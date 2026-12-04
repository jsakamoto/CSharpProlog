namespace CSProlog;

/// <summary>
/// The base class of all Prolog terms.
/// </summary>
public closed class Term : IEquatable<Term>
{
    /// <summary>
    /// Builds a Prolog list that holds the given items, or the empty list atom <c>[]</c> when there are no items.
    /// </summary>
    /// <param name="items">The elements of the list.</param>
    public static Term CreateList(params Term[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Term list = new Atom(Atom.EmptyListName);
        for (var i = items.Length - 1; i >= 0; i--)
        {
            ArgumentNullException.ThrowIfNull(items[i], nameof(items));
            list = new Compound(Compound.ListCellName, items[i], list);
        }
        return list;
    }

    /// <summary>
    /// Determines whether this term has the same structure as the other term.
    /// </summary>
    /// <param name="other">The term to compare with.</param>
    public abstract bool Equals(Term? other);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Term other && this.Equals(other);

    /// <inheritdoc/>
    public abstract override int GetHashCode();

    /// <summary>
    /// Returns the term in the canonical Prolog syntax, without operators.
    /// </summary>
    public abstract override string ToString();
}
