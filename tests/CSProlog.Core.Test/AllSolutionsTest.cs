using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class AllSolutionsTest
{
    private static Term L(params Term[] items) => Term.CreateList(items);

    private static PrologEngine CreateEngine()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("age", A("peter"), I(7)));
        engine.AddClause(C("age", A("ann"), I(11)));
        engine.AddClause(C("age", A("pat"), I(8)));
        engine.AddClause(C("age", A("tom"), I(5)));
        engine.AddClause(C("age", A("mike"), I(11)));
        engine.AddClause(C("color", A("red")));
        engine.AddClause(C("color", A("blue")));
        engine.AddClause(C("color", A("red")));
        return engine;
    }

    [Test]
    public void Findall_CollectsInOrder()
    {
        var engine = CreateEngine();
        var (x, l) = (new Var("X"), new Var("L"));
        engine.Solve(C("findall", x, C("color", x), l)).Single()[l].Is(L(A("red"), A("blue"), A("red")));
        engine.Solve(C("findall", x, A("fail"), l)).Single()[l].Is(L());
    }

    [Test]
    public void Findall_CopiesTemplateWithFreshVariables()
    {
        var engine = new PrologEngine();
        var (x, y, l) = (new Var("X"), new Var("Y"), new Var("L"));
        var list = engine.Solve(C("findall", C("p", x, y), C("=", x, I(1)), l)).Single()[l].IsInstanceOf<Compound>();
        var element = list.Arguments[0].IsInstanceOf<Compound>();
        element.Arguments[0].Is(I(1));
        element.Arguments[1].IsInstanceOf<Var>().IsNotSameReferenceAs(y);
    }

    [Test]
    public void Findall_LeavesNoBindingsAndNoChoicePoints()
    {
        var engine = CreateEngine();
        var (x, l) = (new Var("X"), new Var("L"));
        var solutions = engine.Solve(C("findall", x, C("color", x), l)).ToList();
        solutions.Count.Is(1);
        solutions[0][x].IsInstanceOf<Var>();
    }

    [Test]
    public void Findall_CutInsideIsLocal()
    {
        var engine = CreateEngine();
        var (x, l) = (new Var("X"), new Var("L"));
        engine.Solve(C("findall", x, And(C("color", x), A("!")), l)).Single()[l].Is(L(A("red")));
    }

    [Test]
    public void Findall_Errors()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(C("findall", new Var("X"), new Var("G"), new Var("L"))).ToList())
            .IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("findall", new Var("X"), A("true"), A("foo"))).ToList())
            .IsError(C("type_error", A("list"), A("foo")));
    }

    [Test]
    public void Findall_InsideCatch()
    {
        var engine = new PrologEngine();
        var l = new Var("L");
        var goal = C("findall", new Var("X"), C("throw", A("oops")), l);
        engine.Solve(C("catch", goal, A("oops"), A("true"))).Single()[l].IsSameReferenceAs(l);
    }

    [Test]
    public void Bagof_GroupsByFreeVariables()
    {
        var engine = CreateEngine();
        var (n, a, l) = (new Var("N"), new Var("A"), new Var("L"));
        var groups = engine.Solve(C("bagof", n, C("age", n, a), l)).Select(s => (s[a], s[l])).ToList();
        groups.Is(
            (I(7), L(A("peter"))),
            (I(11), L(A("ann"), A("mike"))),
            (I(8), L(A("pat"))),
            (I(5), L(A("tom"))));
    }

    // Witnesses that are variants, such as f(_A) and f(_B), make one group. f(_C, _C) and f(_D, _E) are not variants.
    [Test]
    public void Bagof_GroupsVariantWitnesses()
    {
        var engine = new PrologEngine();
        var (a, b, c, d, e) = (new Var("A"), new Var("B"), new Var("C"), new Var("D"), new Var("E"));
        engine.AddClause(C("p", C("f", a), I(1)));
        engine.AddClause(C("p", A("g"), I(2)));
        engine.AddClause(C("p", C("f", b), I(3)));
        engine.AddClause(C("p", C("h", c, c), I(4)));
        engine.AddClause(C("p", C("h", d, e), I(5)));
        var (w, x, l) = (new Var("W"), new Var("X"), new Var("L"));
        engine.Solve(C("bagof", x, C("p", w, x), l)).Select(s => s[l]).Is(L(I(1), I(3)), L(I(2)), L(I(4)), L(I(5)));
    }

    [Test]
    public void Bagof_WithExistentialVariable()
    {
        var engine = CreateEngine();
        var (n, a, l) = (new Var("N"), new Var("A"), new Var("L"));
        engine.Solve(C("bagof", n, C("^", a, C("age", n, a)), l)).Single()[l]
            .Is(L(A("peter"), A("ann"), A("pat"), A("tom"), A("mike")));
    }

    [Test]
    public void Bagof_FailsWhenNoSolution()
    {
        var engine = CreateEngine();
        engine.Solve(C("bagof", new Var("X"), A("fail"), new Var("L"))).Count().Is(0);
    }

    [Test]
    public void Setof_SortsAndRemovesDuplicates()
    {
        var engine = CreateEngine();
        var (x, l) = (new Var("X"), new Var("L"));
        engine.Solve(C("setof", x, C("color", x), l)).Single()[l].Is(L(A("blue"), A("red")));
    }

    [Test]
    public void Setof_GroupsInStandardOrder()
    {
        var engine = CreateEngine();
        var (n, a, l) = (new Var("N"), new Var("A"), new Var("L"));
        var groups = engine.Solve(C("setof", n, C("age", n, a), l)).Select(s => (s[a], s[l])).ToList();
        groups.Is(
            (I(5), L(A("tom"))),
            (I(7), L(A("peter"))),
            (I(8), L(A("pat"))),
            (I(11), L(A("ann"), A("mike"))));
    }

    [Test]
    public void Setof_WithNestedExistentialVariables()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("p", I(1), I(2), A("b")));
        engine.AddClause(C("p", I(3), I(4), A("a")));
        var (x, y, z, l) = (new Var("X"), new Var("Y"), new Var("Z"), new Var("L"));
        engine.Solve(C("setof", z, C("^", x, C("^", y, C("p", x, y, z))), l)).Single()[l].Is(L(A("a"), A("b")));
    }
}
