namespace CSProlog.Syntax.Test;

public class ReadTest
{
    private static Atom A(string name) => new(name);

    private static Integer I(int value) => new(value);

    private static Float F(double value) => new(value);

    private static Compound C(string name, params Term[] arguments) => new(name, arguments);

    // Reads the text as the right side of "X = ...", and returns the value of X.
    private static Term Read(string text) => new PrologEngine().Solve($"X = ({text}).").Single()["X"];

    [Test]
    public void Atoms()
    {
        Read("socrates").Is(A("socrates"));
        Read("'Hello World'").Is(A("Hello World"));
        Read("[]").Is(A("[]"));
        Read("{}").Is(A("{}"));
        Read("!").Is(A("!"));
        Read("'it''s'").Is(A("it's"));
        Read(@"'a\nb'").Is(A("a\nb"));
        Read(@"'\x41\'").Is(A("A"));
        Read("café").Is(A("café"));
    }

    // U+10428 and U+10429 are letters outside the BMP, so each takes two UTF-16 code units.
    [Test]
    public void Atoms_WithLettersOutsideTheBmp()
    {
        Read("\U00010428bc").Is(A("\U00010428bc"));
        Read("a\U00010429").Is(A("a\U00010429"));
    }

    [Test]
    public void Numbers()
    {
        Read("42").Is(I(42));
        Read("-7").Is(I(-7));
        Read("0x1F").Is(I(31));
        Read("0o17").Is(I(15));
        Read("0b101").Is(I(5));
        Read("0'a").Is(I(97));
        Read("123456789012345678901234567890").Is(new Integer(System.Numerics.BigInteger.Parse("123456789012345678901234567890")));
    }

    [Test]
    public void CompoundsAndLists()
    {
        Read("f(a, g(b), 1)").Is(C("f", A("a"), C("g", A("b")), I(1)));
        Read("[1, 2, 3]").Is(Term.CreateList(I(1), I(2), I(3)));
        Read("{a, b}").Is(C("{}", C(",", A("a"), A("b"))));
        Read("'hello world'(x)").Is(C("hello world", A("x")));
        var partial = Read("[a|T]").IsInstanceOf<Compound>();
        partial.Arguments[0].Is(A("a"));
        partial.Arguments[1].IsInstanceOf<Var>();
    }

    [Test]
    public void Operators()
    {
        Read("1 + 2 * 3").Is(C("+", I(1), C("*", I(2), I(3))));
        Read("1 - 2 - 3").Is(C("-", C("-", I(1), I(2)), I(3)));
        Read("2 ^ 3 ^ 4").Is(C("^", I(2), C("^", I(3), I(4))));
        Read("a :- b, c").Is(C(":-", A("a"), C(",", A("b"), A("c"))));
        Read("(a ; b -> c)").Is(C(";", A("a"), C("->", A("b"), A("c"))));
        Read("\\+ a").Is(C("\\+", A("a")));
        Read("a = b").Is(C("=", A("a"), A("b")));
        Read("Y is 1 mod 2").IsInstanceOf<Compound>().Name.Is("is");
        Read("(a | b)").Is(C(";", A("a"), A("b")));
        Read("f(+, -)").Is(C("f", A("+"), A("-")));
        Read("- a").Is(C("-", A("a")));
    }

    [Test]
    public void Floats()
    {
        Read("1.5").Is(F(1.5));
        Read("-1.5").Is(F(-1.5));
        Read("0.25").Is(F(0.25));
        Read("1.0e10").Is(F(1e10));
        Read("1.5E-3").Is(F(0.0015));
        Read("2.0e+2").Is(F(200.0));
        Read("f(1.5, 2)").Is(C("f", F(1.5), I(2)));
        Read("[1.5]").Is(Term.CreateList(F(1.5)));
        Read("- 1.5").Is(C("-", F(1.5)));
        Read("a - -1.5").Is(C("-", A("a"), F(-1.5)));
        Read("1.5+2").Is(C("+", F(1.5), I(2)));
    }

    // Float.Equals compares the bits, so these also check the sign of zero.
    [Test]
    public void Floats_SignOfZero()
    {
        Read("0.0").Is(F(0.0));
        Read("-0.0").Is(F(-0.0));
        Read("- 0.0").Is(C("-", F(0.0)));
    }

    [Test]
    public void LongNumbers()
    {
        var digits = new string('9', 400);
        Read(digits).Is(new Integer(System.Numerics.BigInteger.Parse(digits)));
        Read("0." + digits[..20]).Is(F(0.99999999999999999999));
    }

    // "1." followed by layout ends the clause, so it is the integer 1.
    [Test]
    public void IntegerBeforeTheEndOfAClause()
    {
        new PrologEngine().Solve("X = 1.").Single()["X"].Is(I(1));
    }

    [Test]
    public void MinusAndNumbers()
    {
        Read("- 1").Is(C("-", I(1)));
        Read("-(1)").Is(C("-", I(1)));
        Read("a - 1").Is(C("-", A("a"), I(1)));
        Read("a-1").Is(C("-", A("a"), I(1)));
        Read("a - -1").Is(C("-", A("a"), I(-1)));
        Read("[-1]").Is(Term.CreateList(I(-1)));
    }

    [Test]
    public void Variables()
    {
        var engine = new PrologEngine();
        engine.Solve("X = Y, Y = 1.").Single()["X"].Is(I(1));
        engine.Solve("f(_, _) = f(1, 2).").Count().Is(1);
        engine.Solve("f(A, A) = f(1, 2).").Count().Is(0);
    }

    [Test]
    public void Comments()
    {
        Read("f(a, % line comment\n b)").Is(C("f", A("a"), A("b")));
        Read("f(a, /* block\n comment */ b)").Is(C("f", A("a"), A("b")));
    }

    [Test]
    public void QueryWithoutFinalPeriod()
    {
        new PrologEngine().Solve("X = 1").Single()["X"].Is(I(1));
    }
}
