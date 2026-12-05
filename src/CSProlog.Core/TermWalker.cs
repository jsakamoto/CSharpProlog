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
    // A cyclic term, made by X = f(X), throws type_error(acyclic_term) instead of looping forever.
    public static Term Map(Term term, Func<Term, Term> resolve, Func<Var, Term> mapVar)
        => Map(term, resolve, mapVar, [with(ReferenceEqualityComparer.Instance)]);

    private static Term Map(Term term, Func<Term, Term> resolve, Func<Var, Term> mapVar, HashSet<Var> expanding)
    {
        if (term is not Var variable)
        {
            return MapResolved(term, resolve, mapVar, expanding);
        }
        var value = resolve(variable);
        if (value is Var unbound)
        {
            return mapVar(unbound);
        }
        if (!expanding.Add(variable))
        {
            throw PrologErrors.TypeError("acyclic_term", variable);
        }
        try
        {
            return MapResolved(value, resolve, mapVar, expanding);
        }
        finally
        {
            expanding.Remove(variable);
        }
    }

    private static Term MapResolved(Term term, Func<Term, Term> resolve, Func<Var, Term> mapVar, HashSet<Var> expanding)
    {
        switch (term)
        {
            case Compound { IsListCell: true } cell:
                return MapList(cell, resolve, mapVar, expanding);
            case Compound compound:
                var source = compound.ArgumentSpan;
                var arguments = new Term[source.Length];
                for (var i = 0; i < source.Length; i++)
                {
                    arguments[i] = Map(source[i], resolve, mapVar, expanding);
                }
                return Compound.CreateOwned(compound.Name, arguments);
            default:
                return term;
        }
    }

    private static Term MapList(Compound cell, Func<Term, Term> resolve, Func<Var, Term> mapVar, HashSet<Var> expanding)
    {
        var items = new List<Term>();
        var tailVariables = new List<Var>();
        try
        {
            Term current = cell;
            while (current is Compound { IsListCell: true } next)
            {
                items.Add(Map(next.ArgumentSpan[0], resolve, mapVar, expanding));
                current = next.ArgumentSpan[1];
                if (current is Var tailVariable && resolve(tailVariable) is not Var)
                {
                    if (!expanding.Add(tailVariable))
                    {
                        throw PrologErrors.TypeError("acyclic_term", tailVariable);
                    }
                    tailVariables.Add(tailVariable);
                    current = resolve(tailVariable);
                }
            }
            var list = Map(current, resolve, mapVar, expanding);
            for (var i = items.Count - 1; i >= 0; i--)
            {
                list = Compound.CreateOwned(Compound.ListCellName, [items[i], list]);
            }
            return list;
        }
        finally
        {
            foreach (var tailVariable in tailVariables)
            {
                expanding.Remove(tailVariable);
            }
        }
    }
}
