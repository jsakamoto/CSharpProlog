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
    public void Ground()
    {
        var x = new Var("X");
        Count(C("ground", A("a"))).Is(1);
        Count(C("ground", C("f", A("a"), Term.CreateList(I(1), I(2))))).Is(1);
        Count(C("ground", x)).Is(0);
        Count(C("ground", C("f", A("a"), C("g", x)))).Is(0);
        Count(C("ground", Term.CreateList(I(1), x))).Is(0);
        Count(And(C("=", x, I(1)), C("ground", C("f", x)))).Is(1);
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
    public void StandardOrder_OfFloats()
    {
        Count(C("@<", new Var("X"), F(1.5))).Is(1);
        Count(C("@<", F(1.5), A("a"))).Is(1);
        Count(C("@<", F(1.5), F(2.5))).Is(1);
        Count(C("@<", I(1), F(1.5))).Is(1);
        Count(C("@<", F(1.5), I(2))).Is(1);
        Count(C("@<", F(1.0), I(1))).Is(1);
        Count(C("@<", F(-0.0), F(0.0))).Is(1);
        Count(C("@<", F(0.0), I(0))).Is(1);
        Count(C("==", F(1.5), F(1.5))).Is(1);
        Count(C("==", F(1.0), I(1))).Is(0);

        // 2^53 + 1 is rounded to 2^53 as a float, so the comparison must not turn the integer into a float.
        var large = new Integer(System.Numerics.BigInteger.Pow(2, 53) + 1);
        Count(C("@<", F(9007199254740992.0), large)).Is(1);

        var sorted = new Var("S");
        new PrologEngine().Solve(C("msort", Term.CreateList(I(2), F(1.0), A("a"), I(1), F(1.5)), sorted)).Single()[sorted]
            .Is(Term.CreateList(F(1.0), I(1), F(1.5), I(2), A("a")));
    }

    [Test]
    public void Unify_Floats()
    {
        Count(C("=", F(1.5), F(1.5))).Is(1);
        Count(C("=", F(1.0), I(1))).Is(0);
        Count(C("=", F(0.0), F(-0.0))).Is(0);
    }

    [Test]
    public void TypeChecks_OfFloats()
    {
        Count(C("float", F(1.5))).Is(1);
        Count(C("float", I(1))).Is(0);
        Count(C("number", F(1.5))).Is(1);
        Count(C("integer", F(1.0))).Is(0);
        Count(C("atomic", F(1.5))).Is(1);
        Count(C("atom", F(1.5))).Is(0);
        Count(C("callable", F(1.5))).Is(0);
    }

    [Test]
    public void FunctorAndUniv_OfFloats()
    {
        var engine = new PrologEngine();
        var (name, arity, list, term) = (new Var("N"), new Var("A"), new Var("L"), new Var("T"));
        var solution = engine.Solve(C("functor", F(1.5), name, arity)).Single();
        solution[name].Is(F(1.5));
        solution[arity].Is(I(0));
        engine.Solve(C("functor", term, F(1.5), I(0))).Single()[term].Is(F(1.5));
        engine.Solve(C("=..", F(1.5), list)).Single()[list].Is(Term.CreateList(F(1.5)));
        engine.Solve(C("=..", term, Term.CreateList(F(1.5)))).Single()[term].Is(F(1.5));
        Assert.Throws<PrologException>(() => engine.Solve(C("functor", term, F(1.5), I(1))).ToList())
            .IsError(C("type_error", A("atom"), F(1.5)));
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
