using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class TermConstructionTest
{
    private static PrologException Error(Term query)
        => Assert.Throws<PrologException>(() => new PrologEngine().Solve(query).ToList())!;

    [Test]
    public void Functor_Inspects()
    {
        var engine = new PrologEngine();
        var (n, a) = (new Var("N"), new Var("A"));
        var solution = engine.Solve(C("functor", C("foo", A("x"), A("y")), n, a)).Single();
        solution[n].Is(A("foo"));
        solution[a].Is(I(2));
        solution = engine.Solve(C("functor", A("bar"), n, a)).Single();
        solution[n].Is(A("bar"));
        solution[a].Is(I(0));
        engine.Solve(C("functor", I(5), n, a)).Single()[n].Is(I(5));
    }

    [Test]
    public void Functor_Builds()
    {
        var engine = new PrologEngine();
        var t = new Var("T");
        var built = engine.Solve(C("functor", t, A("foo"), I(3))).Single()[t].IsInstanceOf<Compound>();
        built.Name.Is("foo");
        built.Arguments.Count.Is(3);
        built.Arguments.All(arg => arg is Var).IsTrue();
        engine.Solve(C("functor", t, A("bar"), I(0))).Single()[t].Is(A("bar"));
        engine.Solve(C("functor", t, I(7), I(0))).Single()[t].Is(I(7));
    }

    [Test]
    public void Functor_Errors()
    {
        var t = new Var("T");
        Error(C("functor", t, new Var("N"), I(1))).IsError(A("instantiation_error"));
        Error(C("functor", t, A("foo"), new Var("A"))).IsError(A("instantiation_error"));
        Error(C("functor", t, A("foo"), A("x"))).IsError(C("type_error", A("integer"), A("x")));
        Error(C("functor", t, A("foo"), I(-1))).IsError(C("domain_error", A("not_less_than_zero"), I(-1)));
        Error(C("functor", t, I(1), I(2))).IsError(C("type_error", A("atom"), I(1)));
        Error(C("functor", t, C("f", A("a")), I(1))).IsError(C("type_error", A("atomic"), C("f", A("a"))));
    }

    [Test]
    public void Arg()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(C("arg", I(2), C("f", A("a"), A("b")), x)).Single()[x].Is(A("b"));
        engine.Solve(C("arg", I(3), C("f", A("a"), A("b")), x)).Count().Is(0);
        engine.Solve(C("arg", I(0), C("f", A("a")), x)).Count().Is(0);
        Error(C("arg", new Var("N"), C("f", A("a")), x)).IsError(A("instantiation_error"));
        Error(C("arg", I(1), A("a"), x)).IsError(C("type_error", A("compound"), A("a")));
        Error(C("arg", A("a"), C("f", A("a")), x)).IsError(C("type_error", A("integer"), A("a")));
    }

    [Test]
    public void Univ()
    {
        var engine = new PrologEngine();
        var (l, t) = (new Var("L"), new Var("T"));
        engine.Solve(C("=..", C("f", A("a"), I(1)), l)).Single()[l].Is(Term.CreateList(A("f"), A("a"), I(1)));
        engine.Solve(C("=..", A("a"), l)).Single()[l].Is(Term.CreateList(A("a")));
        engine.Solve(C("=..", t, Term.CreateList(A("g"), A("x")))).Single()[t].Is(C("g", A("x")));
        engine.Solve(C("=..", t, Term.CreateList(I(3)))).Single()[t].Is(I(3));

        Error(C("=..", t, C(".", A("f"), new Var("Tail")))).IsError(A("instantiation_error"));
        Error(C("=..", t, Term.CreateList())).IsError(C("domain_error", A("non_empty_list"), Term.CreateList()));
        Error(C("=..", t, Term.CreateList(I(1), A("a")))).IsError(C("type_error", A("atom"), I(1)));
        Error(C("=..", t, A("foo"))).IsError(C("type_error", A("list"), A("foo")));
    }

    [Test]
    public void CopyTerm()
    {
        var engine = new PrologEngine();
        var (x, y, c) = (new Var("X"), new Var("Y"), new Var("C"));
        var copy = engine.Solve(C("copy_term", C("f", x, y, x), c)).Single()[c].IsInstanceOf<Compound>();
        copy.Arguments[0].IsInstanceOf<Var>();
        copy.Arguments[0].IsNotSameReferenceAs(x);
        copy.Arguments[0].IsSameReferenceAs(copy.Arguments[2]);
        copy.Arguments[0].IsNotSameReferenceAs(copy.Arguments[1]);
        engine.Solve(And(C("=", x, A("a")), C("copy_term", C("f", x), c))).Single()[c].Is(C("f", A("a")));
    }

    [Test]
    public void TermVariables()
    {
        var engine = new PrologEngine();
        var (x, y, z, l) = (new Var("X"), new Var("Y"), new Var("Z"), new Var("L"));
        var list = engine.Solve(C("term_variables", C("f", y, C("g", x, y), Term.CreateList(z, x)), l)).Single()[l];
        list.Is(Term.CreateList(y, x, z));
        engine.Solve(C("term_variables", A("a"), l)).Single()[l].Is(Term.CreateList());
        engine.Solve(And(C("=", x, C("h", y)), C("term_variables", C("f", x, y), l))).Single()[l].Is(Term.CreateList(y));
        engine.Solve(C("term_variables", C("f", x), Term.CreateList(A("a")))).Count().Is(1);
        engine.Solve(C("term_variables", C("f", x), Term.CreateList())).Count().Is(0);
        Error(C("term_variables", x, A("a"))).IsError(C("type_error", A("list"), A("a")));
    }
}
