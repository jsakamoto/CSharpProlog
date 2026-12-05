using PrettyPrompt;
using PrettyPrompt.Consoles;
using PrettyPrompt.Highlighting;

namespace CSProlog.Cli;

/// <summary>
/// Reads input from a terminal with line editing and a command history that is saved to a file, using PrettyPrompt.
/// </summary>
internal sealed class LineEditor : IAsyncDisposable
{
    private readonly Prompt prompt;
    private readonly PromptConfiguration configuration;

    public LineEditor(string historyPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(historyPath)!);
        this.configuration = new PromptConfiguration(prompt: new FormattedString(""));
        this.prompt = new Prompt(historyPath, new InputCallbacks(), configuration: this.configuration);
    }

    public static string DefaultHistoryPath
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".csprolog", "history");

    // Gives null when the user ends the input with Ctrl+D. Ctrl+C at the prompt gives an empty string.
    public async Task<(string? Text, CancellationToken CancellationToken)> ReadAsync(string promptText)
    {
        this.configuration.Prompt = new FormattedString(promptText);
        var result = await this.prompt.ReadLineAsync();
        if (result.IsSuccess)
        {
            return (result.Text, result.CancellationToken);
        }
        var key = result.SubmitKeyInfo;
        var endOfInput = key.Key == ConsoleKey.D && key.Modifiers.HasFlag(ConsoleModifiers.Control);
        return (endOfInput ? null : "", CancellationToken.None);
    }

    public ValueTask DisposeAsync() => this.prompt.DisposeAsync();

    // Enter inserts a new line, instead of submitting, until the input ends with a period.
    private sealed class InputCallbacks : PromptCallbacks
    {
        protected override Task<KeyPress> TransformKeyPressAsync(string text, int caret, KeyPress keyPress, CancellationToken cancellationToken)
        {
            var key = keyPress.ConsoleKeyInfo;
            if (key.Key == ConsoleKey.Enter && key.Modifiers == 0 && !Repl.IsComplete(text))
            {
                var newLine = new ConsoleKeyInfo('\n', ConsoleKey.Enter, shift: true, alt: false, control: false);
                return Task.FromResult(new KeyPress(newLine, keyPress.PastedText));
            }
            return Task.FromResult(keyPress);
        }
    }
}
