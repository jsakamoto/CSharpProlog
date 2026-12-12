namespace CSProlog.Interaction.Test;

public class PrologSessionTest
{
    // The messages of a consult that must succeed.
    private static IReadOnlyList<string> Messages(ConsultResult result)
    {
        result.Error.IsNull();
        return result.Messages;
    }

    [Test]
    public void Classify_QueryMode()
    {
        var session = new PrologSession(new PrologEngine());
        session.InputMode.Is(InputMode.Query);
        session.Classify("human(X).").Is(new SessionInput(true, "human(X)."));
        session.Classify("?- human(X).").Is(new SessionInput(true, " human(X)."));
        session.Classify("  ?-human(X).").Is(new SessionInput(true, "human(X)."));
    }

    [Test]
    public void Classify_ConsultMode()
    {
        var session = new PrologSession(new PrologEngine()) { InputMode = InputMode.Consult };
        session.Classify("human(socrates).").Is(new SessionInput(false, "human(socrates)."));
        session.Classify("?- human(X).").Is(new SessionInput(true, " human(X)."));
        session.Classify(":- dynamic(p/1).").Is(new SessionInput(false, ":- dynamic(p/1)."));
    }

    [Test]
    public void Consult_DescribesAddedClauses()
    {
        var session = new PrologSession(new PrologEngine());
        Messages(session.Consult("human(socrates).")).Is("Added 1 clause to human/1.");
        Messages(session.Consult("human(plato). human(aristotle). mortal(X) :- human(X)."))
            .Is("Added 2 clauses to human/1.", "Added 1 clause to mortal/1.");
        Messages(session.Consult("'hello world'(x).")).Is("Added 1 clause to 'hello world'/1.");
    }

    [Test]
    public void Consult_DescribesRemovedClauses()
    {
        var session = new PrologSession(new PrologEngine());
        session.Consult("p(1). p(2).");
        Messages(session.Consult(":- retract(p(1)).")).Is("Removed 1 clause from p/1.");
    }

    [Test]
    public void Consult_DescribesAClauseReplacedByAnother()
    {
        var session = new PrologSession(new PrologEngine());
        session.Consult("p(a).");
        Messages(session.Consult(":- retract(p(a)), assertz(p(b)).")).Is("Removed 1 clause from p/1.", "Added 1 clause to p/1.");
    }

    [Test]
    public void Consult_DescribesAnAbolishedPredicate()
    {
        var session = new PrologSession(new PrologEngine());
        session.Consult("p(a). p(b).");
        Messages(session.Consult(":- abolish(p/1).")).Is("Removed 2 clauses from p/1.");
    }

    [Test]
    public void Consult_DirectiveOnly_GivesNoMessage()
    {
        var session = new PrologSession(new PrologEngine());
        Messages(session.Consult(":- true.")).Count.Is(0);
    }

    [Test]
    public void Consult_ReplacingALibraryPredicate_IsDescribed()
    {
        var session = new PrologSession(new PrologEngine());
        Messages(session.Consult("member(x, y).")).Is("Added 1 clause to member/2.");
    }

    [Test]
    public void Engine_IsTheGivenOne()
    {
        var engine = new PrologEngine();
        new PrologSession(engine).Engine.IsSameReferenceAs(engine);
    }
}

public class ConsultErrorTest
{
    [Test]
    public void Consult_SyntaxError_KeepsMessagesOfClausesReadBefore()
    {
        var session = new PrologSession(new PrologEngine());
        var result = session.Consult("p(1).\np(2");
        result.Messages.Is("Added 1 clause to p/1.");
        result.Error.IsInstanceOf<PrologSyntaxException>().Line.Is(2);
    }

    [Test]
    public async Task ConsultAsync_DescribesAddedClausesAndErrors()
    {
        var session = new PrologSession(new PrologEngine());
        var result = await session.ConsultAsync("p(1).\n:- assertz(p(2)).\n:- fail.");
        result.Messages.Is("Added 2 clauses to p/1.");
        result.Error.IsInstanceOf<PrologException>().ErrorTerm.IsInstanceOf<Compound>().Name.Is("directive_failed");
        result.IsCanceled.IsFalse();
    }

    [Test]
    public async Task ConsultAsync_Cancelled_KeepsMessagesOfClausesReadBefore()
    {
        var session = new PrologSession(new PrologEngine());
        using var cancellation = new CancellationTokenSource();
        var consulting = session.ConsultAsync("p(1).\n:- repeat, fail.\np(2).", cancellation.Token);
        consulting.IsCompleted.IsFalse();

        cancellation.Cancel();
        var result = await consulting;
        result.IsCanceled.IsTrue();
        result.Error.IsNull();
        result.Messages.Is("Added 1 clause to p/1.");
    }
}

public class FormatErrorTest
{
    [Test]
    public void SyntaxError()
    {
        var session = new PrologSession(new PrologEngine());
        var error = session.Consult("p(1).\np(2").Error!;
        session.FormatError(error).Is("ERROR: syntax error: comma_or_close_expected (line 2, column 4)");
    }

    [Test]
    public void OtherError()
    {
        var session = new PrologSession(new PrologEngine());
        var error = Assert.Throws<PrologException>(() => session.Engine.Solve("undefined_thing.").ToList())!;
        session.FormatError(error).Is("ERROR: error(existence_error(procedure,undefined_thing/0),_G1)");
    }
}

// The CLI and the playground run the input on Enter only when this says that it is complete.
public class InputCompletionTest
{
    [TestCase("human(socrates).")]
    [TestCase(".")]
    [TestCase("X = 1 .  ")]
    [TestCase("a. b.")]
    [TestCase("member(X, [a, b]). % first two members")]
    [TestCase("member(X, [a, b]). /* first two */")]
    [TestCase("X = 'a. b'.")]
    [TestCase("X = \"a\".")]
    public void Complete(string input) => PrologSession.IsComplete(input).IsTrue();

    [TestCase("")]
    [TestCase(";")]
    [TestCase("member(X, [a, b])")]
    [TestCase("a. b")]
    [TestCase("X = 'a.")]
    [TestCase("X = \"a.")]
    [TestCase("X = 1. /* not closed")]
    [TestCase("X = a.b")]
    public void NotComplete(string input) => PrologSession.IsComplete(input).IsFalse();
}
