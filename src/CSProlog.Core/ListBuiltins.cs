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
        engine.DefineDeterministicPredicate("reverse", 2, static (context, arguments)
            => context.Unify(arguments[1], ListShape.Build(Enumerable.Reverse(ListShape.RequireProper(context, arguments[0])))), library: true);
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

    private static IEnumerable<bool> Member(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var shape = ListShape.Of(context, arguments[1]);
        foreach (var item in shape.Items)
        {
            yield return context.Unify(arguments[0], item);
        }
        for (var skip = 0; shape.IsPartial; skip++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            yield return context.Unify(shape.Tail, ListShape.Build([.. FreshVariables(skip), arguments[0]], new Var("_")));
        }
    }

    private static bool Memberchk(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var shape = ListShape.Of(context, arguments[1]);
        foreach (var item in shape.Items)
        {
            if (context.Unify(arguments[0], item))
            {
                return true;
            }
        }
        return shape.IsPartial && context.Unify(shape.Tail, ListShape.Build([arguments[0]], new Var("_")));
    }

    private static IEnumerable<bool> Length(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var shape = ListShape.Of(context, arguments[0]);
        var length = context.Resolve(arguments[1]);
        BigInteger? wanted = length is Var ? null : TermBuiltins.RequireNonNegative(context, length);
        if (shape.IsProper)
        {
            yield return context.Unify(length, new Integer(shape.Items.Count));
            yield break;
        }
        if (!shape.IsPartial)
        {
            throw PrologErrors.TypeError("list", context.ResolveDeep(arguments[0]));
        }
        if (wanted is { } wantedCount)
        {
            if (wantedCount > int.MaxValue)
            {
                throw PrologErrors.ResourceError("memory");
            }
            yield return wantedCount >= shape.Items.Count && context.Unify(shape.Tail, ListShape.Build(FreshVariables((int)wantedCount - shape.Items.Count)));
            yield break;
        }
        for (var count = shape.Items.Count; ; count++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            yield return context.Unify(shape.Tail, ListShape.Build(FreshVariables(count - shape.Items.Count))) && context.Unify(length, new Integer(count));
        }
    }

    private static IEnumerable<bool> Nth(PredicateContext context, IReadOnlyList<Term> arguments, int origin)
    {
        var shape = ListShape.Of(context, arguments[1]);
        var index = context.Resolve(arguments[0]);
        switch (index)
        {
            case Integer integer:
                var position = integer.Value - origin;
                if (position < 0)
                {
                    yield break;
                }
                if (position < shape.Items.Count)
                {
                    yield return context.Unify(arguments[2], shape.Items[(int)position]);
                }
                else if (shape.IsPartial && position <= int.MaxValue)
                {
                    yield return context.Unify(shape.Tail, ListShape.Build([.. FreshVariables((int)position - shape.Items.Count), arguments[2]], new Var("_")));
                }
                break;
            case Var:
                for (var i = 0; i < shape.Items.Count; i++)
                {
                    yield return context.Unify(arguments[2], shape.Items[i]) && context.Unify(index, new Integer(i + origin));
                }
                break;
            default:
                throw PrologErrors.TypeError("integer", context.ResolveDeep(index));
        }
    }

    private static IEnumerable<bool> Last(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var shape = ListShape.Of(context, arguments[0]);
        if (shape.Items.Count > 0 && (shape.IsProper || shape.IsPartial))
        {
            yield return context.Unify(shape.Tail, new Atom(Atom.EmptyListName)) && context.Unify(arguments[1], shape.Items[^1]);
        }
        for (var skip = 0; shape.IsPartial; skip++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            yield return context.Unify(shape.Tail, ListShape.Build([.. FreshVariables(skip), arguments[1]]));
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
        RequireListOrPartialList(context, arguments[1]);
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
        RequireListOrPartialList(context, arguments[1]);
        var sorted = pairs.OrderBy(pair => pair.ArgumentSpan[0], Comparer<Term>.Create(context.Compare));
        return context.Unify(arguments[1], ListShape.Build(sorted.Cast<Term>()));
    }

    private static void RequireListOrPartialList(PredicateContext context, Term list)
    {
        var shape = ListShape.Of(context, list);
        if (!shape.IsProper && !shape.IsPartial)
        {
            throw PrologErrors.TypeError("list", context.ResolveDeep(list));
        }
    }

    private static IEnumerable<Term> FreshVariables(int count) => Enumerable.Range(0, count).Select(_ => (Term)new Var("_"));
}
