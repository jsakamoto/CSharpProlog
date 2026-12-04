using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class EngineStateTest
{
    private sealed class MyState
    {
        public int Count { get; set; }
    }

    [Test]
    public void AddState_ThenGetState()
    {
        var engine = new PrologEngine();
        var state = new MyState();
        engine.AddState(state);

        engine.GetState<MyState>().IsSameReferenceAs(state);
        engine.TryGetState<MyState>(out var found).IsTrue();
        found.IsSameReferenceAs(state);
    }

    [Test]
    public void MissingState()
    {
        var engine = new PrologEngine();
        engine.TryGetState<MyState>(out var found).IsFalse();
        found.IsNull();
        Assert.Throws<InvalidOperationException>(() => engine.GetState<MyState>());
    }

    [Test]
    public void AddState_Twice_Throws()
    {
        var engine = new PrologEngine();
        engine.AddState(new MyState());
        Assert.Throws<InvalidOperationException>(() => engine.AddState(new MyState()));
    }

    [Test]
    public void State_IsPerEngine()
    {
        var engine1 = new PrologEngine();
        var engine2 = new PrologEngine();
        engine1.AddState(new MyState());
        engine2.TryGetState<MyState>(out _).IsFalse();
    }

    [Test]
    public void Predicate_ReachesStateThroughContext()
    {
        var engine = new PrologEngine();
        engine.AddState(new MyState());
        engine.DefineDeterministicPredicate("count_up", 0, (context, _) =>
        {
            context.GetState<MyState>().Count++;
            return context.TryGetState<MyState>(out var found);
        });

        engine.Solve(A("count_up")).Count().Is(1);
        engine.GetState<MyState>().Count.Is(1);
    }
}
