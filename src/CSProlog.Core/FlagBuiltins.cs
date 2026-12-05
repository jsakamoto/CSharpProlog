namespace CSProlog;

/// <summary>
/// A Prolog flag of one engine. A flag without <see cref="SetValue"/> is read-only.
/// <see cref="SetValue"/> gets the new value with its bindings followed, and returns <see langword="false"/> for a value the flag does not take.
/// </summary>
internal sealed record PrologFlag(string Name, Func<Term> GetValue, Func<Term, bool>? SetValue);

/// <summary>
/// Prolog flags, read and changed by <c>current_prolog_flag/2</c> and <c>set_prolog_flag/2</c>.
/// </summary>
internal static class FlagBuiltins
{
    public static void Register(PrologEngine engine)
    {
        engine.DefineFlag("bounded", static () => new Atom("false"));
        engine.DefineFlag("max_arity", static () => new Atom("unbounded"));
        engine.DefineFlag("integer_rounding_function", static () => new Atom("toward_zero"));
        engine.DefineFlag("occurs_check", () => new Atom(engine.OccursCheck ? "true" : "false"), value =>
        {
            switch (value)
            {
                case Atom { Name: "true" or "false" } atom:
                    engine.OccursCheck = atom.Name == "true";
                    return true;
                default:
                    return false;
            }
        });
        engine.DefineNondeterministicPredicate("current_prolog_flag", 2, CurrentPrologFlag);
        engine.DefineDeterministicPredicate("set_prolog_flag", 2, SetPrologFlag);
    }

    private static IEnumerable<bool> CurrentPrologFlag(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var flag = context.Resolve(arguments[0]);
        switch (flag)
        {
            case Var:
                // The list is copied, because a flag can be added while this predicate is backtracked into.
                foreach (var entry in context.Engine.Flags.ToArray())
                {
                    yield return context.Unify(flag, new Atom(entry.Name)) && context.Unify(arguments[1], entry.GetValue());
                }
                break;
            case Atom atom when context.Engine.FindFlag(atom.Name) is { } entry:
                yield return context.Unify(arguments[1], entry.GetValue());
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
        if (context.Engine.FindFlag(atom.Name) is not { } entry)
        {
            throw PrologErrors.DomainError("prolog_flag", atom);
        }
        if (entry.SetValue is null)
        {
            throw PrologErrors.PermissionError("modify", "flag", atom);
        }
        var resolved = context.ResolveDeep(value);
        return entry.SetValue(resolved) ? true : throw PrologErrors.DomainError("flag_value", new Compound("+", atom, resolved));
    }
}
