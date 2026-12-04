namespace CSProlog;

/// <summary>
/// What the engine knows about one predicate.
/// </summary>
internal closed class PredicateEntry;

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
    // Clauses are only appended for now, so a call sees a fixed set by keeping the count at call time.
    public List<Clause> Clauses { get; } = [];
}
