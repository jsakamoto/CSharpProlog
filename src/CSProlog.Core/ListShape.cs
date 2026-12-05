namespace CSProlog;

/// <summary>
/// The known elements of a list term and what follows them, after following bindings.
/// </summary>
internal readonly record struct ListShape(List<Term> Items, Term Tail)
{
    public bool IsProper => this.Tail is Atom { Name: Atom.EmptyListName };

    public bool IsPartial => this.Tail is Var;

    public static ListShape Of(PredicateContext context, Term list)
    {
        var items = new List<Term>();
        var current = context.Resolve(list);
        while (current is Compound { IsListCell: true } cell)
        {
            items.Add(cell.ArgumentSpan[0]);
            current = context.Resolve(cell.ArgumentSpan[1]);
        }
        return new(items, current);
    }

    // Like Of, but counts the cells instead of collecting the elements.
    public static (int Count, Term Tail) Measure(PredicateContext context, Term list)
    {
        var count = 0;
        var current = context.Resolve(list);
        while (current is Compound { IsListCell: true } cell)
        {
            count++;
            current = context.Resolve(cell.ArgumentSpan[1]);
        }
        return (count, current);
    }

    public static bool IsProperList(PredicateContext context, Term list) => Measure(context, list).Tail is Atom { Name: Atom.EmptyListName };

    // A proper list or a partial list, as the last argument of findall/3 and sort/2 must be. Otherwise type_error(list).
    public static void RequireListOrPartialList(PredicateContext context, Term list)
    {
        if (Measure(context, list).Tail is not (Var or Atom { Name: Atom.EmptyListName }))
        {
            throw PrologErrors.TypeError("list", context.ResolveDeep(list));
        }
    }

    // A proper list, or an error: instantiation_error for a partial list, type_error(list) otherwise.
    public static List<Term> RequireProper(PredicateContext context, Term list)
    {
        var shape = Of(context, list);
        return shape.IsProper ? shape.Items
            : shape.IsPartial ? throw PrologErrors.InstantiationError()
            : throw PrologErrors.TypeError("list", context.ResolveDeep(list));
    }

    public static Term Build(IEnumerable<Term> items, Term tail)
    {
        var array = items as IList<Term> ?? [.. items];
        var list = tail;
        for (var i = array.Count - 1; i >= 0; i--)
        {
            list = Compound.CreateOwned(Compound.ListCellName, [array[i], list]);
        }
        return list;
    }

    public static Term Build(IEnumerable<Term> items) => Build(items, new Atom(Atom.EmptyListName));
}
