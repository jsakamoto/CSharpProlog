namespace CSProlog;

/// <summary>
/// Runs one query. It keeps goals and choice points in its own data, not on the C# call stack,
/// so it can stop after each step and go on later.
/// </summary>
internal sealed class Machine : IDisposable
{
    private static readonly IReadOnlyList<Term> noArguments = [];

    private readonly PrologEngine engine;
    private readonly Bindings bindings = new();
    private readonly List<ChoicePoint> choicePoints = [];
    private readonly PredicateContext context;
    private readonly CancellationToken cancellationToken;
    private Goal? goals;
    private bool started;

    public Machine(PrologEngine engine, Term query, CancellationToken cancellationToken)
    {
        this.engine = engine;
        this.cancellationToken = cancellationToken;
        this.context = new PredicateContext(engine, this.bindings, cancellationToken);
        this.goals = new Goal(query, 0, null);
    }

    public Term ResolveDeep(Term term) => this.bindings.ResolveDeep(term);

    public bool NextSolution()
    {
        if (this.started && !this.Backtrack())
        {
            return false;
        }
        this.started = true;
        return this.Run();
    }

    public void Dispose() => this.CutTo(0);

    private bool Run()
    {
        while (true)
        {
            this.cancellationToken.ThrowIfCancellationRequested();
            if (this.goals is null)
            {
                return true;
            }
            var goal = this.goals;
            this.goals = goal.Next;
            if (!this.Step(goal) && !this.Backtrack())
            {
                return false;
            }
        }
    }

    private bool Step(Goal goal)
    {
        var term = this.bindings.Resolve(goal.Term);

        // A goal given as a variable acts like call/1, so a cut inside it stays inside it.
        var cutBarrier = goal.Term is Var ? this.choicePoints.Count : goal.CutBarrier;
        switch (term)
        {
            case Var:
                throw PrologErrors.InstantiationError();
            case Atom { Name: "!" }:
                this.CutTo(cutBarrier);
                return true;
            case Compound { Name: ",", ArgumentSpan.Length: 2 } conjunction:
                this.goals = new Goal(conjunction.ArgumentSpan[0], cutBarrier, new Goal(conjunction.ArgumentSpan[1], cutBarrier, this.goals));
                return true;
            case Atom or Compound:
                return this.Call(term);
            default:
                throw PrologErrors.TypeError("callable", term);
        }
    }

    private bool Call(Term goal)
    {
        var indicator = PredicateIndicator.Of(goal);
        if (!this.engine.TryGetPredicate(indicator, out var entry))
        {
            throw PrologErrors.ExistenceError(indicator);
        }
        var arguments = goal is Compound compound ? compound.Arguments : noArguments;
        return entry switch
        {
            DeterministicBuiltin builtin => builtin.Predicate(this.context, arguments),
            NondeterministicBuiltin builtin => this.CallIterator(builtin, arguments),
            UserPredicate predicate => this.CallClauses(predicate, goal),
            ControlConstruct => throw new InvalidOperationException($"The control construct {indicator.Name}/{indicator.Arity} must be handled by the machine."),
        };
    }

    private bool CallIterator(NondeterministicBuiltin builtin, IReadOnlyList<Term> arguments)
    {
        var choicePoint = new IteratorChoicePoint(this.bindings.Mark, this.goals, builtin.Predicate(this.context, arguments).GetEnumerator());
        this.choicePoints.Add(choicePoint);
        return this.ResumeIterator(choicePoint);
    }

    private bool CallClauses(UserPredicate predicate, Term goal)
    {
        var choicePoint = new ClauseChoicePoint(this.bindings.Mark, this.goals, goal, predicate.Clauses, predicate.Clauses.Count, this.choicePoints.Count);
        this.choicePoints.Add(choicePoint);
        return this.ResumeClauses(choicePoint);
    }

    // The choice point must be on top. It is removed when no alternative remains.
    private bool ResumeClauses(ClauseChoicePoint choicePoint)
    {
        while (choicePoint.NextIndex < choicePoint.Count)
        {
            var clause = choicePoint.Clauses[choicePoint.NextIndex++];
            if (choicePoint.NextIndex == choicePoint.Count)
            {
                this.choicePoints.RemoveAt(this.choicePoints.Count - 1);
            }
            var (head, body) = clause.Rename();
            if (this.bindings.Unify(choicePoint.Goal, head))
            {
                this.goals = body is Atom { Name: "true" }
                    ? choicePoint.Continuation
                    : new Goal(body, choicePoint.CutBarrier, choicePoint.Continuation);
                return true;
            }
        }
        return false;
    }

    // The choice point must be on top. It is removed and disposed when the iterator ends.
    private bool ResumeIterator(IteratorChoicePoint choicePoint)
    {
        while (choicePoint.Iterator.MoveNext())
        {
            if (choicePoint.Iterator.Current)
            {
                this.goals = choicePoint.Continuation;
                return true;
            }
            this.bindings.UndoTo(choicePoint.Mark);
        }
        this.choicePoints.RemoveAt(this.choicePoints.Count - 1);
        choicePoint.Iterator.Dispose();
        return false;
    }

    private bool Backtrack()
    {
        while (this.choicePoints.Count > 0)
        {
            var choicePoint = this.choicePoints[^1];
            this.bindings.UndoTo(choicePoint.Mark);
            var resumed = choicePoint switch
            {
                ClauseChoicePoint clauses => this.ResumeClauses(clauses),
                IteratorChoicePoint iterator => this.ResumeIterator(iterator),
            };
            if (resumed)
            {
                return true;
            }
        }
        return false;
    }

    private void CutTo(int height)
    {
        for (var i = this.choicePoints.Count - 1; i >= height; i--)
        {
            if (this.choicePoints[i] is IteratorChoicePoint iterator)
            {
                iterator.Iterator.Dispose();
            }
        }
        this.choicePoints.RemoveRange(height, this.choicePoints.Count - height);
    }
}
