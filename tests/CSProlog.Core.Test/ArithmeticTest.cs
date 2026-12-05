using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class ArithmeticTest
{
    private static Term Evaluate(Term expression)
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        return engine.Solve(C("is", x, expression)).Single()[x];
    }

    private static PrologException EvaluateError(Term expression)
    {
        var engine = new PrologEngine();
        return Assert.Throws<PrologException>(() => engine.Solve(C("is", new Var("X"), expression)).ToList());
    }

    [Test]
    public void Power_WithAnExponentLargerThanAnInt()
    {
        var large = C("+", I(int.MaxValue), I(1));
        Evaluate(C("^", I(-1), large)).Is(I(1));
        Evaluate(C("^", I(-1), C("+", large, I(1)))).Is(I(-1));
        Evaluate(C("^", I(1), large)).Is(I(1));
        Evaluate(C("^", I(0), large)).Is(I(0));
        Evaluate(C("^", I(0), I(0))).Is(I(1));
        EvaluateError(C("^", I(2), large)).IsError(C("resource_error", A("memory")));
    }

    [Test]
    public void Is_Evaluates()
    {
        Evaluate(C("+", I(1), C("*", I(2), I(3)))).Is(I(7));
        Evaluate(C("-", I(1), I(5))).Is(I(-4));
        Evaluate(C("-", I(5))).Is(I(-5));
        Evaluate(C("+", I(5))).Is(I(5));
        Evaluate(I(42)).Is(I(42));
    }

    [Test]
    public void Is_IntegerDivision()
    {
        Evaluate(C("//", I(7), I(2))).Is(I(3));
        Evaluate(C("//", I(-7), I(2))).Is(I(-3));
        Evaluate(C("div", I(-7), I(2))).Is(I(-4));
        Evaluate(C("mod", I(-7), I(2))).Is(I(1));
        Evaluate(C("mod", I(7), I(-2))).Is(I(-1));
        Evaluate(C("rem", I(-7), I(2))).Is(I(-1));
    }

    [Test]
    public void Is_OtherFunctions()
    {
        Evaluate(C("min", I(3), I(5))).Is(I(3));
        Evaluate(C("max", I(3), I(5))).Is(I(5));
        Evaluate(C("abs", I(-3))).Is(I(3));
        Evaluate(C("sign", I(-3))).Is(I(-1));
        Evaluate(C("^", I(2), I(10))).Is(I(1024));
        Evaluate(C("^", I(2), I(100))).Is(new Integer(System.Numerics.BigInteger.Pow(2, 100)));
        Evaluate(C("^", I(1), I(-1))).Is(I(1));
        Evaluate(C("^", I(-1), I(-3))).Is(I(-1));
    }

    [Test]
    public void Is_BitOperations()
    {
        Evaluate(C("/\\", I(5), I(3))).Is(I(1));
        Evaluate(C("\\/", I(5), I(3))).Is(I(7));
        Evaluate(C("xor", I(5), I(3))).Is(I(6));
        Evaluate(C("\\", I(5))).Is(I(-6));
        Evaluate(C("<<", I(1), I(70))).Is(new Integer(System.Numerics.BigInteger.Pow(2, 70)));
        Evaluate(C(">>", I(256), I(4))).Is(I(16));
    }

    [Test]
    public void Is_ComparesWhenBound()
    {
        var engine = new PrologEngine();
        engine.Solve(C("is", I(3), C("+", I(1), I(2)))).Count().Is(1);
        engine.Solve(C("is", I(4), C("+", I(1), I(2)))).Count().Is(0);
    }

    [Test]
    public void Is_Errors()
    {
        EvaluateError(new Var("Y")).IsError(A("instantiation_error"));
        EvaluateError(A("foo")).IsError(C("type_error", A("evaluable"), C("/", A("foo"), I(0))));
        EvaluateError(C("foo", I(1), I(2))).IsError(C("type_error", A("evaluable"), C("/", A("foo"), I(2))));
        EvaluateError(C("//", I(1), I(0))).IsError(C("evaluation_error", A("zero_divisor")));
        EvaluateError(C("mod", I(1), I(0))).IsError(C("evaluation_error", A("zero_divisor")));
        EvaluateError(C("^", I(2), I(-1))).IsError(C("type_error", A("float"), I(2)));
    }

    [Test]
    public void Is_Floats()
    {
        Evaluate(F(1.5)).Is(F(1.5));
        Evaluate(C("+", F(1.5), F(2.25))).Is(F(3.75));
        Evaluate(C("+", I(1), F(0.5))).Is(F(1.5));
        Evaluate(C("-", F(0.5), I(1))).Is(F(-0.5));
        Evaluate(C("*", I(2), F(1.5))).Is(F(3.0));
        Evaluate(C("-", F(1.5))).Is(F(-1.5));
        Evaluate(C("abs", F(-1.5))).Is(F(1.5));
        Evaluate(C("sign", F(-1.5))).Is(F(-1.0));
        Evaluate(C("min", I(1), F(1.5))).Is(I(1));
        Evaluate(C("max", I(1), F(1.5))).Is(F(1.5));
    }

    [Test]
    public void Is_Division_GivesAFloat()
    {
        Evaluate(C("/", I(7), I(2))).Is(F(3.5));
        Evaluate(C("/", I(4), I(2))).Is(F(2.0));
        Evaluate(C("/", F(1.0), I(4))).Is(F(0.25));
        EvaluateError(C("/", I(1), I(0))).IsError(C("evaluation_error", A("zero_divisor")));
        EvaluateError(C("/", F(1.0), F(0.0))).IsError(C("evaluation_error", A("zero_divisor")));
    }

    // 10^400 is too large for a double, so these must not turn it into a float before dividing.
    [Test]
    public void Is_Division_OfIntegersTooLargeForAFloat()
    {
        var large = C("^", I(10), I(400));
        EvaluateError(C("/", large, I(0))).IsError(C("evaluation_error", A("zero_divisor")));
        Evaluate(C("/", large, C("^", I(10), I(399)))).Is(F(10.0));
        Evaluate(C("/", C("-", large), C("*", I(4), C("^", I(10), I(399))))).Is(F(-2.5));
        Evaluate(C("/", C("^", I(10), I(399)), C("-", large))).Is(F(-0.1));
        Evaluate(C("/", I(1), large)).Is(F(0.0));
        EvaluateError(C("/", large, I(3))).IsError(C("evaluation_error", A("float_overflow")));

        // 2^60 + 1 is not exact as a double. The quotient is rounded once, to the nearest double.
        var beyondDouble = C("+", C("^", I(2), I(60)), I(1));
        Evaluate(C("/", beyondDouble, I(1))).Is(F(1152921504606846976.0));
    }

    [Test]
    public void Is_Powers()
    {
        Evaluate(C("**", I(2), I(3))).Is(F(8.0));
        Evaluate(C("**", I(2), I(-1))).Is(F(0.5));
        Evaluate(C("**", F(4.0), F(0.5))).Is(F(2.0));
        Evaluate(C("^", F(2.0), I(3))).Is(F(8.0));
        Evaluate(C("^", I(2), F(-1.0))).Is(F(0.5));
        EvaluateError(C("**", I(0), I(-1))).IsError(C("evaluation_error", A("zero_divisor")));
        EvaluateError(C("**", F(-8.0), F(0.5))).IsError(C("evaluation_error", A("undefined")));
    }

    [Test]
    public void Is_FloatToInteger()
    {
        Evaluate(C("truncate", F(-2.5))).Is(I(-2));
        Evaluate(C("round", F(2.5))).Is(I(3));
        Evaluate(C("round", F(-2.5))).Is(I(-3));
        Evaluate(C("ceiling", F(2.1))).Is(I(3));
        Evaluate(C("floor", F(-2.1))).Is(I(-3));
        Evaluate(C("floor", I(5))).Is(I(5));
        Evaluate(C("truncate", F(1e20))).Is(new Integer(System.Numerics.BigInteger.Pow(10, 20)));
        Evaluate(C("float", I(2))).Is(F(2.0));
        Evaluate(C("float", F(2.5))).Is(F(2.5));
        Evaluate(C("float_integer_part", F(-2.5))).Is(F(-2.0));
        Evaluate(C("float_fractional_part", F(2.75))).Is(F(0.75));
    }

    [Test]
    public void Is_FloatFunctions()
    {
        Evaluate(A("pi")).Is(F(Math.PI));
        Evaluate(A("e")).Is(F(Math.E));
        Evaluate(C("sqrt", I(4))).Is(F(2.0));
        Evaluate(C("sin", I(0))).Is(F(0.0));
        Evaluate(C("cos", I(0))).Is(F(1.0));
        Evaluate(C("tan", I(0))).Is(F(0.0));
        Evaluate(C("asin", I(1))).Is(F(Math.PI / 2));
        Evaluate(C("acos", I(1))).Is(F(0.0));
        Evaluate(C("atan", I(1))).Is(F(Math.PI / 4));
        Evaluate(C("atan2", I(1), I(1))).Is(F(Math.PI / 4));
        Evaluate(C("atan", I(1), I(-1))).Is(F(3 * Math.PI / 4));
        Evaluate(C("exp", I(0))).Is(F(1.0));
        Evaluate(C("log", A("e"))).Is(F(1.0));
    }

    [Test]
    public void Is_FloatErrors()
    {
        EvaluateError(C("sqrt", I(-1))).IsError(C("evaluation_error", A("undefined")));
        EvaluateError(C("log", I(0))).IsError(C("evaluation_error", A("undefined")));
        EvaluateError(C("log", F(-1.0))).IsError(C("evaluation_error", A("undefined")));
        EvaluateError(C("asin", I(2))).IsError(C("evaluation_error", A("undefined")));
        EvaluateError(C("atan2", I(0), I(0))).IsError(C("evaluation_error", A("undefined")));
        EvaluateError(C("exp", I(1000))).IsError(C("evaluation_error", A("float_overflow")));
        EvaluateError(C("*", F(1e300), F(1e300))).IsError(C("evaluation_error", A("float_overflow")));
        EvaluateError(C("float", new Integer(System.Numerics.BigInteger.Pow(10, 400)))).IsError(C("evaluation_error", A("float_overflow")));
    }

    [Test]
    public void Is_IntegerOnlyFunctions_RejectFloats()
    {
        EvaluateError(C("//", F(7.0), I(2))).IsError(C("type_error", A("integer"), F(7.0)));
        EvaluateError(C("mod", I(7), F(2.0))).IsError(C("type_error", A("integer"), F(2.0)));
        EvaluateError(C("rem", F(7.0), I(2))).IsError(C("type_error", A("integer"), F(7.0)));
        EvaluateError(C("div", F(7.0), I(2))).IsError(C("type_error", A("integer"), F(7.0)));
        EvaluateError(C("/\\", F(1.0), I(1))).IsError(C("type_error", A("integer"), F(1.0)));
        EvaluateError(C("<<", I(1), F(1.0))).IsError(C("type_error", A("integer"), F(1.0)));
        EvaluateError(C("\\", F(1.0))).IsError(C("type_error", A("integer"), F(1.0)));
    }

    [Test]
    public void Comparisons_WithFloats()
    {
        var engine = new PrologEngine();
        engine.Solve(C("=:=", I(1), F(1.0))).Count().Is(1);
        engine.Solve(C("=:=", F(0.0), F(-0.0))).Count().Is(1);
        engine.Solve(C("<", I(1), F(1.5))).Count().Is(1);
        engine.Solve(C(">", F(1.5), I(2))).Count().Is(0);
        engine.Solve(C("=<", F(-1.5), I(-1))).Count().Is(1);

        // 2^53 + 1 is rounded to 2^53 as a float, so the comparison must not turn the integer into a float.
        var large = new Integer(System.Numerics.BigInteger.Pow(2, 53) + 1);
        engine.Solve(C("=:=", large, F(9007199254740992.0))).Count().Is(0);
        engine.Solve(C(">", large, F(9007199254740992.0))).Count().Is(1);
    }

    [Test]
    public void Comparisons()
    {
        var engine = new PrologEngine();
        engine.Solve(C("<", I(1), I(2))).Count().Is(1);
        engine.Solve(C("<", I(2), I(1))).Count().Is(0);
        engine.Solve(C(">", I(3), I(2))).Count().Is(1);
        engine.Solve(C("=<", I(2), I(2))).Count().Is(1);
        engine.Solve(C(">=", I(1), I(2))).Count().Is(0);
        engine.Solve(C("=:=", C("+", I(1), I(1)), I(2))).Count().Is(1);
        engine.Solve(C("=\\=", I(1), I(2))).Count().Is(1);
        Assert.Throws<PrologException>(() => engine.Solve(C("<", new Var("X"), I(1))).ToList()).IsError(A("instantiation_error"));
    }

    [Test]
    public void Countdown_WithRecursion()
    {
        var engine = new PrologEngine();
        var (n, m) = (new Var("N"), new Var("M"));
        engine.AddClause(C("count", I(0)));
        engine.AddClause(Rule(C("count", n), And(C(">", n, I(0)), And(C("is", m, C("-", n, I(1))), C("count", m)))));
        engine.Solve(C("count", I(100_000))).Count().Is(1);
    }
}
