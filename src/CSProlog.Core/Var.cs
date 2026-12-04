namespace CSProlog;

/// <summary>
/// A Prolog variable. Two variables are the same only when they are the same instance.
/// </summary>
public sealed class Var : Term
{
    /// <summary>
    /// Initializes a new variable with the given name.
    /// </summary>
    /// <param name="name">The name of the variable, used only for display. It must start with an uppercase letter or an underscore.</param>
    public Var(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!IsValidName(name))
        {
            throw new ArgumentException($"'{name}' is not a valid variable name. It must start with an uppercase letter or an underscore, followed by letters, digits, or underscores.", nameof(name));
        }
        this.Name = name;
    }

    private Var(Var original) => this.Name = original.Name;

    /// <summary>
    /// Gets the name of the variable.
    /// </summary>
    public string Name { get; }

    internal static Var CreateFresh(Var original) => new(original);

    /// <inheritdoc/>
    public override bool Equals(Term? other) => ReferenceEquals(this, other);

    /// <inheritdoc/>
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

    /// <inheritdoc/>
    public override string ToString() => this.Name;

    // Only ASCII letters for now; the Prolog parser will define the final rule.
    private static bool IsValidName(string name)
    {
        if (name.Length == 0 || !(char.IsAsciiLetterUpper(name[0]) || name[0] == '_'))
        {
            return false;
        }
        foreach (var c in name.AsSpan(1))
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
            {
                return false;
            }
        }
        return true;
    }
}
