using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class CancellationTest
{
    [Test]
    public void CancelledToken_StopsTheQuery()
    {
        var engine = new PrologEngine();
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => engine.Solve(A("true"), source.Token).ToList());
    }

    [Test]
    public void EndlessQuery_IsStopped()
    {
        var engine = new PrologEngine();
        engine.AddClause(Rule(A("loop"), A("loop")));
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        Assert.Throws<OperationCanceledException>(() => engine.Solve(A("loop"), source.Token).ToList());
    }

    [Test]
    public void RepeatFailLoop_IsStopped()
    {
        var engine = new PrologEngine();
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        Assert.Throws<OperationCanceledException>(() => engine.Solve(And(A("repeat"), A("fail")), source.Token).ToList());
    }

    [Test]
    public void PredicateContext_HasTheToken()
    {
        var engine = new PrologEngine();
        using var source = new CancellationTokenSource();
        var seen = CancellationToken.None;
        engine.DefineDeterministicPredicate("peek", 0, (context, _) =>
        {
            seen = context.CancellationToken;
            return true;
        });

        engine.Solve(A("peek"), source.Token).ToList();
        seen.Is(source.Token);
    }
}
