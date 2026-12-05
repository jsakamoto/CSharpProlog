namespace CSProlog;

/// <summary>
/// A port of the procedure box model, which a call of a predicate passes through.
/// </summary>
public enum TracePort
{
    /// <summary>
    /// The predicate is called.
    /// </summary>
    Call,

    /// <summary>
    /// The predicate succeeded.
    /// </summary>
    Exit,

    /// <summary>
    /// Backtracking came back into the predicate to look for another solution.
    /// </summary>
    Redo,

    /// <summary>
    /// The predicate has no more solutions.
    /// </summary>
    Fail,
}

/// <summary>
/// What the engine does after the tracer received a port.
/// </summary>
public enum TraceAction
{
    /// <summary>
    /// Goes on, and keeps reporting the ports.
    /// </summary>
    Continue,

    /// <summary>
    /// Goes on without reporting the ports inside this call, until it exits or fails.
    /// </summary>
    Skip,

    /// <summary>
    /// Turns off the trace mode, and goes on until a spy point.
    /// </summary>
    Leap,

    /// <summary>
    /// Stops the query. The query throws <see cref="OperationCanceledException"/>.
    /// </summary>
    Abort,
}

/// <summary>
/// One port that a call passed through, reported to <see cref="PrologEngine.Tracer"/>.
/// </summary>
/// <param name="Port">The port.</param>
/// <param name="Goal">The goal of the call, with the bindings at this moment.</param>
/// <param name="Depth">The depth of the call. A goal of the query has the depth 1.</param>
public sealed record TraceEvent(TracePort Port, Term Goal, int Depth);
