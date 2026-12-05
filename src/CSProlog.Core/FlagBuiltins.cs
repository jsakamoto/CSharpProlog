namespace CSProlog;

/// <summary>
/// Prolog flags, read and changed by <c>current_prolog_flag/2</c> and <c>set_prolog_flag/2</c>.
/// </summary>
internal static class FlagBuiltins
{
    private static readonly string[] flagNames = ["bounded", "max_arity", "integer_rounding_function", "occurs_check"];

    public static void Register(PrologEngine engine)
    {
        engine.DefineNondeterministicPredicate("current_prolog_flag", 2, CurrentPrologFlag);
        engine.DefineDeterministicPredicate("set_prolog_flag", 2, SetPrologFlag);
    }

    private static Term GetValue(PrologEngine engine, string flag) => flag switch
    {
        "bounded" => new Atom("false"),
        "max_arity" => new Atom("unbounded"),
        "integer_rounding_function" => new Atom("toward_zero"),
        "occurs_check" => new Atom(engine.OccursCheck ? "true" : "false"),
        _ => throw new ArgumentOutOfRangeException(nameof(flag)),
    };

    private static IEnumerable<bool> CurrentPrologFlag(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var flag = context.Resolve(arguments[0]);
        switch (flag)
        {
            case Var:
                foreach (var name in flagNames)
                {
                    yield return context.Unify(flag, new Atom(name)) && context.Unify(arguments[1], GetValue(context.Engine, name));
                }
                break;
            case Atom atom when flagNames.Contains(atom.Name):
                yield return context.Unify(arguments[1], GetValue(context.Engine, atom.Name));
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
        if (!flagNames.Contains(atom.Name))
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
