using System.Numerics;

namespace CSProlog;

/// <summary>
/// The builtin predicates that every engine has.
/// </summary>
internal static class CoreBuiltins
{
    public static void Register(PrologEngine engine)
    {
        engine.DefineControlConstruct(",", 2);
        engine.DefineControlConstruct("!", 0);

        engine.DefineDeterministicPredicate("true", 0, static (_, _) => true);
        engine.DefineDeterministicPredicate("fail", 0, static (_, _) => false);
        engine.DefineDeterministicPredicate("false", 0, static (_, _) => false);
        engine.DefineDeterministicPredicate("=", 2, static (context, arguments) => context.Unify(arguments[0], arguments[1]));
        engine.DefineNondeterministicPredicate("between", 3, Between);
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
