using System.Numerics;

namespace CSProlog;

/// <summary>
/// Evaluates arithmetic expressions for <c>is/2</c> and the comparison predicates.
/// </summary>
internal static class Arithmetic
{
    public static void Register(PrologEngine engine)
    {
        engine.DefineDeterministicPredicate("is", 2, static (context, arguments) => context.Unify(arguments[0], new Integer(Evaluate(context, arguments[1]))));
        DefineComparison(engine, "=:=", static (a, b) => a == b);
        DefineComparison(engine, "=\\=", static (a, b) => a != b);
        DefineComparison(engine, "<", static (a, b) => a < b);
        DefineComparison(engine, ">", static (a, b) => a > b);
        DefineComparison(engine, "=<", static (a, b) => a <= b);
        DefineComparison(engine, ">=", static (a, b) => a >= b);
    }

    private static void DefineComparison(PrologEngine engine, string name, Func<BigInteger, BigInteger, bool> compare)
        => engine.DefineDeterministicPredicate(name, 2, (context, arguments) => compare(Evaluate(context, arguments[0]), Evaluate(context, arguments[1])));

    public static BigInteger Evaluate(PredicateContext context, Term expression)
    {
        var term = context.Resolve(expression);
        return term switch
        {
            Integer integer => integer.Value,
            Var => throw PrologErrors.InstantiationError(),
            Atom atom => throw PrologErrors.TypeError("evaluable", new PredicateIndicator(atom.Name, 0).ToTerm()),
            Compound { ArgumentSpan.Length: 1 } compound
                => EvaluateUnary(compound.Name, Evaluate(context, compound.ArgumentSpan[0]))
                ?? throw PrologErrors.TypeError("evaluable", PredicateIndicator.Of(compound).ToTerm()),
            Compound { ArgumentSpan.Length: 2 } compound
                => EvaluateBinary(compound.Name, Evaluate(context, compound.ArgumentSpan[0]), Evaluate(context, compound.ArgumentSpan[1]))
                ?? throw PrologErrors.TypeError("evaluable", PredicateIndicator.Of(compound).ToTerm()),
            Compound compound => throw PrologErrors.TypeError("evaluable", PredicateIndicator.Of(compound).ToTerm()),
        };
    }

    private static BigInteger? EvaluateUnary(string name, BigInteger x) => name switch
    {
        "-" => -x,
        "+" => x,
        "abs" => BigInteger.Abs(x),
        "sign" => x.Sign,
        "\\" => ~x,
        _ => null,
    };

    private static BigInteger? EvaluateBinary(string name, BigInteger x, BigInteger y) => name switch
    {
        "+" => x + y,
        "-" => x - y,
        "*" => x * y,
        "//" => BigInteger.Divide(x, NonZero(y)),
        "rem" => BigInteger.Remainder(x, NonZero(y)),
        "div" => FloorDivide(x, NonZero(y)),
        "mod" => x - (FloorDivide(x, NonZero(y)) * y),
        "min" => BigInteger.Min(x, y),
        "max" => BigInteger.Max(x, y),
        "^" => Power(x, y),
        "/\\" => x & y,
        "\\/" => x | y,
        "xor" => x ^ y,
        "<<" => x << ShiftCount(y),
        ">>" => x >> ShiftCount(y),
        _ => null,
    };

    private static BigInteger NonZero(BigInteger value) => value.IsZero ? throw PrologErrors.EvaluationError("zero_divisor") : value;

    private static BigInteger FloorDivide(BigInteger x, BigInteger y)
    {
        var quotient = BigInteger.DivRem(x, y, out var remainder);
        return !remainder.IsZero && (remainder.Sign != y.Sign) ? quotient - 1 : quotient;
    }

    private static BigInteger Power(BigInteger x, BigInteger y)
    {
        if (y.Sign >= 0)
        {
            if (x.IsZero || x.IsOne)
            {
                return y.IsZero ? BigInteger.One : x;
            }
            if (x == BigInteger.MinusOne)
            {
                return y.IsEven ? BigInteger.One : BigInteger.MinusOne;
            }
            return y <= int.MaxValue ? BigInteger.Pow(x, (int)y) : throw PrologErrors.ResourceError("memory");
        }

        // A negative exponent gives an integer only for 1 and -1.
        if (x.IsOne)
        {
            return BigInteger.One;
        }
        if (x == BigInteger.MinusOne)
        {
            return y.IsEven ? BigInteger.One : BigInteger.MinusOne;
        }
        if (x.IsZero)
        {
            throw PrologErrors.EvaluationError("zero_divisor");
        }
        throw PrologErrors.TypeError("float", new Integer(x));
    }

    private static int ShiftCount(BigInteger count)
        => count >= int.MinValue && count <= int.MaxValue ? (int)count : throw PrologErrors.RepresentationError("max_integer");
}
