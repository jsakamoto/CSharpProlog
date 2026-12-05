namespace CSProlog;

/// <summary>
/// Prolog flags, read and changed by <c>current_prolog_flag/2</c> and <c>set_prolog_flag/2</c>.
/// </summary>
internal static class FlagBuiltins
{
    // Each flag with the function that reads its value. The order is the order in which current_prolog_flag/2 lists them.
    private static readonly (string Name, Func<PrologEngine, Term> GetValue)[] flags =
    [
        ("bounded", static _ => new Atom("false")),
        ("max_arity", static _ => new Atom("unbounded")),
        ("integer_rounding_function", static _ => new Atom("toward_zero")),
        ("occurs_check", static engine => new Atom(engine.OccursCheck ? "true" : "false")),
    ];

    public static void Register(PrologEngine engine)
    {
        engine.DefineNondeterministicPredicate("current_prolog_flag", 2, CurrentPrologFlag);
        engine.DefineDeterministicPredicate("set_prolog_flag", 2, SetPrologFlag);
    }

    private static Func<PrologEngine, Term>? FindFlag(string name) => Array.Find(flags, flag => flag.Name == name).GetValue;

    private static IEnumerable<bool> CurrentPrologFlag(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var flag = context.Resolve(arguments[0]);
        switch (flag)
        {
            case Var:
                foreach (var (name, getValue) in flags)
                {
                    yield return context.Unify(flag, new Atom(name)) && context.Unify(arguments[1], getValue(context.Engine));
                }
                break;
            case Atom atom when FindFlag(atom.Name) is { } getValue:
                yield return context.Unify(arguments[1], getValue(context.Engine));
                break;
            case Atom atom:
                throw PrologErrors.DomainError("prolog_flag", atom);
            default:
                throw PrologErrors.TypeError("atom", context.ResolveDeep(flag));
        }
    }

    private static bool SetPrologFlag(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var flag = context.Resolve(arguments[0]);
        var value = context.Resolve(arguments[1]);
        if (flag is Var || value is Var)
        {
            throw PrologErrors.InstantiationError();
        }
        if (flag is not Atom atom)
        {
            throw PrologErrors.TypeError("atom", context.ResolveDeep(flag));
        }
        if (FindFlag(atom.Name) is null)
        {
            throw PrologErrors.DomainError("prolog_flag", atom);
        }
        if (atom.Name != "occurs_check")
        {
            throw PrologErrors.PermissionError("modify", "flag", atom);
        }
        context.Engine.OccursCheck = value switch
        {
            Atom { Name: "true" } => true,
            Atom { Name: "false" } => false,
            _ => throw PrologErrors.DomainError("flag_value", new Compound("+", atom, context.ResolveDeep(value))),
        };
        return true;
    }
}
