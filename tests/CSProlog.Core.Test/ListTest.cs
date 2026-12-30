using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class ListTest
{
    private static Term L(params Term[] items) => Term.CreateList(items);

    private static Term One(Term query, Var variable) => new PrologEngine().Solve(query).Single()[variable];

    private static PrologException Error(Term query) => Assert.Throws<PrologException>(() => new PrologEngine().Solve(query).ToList())!;

    // The elements of a proper list. Fails the test when the term is not a proper list.
    private static List<Term> Items(Term list)
    {
        var items = new List<Term>();
        while (list is Compound { Name: ".", Arguments.Count: 2 } cell)
        {
            items.Add(cell.Arguments[0]);
            list = cell.Arguments[1];
        }
        list.Is(A("[]"));
        return items;
    }

    [Test]
    public void Append()
    {
        var engine = new PrologEngine();
        var (x, y) = (new Var("X"), new Var("Y"));
        One(C("append", L(A("a"), A("b")), L(A("c")), x), x).Is(L(A("a"), A("b"), A("c")));
        One(C("append", x, L(A("c")), L(A("a"), A("b"), A("c"))), x).Is(L(A("a"), A("b")));
        engine.Solve(C("append", x, y, L(A("a"), A("b")))).Select(s => (s[x], s[y]))
            .Is((L(), L(A("a"), A("b"))), (L(A("a")), L(A("b"))), (L(A("a"), A("b")), L()));
        engine.Solve(C("append", x, y, A("foo"))).Select(s => (s[x], s[y])).Is((L(), A("foo")));
        var third = engine.Solve(C("append", x, L(A("z")), y)).Take(3).Last();
        var prefix = Items(third[x]);
        prefix.Count.Is(2);
        prefix.All(item => item is Var).IsTrue();
        prefix[0].IsNotSameReferenceAs(prefix[1]);
        Items(third[y]).Is(prefix[0], prefix[1], A("z"));
        engine.Solve(C("append", L(A("a")), L(A("b")), L(A("a"), A("c")))).Count().Is(0);
    }

    [Test]
    public void Member()
    {
        var engine = new PrologEngine();
        var (x, t) = (new Var("X"), new Var("T"));
        engine.Solve(C("member", x, L(A("a"), A("b"), A("c")))).Select(s => s[x]).Is(A("a"), A("b"), A("c"));
        engine.Solve(C("member", A("b"), L(A("a"), A("b"), A("c")))).Count().Is(1);
        engine.Solve(C("member", A("z"), L(A("a"), A("b")))).Count().Is(0);
        var lists = engine.Solve(C("member", A("z"), C(".", A("a"), t))).Take(2).Select(s => s[t]).ToList();
        lists[0].IsInstanceOf<Compound>().Arguments[0].Is(A("z"));
        lists[1].IsInstanceOf<Compound>().Arguments[1].IsInstanceOf<Compound>().Arguments[0].Is(A("z"));
    }

    [Test]
    public void Memberchk()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(C("memberchk", x, L(A("a"), A("b")))).Select(s => s[x]).Is(A("a"));
        engine.Solve(C("memberchk", A("z"), L(A("a"), A("b")))).Count().Is(0);
    }

    [Test]
    public void Length()
    {
        var engine = new PrologEngine();
        var (n, l) = (new Var("N"), new Var("L"));
        One(C("length", L(A("a"), A("b")), n), n).Is(I(2));
        var items = Items(One(C("length", l, I(3)), l));
        items.Count.Is(3);
        items.All(item => item is Var).IsTrue();
        items.Distinct(ReferenceEqualityComparer.Instance).Count().Is(3);
        engine.Solve(C("length", l, n)).Take(3).Select(s => s[n]).Is(I(0), I(1), I(2));
        engine.Solve(C("length", C(".", A("a"), l), I(1))).Single()[l].Is(L());
        engine.Solve(C("length", C(".", A("a"), l), I(0))).Count().Is(0);
        Error(C("length", l, I(-1))).IsError(C("domain_error", A("not_less_than_zero"), I(-1)));
        var large = new Integer(new System.Numerics.BigInteger(int.MaxValue) + 1);
        engine.Solve(C("length", L(A("a")), large)).Count().Is(0);
        Error(C("length", l, large)).IsError(C("resource_error", A("memory")));
        Error(C("length", l, A("a"))).IsError(C("type_error", A("integer"), A("a")));
        Error(C("length", A("foo"), n)).IsError(C("type_error", A("list"), A("foo")));
    }

    [Test]
    public void Reverse()
    {
        var x = new Var("X");
        One(C("reverse", L(A("a"), A("b"), A("c")), x), x).Is(L(A("c"), A("b"), A("a")));
        One(C("reverse", L(), x), x).Is(L());
        Error(C("reverse", new Var("L"), x)).IsError(A("instantiation_error"));
    }

    [Test]
    public void Reverse_FromTheSecondArgument()
    {
        var engine = new PrologEngine();
        var (x, t) = (new Var("X"), new Var("T"));
        One(C("reverse", x, L(A("a"), A("b"))), x).Is(L(A("b"), A("a")));
        One(C("reverse", C(".", A("c"), t), L(A("a"), A("b"), A("c"))), t).Is(L(A("b"), A("a")));
        engine.Solve(C("reverse", C(".", A("z"), t), L(A("a")))).Count().Is(0);
    }

    [Test]
    public void Nth()
    {
        var engine = new PrologEngine();
        var (i, e) = (new Var("I"), new Var("E"));
        One(C("nth0", I(1), L(A("a"), A("b"), A("c")), e), e).Is(A("b"));
        One(C("nth1", I(1), L(A("a"), A("b"), A("c")), e), e).Is(A("a"));
        engine.Solve(C("nth0", I(5), L(A("a")), e)).Count().Is(0);
        engine.Solve(C("nth1", i, L(A("a"), A("b")), e)).Select(s => (s[i], s[e])).Is((I(1), A("a")), (I(2), A("b")));
        engine.Solve(C("nth0", i, L(A("a"), A("b"), A("a")), A("a"))).Select(s => s[i]).Is(I(0), I(2));
        Error(C("nth0", A("x"), L(A("a")), e)).IsError(C("type_error", A("integer"), A("x")));
    }

    [Test]
    public void Nth_ExtendsAPartialList()
    {
        var engine = new PrologEngine();
        var (i, e, t) = (new Var("I"), new Var("E"), new Var("T"));
        engine.Solve(C("nth0", i, C(".", A("a"), t), A("b"))).Take(2).Select(s => s[i]).Is(I(1), I(2));

        var answers = engine.Solve(C("nth1", i, C(".", A("a"), t), e)).Take(3).ToList();
        answers.Select(s => s[i]).Is(I(1), I(2), I(3));
        answers[0][e].Is(A("a"));
        // I = 3, T = [_, E|_]
        answers[2][t].IsInstanceOf<Compound>().Arguments[1].IsInstanceOf<Compound>().Arguments[0].Is(answers[2][e]);
    }

    [Test]
    public void Last()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        One(C("last", L(A("a"), A("b"), A("c")), x), x).Is(A("c"));
        engine.Solve(C("last", L(), x)).Count().Is(0);
    }

    [Test]
    public void Select()
    {
        var engine = new PrologEngine();
        var (x, r, l) = (new Var("X"), new Var("R"), new Var("L"));
        engine.Solve(C("select", x, L(A("a"), A("b"), A("c")), r)).Select(s => (s[x], s[r]))
            .Is((A("a"), L(A("b"), A("c"))), (A("b"), L(A("a"), A("c"))), (A("c"), L(A("a"), A("b"))));
        engine.Solve(C("select", A("z"), l, L(A("a"), A("b")))).Select(s => s[l])
            .Is(L(A("z"), A("a"), A("b")), L(A("a"), A("z"), A("b")), L(A("a"), A("b"), A("z")));
    }

    [Test]
    public void Sorting()
    {
        var x = new Var("X");
        var unsorted = L(A("c"), I(2), A("a"), C("f", A("x")), A("c"), I(1));
        One(C("msort", unsorted, x), x).Is(L(I(1), I(2), A("a"), A("c"), A("c"), C("f", A("x"))));
        One(C("sort", unsorted, x), x).Is(L(I(1), I(2), A("a"), A("c"), C("f", A("x"))));
        var pairs = L(C("-", I(2), A("b")), C("-", I(1), A("z")), C("-", I(2), A("a")));
        One(C("keysort", pairs, x), x).Is(L(C("-", I(1), A("z")), C("-", I(2), A("b")), C("-", I(2), A("a"))));
        Error(C("sort", C(".", A("a"), new Var("T")), x)).IsError(A("instantiation_error"));
        Error(C("keysort", L(A("a")), x)).IsError(C("type_error", A("pair"), A("a")));
        Error(C("sort", L(A("a")), A("foo"))).IsError(C("type_error", A("list"), A("foo")));
    }
}

public class LibraryPredicateTest
{
    [Test]
    public void UserClauses_ReplaceALibraryPredicate()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("append", A("mine"), A("mine"), A("mine")));
        engine.Solve(C("append", A("mine"), A("mine"), A("mine"))).Count().Is(1);
        engine.Solve(C("append", Term.CreateList(), Term.CreateList(), new Var("X"))).Count().Is(0);
    }

    [Test]
    public void SystemPredicates_CannotBeReplaced()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.AddClause(C("length", A("a"), A("b"))))
            .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("length"), I(2))));
    }
}
