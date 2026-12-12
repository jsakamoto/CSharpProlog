using System.Numerics;

namespace CSProlog;

/// <summary>
/// The builtin predicates that every engine has.
/// </summary>
internal static class CoreBuiltins
{
    public static void Register(PrologEngine engine)
    {
        // Control constructs are run by the machine. They are listed here so that nobody can redefine them.
        engine.DefineControlConstruct(",", 2);
        engine.DefineControlConstruct("!", 0);
        engine.DefineControlConstruct(";", 2);
        engine.DefineControlConstruct("->", 2);
        engine.DefineControlConstruct("\\+", 1);
        engine.DefineControlConstruct("not", 1);
        engine.DefineControlConstruct("catch", 3);
        engine.DefineControlConstruct("once", 1);
        engine.DefineControlConstruct("ignore", 1);
        engine.DefineControlConstruct("forall", 2);
        for (var arity = 1; arity <= Machine.MaxCallArity; arity++)
        {
            engine.DefineControlConstruct("call", arity);
        }

        engine.DefineDeterministicPredicate("true", 0, static (_, _) => true);
        engine.DefineDeterministicPredicate("fail", 0, static (_, _) => false);
        engine.DefineDeterministicPredicate("false", 0, static (_, _) => false);
        engine.DefineDeterministicPredicate("=", 2, static (context, arguments) => context.Unify(arguments[0], arguments[1]));
        engine.DefineDeterministicPredicate("unify_with_occurs_check", 2, static (context, arguments) => context.UnifyWithOccursCheck(arguments[0], arguments[1]));
        engine.DefineDeterministicPredicate("throw", 1, Throw);
        engine.DefineNondeterministicPredicate("between", 3, Between);
        engine.DefineNondeterministicPredicate("repeat", 0, Repeat);
        Arithmetic.Register(engine);
        TermBuiltins.Register(engine);
        AllSolutions.Register(engine);
        DatabaseBuiltins.Register(engine);
        AtomBuiltins.Register(engine);
        ListBuiltins.Register(engine);
        FlagBuiltins.Register(engine);
        TraceBuiltins.Register(engine);
    }

    private static bool Throw(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var ball = context.ResolveDeep(arguments[0]);
        throw ball is Var ? PrologErrors.InstantiationError() : new PrologException(ball);
    }

    private static IEnumerable<bool> Repeat(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        while (true)
        {
            yield return true;
        }
    }

    private static IEnumerable<bool> Between(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var low = GetInteger(context, arguments[0]);
        var high = GetInteger(context, arguments[1]);
        var value = context.Resolve(arguments[2]);
        switch (value)
        {
            case Integer integer:
                yield return low <= integer.Value && integer.Value <= high;
                break;
            case Var:
                for (var i = low; i <= high; i++)
                {
                    yield return context.Unify(value, new Integer(i));
                }
                break;
            default:
                throw PrologErrors.TypeError("integer", value);
        }
    }

    private static BigInteger GetInteger(PredicateContext context, Term term) => context.Resolve(term) switch
    {
        Integer integer => integer.Value,
        Var => throw PrologErrors.InstantiationError(),
        var other => throw PrologErrors.TypeError("integer", other),
    };
}
