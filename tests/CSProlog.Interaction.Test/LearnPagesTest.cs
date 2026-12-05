using System.Text;
using System.Text.RegularExpressions;
using Toolbelt;

namespace CSProlog.Interaction.Test;

// Runs every runnable example of the Learn Prolog pages and compares the transcript with LearnPages/<page>.txt.
// When they differ, the new transcript is written to LearnPages/<page>.actual.txt, so that it can be reviewed and copied.
public partial class LearnPagesTest
{
    private const int MaxAnswers = 10;

    private static string SolutionDir => FileIO.FindContainerDirToAncestor("*.slnx");

    private static string PagesDir => Path.Combine(SolutionDir, "site", "CSProlog.Site", "Pages", "Learn");

    private static string ExpectedDir => Path.Combine(SolutionDir, "tests", "CSProlog.Interaction.Test", "LearnPages");

    public static IEnumerable<string> Pages()
        => Directory.GetFiles(Path.Combine(FileIO.FindContainerDirToAncestor("*.slnx"), "site", "CSProlog.Site", "Pages", "Learn"), "*.md")
            .Select(Path.GetFileNameWithoutExtension)
            .Order()!;

    [GeneratedRegex("^```prolog-run\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex RunnableBlock();

    [TestCaseSource(nameof(Pages))]
    public async Task Examples_GiveTheExpectedTranscript(string page)
    {
        var markdown = File.ReadAllText(Path.Combine(PagesDir, page + ".md")).ReplaceLineEndings("\n");
        var transcript = new StringBuilder();
        var number = 0;
        foreach (Match example in RunnableBlock().Matches(markdown))
        {
            transcript.Append($"=== Example {++number}\n");
            transcript.Append(await RunAsync(example.Groups[1].Value));
        }

        var expectedPath = Path.Combine(ExpectedDir, page + ".txt");
        var actualPath = Path.Combine(ExpectedDir, page + ".actual.txt");
        // nl/0 writes the new line of the platform, which is "\r\n" on Windows but "\n" in the browser.
        var actual = transcript.ToString().ReplaceLineEndings("\n");
        var expected = File.Exists(expectedPath) ? File.ReadAllText(expectedPath).ReplaceLineEndings("\n") : null;
        if (actual == expected)
        {
            File.Delete(actualPath);
            return;
        }
        Directory.CreateDirectory(ExpectedDir);
        File.WriteAllText(actualPath, actual);
        Assert.Fail($"The transcript of {page}.md differs from {expectedPath}. See {actualPath}.");
    }

    // Runs an example as the runnable area does, asking for up to MaxAnswers answers of each query.
    // Clauses that were added without an error are left out, so that the transcript shows only what matters.
    private static async Task<string> RunAsync(string code)
    {
        // The same settings as PrologCell.razor of the site.
        var engine = new PrologEngine { OccursCheck = true };
        var output = new StringWriter();
        engine.SetOutput(output);
        var session = new PrologSession(engine) { InputMode = InputMode.Consult };

        var lines = new List<string>();
        var answers = 0;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await PrologScript.RunAsync(session, code, output, (kind, text) =>
        {
            switch (kind)
            {
                case ScriptEntryKind.Input when !text.StartsWith("|: ", StringComparison.Ordinal):
                    answers = 0;
                    lines.Add(text);
                    break;
                case ScriptEntryKind.Input or ScriptEntryKind.Message:
                    break;
                case ScriptEntryKind.Output:
                    // Normalize first and drop only the last new line, so that blank lines are kept on every platform.
                    var block = text.ReplaceLineEndings("\n");
                    if (block.EndsWith('\n')) block = block[..^1];
                    lines.Add("| " + block.Replace("\n", "\n| ", StringComparison.Ordinal));
                    break;
                case ScriptEntryKind.Answer:
                    answers++;
                    lines.Add(text);
                    break;
                default:
                    lines.Add(text);
                    break;
            }
        }, _ => Task.FromResult(answers < MaxAnswers), timeout.Token);
        return string.Join("\n", lines) + "\n";
    }
}
