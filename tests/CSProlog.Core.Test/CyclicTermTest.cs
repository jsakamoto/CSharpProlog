using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class CyclicTermTest
{
    [Test]
    public void CyclicSolution_ThrowsInsteadOfCrashing()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        Assert.Throws<PrologException>(() => engine.Solve(C("=", x, C("f", x))).ToList())
            .IsError(C("type_error", A("acyclic_term"), x));
        var l = new Var("L");
        Assert.Throws<PrologException>(() => engine.Solve(C("=", l, C(".", A("a"), l))).ToList())
            .IsError(C("type_error", A("acyclic_term"), l));
    }

    [Test]
    public void SharedSubterms_AreNotCyclic()
    {
        var engine = new PrologEngine();
        var (x, y) = (new Var("X"), new Var("Y"));
        engine.Solve(And(C("=", x, C("g", y, y)), C("=", y, C("f", A("a"))))).Single()[x]
            .Is(C("g", C("f", A("a")), C("f", A("a"))));
    }

    [Test]
    public void UnifyWithOccursCheck()
    {
        var engine = new PrologEngine();
        var (x, y) = (new Var("X"), new Var("Y"));
        engine.Solve(C("unify_with_occurs_check", x, C("f", x))).Count().Is(0);
        engine.Solve(C("unify_with_occurs_check", x, C("f", y))).Single()[x].IsInstanceOf<Compound>();
        engine.Solve(C("unify_with_occurs_check", C("f", x, A("a")), C("f", I(1), A("a")))).Single()[x].Is(I(1));
    }
}
