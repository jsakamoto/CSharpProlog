using System.Collections.Immutable;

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
public sealed record ConsultResult(IReadOnlyList<string> Messages, PrologException? Error)
{
    /// <summary>
    /// Gets the number of clauses that were added.
    /// </summary>
    public int AddedCount { get; init; }

    /// <summary>
    /// Gets the number of clauses that were removed.
    /// </summary>
    public int RemovedCount { get; init; }

    /// <summary>
    /// Gets whether a cancellation token stopped consulting.
    /// </summary>
    public bool IsCanceled { get; init; }
}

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
        var before = this.GetClauses();
        PrologException? error = null;
        try
        {
            this.Engine.Consult(text);
        }
        catch (PrologException exception)
        {
            error = exception;
        }
        var messages = this.Describe(before, this.GetClauses(), out var added, out var removed);
        return new(messages, error) { AddedCount = added, RemovedCount = removed };
    }

    /// <summary>
    /// Consults the text as <see cref="Consult(string)"/> does, but runs the directives without blocking the caller.
    /// When the token stops a directive, the result tells so by <see cref="ConsultResult.IsCanceled"/>, with the messages about the clauses added before it.
    /// </summary>
    /// <param name="text">The Prolog text to consult.</param>
    /// <param name="cancellationToken">A token to stop a directive.</param>
    public async Task<ConsultResult> ConsultAsync(string text, CancellationToken cancellationToken = default)
    {
        var before = this.GetClauses();
        PrologException? error = null;
        var canceled = false;
        try
        {
            await this.Engine.ConsultAsync(text, cancellationToken);
        }
        catch (PrologException exception)
        {
            error = exception;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            canceled = true;
        }
        var messages = this.Describe(before, this.GetClauses(), out var added, out var removed);
        return new(messages, error) { AddedCount = added, RemovedCount = removed, IsCanceled = canceled };
    }

    /// <summary>
    /// Tells whether the input ends with the end of a clause or a query, a period that is not inside a quoted atom or a comment.
    /// Enter runs the input only then, and otherwise starts a new line.
    /// </summary>
    /// <param name="input">The input typed so far.</param>
    public static bool IsComplete(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        try
        {
            var tokenizer = new Tokenizer(input);
            var last = TokenKind.EndOfText;
            for (var token = tokenizer.Next(); token.Kind != TokenKind.EndOfText; token = tokenizer.Next())
            {
                last = token.Kind;
            }
            return last == TokenKind.End;
        }
        catch (PrologSyntaxException exception) when (exception.ErrorTerm is Compound { Arguments: [Compound { Arguments: [Atom { Name: "unterminated_quoted" or "unterminated_block_comment" }] }, _] })
        {
            return false;
        }
        catch (PrologSyntaxException)
        {
            // Other errors cannot be fixed by typing more, so input that ends with a period runs and shows the error.
            return input.TrimEnd().EndsWith('.');
        }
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

    private Dictionary<PredicateIndicator, ImmutableList<Clause>> GetClauses()
        => this.Engine.GetPredicates()
            .Where(pair => pair.Value is UserPredicate)
            .ToDictionary(pair => pair.Key, pair => ((UserPredicate)pair.Value).Clauses);

    // Compares the clause objects, not their numbers, so that retracting one clause and adding another is told too.
    private List<string> Describe(Dictionary<PredicateIndicator, ImmutableList<Clause>> before, Dictionary<PredicateIndicator, ImmutableList<Clause>> after, out int added, out int removed)
    {
        var messages = new List<string>();
        added = 0;
        removed = 0;
        foreach (var (indicator, clauses) in after)
        {
            var old = before.GetValueOrDefault(indicator, []);
            if (ReferenceEquals(old, clauses))
            {
                continue;
            }
            var kept = old.Intersect(clauses, ReferenceEqualityComparer.Instance).Count();
            added += clauses.Count - kept;
            removed += old.Count - kept;
            if (old.Count > kept)
            {
                messages.Add(this.Describe(indicator, kept - old.Count));
            }
            if (clauses.Count > kept)
            {
                messages.Add(this.Describe(indicator, clauses.Count - kept));
            }
        }
        foreach (var (indicator, clauses) in before)
        {
            if (!after.ContainsKey(indicator) && clauses.Count > 0)
            {
                removed += clauses.Count;
                messages.Add(this.Describe(indicator, -clauses.Count));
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
