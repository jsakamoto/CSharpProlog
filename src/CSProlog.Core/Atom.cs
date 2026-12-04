namespace CSProlog;

/// <summary>
/// A Prolog atom, such as <c>socrates</c> or <c>'Hello World'</c>.
/// </summary>
public sealed class Atom : Term
{
    internal const string EmptyListName = "[]";

    /// <summary>
    /// Initializes a new atom with the given name.
    /// </summary>
    /// <param name="name">The name of the atom. Any string is accepted.</param>
    public Atom(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        this.Name = name;
    }

    /// <summary>
    /// Gets the name of the atom.
    /// </summary>
    public string Name { get; }

    /// <inheritdoc/>
    public override bool Equals(Term? other) => other is Atom atom && string.Equals(this.Name, atom.Name, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(typeof(Atom), this.Name);

    /// <inheritdoc/>
    public override string ToString() => TermFormatter.FormatAtomName(this.Name);
}
