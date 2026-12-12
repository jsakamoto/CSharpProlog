namespace CSProlog.Interaction.Test;

public class PrologScriptTest
{
    // Runs the text, asking for every answer.
    private static async Task<List<string>> RunAsync(string text)
    {
        var engine = new PrologEngine();
        var output = new StringWriter();
        engine.SetOutput(output);
        var session = new PrologSession(engine) { InputMode = InputMode.Consult };
        var lines = new List<string>();
        await PrologScript.RunAsync(session, text, output, (kind, line) => lines.Add($"{kind}: {line}"), _ => Task.FromResult(true));
        return lines;
    }

    [Test]
    public void Split_EndsEachInputAtItsPeriod()
    {
        PrologScript.Split("a. % note.\n/* b. */ p(X) :-\n  q(X, 'x. y').\n?- p(1.5).\n% end\n")
            .Is("a.", "p(X) :-\n  q(X, 'x. y').", "?- p(1.5).");
    }

    [Test]
    public void Split_KeepsTextItCannotSplit()
    {
        PrologScript.Split("a.\nb").Is("a.", "b");
        PrologScript.Split("a.\n'b.\nc.").Is("a.", "'b.\nc.");
        PrologScript.Split("a.\n/* b.").Is("a.", "/* b.");
    }

    [Test]
    public async Task Run_AddsClausesAndAnswersQueries()
    {
        var lines = await RunAsync("p(1).\n% A comment before a query.\n?- p(X).\n?- write(hi).");
        lines.Is(
            "Message: Added 1 clause.",
            "Input: ?- p(X).",
            "Answer: X = 1",
            "Answer: false.",
            "Input: ?- write(hi).",
            "Output: hi",
            "Answer: true",
            "Answer: false.");
    }

    [Test]
    public async Task Run_CountsTheClausesAddedInARowInOneLine()
    {
        var lines = await RunAsync("p(1).\np(2).\n% Another predicate.\nq(a).\n?- true.\np(3).");
        lines.Is(
            "Message: Added 3 clauses.",
            "Input: ?- true.",
            "Answer: true",
            "Answer: false.",
            "Message: Added 1 clause.");
    }

    [Test]
    public async Task Run_EchoesInputsThatDoMoreThanAddClauses()
    {
        var lines = await RunAsync("p(1).\n:- assertz(p(2)).\n:- write(hi).\nq(.\np(3).");
        lines.Count.Is(8);
        lines.Take(6).Is(
            "Message: Added 1 clause.",
            "Input: |: :- assertz(p(2)).",
            "Message: Added 1 clause to p/1.",
            "Input: |: :- write(hi).",
            "Output: hi",
            "Input: |: q(.");
        lines[6].StartsWith("Error: ERROR: syntax error").IsTrue();
        lines[7].Is("Message: Added 1 clause.");
    }

    [Test]
    public async Task Run_GoesOnAfterAnError()
    {
        var lines = await RunAsync("p(.\n?- true.");
        lines.Count.Is(5);
        lines[1].StartsWith("Error: ERROR: syntax error").IsTrue();
        lines[3].Is("Answer: true");
    }

    [Test]
    public async Task Run_StopsWhenCancelledInAnEndlessDirective()
    {
        var session = new PrologSession(new PrologEngine()) { InputMode = InputMode.Consult };
        using var cancellation = new CancellationTokenSource();
        var lines = new List<string>();
        var running = PrologScript.RunAsync(session, "p(1).\n:- repeat, fail.\n?- true.", new StringWriter(), (kind, line) => lines.Add($"{kind}: {line}"), _ => Task.FromResult(true), cancellation.Token);
        running.IsCompleted.IsFalse();

        cancellation.Cancel();
        await running;
        lines.Is("Message: Added 1 clause.", "Input: |: :- repeat, fail.", "Info: % Execution aborted");
    }

    [Test]
    public async Task Run_StopsWhenCancelledWhileWaitingForTheChoice()
    {
        var session = new PrologSession(new PrologEngine()) { InputMode = InputMode.Consult };
        using var cancellation = new CancellationTokenSource();
        var lines = new List<string>();
        await PrologScript.RunAsync(session, "?- member(X, [1, 2]).\n?- true.", new StringWriter(), (_, line) => lines.Add(line), token =>
        {
            cancellation.Cancel();
            return Task.FromCanceled<bool>(token);
        }, cancellation.Token);
        lines.Is("?- member(X, [1, 2]).", "X = 1", "% Execution aborted");
    }
}
