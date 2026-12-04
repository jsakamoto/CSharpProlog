namespace CSProlog;

/// <summary>
/// The name and arity that identify a predicate, such as <c>foo/2</c>.
/// </summary>
internal readonly record struct PredicateIndicator(string Name, int Arity)
{
    public static PredicateIndicator Of(Term callable) => callable switch
    {
        Atom atom => new(atom.Name, 0),
        Compound compound => new(compound.Name, compound.ArgumentSpan.Length),
        _ => throw new ArgumentException("The term must be an atom or a compound term.", nameof(callable)),
    };

    public Term ToTerm() => new Compound("/", new Atom(this.Name), new Integer(this.Arity));
}
