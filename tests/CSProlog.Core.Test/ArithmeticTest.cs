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
        EvaluateError(C("/", I(1), I(2))).IsError(C("type_error", A("evaluable"), C("/", A("/"), I(2))));
        EvaluateError(C("//", I(1), I(0))).IsError(C("evaluation_error", A("zero_divisor")));
        EvaluateError(C("mod", I(1), I(0))).IsError(C("evaluation_error", A("zero_divisor")));
        EvaluateError(C("^", I(2), I(-1))).IsError(C("type_error", A("float"), I(2)));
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
