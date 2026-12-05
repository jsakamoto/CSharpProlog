using System.Numerics;

namespace CSProlog;

/// <summary>
/// The value of an arithmetic expression, either an integer or a finite float.
/// </summary>
internal readonly struct Number
{
    private Number(BigInteger integer, double value, bool isFloat)
    {
        this.Integer = integer;
        this.Float = value;
        this.IsFloat = isFloat;
    }

    public BigInteger Integer { get; }

    public double Float { get; }

    public bool IsFloat { get; }

    public bool IsZero => this.IsFloat ? this.Float == 0.0 : this.Integer.IsZero;

    public static Number Of(BigInteger value) => new(value, 0.0, false);

    // An infinite result is float_overflow and NaN is undefined, so that a float term is always finite.
    public static Number Of(double value)
        => double.IsNaN(value) ? throw PrologErrors.EvaluationError("undefined")
        : double.IsInfinity(value) ? throw PrologErrors.EvaluationError("float_overflow")
        : new(default, value, true);

    public static Number Of(Term number) => number switch
    {
        Integer integer => Of(integer.Value),
        Float value => new(default, value.Value, true),
        _ => throw new ArgumentException("Not a number.", nameof(number)),
    };

    public double ToDouble() => this.IsFloat ? this.Float : Of((double)this.Integer).Float;

    public Term ToTerm() => this.IsFloat ? new Float(this.Float) : new Integer(this.Integer);

    // Compares the exact values, so a large integer is not rounded to a float first.
    public static int Compare(Number x, Number y) => (x.IsFloat, y.IsFloat) switch
    {
        (false, false) => x.Integer.CompareTo(y.Integer),
        (true, true) => x.Float.CompareTo(y.Float),
        (false, true) => CompareExact(x.Integer, y.Float),
        (true, false) => -CompareExact(y.Integer, x.Float),
    };

    private static int CompareExact(BigInteger integer, double value)
    {
        var floor = Math.Floor(value);
        var order = integer.CompareTo(new BigInteger(floor));
        return order != 0 ? order : floor == value ? 0 : -1;
    }
}

/// <summary>
/// Evaluates arithmetic expressions for <c>is/2</c> and the comparison predicates.
/// </summary>
internal static class Arithmetic
{
    // Integers up to 2^53 turn into a double without rounding.
    private static readonly BigInteger maxExactInteger = BigInteger.One << 53;

    public static void Register(PrologEngine engine)
    {
        engine.DefineDeterministicPredicate("is", 2, static (context, arguments) => context.Unify(arguments[0], Evaluate(context, arguments[1]).ToTerm()));
        DefineComparison(engine, "=:=", static order => order == 0);
        DefineComparison(engine, "=\\=", static order => order != 0);
        DefineComparison(engine, "<", static order => order < 0);
        DefineComparison(engine, ">", static order => order > 0);
        DefineComparison(engine, "=<", static order => order <= 0);
        DefineComparison(engine, ">=", static order => order >= 0);
    }

    private static void DefineComparison(PrologEngine engine, string name, Func<int, bool> test)
        => engine.DefineDeterministicPredicate(name, 2, (context, arguments) => test(Number.Compare(Evaluate(context, arguments[0]), Evaluate(context, arguments[1]))));

    public static BigInteger EvaluateInteger(PredicateContext context, Term expression) => RequireInteger(Evaluate(context, expression));

    public static Number Evaluate(PredicateContext context, Term expression)
    {
        var term = context.Resolve(expression);
        return term switch
        {
            Integer integer => Number.Of(integer.Value),
            Float value => Number.Of(value),
            Var => throw PrologErrors.InstantiationError(),
            Atom atom => EvaluateConstant(atom.Name) ?? throw PrologErrors.TypeError("evaluable", new PredicateIndicator(atom.Name, 0).ToTerm()),
            Compound { ArgumentSpan.Length: 1 } compound
                => EvaluateUnary(compound.Name, Evaluate(context, compound.ArgumentSpan[0]))
                ?? throw PrologErrors.TypeError("evaluable", PredicateIndicator.Of(compound).ToTerm()),
            Compound { ArgumentSpan.Length: 2 } compound
                => EvaluateBinary(compound.Name, Evaluate(context, compound.ArgumentSpan[0]), Evaluate(context, compound.ArgumentSpan[1]))
                ?? throw PrologErrors.TypeError("evaluable", PredicateIndicator.Of(compound).ToTerm()),
            Compound compound => throw PrologErrors.TypeError("evaluable", PredicateIndicator.Of(compound).ToTerm()),
        };
    }

    private static Number? EvaluateConstant(string name) => name switch
    {
        "pi" => Number.Of(Math.PI),
        "e" => Number.Of(Math.E),
        _ => null,
    };

