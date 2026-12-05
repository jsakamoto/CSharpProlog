using System.Diagnostics.CodeAnalysis;

namespace CSProlog;

/// <summary>
/// The way into the engine for a predicate written in C#.
/// </summary>
internal sealed class PredicateContext(PrologEngine engine, Bindings bindings, CancellationToken cancellationToken)
{
    public CancellationToken CancellationToken { get; } = cancellationToken;

    public Term Resolve(Term term) => bindings.Resolve(term);

    public Term ResolveDeep(Term term) => bindings.ResolveDeep(term);

    public Term CopyResolved(Term term) => bindings.CopyResolved(term);

    public bool IsUnifiable(Term left, Term right) => bindings.IsUnifiable(left, right);

    public int Compare(Term left, Term right) => TermOrder.Compare(bindings, left, right);

    public PrologEngine Engine => engine;

    public bool Unify(Term left, Term right) => bindings.Unify(left, right);

    public bool UnifyWithOccursCheck(Term left, Term right) => bindings.Unify(left, right, occursCheck: true);

    public T GetState<T>() where T : class => engine.GetState<T>();

    public bool TryGetState<T>([NotNullWhen(true)] out T? state) where T : class => engine.TryGetState(out state);
}
