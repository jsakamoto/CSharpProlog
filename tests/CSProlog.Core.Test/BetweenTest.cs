using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class BetweenTest
{
    [Test]
    public void Enumerates()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(C("between", I(1), I(3), x)).Select(s => s[x]).Is(I(1), I(2), I(3));
        engine.Solve(C("between", I(3), I(1), x)).Count().Is(0);
    }

    [Test]
    public void Tests()
    {
        var engine = new PrologEngine();
        engine.Solve(C("between", I(1), I(3), I(2))).Count().Is(1);
        engine.Solve(C("between", I(1), I(3), I(5))).Count().Is(0);
    }

    [Test]
    public void Errors()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        Assert.Throws<PrologException>(() => engine.Solve(C("between", new Var("L"), I(3), x)).ToList())
            .IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("between", A("a"), I(3), x)).ToList())
            .IsError(C("type_error", A("integer"), A("a")));
        Assert.Throws<PrologException>(() => engine.Solve(C("between", I(1), I(3), A("foo"))).ToList())
            .IsError(C("type_error", A("integer"), A("foo")));
    }
}
