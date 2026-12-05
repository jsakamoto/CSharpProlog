namespace CSProlog;

/// <summary>
/// A clause in the database, kept as its head and body.
/// </summary>
internal sealed class Clause
{
    private readonly bool hasVariables;

    public Clause(Term head, Term body)
    {
        this.Head = head;
        this.Body = body;
        this.hasVariables = TermWalker.ContainsVariable(head) || TermWalker.ContainsVariable(body);
    }

    public Term Head { get; }

    public Term Body { get; }

    // Each call of a clause needs its own fresh variables. Parts without variables are shared, not copied.
    public (Term Head, Term Body) Rename()
    {
        if (!this.hasVariables)
        {
            return (this.Head, this.Body);
        }
        var fresh = new Dictionary<Var, Var>(ReferenceEqualityComparer.Instance);
        Term MapVar(Var variable)
        {
            if (!fresh.TryGetValue(variable, out var renamed))
            {
                renamed = Var.CreateFresh(variable);
                fresh.Add(variable, renamed);
            }
            return renamed;
        }
        return (TermWalker.Map(this.Head, static term => term, MapVar), TermWalker.Map(this.Body, static term => term, MapVar));
    }
}
