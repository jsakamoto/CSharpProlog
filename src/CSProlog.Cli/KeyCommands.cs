namespace CSProlog.Cli;

/// <summary>
/// The meaning of the keys that the CLI reads one at a time on a terminal, after an answer and at a traced port.
/// </summary>
internal static class KeyCommands
{
    /// <summary>
    /// Tells whether a key after an answer asks for the next answer (<see langword="true"/>), stops the query
    /// (<see langword="false"/>), or means nothing (<see langword="null"/>).
    /// </summary>
    /// <param name="key">The key that was pressed.</param>
    public static bool? ToNextAnswer(ConsoleKeyInfo key) => key.KeyChar switch
    {
        ';' or 'n' or ' ' => true,
        '\r' or '\n' or '.' or 'c' or 'a' => false,
        _ => null,
    };

    /// <summary>
    /// Gives the trace action that a key at a traced port chooses, or <see langword="null"/> when the key means nothing.
    /// </summary>
    /// <param name="key">The key that was pressed.</param>
    public static TraceAction? ToTraceAction(ConsoleKeyInfo key) => key.Key == ConsoleKey.Enter ? TraceAction.Continue : key.KeyChar switch
    {
        'c' or ' ' => TraceAction.Continue,
        's' => TraceAction.Skip,
        'l' => TraceAction.Leap,
        'a' => TraceAction.Abort,
        _ => null,
    };
}
