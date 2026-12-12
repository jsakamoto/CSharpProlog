namespace CSProlog;

/// <summary>
/// What a line of the transcript of a script is.
/// </summary>
public enum ScriptEntryKind
{
    /// <summary>The echo of a query, or of an input to consult that does more than add clauses.</summary>
    Input,

    /// <summary>Text written by the program, such as by <c>write/1</c>.</summary>
    Output,

    /// <summary>A message about added or removed clauses.</summary>
    Message,

    /// <summary>An answer of a query.</summary>
    Answer,

    /// <summary>A Prolog error.</summary>
    Error,

    /// <summary>A note from the runner.</summary>
    Info,
}

/// <summary>
/// Runs a text that has clauses and queries, as typing it into the CLI with <c>--input-mode consult</c> does.
/// The transcript is shorter than the one of the CLI. Clauses that are added in a row make only one line.
/// </summary>
public static class PrologScript
{
    /// <summary>
    /// Splits the text into inputs, each ending with the period of a clause or a query. Comments between inputs are dropped.
    /// Text that cannot be split, such as an unclosed quoted atom, becomes the last input.
    /// </summary>
    /// <param name="text">The text.</param>
    public static IReadOnlyList<string> Split(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var inputs = new List<string>();
        var tokenizer = new Tokenizer(text);
        var start = -1;
        var end = 0;
        try
        {
            for (var token = tokenizer.Next(); token.Kind != TokenKind.EndOfText; token = tokenizer.Next())
            {
                if (start < 0)
                {
                    start = tokenizer.TokenStart;
                }
                if (token.Kind == TokenKind.End)
                {
                    end = tokenizer.Position;
                    inputs.Add(text[start..end]);
                    start = -1;
                }
            }
            if (start >= 0)
            {
                inputs.Add(text[start..].TrimEnd());
            }
        }
        catch (PrologSyntaxException)
        {
            inputs.Add(text[(start < 0 ? end : start)..].Trim());
        }
        return inputs;
    }

    /// <summary>
    /// Runs the inputs of the text one by one. After each answer of a query, it waits for the choice of the user.
    /// Cancelling the token stops the whole text.
    /// </summary>
    /// <param name="session">The session, which must be in <see cref="InputMode.Consult"/>.</param>
    /// <param name="text">The text.</param>
    /// <param name="output">The writer that the engine of the session writes to.</param>
    /// <param name="report">Receives the lines of the transcript.</param>
    /// <param name="askForNextAnswer">Returns <see langword="true"/> to find the next answer, or <see langword="false"/> to end the query.</param>
    /// <param name="cancellationToken">A token to stop the run.</param>
    public static async Task RunAsync(
        PrologSession session,
        string text,
        StringWriter output,
        Action<ScriptEntryKind, string> report,
        Func<CancellationToken, Task<bool>> askForNextAnswer,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(askForNextAnswer);

        void FlushOutput()
        {
            if (output.GetStringBuilder().Length > 0)
            {
                report(ScriptEntryKind.Output, output.ToString());
                output.GetStringBuilder().Clear();
            }
        }

        // Clauses added since the last line of the transcript.
        var added = 0;

        void FlushAdded()
        {
            if (added > 0)
            {
                report(ScriptEntryKind.Message, $"Added {added} {(added == 1 ? "clause" : "clauses")}.");
                added = 0;
            }
        }

        try
        {
            foreach (var input in Split(text))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var classified = session.Classify(input);
                try
                {
                    if (!classified.IsQuery)
                    {
                        var result = await session.ConsultAsync(classified.Text, cancellationToken);
                        // A directive is always echoed, so that the reader can tell what its lines come from.
                        if (!input.StartsWith(":-", StringComparison.Ordinal)
                            && result is { Error: null, IsCanceled: false, AddedCount: > 0, RemovedCount: 0 }
                            && output.GetStringBuilder().Length == 0)
                        {
                            added += result.AddedCount;
                            continue;
                        }
                        FlushAdded();
                        report(ScriptEntryKind.Input, $"|: {input}");
                        FlushOutput();
                        foreach (var message in result.Messages)
                        {
                            report(ScriptEntryKind.Message, message);
                        }
                        if (result.Error is not null)
                        {
                            report(ScriptEntryKind.Error, session.FormatError(result.Error));
                        }
                        cancellationToken.ThrowIfCancellationRequested();
                        continue;
                    }
                    FlushAdded();
                    report(ScriptEntryKind.Input, input);
                    await using var answers = session.Engine.SolveAsync(classified.Text, cancellationToken).GetAsyncEnumerator(cancellationToken);
                    while (true)
                    {
                        var found = await answers.MoveNextAsync();
                        FlushOutput();
                        report(ScriptEntryKind.Answer, found ? answers.Current.ToString() : "false.");
                        if (!found || !await askForNextAnswer(cancellationToken))
                        {
                            break;
                        }
                    }
                }
                catch (PrologException exception)
                {
                    FlushOutput();
                    report(ScriptEntryKind.Error, session.FormatError(exception));
                }
            }
            FlushAdded();
        }
        catch (OperationCanceledException)
        {
            FlushAdded();
            FlushOutput();
            report(ScriptEntryKind.Info, "% Execution aborted");
        }
    }
}
