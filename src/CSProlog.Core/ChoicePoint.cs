using System.Collections.Immutable;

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
internal sealed class ClauseChoicePoint(int mark, Goal? continuation, Term goal, ImmutableList<Clause> clauses, int cutBarrier, int depth, TraceBox? box)
    : ChoicePoint(mark, continuation)
{
    public int Depth { get; } = depth;

    public TraceBox? Box { get; } = box;

    public Term Goal { get; } = goal;

    public ImmutableList<Clause> Clauses { get; } = clauses;

    public int CutBarrier { get; } = cutBarrier;

    public int NextIndex { get; set; }
}

/// <summary>
/// The running iterator of a nondeterministic builtin predicate.
/// </summary>
internal sealed class IteratorChoicePoint(int mark, Goal? continuation, IEnumerator<bool> iterator, TraceBox? box)
    : ChoicePoint(mark, continuation)
{
    public TraceBox? Box { get; } = box;

    public IEnumerator<bool> Iterator { get; } = iterator;
}

/// <summary>
/// One more way to go on, such as the right branch of a disjunction. Backtracking runs its continuation once.
/// </summary>
internal sealed class AlternativeChoicePoint(int mark, Goal? continuation) : ChoicePoint(mark, continuation);

/// <summary>
/// A running <c>catch/3</c>. Backtracking into it just fails.
/// </summary>
internal sealed class CatchChoicePoint(int mark, Goal? continuation, Term catcher, Term recovery, int depth)
    : ChoicePoint(mark, continuation)
{
    // The depth of the catch/3 call, which the recovery goal also has.
    public int Depth { get; } = depth;

    public Term Catcher { get; } = catcher;

    public Term Recovery { get; } = recovery;
}

/// <summary>
/// A running <c>findall/3</c>. When backtracking reaches it, all solutions are found, and the results are unified with the bag.
/// </summary>
internal sealed class FindallChoicePoint(int mark, Goal? continuation, Term template, Term bag)
    : ChoicePoint(mark, continuation)
{
    public Term Template { get; } = template;

    public Term Bag { get; } = bag;

    public List<Term> Results { get; } = [];
}

/// <summary>
/// Reports the Fail port of a traced call when backtracking reaches it, then lets backtracking go on.
/// </summary>
internal sealed class TraceFailChoicePoint(int mark, TraceBox box) : ChoicePoint(mark, null)
{
    public TraceBox Box { get; } = box;
}
