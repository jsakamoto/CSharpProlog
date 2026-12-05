namespace CSProlog;

/// <summary>
/// Sorts terms in the standard order, and checks whether two terms are variants.
/// </summary>
internal static class TermSorting
{
    // A stable sort. With "unique", terms that are identical in the standard order are kept once.
    public static List<Term> Sort(PredicateContext context, IEnumerable<Term> terms, bool unique)
    {
        var sorted = terms.Order(Comparer<Term>.Create(context.Compare)).ToList();
        if (unique)
        {
            sorted = [.. sorted.Where((term, i) => i == 0 || context.Compare(sorted[i - 1], term) != 0)];
        }
        return sorted;
    }

    // Two terms are variants when they are the same except for a one-to-one renaming of variables.
    public static bool IsVariant(PredicateContext context, Term left, Term right)
    {
        var leftToRight = new Dictionary<Var, Var>(ReferenceEqualityComparer.Instance);
        var rightToLeft = new Dictionary<Var, Var>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<(Term Left, Term Right)>();
        pending.Push((left, right));
        while (pending.TryPop(out var pair))
        {
            var a = context.Resolve(pair.Left);
            var b = context.Resolve(pair.Right);
            switch (a, b)
            {
                case (Var variableA, Var variableB):
                    if (!leftToRight.TryAdd(variableA, variableB) && !ReferenceEquals(leftToRight[variableA], variableB))
                    {
                        return false;
                    }
                    if (!rightToLeft.TryAdd(variableB, variableA) && !ReferenceEquals(rightToLeft[variableB], variableA))
                    {
                        return false;
                    }
                    break;
                case (Compound compoundA, Compound compoundB):
                    if (compoundA.Name != compoundB.Name || compoundA.ArgumentSpan.Length != compoundB.ArgumentSpan.Length)
                    {
                        return false;
                    }
                    for (var i = 0; i < compoundA.ArgumentSpan.Length; i++)
                    {
                        pending.Push((compoundA.ArgumentSpan[i], compoundB.ArgumentSpan[i]));
                    }
                    break;
                case (Var, _) or (_, Var) or (Compound, _) or (_, Compound):
                    return false;
                default:
                    if (!a.Equals(b))
                    {
                        return false;
                    }
                    break;
            }
        }
        return true;
    }
}
