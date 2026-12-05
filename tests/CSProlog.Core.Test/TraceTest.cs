using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class TraceTest
{
    // Records each reported port as "Port Depth Goal".
    private static List<string> Record(PrologEngine engine, Func<TraceEvent, TraceAction>? decide = null)
    {
        var events = new List<string>();
        engine.Tracer = e =>
        {
            events.Add($"{e.Port} {e.Depth} {e.Goal}");
            return ValueTask.FromResult(decide?.Invoke(e) ?? TraceAction.Continue);
        };
        return events;
    }

    private static PrologEngine CreateEngine()
    {
        var engine = new PrologEngine();
        engine.AddClause(Rule(A("p"), A("q")));
        engine.AddClause(A("q"));
        engine.AddClause(Rule(A("r"), A("fail")));
        engine.AddClause(C("num", I(1)));
        engine.AddClause(C("num", I(2)));
        return engine;
    }

    private static void TraceOn(PrologEngine engine) => engine.Solve(A("trace")).Count().Is(1);

    [Test]
    public void WithoutTracer_TraceDoesNothing()
    {
        var engine = CreateEngine();
        TraceOn(engine);
        engine.Solve(A("p")).Count().Is(1);
    }

    [Test]
    public void TraceOff_ReportsNothing()
    {
        var engine = CreateEngine();
        var events = Record(engine);
        engine.Solve(A("p")).Count().Is(1);
        events.Count.Is(0);
    }

    [Test]
    public void CallAndExit()
    {
        var engine = CreateEngine();
        var events = Record(engine);
        TraceOn(engine);
        events.Clear();
        engine.Solve(A("p")).ToList();
        events.Is("Call 1 p", "Call 2 q", "Exit 2 q", "Exit 1 p", "Fail 2 q", "Fail 1 p");
    }

    [Test]
    public void Fail()
    {
        var engine = CreateEngine();
        var events = Record(engine);
        TraceOn(engine);
        events.Clear();
        engine.Solve(A("r")).Count().Is(0);
        events.Is("Call 1 r", "Call 2 fail", "Fail 2 fail", "Fail 1 r");
    }

    [Test]
    public void Redo()
    {
        var engine = CreateEngine();
        var events = Record(engine);
        TraceOn(engine);
        events.Clear();
        var x = new Var("X");
        engine.Solve(And(C("num", x), C(">", x, I(1)))).Select(s => s[x]).Is(I(2));
        events.Take(7).Is(
            "Call 1 num(X)", "Exit 1 num(1)", "Call 1 >(1, 1)", "Fail 1 >(1, 1)",
            "Redo 1 num(X)", "Exit 1 num(2)", "Call 1 >(2, 1)");
    }

    [Test]
    public void NondeterministicBuiltin()
    {
        var engine = CreateEngine();
        var events = Record(engine);
        TraceOn(engine);
        events.Clear();
        var x = new Var("X");
        engine.Solve(C("between", I(1), I(2), x)).Count().Is(2);
        events.Is("Call 1 between(1, 2, X)", "Exit 1 between(1, 2, 1)", "Redo 1 between(1, 2, X)", "Exit 1 between(1, 2, 2)",
            "Redo 1 between(1, 2, X)", "Fail 1 between(1, 2, X)");
    }

    [Test]
    public void Skip_HidesTheInsideOfTheCall()
    {
        var engine = CreateEngine();
        var events = Record(engine, e => e.Port == TracePort.Call && e.Goal is Atom { Name: "p" } ? TraceAction.Skip : TraceAction.Continue);
        TraceOn(engine);
        events.Clear();
        engine.Solve(A("p")).First();
        events.Is("Call 1 p", "Exit 1 p");
    }

    [Test]
    public void Skip_EndsWhenAnExceptionLeavesTheSkippedCall()
    {
        var engine = CreateEngine();
        engine.AddClause(Rule(A("boom"), C("throw", A("oops"))));
        engine.AddClause(Rule(A("after"), A("q")));
        var events = Record(engine, e => e.Port == TracePort.Call && e.Goal is Atom { Name: "boom" } ? TraceAction.Skip : TraceAction.Continue);
        TraceOn(engine);
        events.Clear();
        engine.Solve(C("catch", A("boom"), A("oops"), A("after"))).First();
        events.Is("Call 1 boom", "Call 1 after", "Call 2 q", "Exit 2 q", "Exit 1 after");
    }

    [Test]
    public void Cancellation_StopsWaitingForTheTracer()
    {
        var engine = CreateEngine();
        engine.Tracer = _ => new ValueTask<TraceAction>(new TaskCompletionSource<TraceAction>().Task);
        TraceOn(engine);
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        Assert.Catch<OperationCanceledException>(() => engine.Solve(A("p"), source.Token).ToList());
    }

    [Test]
    public async Task Cancellation_StopsWaitingForTheTracer_Async()
    {
        var engine = CreateEngine();
        engine.Tracer = _ => new ValueTask<TraceAction>(new TaskCompletionSource<TraceAction>().Task);
        TraceOn(engine);
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.CatchAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in engine.SolveAsync(A("p"), source.Token))
            {
            }
        });
    }

    [Test]
    public void Abort_StopsTheQuery()
    {
        var engine = CreateEngine();
        Record(engine, e => e.Goal is Atom { Name: "q" } ? TraceAction.Abort : TraceAction.Continue);
        TraceOn(engine);
        Assert.Throws<OperationCanceledException>(() => engine.Solve(A("p")).ToList());
    }

    [Test]
    public void Leap_GoesOnToTheNextSpyPoint()
    {
        var engine = CreateEngine();
        var events = Record(engine, e => e.Goal is Atom { Name: "p" } && e.Port == TracePort.Call ? TraceAction.Leap : TraceAction.Continue);
        engine.Solve(C("spy", C("/", A("q"), I(0)))).Count().Is(1);
        TraceOn(engine);
        events.Clear();
        engine.Solve(A("p")).First();
        events.Is("Call 1 p", "Call 2 q", "Exit 2 q");
    }

    [Test]
    public void SpyPoint_WithoutTrace()
    {
        var engine = CreateEngine();
        var events = Record(engine);
        engine.Solve(C("spy", A("q"))).Count().Is(1);
        engine.Solve(A("p")).First();
        events.Is("Call 2 q", "Exit 2 q");

        events.Clear();
        engine.Solve(C("nospy", A("q"))).Count().Is(1);
        engine.Solve(A("p")).First();
        events.Count.Is(0);
    }

    [Test]
    public void Notrace()
    {
        var engine = CreateEngine();
        var events = Record(engine);
        TraceOn(engine);
        engine.Solve(A("notrace")).Count().Is(1);
        events.Clear();
        engine.Solve(A("p")).First();
        events.Count.Is(0);
    }

    [Test]
    public void CutAndControlConstructs_AreNotReported()
    {
        var engine = CreateEngine();
        var x = new Var("X");
        engine.AddClause(Rule(C("first", x), And(C("num", x), A("!"))));
        var events = Record(engine);
        TraceOn(engine);
        events.Clear();
        engine.Solve(C("first", x)).Select(s => s[x]).Is(I(1));
        events.Is("Call 1 first(X)", "Call 2 num(X)", "Exit 2 num(1)", "Exit 1 first(1)", "Fail 1 first(X)");
    }

    [Test]
    public async Task AsyncTracer_WithSolveAsync()
    {
        var engine = CreateEngine();
        var events = new List<string>();
        engine.Tracer = async e =>
        {
            await Task.Delay(1);
            events.Add($"{e.Port} {e.Goal}");
            return TraceAction.Continue;
        };
        TraceOn(engine);
        events.Clear();
        var solutions = 0;
        await foreach (var _ in engine.SolveAsync(A("p")))
        {
            solutions++;
        }
        solutions.Is(1);
        events.Is("Call p", "Call q", "Exit q", "Exit p", "Fail q", "Fail p");
    }

    [Test]
    public void AsyncTracer_WithSolve()
    {
        var engine = CreateEngine();
        var events = new List<string>();
        engine.Tracer = async e =>
        {
            await Task.Delay(1);
            events.Add($"{e.Port} {e.Goal}");
            return TraceAction.Continue;
        };
        TraceOn(engine);
        events.Clear();
        engine.Solve(A("p")).Count().Is(1);
        events.Is("Call p", "Call q", "Exit q", "Exit p", "Fail q", "Fail p");
    }

    [Test]
    public void ExceptionThroughTracedCalls()
    {
        var engine = CreateEngine();
        engine.AddClause(Rule(A("boom"), C("throw", A("oops"))));
        var events = Record(engine);
        TraceOn(engine);
        events.Clear();
        engine.Solve(C("catch", A("boom"), A("oops"), A("true"))).Count().Is(1);
        // No port reports that boom and throw/1 ended, because there is no Exception port. The recovery has the depth of catch/3.
        events.Is("Call 1 boom", "Call 2 throw(oops)", "Call 1 true", "Exit 1 true", "Fail 1 true");
    }
}
