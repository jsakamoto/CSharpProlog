using System.Runtime.CompilerServices;

namespace CSProlog;

/// <summary>
/// Reads and writes Prolog text for a <see cref="PrologEngine"/>.
/// </summary>
public static class PrologSyntax
{
    /// <summary>
    /// Reads the clauses and directives in the Prolog text, and adds the clauses to the database.
    /// </summary>
    /// <param name="engine">The engine.</param>
    /// <param name="text">The Prolog text.</param>
    public static void Consult(this PrologEngine engine, string text)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(text);
        var state = SyntaxState.Of(engine);
        var reader = new PrologReader(text, state.Operators);
        var initializations = new List<Term>();
        while (reader.ReadClause() is { } result)
        {
            switch (result.Term)
            {
                case Compound { Name: ":-" or "?-", ArgumentSpan.Length: 1 } directive:
                    if (directive.ArgumentSpan[0] is Compound { Name: "initialization", ArgumentSpan.Length: 1 } initialization)
                    {
                        initializations.Add(initialization.ArgumentSpan[0]);
                    }
                    else
                    {
                        RunDirective(engine, directive.ArgumentSpan[0]);
                    }
                    break;
                case Compound { Name: "-->", ArgumentSpan.Length: 2 } rule:
                    engine.AddClause(Dcg.TranslateRule(rule));
                    break;
                default:
                    engine.AddClause(result.Term);
                    break;
            }
        }
        foreach (var goal in initializations)
        {
            RunDirective(engine, goal);
        }
    }

    /// <summary>
    /// Runs a query written as Prolog text, such as <c>mortal(Who).</c>, and returns its solutions one by one.
    /// </summary>
    /// <param name="engine">The engine.</param>
    /// <param name="query">The query text. The final period can be left out.</param>
    /// <param name="cancellationToken">A token to stop the query.</param>
    public static IEnumerable<TextSolution> Solve(this PrologEngine engine, string query, CancellationToken cancellationToken = default)
    {
        var (state, read) = ReadQuery(engine, query);
        return engine.Solve(read.Term, cancellationToken).Select(solution => new TextSolution(state.Operators, read.Variables, solution));
    }

    /// <summary>
    /// Runs a query written as Prolog text, giving control back to the caller from time to time.
    /// </summary>
    /// <param name="engine">The engine.</param>
    /// <param name="query">The query text. The final period can be left out.</param>
    /// <param name="cancellationToken">A token to stop the query.</param>
    public static IAsyncEnumerable<TextSolution> SolveAsync(this PrologEngine engine, string query, CancellationToken cancellationToken = default)
    {
        var (state, read) = ReadQuery(engine, query);
        return SolveAsyncCore(engine, state, read, cancellationToken);
    }

    /// <summary>
    /// Writes the term as Prolog text, using the operators of the engine.
    /// </summary>
    /// <param name="engine">The engine.</param>
    /// <param name="term">The term to write.</param>
    /// <param name="quoted">Whether to quote atoms where needed, as <c>writeq/1</c> does.</param>
    public static string FormatTerm(this PrologEngine engine, Term term, bool quoted = true)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(term);
        return new TermWriter(SyntaxState.Of(engine).Operators, quoted ? WriteOptions.Writeq : WriteOptions.Write).Format(term);
    }

    /// <summary>
    /// Sets where <c>write/1</c>, <c>nl/0</c>, and other output predicates of this engine write to.
    /// </summary>
    /// <param name="engine">The engine.</param>
    /// <param name="output">The writer to write to.</param>
    public static void SetOutput(this PrologEngine engine, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(output);
        SyntaxState.Of(engine).Output = output;
    }

    private static (SyntaxState State, ReadResult Read) ReadQuery(PrologEngine engine, string query)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(query);
        var state = SyntaxState.Of(engine);
        return (state, new PrologReader(query, state.Operators).ReadQuery());
    }

    private static async IAsyncEnumerable<TextSolution> SolveAsyncCore(PrologEngine engine, SyntaxState state, ReadResult read, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var solution in engine.SolveAsync(read.Term, cancellationToken))
        {
            yield return new TextSolution(state.Operators, read.Variables, solution);
        }
    }

    private static void RunDirective(PrologEngine engine, Term goal)
    {
        if (!engine.Solve(goal).Any())
        {
            throw new PrologException(new Compound("directive_failed", goal));
        }
    }
}
