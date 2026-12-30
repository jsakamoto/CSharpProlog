using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class AtomTextTest
{
    private static Term L(params Term[] items) => Term.CreateList(items);

    private static Term Codes(string text) => Term.CreateList([.. text.Select(c => (Term)new Integer(c))]);

    private static Term One(Term query, Var variable) => new PrologEngine().Solve(query).Single()[variable];

    private static PrologException Error(Term query) => Assert.Throws<PrologException>(() => new PrologEngine().Solve(query).ToList())!;

    [Test]
    public void AtomLength()
    {
        var n = new Var("N");
        One(C("atom_length", A("hello"), n), n).Is(I(5));
        One(C("atom_length", A(""), n), n).Is(I(0));
        One(C("atom_length", A("😀a"), n), n).Is(I(2));
        new PrologEngine().Solve(C("atom_length", A("abc"), I(4))).Count().Is(0);
        Error(C("atom_length", new Var("A"), n)).IsError(A("instantiation_error"));
        Error(C("atom_length", I(1), n)).IsError(C("type_error", A("atom"), I(1)));
        Error(C("atom_length", A("abc"), A("foo"))).IsError(C("type_error", A("integer"), A("foo")));
        Error(C("atom_length", A("abc"), I(-1))).IsError(C("domain_error", A("not_less_than_zero"), I(-1)));
    }

    [Test]
    public void AtomConcat()
    {
        var (x, y) = (new Var("X"), new Var("Y"));
        One(C("atom_concat", A("abc"), A("def"), x), x).Is(A("abcdef"));
        One(C("atom_concat", x, A("def"), A("abcdef")), x).Is(A("abc"));
        new PrologEngine().Solve(C("atom_concat", x, y, A("ab"))).Select(s => (s[x], s[y]))
            .Is((A(""), A("ab")), (A("a"), A("b")), (A("ab"), A("")));
        new PrologEngine().Solve(C("atom_concat", x, y, A("😀a"))).Select(s => (s[x], s[y]))
            .Is((A(""), A("😀a")), (A("😀"), A("a")), (A("😀a"), A("")));
        Error(C("atom_concat", x, A("b"), new Var("Z"))).IsError(A("instantiation_error"));
        Error(C("atom_concat", I(1), A("b"), new Var("Z"))).IsError(C("type_error", A("atom"), I(1)));
    }

    [Test]
    public void SubAtom()
    {
        var engine = new PrologEngine();
        var (b, l, a, s) = (new Var("B"), new Var("L"), new Var("A"), new Var("S"));
        engine.Solve(C("sub_atom", A("abcde"), b, I(2), a, s)).Select(x => x[s]).Is(A("ab"), A("bc"), A("cd"), A("de"));
        engine.Solve(C("sub_atom", A("abcab"), b, l, a, A("ab"))).Select(x => x[b]).Is(I(0), I(3));
        engine.Solve(C("sub_atom", A("abc"), b, l, a, s)).Select(x => (x[b], x[l], x[a], x[s])).Is(
            (I(0), I(0), I(3), A("")),
            (I(0), I(1), I(2), A("a")),
            (I(0), I(2), I(1), A("ab")),
            (I(0), I(3), I(0), A("abc")),
            (I(1), I(0), I(2), A("")),
            (I(1), I(1), I(1), A("b")),
            (I(1), I(2), I(0), A("bc")),
            (I(2), I(0), I(1), A("")),
            (I(2), I(1), I(0), A("c")),
            (I(3), I(0), I(0), A("")));
        engine.Solve(C("sub_atom", A("😀a"), I(1), I(1), I(0), s)).Single()[s].Is(A("a"));
        engine.Solve(C("sub_atom", A("😀a"), b, l, a, A("a"))).Select(x => (x[b], x[l], x[a])).Is((I(1), I(1), I(0)));
        var solution = engine.Solve(C("sub_atom", A("abc"), I(1), I(1), a, s)).Single();
        solution[s].Is(A("b"));
        solution[a].Is(I(1));
        Error(C("sub_atom", new Var("X"), b, l, a, s)).IsError(A("instantiation_error"));
        Error(C("sub_atom", A("abc"), b, l, a, I(1))).IsError(C("type_error", A("atom"), I(1)));
    }

    [Test]
    public void AtomChars()
    {
        var (x, t) = (new Var("X"), new Var("T"));
        One(C("atom_chars", A("abc"), x), x).Is(L(A("a"), A("b"), A("c")));
        One(C("atom_chars", x, L(A("a"), A("b"))), x).Is(A("ab"));
        One(C("atom_chars", A("abc"), C(".", A("a"), t)), t).Is(L(A("b"), A("c")));
        One(C("atom_chars", x, L()), x).Is(A(""));
        One(C("atom_chars", A("😀a"), x), x).Is(L(A("😀"), A("a")));
        One(C("atom_chars", x, L(A("😀"), A("a"))), x).Is(A("😀a"));
        Error(C("atom_chars", x, C(".", A("a"), new Var("Tail")))).IsError(A("instantiation_error"));
        Error(C("atom_chars", x, L(A("a"), I(1)))).IsError(C("type_error", A("character"), I(1)));
        Error(C("atom_chars", x, L(A("ab")))).IsError(C("type_error", A("character"), A("ab")));
        Error(C("atom_chars", A("a"), A("foo"))).IsError(C("type_error", A("list"), A("foo")));
        Error(C("atom_chars", A("a"), C(".", A("a"), A("foo")))).IsError(C("type_error", A("list"), C(".", A("a"), A("foo"))));
    }

    [Test]
    public void AtomCodes()
    {
        var x = new Var("X");
        One(C("atom_codes", A("abc"), x), x).Is(Codes("abc"));
        One(C("atom_codes", x, Codes("hi")), x).Is(A("hi"));
        One(C("atom_codes", A("😀a"), x), x).Is(L(I(0x1F600), I(97)));
        One(C("atom_codes", x, L(I(0x1F600), I(97))), x).Is(A("😀a"));
        Error(C("atom_codes", x, L(I(-1)))).IsError(C("representation_error", A("character_code")));
        Error(C("atom_codes", x, L(A("a")))).IsError(C("type_error", A("integer"), A("a")));
        Error(C("atom_codes", A("a"), A("foo"))).IsError(C("type_error", A("list"), A("foo")));
    }

    [Test]
    public void CharCode()
    {
        var x = new Var("X");
        One(C("char_code", A("a"), x), x).Is(I(97));
        One(C("char_code", x, I(98)), x).Is(A("b"));
        One(C("char_code", x, I(0x1F600)), x).Is(A("😀"));
        Error(C("char_code", x, new Var("Y"))).IsError(A("instantiation_error"));
        Error(C("char_code", A("ab"), x)).IsError(C("type_error", A("character"), A("ab")));
    }

    [Test]
    public void NumberCodesAndChars()
    {
        var (n, x) = (new Var("N"), new Var("X"));
        One(C("number_codes", n, Codes("123")), n).Is(I(123));
        One(C("number_codes", n, Codes("-12")), n).Is(I(-12));
        One(C("number_codes", n, Codes(" 42")), n).Is(I(42));
        One(C("number_codes", n, Codes("0x1F")), n).Is(I(31));
        One(C("number_codes", I(123), x), x).Is(Codes("123"));
        One(C("number_chars", n, L(A("4"), A("2"))), n).Is(I(42));
        One(C("number_chars", I(-7), x), x).Is(L(A("-"), A("7")));
        Error(C("number_codes", n, Codes("12a"))).IsError(C("syntax_error", A("illegal_number")));
        Error(C("number_codes", n, new Var("L"))).IsError(A("instantiation_error"));
        Error(C("number_codes", A("a"), x)).IsError(C("type_error", A("number"), A("a")));
        Error(C("number_codes", A("foo"), Codes("1"))).IsError(C("type_error", A("number"), A("foo")));
        Error(C("number_chars", A("foo"), L(A("1")))).IsError(C("type_error", A("number"), A("foo")));
        Error(C("number_codes", I(42), A("foo"))).IsError(C("type_error", A("list"), A("foo")));
        Error(C("number_codes", n, A("foo"))).IsError(C("type_error", A("list"), A("foo")));
        Error(C("number_chars", I(42), A("foo"))).IsError(C("type_error", A("list"), A("foo")));
        new PrologEngine().Solve(C("number_chars", I(12), L(A("1"), A("2")))).Count().Is(1);
    }

    [Test]
    public void NumberCodesAndChars_OfFloats()
    {
        var (n, x) = (new Var("N"), new Var("X"));
        One(C("number_codes", n, Codes("1.5")), n).Is(F(1.5));
        One(C("number_codes", n, Codes("-0.25")), n).Is(F(-0.25));
        One(C("number_codes", n, Codes(" 1.0e10")), n).Is(F(1e10));
        One(C("number_codes", n, Codes("1.5E-3")), n).Is(F(0.0015));
        One(C("number_codes", n, Codes("2.0e+2")), n).Is(F(200.0));
        One(C("number_codes", F(1.5), x), x).Is(Codes("1.5"));
        One(C("number_codes", F(1e20), x), x).Is(Codes("1.0e20"));
        One(C("number_chars", F(-2.0), x), x).Is(L(A("-"), A("2"), A("."), A("0")));
    }

    [TestCase("1.")]
    [TestCase(".5")]
    [TestCase("1e10")]
    [TestCase("1.5e")]
    [TestCase("1.5e+")]
    [TestCase("1.5x")]
    [TestCase("1.0e400")]
    public void NumberCodes_RejectsTextThatIsNotANumber(string text)
    {
        Error(C("number_codes", new Var("N"), Codes(text))).IsError(C("syntax_error", A("illegal_number")));
    }

    // A length or a position that does not fit in an int has no answer. It is not an error about arities.
    [Test]
    public void CountsLargerThanAnInt()
    {
        var engine = new PrologEngine();
        var large = new Integer(new System.Numerics.BigInteger(int.MaxValue) + 1);
        var (l, a, s) = (new Var("L"), new Var("A"), new Var("S"));
        engine.Solve(C("atom_length", A("a"), large)).Count().Is(0);
        engine.Solve(C("sub_atom", A("abc"), large, l, a, s)).Count().Is(0);
        engine.Solve(C("sub_atom", A("abc"), I(0), large, a, s)).Count().Is(0);
        engine.Solve(C("sub_atom", A("abc"), new Var("B"), l, large, s)).Count().Is(0);
    }
}
