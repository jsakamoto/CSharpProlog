using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class TypeAndCompareTest
{
    private static int Count(Term query) => new PrologEngine().Solve(query).Count();

    [Test]
    public void TypeChecks()
    {
        var x = new Var("X");
        Count(C("var", x)).Is(1);
        Count(C("var", A("a"))).Is(0);
        Count(And(C("=", x, A("a")), C("var", x))).Is(0);
        Count(C("nonvar", A("a"))).Is(1);
        Count(C("nonvar", x)).Is(0);
        Count(C("atom", A("a"))).Is(1);
        Count(C("atom", Term.CreateList())).Is(1);
        Count(C("atom", I(1))).Is(0);
        Count(C("integer", I(1))).Is(1);
        Count(C("integer", A("a"))).Is(0);
        Count(C("number", I(1))).Is(1);
        Count(C("atomic", A("a"))).Is(1);
        Count(C("atomic", I(1))).Is(1);
        Count(C("atomic", C("f", A("a")))).Is(0);
        Count(C("compound", C("f", A("a")))).Is(1);
        Count(C("compound", A("a"))).Is(0);
        Count(C("callable", A("a"))).Is(1);
        Count(C("callable", C("f", A("a")))).Is(1);
        Count(C("callable", I(1))).Is(0);
        Count(C("is_list", Term.CreateList(A("a"), A("b")))).Is(1);
        Count(C("is_list", Term.CreateList())).Is(1);
        Count(C("is_list", C(".", A("a"), x))).Is(0);
        Count(C("is_list", A("a"))).Is(0);
    }

    [Test]
    public void OnceIgnoreForall()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("num", I(1)));
        engine.AddClause(C("num", I(2)));
        var x = new Var("X");
        engine.Solve(C("once", C("num", x))).Select(s => s[x]).Is(I(1));
        engine.Solve(C("ignore", A("fail"))).Count().Is(1);
        engine.Solve(C("ignore", C("num", x))).Select(s => s[x]).Is(I(1));
        engine.Solve(C("forall", C("num", x), C(">", x, I(0)))).Count().Is(1);
        engine.Solve(C("forall", C("num", x), C(">", x, I(1)))).Count().Is(0);
    }

    [Test]
    public void StructuralEquality()
    {
        var (x, y) = (new Var("X"), new Var("Y"));
        Count(C("==", C("f", A("a")), C("f", A("a")))).Is(1);
        Count(C("==", x, x)).Is(1);
        Count(C("==", x, y)).Is(0);
        Count(And(C("=", x, y), C("==", x, y))).Is(1);
        Count(C("\\==", x, y)).Is(1);
        Count(C("\\==", A("a"), A("a"))).Is(0);
    }

    [Test]
    public void NotUnifiable()
    {
        var x = new Var("X");
        Count(C("\\=", A("a"), A("b"))).Is(1);
        Count(C("\\=", x, A("b"))).Is(0);
        var engine = new PrologEngine();
        engine.Solve(And(C("\\+", C("\\=", x, A("b"))), A("true"))).Single()[x].IsInstanceOf<Var>();
    }

    [Test]
    public void StandardOrder()
    {
        var x = new Var("X");
        Count(C("@<", x, I(1))).Is(1);
        Count(C("@<", I(1), A("a"))).Is(1);
        Count(C("@<", A("a"), C("f", A("a")))).Is(1);
        Count(C("@<", I(1), I(2))).Is(1);
        Count(C("@<", A("abc"), A("abd"))).Is(1);
        Count(C("@<", C("g", A("a")), C("f", A("a"), A("b")))).Is(1);
        Count(C("@<", C("f", A("b")), C("g", A("a")))).Is(1);
        Count(C("@<", C("f", A("a"), A("b")), C("f", A("a"), A("c")))).Is(1);
        Count(C("@>", A("b"), A("a"))).Is(1);
        Count(C("@=<", A("a"), A("a"))).Is(1);
        Count(C("@>=", A("a"), A("b"))).Is(0);
    }

    [Test]
    public void Compare()
    {
        var engine = new PrologEngine();
        var order = new Var("O");
        engine.Solve(C("compare", order, I(1), I(2))).Single()[order].Is(A("<"));
        engine.Solve(C("compare", order, A("a"), A("a"))).Single()[order].Is(A("="));
        engine.Solve(C("compare", order, A("b"), A("a"))).Single()[order].Is(A(">"));
        engine.Solve(C("compare", A("<"), I(2), I(1))).Count().Is(0);
        Assert.Throws<PrologException>(() => engine.Solve(C("compare", I(1), A("a"), A("b"))).ToList())
            .IsError(C("type_error", A("atom"), I(1)));
        Assert.Throws<PrologException>(() => engine.Solve(C("compare", A("foo"), A("a"), A("b"))).ToList())
            .IsError(C("domain_error", A("order"), A("foo")));
    }
}

public class VariableOrderTest
{
    // Without this, comparing new variables in a failure-driven loop would grow the table for the whole query.
    [Test]
    public void Backtracking_ForgetsTheOrderOfVariablesComparedAfterTheChoicePoint()
    {
        var bindings = new Bindings(new PrologEngine());
        var (x, y, z) = (new Var("X"), new Var("Y"), new Var("Z"));
        bindings.GetVariableOrder(x).Is(0);
        var mark = bindings.Mark;
        bindings.GetVariableOrder(y).Is(1);
        bindings.UndoTo(mark);
        bindings.GetVariableOrder(z).Is(1);
        bindings.GetVariableOrder(x).Is(0);
    }
}
