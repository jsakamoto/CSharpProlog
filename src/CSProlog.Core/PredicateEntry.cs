using System.Collections.Immutable;

namespace CSProlog;

/// <summary>
/// What the engine knows about one predicate.
/// </summary>
internal closed class PredicateEntry
{
    // A library predicate, such as append/3, is replaced when user code adds its own clauses for it.
    public bool IsLibrary { get; init; }
}

/// <summary>
/// A control construct, such as <c>,/2</c> or <c>!/0</c>, that the machine runs by itself.
/// </summary>
internal sealed class ControlConstruct : PredicateEntry;

/// <summary>
/// A predicate written in C# that succeeds at most once.
/// </summary>
internal sealed class DeterministicBuiltin(DeterministicPredicate predicate) : PredicateEntry
{
    public DeterministicPredicate Predicate { get; } = predicate;
}

/// <summary>
/// A predicate written in C# that can succeed many times.
/// </summary>
internal sealed class NondeterministicBuiltin(NondeterministicPredicate predicate) : PredicateEntry
{
    public NondeterministicPredicate Predicate { get; } = predicate;
}

/// <summary>
/// A predicate defined by clauses.
/// </summary>
internal sealed class UserPredicate : PredicateEntry
{
    private readonly ClauseIndex index = new();

    // Immutable, so a running call keeps the set of clauses it started with (the logical update view).
    public ImmutableList<Clause> Clauses { get; private set; } = [];

    // The clauses that can match a call whose first argument is not a variable.
    public ImmutableList<Clause> FindClauses(Term firstArgument) => this.index.Find(firstArgument);

    public void Add(Clause clause, bool atEnd)
    {
        this.Clauses = atEnd ? this.Clauses.Add(clause) : this.Clauses.Insert(0, clause);
        this.index.Add(clause, atEnd);
    }

    public void Remove(Clause clause)
    {
        this.Clauses = this.Clauses.Remove(clause, ReferenceEqualityComparer.Instance);
        this.index.Remove(clause);
    }
}

/// <summary>
/// A predicate written in C# that gives a goal to run in its place.
/// </summary>
internal sealed class ExpandingBuiltin(ExpandingPredicate predicate) : PredicateEntry
{
    public ExpandingPredicate Predicate { get; } = predicate;
}
