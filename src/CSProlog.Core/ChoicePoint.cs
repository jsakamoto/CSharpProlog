namespace CSProlog;

/// <summary>
/// A point that backtracking can go back to.
/// </summary>
internal closed class ChoicePoint(int mark, Goal? continuation)
{
    public int Mark { get; } = mark;

    public Goal? Continuation { get; } = continuation;
}

/// <summary>
/// The remaining clauses of a call to a user predicate.
/// </summary>
internal sealed class ClauseChoicePoint(int mark, Goal? continuation, Term goal, List<Clause> clauses, int count, int cutBarrier)
    : ChoicePoint(mark, continuation)
{
    public Term Goal { get; } = goal;

    public List<Clause> Clauses { get; } = clauses;

    public int Count { get; } = count;

    public int CutBarrier { get; } = cutBarrier;

    public int NextIndex { get; set; }
}

/// <summary>
/// The running iterator of a nondeterministic builtin predicate.
/// </summary>
internal sealed class IteratorChoicePoint(int mark, Goal? continuation, IEnumerator<bool> iterator)
    : ChoicePoint(mark, continuation)
{
    public IEnumerator<bool> Iterator { get; } = iterator;
}

/// <summary>
/// A goal to run, linked to the goals that follow it.
/// </summary>
internal sealed class Goal(Term term, int cutBarrier, Goal? next)
{
    public Term Term { get; } = term;

    // A cut in this goal removes the choice points above this height.
    public int CutBarrier { get; } = cutBarrier;

    public Goal? Next { get; } = next;
}
