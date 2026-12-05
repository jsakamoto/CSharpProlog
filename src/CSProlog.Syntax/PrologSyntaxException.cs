namespace CSProlog;

/// <summary>
/// The exception for a syntax error in Prolog text. It holds where the error starts.
/// </summary>
public class PrologSyntaxException : PrologException
{
    /// <summary>
    /// Initializes a new exception for a syntax error.
    /// </summary>
    /// <param name="description">A short description of the error, such as <c>operator_expected</c>.</param>
    /// <param name="line">The line where the error starts, counted from 1.</param>
    /// <param name="column">The column where the error starts, counted from 1 in UTF-16 code units.</param>
    public PrologSyntaxException(string description, int line, int column)
        : base(new Compound("error", new Compound("syntax_error", new Atom(description)), new Var("_")))
    {
        this.Line = line;
        this.Column = column;
    }

    /// <summary>
    /// Gets the line where the error starts, counted from 1.
    /// </summary>
    public int Line { get; }

    /// <summary>
    /// Gets the column where the error starts, counted from 1 in UTF-16 code units. A tab counts as one.
    /// </summary>
    public int Column { get; }
}
