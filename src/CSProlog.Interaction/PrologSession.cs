namespace CSProlog;

/// <summary>
/// How a session treats input that does not start with <c>?- </c>.
/// </summary>
public enum InputMode
{
    /// <summary>
    /// All input is a query, as in a usual Prolog top level.
    /// </summary>
    Query,

    /// <summary>
    /// Input is consulted, and only input that starts with <c>?- </c> is a query.
    /// </summary>
    Consult,
}

/// <summary>
/// What a piece of input is, and its text without the <c>?- </c> prefix.
/// </summary>
/// <param name="IsQuery">Whether the input is a query.</param>
/// <param name="Text">The text to consult or to run as a query.</param>
public readonly record struct SessionInput(bool IsQuery, string Text);

/// <summary>
/// The result of consulting text in a session.
/// </summary>
/// <param name="Messages">Messages about the clauses that were added or removed.</param>
/// <param name="Error">The Prolog error that stopped consulting, or <see langword="null"/>.</param>
public sealed record ConsultResult(IReadOnlyList<string> Messages, PrologException? Error);

/// <summary>
/// An interactive session with a Prolog engine, shared by the CLI and the playground.
/// </summary>
public sealed class PrologSession
{
    private const string QueryPrefix = "?-";

    /// <summary>
    /// Initializes a new session for the engine.
    /// </summary>
    /// <param name="engine">The engine to use.</param>
    public PrologSession(PrologEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        this.Engine = engine;
    }

    /// <summary>
    /// Gets the engine of this session.
    /// </summary>
    public PrologEngine Engine { get; }

    /// <summary>
    /// Gets or sets how input that does not start with <c>?- </c> is treated.
    /// </summary>
    public InputMode InputMode { get; set; } = InputMode.Query;

    /// <summary>
    /// Tells whether the input is a query or text to consult.
    /// </summary>
    /// <param name="input">The input.</param>
    public SessionInput Classify(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var trimmed = input.TrimStart();
        if (trimmed.StartsWith(QueryPrefix, StringComparison.Ordinal))
        {
            return new(true, trimmed[QueryPrefix.Length..]);
        }
        return new(this.InputMode == InputMode.Query, input);
    }

    /// <summary>
    /// Consults the text. The result has messages about the clauses that were added or removed, such as <c>Added 1 clause to human/1.</c>,
    /// and the Prolog error if one happened. Clauses read before an error stay added, so the messages tell about them too.
    /// </summary>
    /// <param name="text">The Prolog text to consult.</param>
    public ConsultResult Consult(string text)
    {
        var before = this.CountClauses();
        PrologException? error = null;
        try
        {
            this.Engine.Consult(text);
        }
        catch (PrologException exception)
        {
            error = exception;
        }
        return new(this.Describe(before, this.CountClauses()), error);
    }

    /// <summary>
    /// Formats a Prolog error for the user, such as <c>ERROR: syntax error: operator_expected (line 1, column 5)</c>.
    /// </summary>
    /// <param name="exception">The Prolog error.</param>
    public string FormatError(PrologException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is PrologSyntaxException syntax
            && syntax.ErrorTerm is Compound { Name: "error" } error
            && error.Arguments[0] is Compound { Name: "syntax_error" } formal)
        {
            return $"ERROR: syntax error: {formal.Arguments[0]} (line {syntax.Line}, column {syntax.Column})";
        }
        return $"ERROR: {this.Engine.FormatTerm(exception.ErrorTerm)}";
    }

    private Dictionary<PredicateIndicator, int> CountClauses()
        => this.Engine.GetPredicates()
            .Where(pair => pair.Value is UserPredicate)
            .ToDictionary(pair => pair.Key, pair => ((UserPredicate)pair.Value).Clauses.Count);

    private List<string> Describe(Dictionary<PredicateIndicator, int> before, Dictionary<PredicateIndicator, int> after)
    {
        var messages = new List<string>();
        foreach (var (indicator, count) in after)
        {
            var change = count - before.GetValueOrDefault(indicator);
            if (change != 0)
            {
                messages.Add(this.Describe(indicator, change));
            }
        }
        foreach (var (indicator, count) in before)
        {
            if (!after.ContainsKey(indicator) && count > 0)
            {
                messages.Add(this.Describe(indicator, -count));
            }
        }
        return messages;
    }

    private string Describe(PredicateIndicator indicator, int change)
    {
        var count = Math.Abs(change);
        var clauses = count == 1 ? "clause" : "clauses";
        var name = this.Engine.FormatTerm(indicator.ToTerm());
        return change > 0 ? $"Added {count} {clauses} to {name}." : $"Removed {count} {clauses} from {name}.";
    }
}
