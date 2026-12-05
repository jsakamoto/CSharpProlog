namespace CSProlog;

/// <summary>
/// The parts of <c>bagof/3</c> and <c>setof/3</c> that run after <c>findall/3</c> has collected the solutions.
/// </summary>
internal static class AllSolutions
{
    public const string GroupsPredicateName = "$bagof_groups";

    public static void Register(PrologEngine engine)
    {
        engine.DefineControlConstruct("findall", 3);
        engine.DefineControlConstruct("bagof", 3);
        engine.DefineControlConstruct("setof", 3);
        engine.DefineNondeterministicPredicate(GroupsPredicateName, 4, Groups);
    }

    // '$bagof_groups'(Witness, Pairs, Bag, Kind) gives one solution for each group of pairs whose witnesses are variants.
    private static IEnumerable<bool> Groups(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var witness = arguments[0];
        var isSet = context.Resolve(arguments[3]) is Atom { Name: "setof" };
        var pairs = ListShape.RequireProper(context, arguments[1])
            .Select(pair => (Compound)context.Resolve(pair))
            .Select(pair => (Witness: pair.ArgumentSpan[0], Template: pair.ArgumentSpan[1]))
            .ToList();
        if (pairs.Count == 0)
        {
            yield break;
        }
        if (isSet)
        {
            var comparer = Comparer<Term>.Create(context.Compare);
            pairs = [.. pairs.OrderBy(pair => pair.Witness, comparer)];
        }

        // Groups by a key that is the same for variants, in the order in which each group first appears.
        var groups = new Dictionary<string, List<(Term Witness, Term Template)>>();
        var order = new List<List<(Term Witness, Term Template)>>();
        foreach (var pair in pairs)
        {
            var key = TermSorting.VariantKey(context, pair.Witness);
            if (!groups.TryGetValue(key, out var members))
            {
                members = [];
                groups.Add(key, members);
                order.Add(members);
            }
            members.Add(pair);
        }

        foreach (var group in order)
        {
            var bag = group.Select(pair => pair.Template);
            if (isSet)
            {
                bag = TermSorting.Sort(context, bag, unique: true);
            }
            yield return group.All(pair => context.Unify(witness, pair.Witness)) && context.Unify(arguments[2], ListShape.Build(bag));
        }
    }
}
