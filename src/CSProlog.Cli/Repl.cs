using System.Text;

namespace CSProlog.Cli;

/// <summary>
/// The interactive console. It reads input until a period, then consults it or runs it as a query.
/// </summary>
internal sealed class Repl
{
    private readonly CommandLineOptions options;
    private readonly PrologSession session;
    private readonly bool interactive = !Console.IsInputRedirected;
    private CancellationTokenSource? runningQuery;

    public Repl(CommandLineOptions options)
    {
        this.options = options;
        var engine = new PrologEngine { Tracer = this.Trace };
        CliBuiltins.Register(engine);
        this.session = new PrologSession(engine) { InputMode = options.InputMode };
    }

    public async Task<int> RunAsync()
    {
        Console.CancelKeyPress += this.OnCancelKeyPress;
        await using var editor = this.interactive ? new LineEditor(LineEditor.DefaultHistoryPath) : null;
        try
        {
            foreach (var file in this.options.Files)
            {
                this.Guard(() => CliBuiltins.ConsultFile(this.session.Engine, file));
            }
            if (this.interactive)
            {
                Console.WriteLine($"CSProlog {Program.Version}");
                Console.WriteLine("Type \"halt.\" to exit.");
            }
            while (await this.ReadInputAsync(editor) is ({ } input, var promptCancellation))
            {
                var classified = this.session.Classify(input);
                if (classified.IsQuery)
                {
                    this.Guard(() => this.RunQuery(classified.Text, promptCancellation));
                }
                else
                {
                    this.Consult(classified.Text);
                }
            }
            return 0;
        }
        catch (HaltException halt)
        {
            return halt.ExitCode;
        }
        finally
        {
            Console.CancelKeyPress -= this.OnCancelKeyPress;
        }
    }

    public static bool IsComplete(string input) => input.TrimEnd().EndsWith('.');

    // Reads input until it ends with a period. Gives null text at the end of input.
    // On a terminal, the line editor also gives a token that Ctrl+C cancels while the input runs.
    private async Task<(string? Text, CancellationToken Cancellation)> ReadInputAsync(LineEditor? editor)
    {
        var buffer = new StringBuilder();
        while (true)
        {
            var promptText = buffer.Length > 0 ? "|    " : this.session.InputMode == InputMode.Query ? "?- " : "|: ";
            if (editor is not null)
            {
                var (text, cancellation) = await editor.ReadAsync(promptText);
                if (text is null)
                {
                    return (buffer.Length > 0 ? buffer.ToString() : null, default);
                }
                if (buffer.Length == 0 && string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }
                buffer.Append(text).Append('\n');
                if (IsComplete(text))
                {
                    return (buffer.ToString(), cancellation);
                }
                continue;
            }
            var line = Console.ReadLine();
            if (line is null)
            {
                return (buffer.Length > 0 ? buffer.ToString() : null, default);
            }
            if (buffer.Length == 0 && string.IsNullOrWhiteSpace(line))
            {
                continue;
            }
            buffer.Append(line).Append('\n');
            if (IsComplete(line))
            {
                return (buffer.ToString(), default);
            }
        }
    }

    private void Consult(string text)
    {
        var result = this.session.Consult(text);
        foreach (var message in result.Messages)
        {
            Console.WriteLine(message);
        }
        if (result.Error is not null)
        {
            this.ShowError(result.Error);
        }
    }

    private void RunQuery(string query, CancellationToken promptCancellation)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(promptCancellation);
        this.runningQuery = cancellation;
        try
        {
            using var answers = this.session.Engine.Solve(query, cancellation.Token).GetEnumerator();
            while (answers.MoveNext())
            {
                Console.Write(answers.Current.ToString());
                if (!this.AskForNextAnswer())
                {
                    Console.WriteLine(".");
                    return;
                }
                Console.WriteLine(" ;");
            }
            Console.WriteLine("false.");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine();
            Console.WriteLine("% Execution aborted");
        }
        finally
        {
            this.runningQuery = null;
        }
    }

    // ";", "n", and space ask for the next answer. Enter and "." stop. Redirected input always takes all answers.
    private bool AskForNextAnswer()
    {
        if (!this.interactive)
        {
            return true;
        }
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            switch (key.KeyChar)
            {
                case ';' or 'n' or ' ':
                    return true;
                case '\r' or '\n' or '.' or 'c' or 'a':
                    return false;
            }
        }
    }

    // Shows each traced port. On a terminal, it waits for a key, as the tracers of other Prolog systems do.
    private ValueTask<TraceAction> Trace(TraceEvent e)
    {
        var line = $"   {e.Port}: ({e.Depth}) {this.session.Engine.FormatTerm(e.Goal)}";
        if (!this.interactive)
        {
            Console.WriteLine(line);
            return ValueTask.FromResult(TraceAction.Continue);
        }
        Console.Write(line + " ? ");
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            TraceAction? action = key.Key == ConsoleKey.Enter ? TraceAction.Continue : key.KeyChar switch
            {
                'c' or ' ' => TraceAction.Continue,
                's' => TraceAction.Skip,
                'l' => TraceAction.Leap,
                'a' => TraceAction.Abort,
                _ => null,
            };
            if (action is { } chosen)
            {
                Console.WriteLine(chosen switch
                {
                    TraceAction.Skip => "skip",
                    TraceAction.Leap => "leap",
                    TraceAction.Abort => "abort",
                    _ => "creep",
                });
                return ValueTask.FromResult(chosen);
            }
            Console.Write("\n   Enter or c: creep, s: skip, l: leap, a: abort ? ");
        }
    }

    // Shows a Prolog error and goes on. halt/0 and halt/1 still end the session.
    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (PrologException exception)
        {
            this.ShowError(exception);
        }
    }

    private void ShowError(PrologException exception) => Console.WriteLine(this.session.FormatError(exception));

    // Ctrl+C stops a running query. At the prompt, it ends the CLI as usual.
    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        if (this.runningQuery is { } query)
        {
            e.Cancel = true;
            query.Cancel();
        }
    }
}
