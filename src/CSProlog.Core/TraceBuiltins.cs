namespace CSProlog;

/// <summary>
/// Builtin predicates that choose which calls are reported to <see cref="PrologEngine.Tracer"/>.
/// They only change what is reported. How it is shown, and whether the query stops, is up to the host.
/// </summary>
internal static class TraceBuiltins
{
    public static void Register(PrologEngine engine)
    {
        engine.DefineDeterministicPredicate("trace", 0, static (context, _) =>
        {
            context.Engine.TraceMode = true;
            return true;
        });
        engine.DefineDeterministicPredicate("notrace", 0, static (context, _) =>
        {
            context.Engine.TraceMode = false;
            return true;
        });
        engine.DefineDeterministicPredicate("spy", 1, static (context, arguments) => ChangeSpyPoints(context, arguments[0], add: true));
        engine.DefineDeterministicPredicate("nospy", 1, static (context, arguments) => ChangeSpyPoints(context, arguments[0], add: false));
    }

    // Accepts Name/Arity, a Name for all arities, or a list of them.
    private static bool ChangeSpyPoints(PredicateContext context, Term specification, bool add)
    {
        var engine = context.Engine;
        var pending = new Stack<Term>();
        pending.Push(specification);
        while (pending.TryPop(out var item))
        {
            switch (context.Resolve(item))
            {
                case Compound { IsListCell: true } cell:
                    pending.Push(cell.ArgumentSpan[1]);
                    pending.Push(cell.ArgumentSpan[0]);
                    break;
                case Atom { Name: Atom.EmptyListName }:
                    break;
                case Atom atom:
                    _ = add ? engine.SpyNames.Add(atom.Name) : engine.SpyNames.Remove(atom.Name);
                    break;
                case Compound { Name: "/", ArgumentSpan.Length: 2 } indicator:
                    var name = context.Resolve(indicator.ArgumentSpan[0]) as Atom ?? throw PrologErrors.TypeError("atom", context.ResolveDeep(indicator.ArgumentSpan[0]));
                    var predicate = new PredicateIndicator(name.Name, TermBuiltins.RequireNonNegativeInteger(context, indicator.ArgumentSpan[1]));
                    _ = add ? engine.SpyPoints.Add(predicate) : engine.SpyPoints.Remove(predicate);
                    break;
                case Var:
                    throw PrologErrors.InstantiationError();
                case var other:
                    throw PrologErrors.TypeError("predicate_indicator", context.ResolveDeep(other));
            }
        }
        return true;
    }
}
