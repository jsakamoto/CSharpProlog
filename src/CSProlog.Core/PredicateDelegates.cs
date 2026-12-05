namespace CSProlog;

/// <summary>
/// A predicate written in C# that succeeds at most once. It returns <see langword="true"/> on success.
/// </summary>
internal delegate bool DeterministicPredicate(PredicateContext context, IReadOnlyList<Term> arguments);

/// <summary>
/// A predicate written in C# that can succeed many times. Each <c>yield return</c> is one try, and <see langword="true"/> means a solution.
/// </summary>
internal delegate IEnumerable<bool> NondeterministicPredicate(PredicateContext context, IReadOnlyList<Term> arguments);

/// <summary>
/// A predicate written in C# that gives a goal to run in its place, like <c>call/1</c>. A cut in that goal stays inside it.
/// </summary>
internal delegate Term ExpandingPredicate(PredicateContext context, IReadOnlyList<Term> arguments);
