using System.Numerics;

namespace CSProlog;

/// <summary>
/// Common list predicates, such as <c>append/3</c> and <c>member/2</c>. Partial lists are extended on backtracking, as in Prolog.
/// </summary>
internal static class ListBuiltins
{
    public static void Register(PrologEngine engine)
    {
        engine.DefineNondeterministicPredicate("append", 3, Append, library: true);
        engine.DefineNondeterministicPredicate("member", 2, Member, library: true);
        engine.DefineDeterministicPredicate("memberchk", 2, Memberchk, library: true);
        engine.DefineNondeterministicPredicate("length", 2, Length);
        engine.DefineDeterministicPredicate("reverse", 2, Reverse, library: true);
        engine.DefineNondeterministicPredicate("nth0", 3, static (context, arguments) => Nth(context, arguments, 0), library: true);
        engine.DefineNondeterministicPredicate("nth1", 3, static (context, arguments) => Nth(context, arguments, 1), library: true);
        engine.DefineNondeterministicPredicate("last", 2, Last, library: true);
        engine.DefineNondeterministicPredicate("select", 3, Select, library: true);
        engine.DefineDeterministicPredicate("msort", 2, static (context, arguments) => Sort(context, arguments, unique: false));
        engine.DefineDeterministicPredicate("sort", 2, static (context, arguments) => Sort(context, arguments, unique: true));
        engine.DefineDeterministicPredicate("keysort", 2, KeySort);
    }

    private static IEnumerable<bool> Append(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var first = ListShape.Of(context, arguments[0]);
        if (first.IsProper)
        {
            yield return context.Unify(arguments[2], ListShape.Build(first.Items, arguments[1]));
            yield break;
        }
        if (!first.IsPartial)
        {
            yield break;
        }

        // The first list is partial, so try it with each length. The third list limits the length unless it is partial too.
        var whole = ListShape.Of(context, arguments[2]);
        for (var length = first.Items.Count; whole.IsPartial || length <= whole.Items.Count; length++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            List<Term> items = [.. first.Items, .. FreshVariables(length - first.Items.Count)];
            yield return context.Unify(arguments[0], ListShape.Build(items)) && context.Unify(arguments[2], ListShape.Build(items, arguments[1]));
        }
    }

    // The predicates below follow the cells one by one instead of collecting the elements first,
    // so that memberchk/2 or nth0/3 near the head of a long list does not walk the whole list.
    private static IEnumerable<bool> Member(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var current = context.Resolve(arguments[1]);
        while (current is Compound { IsListCell: true } cell)
        {
            yield return context.Unify(arguments[0], cell.ArgumentSpan[0]);
            current = context.Resolve(cell.ArgumentSpan[1]);
        }
        for (var skip = 0; current is Var; skip++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            yield return context.Unify(current, ListShape.Build([.. FreshVariables(skip), arguments[0]], new Var("_")));
        }
    }

    private static bool Memberchk(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var current = context.Resolve(arguments[1]);
        while (current is Compound { IsListCell: true } cell)
        {
            if (context.Unify(arguments[0], cell.ArgumentSpan[0]))
            {
                return true;
            }
            current = context.Resolve(cell.ArgumentSpan[1]);
        }
        return current is Var && context.Unify(current, ListShape.Build([arguments[0]], new Var("_")));
    }

    private static IEnumerable<bool> Length(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var (known, tail) = ListShape.Measure(context, arguments[0]);
        var length = context.Resolve(arguments[1]);
        BigInteger? wanted = length is Var ? null : TermBuiltins.RequireNonNegative(context, length);
        if (tail is Atom { Name: Atom.EmptyListName })
        {
            yield return context.Unify(length, new Integer(known));
            yield break;
        }
        if (tail is not Var)
        {
            throw PrologErrors.TypeError("list", context.ResolveDeep(arguments[0]));
        }
        if (wanted is { } wantedCount)
        {
            if (wantedCount > int.MaxValue)
            {
                throw PrologErrors.ResourceError("memory");
            }
            yield return wantedCount >= known && context.Unify(tail, ListShape.Build(FreshVariables((int)wantedCount - known)));
            yield break;
        }
        for (var count = known; ; count++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            yield return context.Unify(tail, ListShape.Build(FreshVariables(count - known))) && context.Unify(length, new Integer(count));
        }
    }

    private static bool Reverse(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var list = ListShape.Of(context, arguments[0]);
        if (list.IsPartial)
        {
            var reversed = ListShape.Of(context, arguments[1]);
            if (reversed.IsProper)
            {
                return context.Unify(arguments[0], ListShape.Build(Enumerable.Reverse(reversed.Items)));
            }
        }
        return context.Unify(arguments[1], ListShape.Build(Enumerable.Reverse(ListShape.RequireProper(context, arguments[0]))));
    }

