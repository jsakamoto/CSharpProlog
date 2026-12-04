namespace CSProlog;

/// <summary>
/// Walks through terms without deep recursion on list tails.
/// </summary>
internal static class TermWalker
{
    public static List<Var> CollectVariables(Term term)
    {
        var variables = new List<Var>();
        var seen = new HashSet<Var>();
        var pending = new Stack<Term>();
        pending.Push(term);
        while (pending.TryPop(out var current))
        {
            switch (current)
            {
                case Var variable:
                    if (seen.Add(variable))
                    {
                        variables.Add(variable);
                    }
                    break;
                case Compound compound:
                    var arguments = compound.ArgumentSpan;
                    for (var i = arguments.Length - 1; i >= 0; i--)
                    {
                        pending.Push(arguments[i]);
                    }
                    break;
            }
        }
        return variables;
    }

    // "resolve" follows bindings at each node; "mapVar" gives the final term for an unbound variable.
    public static Term Map(Term term, Func<Term, Term> resolve, Func<Var, Term> mapVar)
    {
        term = resolve(term);
        switch (term)
        {
            case Var variable:
                return mapVar(variable);
            case Compound { IsListCell: true } cell:
                return MapList(cell, resolve, mapVar);
            case Compound compound:
                var source = compound.ArgumentSpan;
                var arguments = new Term[source.Length];
                for (var i = 0; i < source.Length; i++)
                {
                    arguments[i] = Map(source[i], resolve, mapVar);
                }
                return Compound.CreateOwned(compound.Name, arguments);
            default:
                return term;
        }
    }

    private static Term MapList(Compound cell, Func<Term, Term> resolve, Func<Var, Term> mapVar)
    {
        var items = new List<Term>();
        Term current = cell;
        while (current is Compound { IsListCell: true } next)
        {
            items.Add(Map(next.ArgumentSpan[0], resolve, mapVar));
            current = resolve(next.ArgumentSpan[1]);
        }
        var list = Map(current, resolve, mapVar);
        for (var i = items.Count - 1; i >= 0; i--)
        {
            list = Compound.CreateOwned(Compound.ListCellName, [items[i], list]);
        }
        return list;
    }
}
