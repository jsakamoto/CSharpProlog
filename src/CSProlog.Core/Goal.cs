namespace CSProlog;

/// <summary>
/// One step of work for the machine, linked to the steps that follow it.
/// </summary>
internal closed class Goal(Goal? next)
{
    public Goal? Next { get; } = next;
}

/// <summary>
/// A term to call.
/// </summary>
internal sealed class CallGoal(Term term, int cutBarrier, Goal? next, int depth = 1) : Goal(next)
{
    public Term Term { get; } = term;

    // The depth of the call, which tracing reports. A goal of the query has the depth 1.
    public int Depth { get; } = depth;

    // A cut in this goal removes the choice points above this height.
    public int CutBarrier { get; } = cutBarrier;
}

/// <summary>
/// Removes the choice points above a height, such as after the condition of if-then-else.
/// </summary>
internal sealed class CutGoal(int height, Goal? next) : Goal(next)
{
    public int Height { get; } = height;
}

/// <summary>
/// Marks the end of the goal of a <c>catch/3</c>. While this marker is in the goals that follow, the catch is active.
/// </summary>
internal sealed class CatchExitGoal(CatchChoicePoint choicePoint, Goal? next) : Goal(next)
{
    public CatchChoicePoint ChoicePoint { get; } = choicePoint;
}

/// <summary>
/// Adds a copy of the template of a running <c>findall/3</c> to its results, then fails to get the next solution.
/// </summary>
// Its next goals are never run. They are kept so that an exception inside findall/3 still finds the catch/3 around it.
internal sealed class FindallCollectGoal(FindallChoicePoint choicePoint, Goal? next) : Goal(next)
{
    public FindallChoicePoint ChoicePoint { get; } = choicePoint;
}

/// <summary>
/// Reports the Exit port of a traced call, which has just succeeded.
/// </summary>
internal sealed class TraceExitGoal(TraceBox box, Goal? next) : Goal(next)
{
    public TraceBox Box { get; } = box;
}

/// <summary>
/// One traced call of a predicate, a "box" of the procedure box model.
/// </summary>
internal sealed class TraceBox(Term goal, PredicateIndicator indicator, int depth)
{
    public Term Goal { get; } = goal;

    public PredicateIndicator Indicator { get; } = indicator;

    public int Depth { get; } = depth;
}
