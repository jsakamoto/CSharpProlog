using System.Globalization;
using System.Text;

namespace CSProlog;

/// <summary>
/// Sorts terms in the standard order, and makes keys that tell which terms are variants.
/// </summary>
internal static class TermSorting
{
    // With "unique", terms that are identical in the standard order are kept once.
    // Terms that compare as equal are identical, so an unstable sort gives the same result as a stable one.
    public static List<Term> Sort(PredicateContext context, IEnumerable<Term> terms, bool unique)
    {
        var sorted = terms.ToList();
        sorted.Sort(context.Compare);
        if (unique && sorted.Count > 1)
        {
            var kept = 1;
            for (var i = 1; i < sorted.Count; i++)
            {
                if (context.Compare(sorted[kept - 1], sorted[i]) != 0)
                {
                    sorted[kept++] = sorted[i];
                }
            }
            sorted.RemoveRange(kept, sorted.Count - kept);
        }
        return sorted;
    }

    // A text that is the same for two terms exactly when they are variants. Variables are numbered by their first appearance,
    // and names carry their length, so that no two different terms give the same text.
    public static string VariantKey(PredicateContext context, Term term)
    {
        var key = new StringBuilder();
        var numbers = new Dictionary<Var, int>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<Term>();
        pending.Push(term);
        while (pending.TryPop(out var current))
        {
            switch (context.Resolve(current))
            {
                case Var variable:
                    if (!numbers.TryGetValue(variable, out var number))
                    {
                        number = numbers.Count;
                        numbers.Add(variable, number);
                    }
                    key.Append('V').Append(number).Append(';');
                    break;
                case Integer integer:
                    key.Append('I').Append(integer.Value.ToString(CultureInfo.InvariantCulture)).Append(';');
                    break;
                case Float value:
                    key.Append('F').Append(BitConverter.DoubleToInt64Bits(value.Value).ToString(CultureInfo.InvariantCulture)).Append(';');
                    break;
                case Atom atom:
                    key.Append('A').Append(atom.Name.Length).Append(':').Append(atom.Name);
                    break;
                case Compound compound:
                    key.Append('C').Append(compound.ArgumentSpan.Length).Append('/').Append(compound.Name.Length).Append(':').Append(compound.Name);
                    for (var i = compound.ArgumentSpan.Length - 1; i >= 0; i--)
                    {
                        pending.Push(compound.ArgumentSpan[i]);
                    }
                    break;
            }
        }
        return key.ToString();
    }
}