    private static Number? EvaluateUnary(string name, Number x) => name switch
    {
        "-" => x.IsFloat ? Number.Of(-x.Float) : Number.Of(-x.Integer),
        "+" => x,
        "abs" => x.IsFloat ? Number.Of(Math.Abs(x.Float)) : Number.Of(BigInteger.Abs(x.Integer)),
        "sign" => x.IsFloat ? Number.Of((double)Math.Sign(x.Float)) : Number.Of(new BigInteger(x.Integer.Sign)),
        "\\" => Number.Of(~RequireInteger(x)),
        "float" => Number.Of(x.ToDouble()),
        "float_integer_part" => Number.Of(Math.Truncate(x.ToDouble())),
        "float_fractional_part" => Number.Of(x.ToDouble() - Math.Truncate(x.ToDouble())),
        "truncate" => ToInteger(x, Math.Truncate),
        "round" => ToInteger(x, static value => Math.Round(value, MidpointRounding.AwayFromZero)),
        "ceiling" => ToInteger(x, Math.Ceiling),
        "floor" => ToInteger(x, Math.Floor),
        "sqrt" => Number.Of(Math.Sqrt(x.ToDouble())),
        "sin" => Number.Of(Math.Sin(x.ToDouble())),
        "cos" => Number.Of(Math.Cos(x.ToDouble())),
        "tan" => Number.Of(Math.Tan(x.ToDouble())),
        "asin" => Number.Of(Math.Asin(x.ToDouble())),
        "acos" => Number.Of(Math.Acos(x.ToDouble())),
        "atan" => Number.Of(Math.Atan(x.ToDouble())),
        "exp" => Number.Of(Math.Exp(x.ToDouble())),

        // Math.Log(0) is negative infinity, which would otherwise be reported as float_overflow.
        "log" => x.ToDouble() <= 0.0 ? throw PrologErrors.EvaluationError("undefined") : Number.Of(Math.Log(x.ToDouble())),
        _ => null,
    };

    private static Number? EvaluateBinary(string name, Number x, Number y) => name switch
    {
        "+" => x.IsFloat || y.IsFloat ? Number.Of(x.ToDouble() + y.ToDouble()) : Number.Of(x.Integer + y.Integer),
        "-" => x.IsFloat || y.IsFloat ? Number.Of(x.ToDouble() - y.ToDouble()) : Number.Of(x.Integer - y.Integer),
        "*" => x.IsFloat || y.IsFloat ? Number.Of(x.ToDouble() * y.ToDouble()) : Number.Of(x.Integer * y.Integer),

        // As in ISO Prolog, "/" gives a float even for two integers, such as 4 / 2 = 2.0.
        "/" => Divide(x, NonZero(y)),
        "//" => Number.Of(BigInteger.Divide(RequireInteger(x), NonZeroInteger(y))),
        "rem" => Number.Of(BigInteger.Remainder(RequireInteger(x), NonZeroInteger(y))),
        "div" => Number.Of(FloorDivide(RequireInteger(x), NonZeroInteger(y))),
        "mod" => Number.Of(Modulo(RequireInteger(x), NonZeroInteger(y))),
        "min" => Number.Compare(x, y) <= 0 ? x : y,
        "max" => Number.Compare(x, y) >= 0 ? x : y,
        "^" => x.IsFloat || y.IsFloat ? FloatPower(x, y) : Number.Of(Power(x.Integer, y.Integer)),
        "**" => FloatPower(x, y),
        "atan2" or "atan" => x.IsZero && y.IsZero ? throw PrologErrors.EvaluationError("undefined") : Number.Of(Math.Atan2(x.ToDouble(), y.ToDouble())),
        "/\\" => Number.Of(RequireInteger(x) & RequireInteger(y)),
        "\\/" => Number.Of(RequireInteger(x) | RequireInteger(y)),
        "xor" => Number.Of(RequireInteger(x) ^ RequireInteger(y)),
        "<<" => Number.Of(RequireInteger(x) << ShiftCount(RequireInteger(y))),
        ">>" => Number.Of(RequireInteger(x) >> ShiftCount(RequireInteger(y))),
        _ => null,
    };

    private static BigInteger RequireInteger(Number value) => value.IsFloat ? throw PrologErrors.TypeError("integer", value.ToTerm()) : value.Integer;

    private static Number NonZero(Number value) => value.IsZero ? throw PrologErrors.EvaluationError("zero_divisor") : value;

    private static Number Divide(Number x, Number y)
    {
        if (x.IsFloat || y.IsFloat || (BigInteger.Abs(x.Integer) <= maxExactInteger && BigInteger.Abs(y.Integer) <= maxExactInteger))
        {
            return Number.Of(x.ToDouble() / y.ToDouble());
        }

        // Integers that a double cannot hold, such as 10^400 / 10^399, are divided as integers first,
        // keeping about 64 bits of the quotient, and then scaled back.
        var (dividend, divisor) = (BigInteger.Abs(x.Integer), BigInteger.Abs(y.Integer));
        var shift = (int)(divisor.GetBitLength() - dividend.GetBitLength() + 64);
        var quotient = shift >= 0 ? (dividend << shift) / divisor : dividend / (divisor << -shift);
        var value = Math.ScaleB((double)quotient, -shift);
        return Number.Of(x.Integer.Sign * y.Integer.Sign < 0 ? -value : value);
    }

    private static BigInteger NonZeroInteger(Number value) => RequireInteger(value).IsZero ? throw PrologErrors.EvaluationError("zero_divisor") : value.Integer;

    // An integer stays as it is. A float is rounded by the given function.
    private static Number ToInteger(Number x, Func<double, double> round) => x.IsFloat ? Number.Of(new BigInteger(round(x.Float))) : x;

    private static Number FloatPower(Number x, Number y)
        => x.IsZero && Number.Compare(y, Number.Of(BigInteger.Zero)) < 0
            ? throw PrologErrors.EvaluationError("zero_divisor")
            : Number.Of(Math.Pow(x.ToDouble(), y.ToDouble()));

    private static BigInteger FloorDivide(BigInteger x, BigInteger y)
    {
        var quotient = BigInteger.DivRem(x, y, out var remainder);
        return !remainder.IsZero && (remainder.Sign != y.Sign) ? quotient - 1 : quotient;
    }

    private static BigInteger Modulo(BigInteger x, BigInteger y) => x - (FloorDivide(x, y) * y);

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
