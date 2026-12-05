namespace CSProlog;

/// <summary>
/// Compares terms in the ISO standard order: variables, then numbers, then atoms, then compound terms.
/// Integers and floats are compared by value.
/// </summary>
internal static class TermOrder
{
    public static int Compare(Bindings bindings, Term left, Term right)
    {
        // Loops on the last argument, so that long lists do not overflow the stack.
        while (true)
        {
            var a = bindings.Resolve(left);
            var b = bindings.Resolve(right);
            if (ReferenceEquals(a, b))
            {
                return 0;
            }
            var rank = Rank(a).CompareTo(Rank(b));
            if (rank != 0)
            {
                return rank;
            }
            switch (a, b)
            {
                case (Var variableA, Var variableB):
                    return bindings.GetVariableOrder(variableA).CompareTo(bindings.GetVariableOrder(variableB));
                case (Integer integerA, Integer integerB):
                    return integerA.Value.CompareTo(integerB.Value);
                case (Integer or Float, Integer or Float):
                    return CompareNumbers(a, b);
                case (Atom atomA, Atom atomB):
                    return string.CompareOrdinal(atomA.Name, atomB.Name);
                case (Compound compoundA, Compound compoundB):
                    var argumentsA = compoundA.ArgumentSpan;
                    var argumentsB = compoundB.ArgumentSpan;
                    var order = argumentsA.Length.CompareTo(argumentsB.Length);
                    if (order == 0)
                    {
                        order = string.CompareOrdinal(compoundA.Name, compoundB.Name);
                    }
                    for (var i = 0; order == 0 && i < argumentsA.Length - 1; i++)
                    {
                        order = Compare(bindings, argumentsA[i], argumentsB[i]);
                    }
                    if (order != 0)
                    {
                        return order;
                    }
                    left = argumentsA[^1];
                    right = argumentsB[^1];
                    break;
                default:
                    return 0;
            }
        }
    }

    // Numbers are ordered by value. A float comes before an integer of the same value, and -0.0 before 0.0.
    private static int CompareNumbers(Term a, Term b)
    {
        var order = Number.Compare(Number.Of(a), Number.Of(b));
        return order != 0 ? order : (a, b) switch
        {
            (Float floatA, Float floatB) => double.IsNegative(floatB.Value).CompareTo(double.IsNegative(floatA.Value)),
            (Float, Integer) => -1,
            (Integer, Float) => 1,
            _ => 0,
        };
    }

    private static int Rank(Term term) => term switch
    {
        Var => 0,
        Integer or Float => 1,
        Atom => 2,
        Compound => 3,
    };
}
