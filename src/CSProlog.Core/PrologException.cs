namespace CSProlog;

/// <summary>
/// The exception that carries a Prolog error term, such as <c>error(type_error(atom, 123), _)</c>.
/// </summary>
public class PrologException : Exception
{
    /// <summary>
    /// Initializes a new exception with the given Prolog error term.
    /// </summary>
    /// <param name="errorTerm">The Prolog error term.</param>
    public PrologException(Term errorTerm)
        : base(errorTerm?.ToString())
    {
        ArgumentNullException.ThrowIfNull(errorTerm);
        this.ErrorTerm = errorTerm;
    }

    /// <summary>
    /// Gets the Prolog error term.
    /// </summary>
    public Term ErrorTerm { get; }
}
