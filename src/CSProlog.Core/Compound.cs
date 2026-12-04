namespace CSProlog;

/// <summary>
/// A Prolog compound term, such as <c>mortal(X)</c>.
/// </summary>
public sealed class Compound : Term
{
    internal const string ListCellName = ".";

    private readonly Term[] arguments;

    /// <summary>
    /// Initializes a new compound term with the given name and arguments.
    /// </summary>
    /// <param name="name">The name of the compound term. Any string is accepted.</param>
    /// <param name="arguments">The arguments. At least one argument is required.</param>
    public Compound(string name, params ReadOnlySpan<Term> arguments)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (arguments.IsEmpty)
        {
            throw new ArgumentException("A compound term needs at least one argument.", nameof(arguments));
        }
        foreach (var argument in arguments)
        {
            ArgumentNullException.ThrowIfNull(argument, nameof(arguments));
        }
        this.Name = name;
        this.arguments = arguments.ToArray();
        this.Arguments = Array.AsReadOnly(this.arguments);
    }

    private Compound(string name, Term[] ownedArguments, bool _)
    {
        this.Name = name;
        this.arguments = ownedArguments;
        this.Arguments = Array.AsReadOnly(ownedArguments);
    }

    /// <summary>
    /// Gets the name of the compound term.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the arguments of the compound term.
    /// </summary>
    public IReadOnlyList<Term> Arguments { get; }

    // Takes the array as it is, without copying. The caller must not change it later.
    internal static Compound CreateOwned(string name, Term[] arguments) => new(name, arguments, true);

    internal ReadOnlySpan<Term> ArgumentSpan => this.arguments;

    internal bool IsListCell => this.arguments.Length == 2 && this.Name == ListCellName;

    /// <inheritdoc/>
    public override bool Equals(Term? other)
    {
        // Loops on the last argument, so that long lists do not overflow the stack.
        Term current = this;
        var target = other;
        while (true)
        {
            if (ReferenceEquals(current, target))
            {
                return true;
            }
            if (current is not Compound compound1 || target is not Compound compound2)
            {
                return current is not Compound && target is not Compound && current.Equals(target);
            }
            if (compound1.Name != compound2.Name || compound1.arguments.Length != compound2.arguments.Length)
            {
                return false;
            }
            var last = compound1.arguments.Length - 1;
            for (var i = 0; i < last; i++)
            {
                if (!compound1.arguments[i].Equals(compound2.arguments[i]))
                {
                    return false;
                }
            }
            current = compound1.arguments[last];
            target = compound2.arguments[last];
        }
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        Term current = this;
        while (current is Compound compound)
        {
            hash.Add(compound.Name);
            hash.Add(compound.arguments.Length);
            var last = compound.arguments.Length - 1;
            for (var i = 0; i < last; i++)
            {
                hash.Add(compound.arguments[i]);
            }
            current = compound.arguments[last];
        }
        hash.Add(current);
        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() => TermFormatter.Format(this);
}
