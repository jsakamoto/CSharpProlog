namespace CSProlog;

/// <summary>
/// The variable bindings of one running query, with a trail to undo them on backtracking.
/// </summary>
internal sealed class Bindings(PrologEngine engine)
{
    private readonly Dictionary<Var, Term> values = [with(ReferenceEqualityComparer.Instance)];
    // A binding, or an entry of the variable order. Both are undone on backtracking.
    private readonly List<(Var Variable, bool IsOrder)> trail = [];
    private readonly Stack<(Term Left, Term Right)> pending = [];
    private readonly Stack<Term> occursPending = [];
    private readonly Dictionary<Var, long> variableOrder = [with(ReferenceEqualityComparer.Instance)];

    public int Mark => this.trail.Count;

    public Term Resolve(Term term)
    {
        while (term is Var variable && this.values.TryGetValue(variable, out var value))
        {
            term = value;
        }
        return term;
    }

    public Term ResolveDeep(Term term) => TermWalker.Map(term, this.Resolve, static variable => variable);

    // Like ResolveDeep, but unbound variables become fresh ones, as ISO requires for the ball of throw/1.
    public Term CopyResolved(Term term)
    {
        var fresh = new Dictionary<Var, Var>(ReferenceEqualityComparer.Instance);
        return TermWalker.Map(term, this.Resolve, variable =>
        {
            if (!fresh.TryGetValue(variable, out var renamed))
            {
                renamed = Var.CreateFresh(variable);
                fresh.Add(variable, renamed);
            }
            return renamed;
        });
    }

    // Variables are ordered by when this query first compared them. ISO only asks for a fixed order.
    // Backtracking forgets the order of variables first compared after the choice point, so a failure-driven loop does not grow it.
    public long GetVariableOrder(Var variable)
    {
        if (!this.variableOrder.TryGetValue(variable, out var order))
        {
            order = this.variableOrder.Count;
            this.variableOrder.Add(variable, order);
            this.trail.Add((variable, true));
        }
        return order;
    }

    // Tells whether the terms unify, and leaves no bindings behind.
    public bool IsUnifiable(Term left, Term right)
    {
        var mark = this.Mark;
        var unifiable = this.Unify(left, right);
        this.UndoTo(mark);
        return unifiable;
    }

    public void UndoTo(int mark)
    {
        for (var i = this.trail.Count - 1; i >= mark; i--)
        {
            var (variable, isOrder) = this.trail[i];
            if (isOrder)
            {
                this.variableOrder.Remove(variable);
            }
            else
            {
                this.values.Remove(variable);
            }
        }
        this.trail.RemoveRange(mark, this.trail.Count - mark);
    }

    // Leaves no bindings behind when it fails. With the occurs check, a variable is never bound to a term that contains it.
    // Without "occursCheck", the engine setting decides, read on every call so that a change takes effect right away.
    public bool Unify(Term left, Term right, bool? occursCheck = null)
    {
        var check = occursCheck ?? engine.OccursCheck;
        var mark = this.Mark;
        this.pending.Clear();
        this.pending.Push((left, right));
        while (this.pending.TryPop(out var pair))
        {
            var a = this.Resolve(pair.Left);
            var b = this.Resolve(pair.Right);
            if (ReferenceEquals(a, b))
            {
                continue;
            }
            if (a is Var variableA && (!check || !this.Occurs(variableA, b)))
            {
                this.Bind(variableA, b);
                continue;
            }
            if (b is Var variableB && (!check || !this.Occurs(variableB, a)))
            {
                this.Bind(variableB, a);
                continue;
            }
            var matched = (a, b) switch
            {
                (Atom atomA, Atom atomB) => atomA.Name == atomB.Name,
                (Integer integerA, Integer integerB) => integerA.Value == integerB.Value,
                (Float floatA, Float floatB) => floatA.Equals(floatB),
                (Compound compoundA, Compound compoundB) => this.PushArguments(compoundA, compoundB),
                _ => false,
            };
            if (!matched)
            {
                this.pending.Clear();
                this.UndoTo(mark);
                return false;
            }
        }
        return true;
    }

    // Called for each binding when the occurs check is on, so it reuses one stack.
    private bool Occurs(Var variable, Term term)
    {
        var pending = this.occursPending;
        pending.Clear();
        pending.Push(term);
        while (pending.TryPop(out var current))
        {
            switch (this.Resolve(current))
            {
                case Var other when ReferenceEquals(other, variable):
                    return true;
                case Compound compound:
                    foreach (var argument in compound.ArgumentSpan)
                    {
                        pending.Push(argument);
                    }
                    break;
            }
        }
        return false;
    }

    private void Bind(Var variable, Term value)
    {
        this.values[variable] = value;
        this.trail.Add((variable, false));
    }

    private bool PushArguments(Compound a, Compound b)
    {
        var argumentsA = a.ArgumentSpan;
        var argumentsB = b.ArgumentSpan;
        if (a.Name != b.Name || argumentsA.Length != argumentsB.Length)
        {
            return false;
        }
        for (var i = argumentsA.Length - 1; i >= 0; i--)
        {
            this.pending.Push((argumentsA[i], argumentsB[i]));
        }
        return true;
    }
}
