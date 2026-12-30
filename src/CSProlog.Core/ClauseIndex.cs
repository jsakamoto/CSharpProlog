using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace CSProlog;

/// <summary>
/// The clauses of a predicate by the first argument of their heads, so that a call tries only the clauses that can match.
/// It is changed with the clauses, never while a query only reads them.
/// </summary>
internal sealed class ClauseIndex
{
    // Each list also has the clauses of "variableClauses", all in the order of the database.
    private readonly Dictionary<Term, ImmutableList<Clause>> clausesByKey = [with(KeyComparer.Instance)];
    // The clauses whose first argument is a variable, which match any first argument.
    private ImmutableList<Clause> variableClauses = [];

    // The lists are immutable, so a running call keeps the one it got (the logical update view).
    public ImmutableList<Clause> Find(Term firstArgument)
        => this.clausesByKey.GetValueOrDefault(firstArgument) ?? this.variableClauses;

    public void Add(Clause clause, bool atEnd)
    {
        if (clause.FirstArgument is not { } key)
        {
            return;
        }
        if (key is Var)
        {
            this.variableClauses = Insert(this.variableClauses, clause, atEnd);
            foreach (var other in this.clausesByKey.Keys.ToArray())
            {
                this.clausesByKey[other] = Insert(this.clausesByKey[other], clause, atEnd);
            }
        }
        else
        {
            this.clausesByKey[key] = Insert(this.clausesByKey.GetValueOrDefault(key) ?? this.variableClauses, clause, atEnd);
        }
    }

    public void Remove(Clause clause)
    {
        if (clause.FirstArgument is not { } key)
        {
            return;
        }
        if (key is Var)
        {
            this.variableClauses = this.variableClauses.Remove(clause, ReferenceEqualityComparer.Instance);
            foreach (var other in this.clausesByKey.Keys.ToArray())
            {
                this.clausesByKey[other] = this.clausesByKey[other].Remove(clause, ReferenceEqualityComparer.Instance);
            }
        }
        else if (this.clausesByKey.TryGetValue(key, out var clauses))
        {
            clauses = clauses.Remove(clause, ReferenceEqualityComparer.Instance);
            // A key with no clause of its own is dropped, so that a loop of retract and assert does not grow the index.
            if (clauses.Count == this.variableClauses.Count)
            {
                this.clausesByKey.Remove(key);
            }
            else
            {
                this.clausesByKey[key] = clauses;
            }
        }
    }

    private static ImmutableList<Clause> Insert(ImmutableList<Clause> clauses, Clause clause, bool atEnd)
        => atEnd ? clauses.Add(clause) : clauses.Insert(0, clause);

    // Compound terms have the same key when the name and the number of arguments are the same. Other terms must be equal.
    private sealed class KeyComparer : IEqualityComparer<Term>
    {
        public static KeyComparer Instance { get; } = new();

        public bool Equals(Term? x, Term? y) => x is Compound a
            ? y is Compound b && a.ArgumentSpan.Length == b.ArgumentSpan.Length && a.Name == b.Name
            : x?.Equals(y) ?? y is null;

        public int GetHashCode([DisallowNull] Term term) => term is Compound compound
            ? HashCode.Combine(compound.Name, compound.ArgumentSpan.Length)
            : term.GetHashCode();
    }
}