    private static IEnumerable<bool> Nth(PredicateContext context, IReadOnlyList<Term> arguments, int origin)
    {
        var index = context.Resolve(arguments[0]);
        var current = context.Resolve(arguments[1]);
        switch (index)
        {
            case Integer integer:
                var position = integer.Value - origin;
                if (position < 0)
                {
                    yield break;
                }
                var i = 0;
                while (current is Compound { IsListCell: true } cell)
                {
                    if (i == position)
                    {
                        yield return context.Unify(arguments[2], cell.ArgumentSpan[0]);
                        yield break;
                    }
                    i++;
                    current = context.Resolve(cell.ArgumentSpan[1]);
                }
                if (current is Var && position <= int.MaxValue)
                {
                    yield return context.Unify(current, ListShape.Build([.. FreshVariables((int)position - i), arguments[2]], new Var("_")));
                }
                break;
            case Var:
                var j = 0;
                while (current is Compound { IsListCell: true } cell)
                {
                    yield return context.Unify(arguments[2], cell.ArgumentSpan[0]) && context.Unify(index, new Integer(j + origin));
                    j++;
                    current = context.Resolve(cell.ArgumentSpan[1]);
                }
                for (var skip = 0; current is Var; skip++)
                {
                    context.CancellationToken.ThrowIfCancellationRequested();
                    var tail = ListShape.Build([.. FreshVariables(skip), arguments[2]], new Var("_"));
                    yield return context.Unify(current, tail) && context.Unify(index, new Integer(j + skip + origin));
                }
                break;
            default:
                throw PrologErrors.TypeError("integer", context.ResolveDeep(index));
        }
    }

    private static IEnumerable<bool> Last(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        Term? last = null;
        var current = context.Resolve(arguments[0]);
        while (current is Compound { IsListCell: true } cell)
        {
            last = cell.ArgumentSpan[0];
            current = context.Resolve(cell.ArgumentSpan[1]);
        }
        if (last is not null && current is Var or Atom { Name: Atom.EmptyListName })
        {
            yield return context.Unify(current, new Atom(Atom.EmptyListName)) && context.Unify(arguments[1], last);
        }
        for (var skip = 0; current is Var; skip++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            yield return context.Unify(current, ListShape.Build([.. FreshVariables(skip), arguments[1]]));
        }
    }

    private static IEnumerable<bool> Select(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var list = ListShape.Of(context, arguments[1]);
        if (list.IsProper)
        {
            for (var i = 0; i < list.Items.Count; i++)
            {
                List<Term> rest = [.. list.Items[..i], .. list.Items[(i + 1)..]];
                yield return context.Unify(arguments[0], list.Items[i]) && context.Unify(arguments[2], ListShape.Build(rest));
            }
            yield break;
        }
        if (!list.IsPartial)
        {
            yield break;
        }
        var rest2 = ListShape.Of(context, arguments[2]);
        if (!rest2.IsProper)
        {
            throw PrologErrors.InstantiationError();
        }
        for (var i = 0; i <= rest2.Items.Count; i++)
        {
            List<Term> candidate = [.. rest2.Items[..i], arguments[0], .. rest2.Items[i..]];
            yield return context.Unify(arguments[1], ListShape.Build(candidate));
        }
    }

    private static bool Sort(PredicateContext context, IReadOnlyList<Term> arguments, bool unique)
    {
        var items = ListShape.RequireProper(context, arguments[0]);
        ListShape.RequireListOrPartialList(context, arguments[1]);
        return context.Unify(arguments[1], ListShape.Build(TermSorting.Sort(context, items, unique)));
    }

    private static bool KeySort(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var pairs = ListShape.RequireProper(context, arguments[0]).Select(item => context.Resolve(item) switch
        {
            Compound { Name: "-", ArgumentSpan.Length: 2 } pair => pair,
            Var => throw PrologErrors.InstantiationError(),
            var other => throw PrologErrors.TypeError("pair", context.ResolveDeep(other)),
        }).ToList();
        ListShape.RequireListOrPartialList(context, arguments[1]);
        var sorted = pairs.OrderBy(pair => pair.ArgumentSpan[0], Comparer<Term>.Create(context.Compare));
        return context.Unify(arguments[1], ListShape.Build(sorted.Cast<Term>()));
    }

    private static IEnumerable<Term> FreshVariables(int count) => Enumerable.Range(0, count).Select(_ => (Term)new Var("_"));
}
