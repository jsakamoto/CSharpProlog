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
/// One more way to go on, such as the right branch of a disjunction. Backtracking runs its continuation once.
/// </summary>
internal sealed class AlternativeChoicePoint(int mark, Goal? continuation) : ChoicePoint(mark, continuation);

/// <summary>
/// A running <c>catch/3</c>. Backtracking into it just fails.
/// </summary>
internal sealed class CatchChoicePoint(int mark, Goal? continuation, Term catcher, Term recovery)
    : ChoicePoint(mark, continuation)
{
    public Term Catcher { get; } = catcher;

    public Term Recovery { get; } = recovery;
}
