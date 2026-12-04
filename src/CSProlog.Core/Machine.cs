namespace CSProlog;

/// <summary>
/// Runs one query. It keeps goals and choice points in its own data, not on the C# call stack,
/// so it can stop after each step and go on later.
/// </summary>
internal sealed class Machine : IDisposable
{
    public const int MaxCallArity = 8;

    private static readonly IReadOnlyList<Term> noArguments = [];
    private static readonly Atom failAtom = new("fail");

    private readonly PrologEngine engine;
    private readonly Bindings bindings = new();
    private readonly List<ChoicePoint> choicePoints = [];
    private readonly PredicateContext context;
    private readonly CancellationToken cancellationToken;
    private Goal? goals;
    private bool started;

    // The goals that follow the work that may throw now. A catch is active while its exit marker is in them.
    private Goal? faultContinuation;

    public Machine(PrologEngine engine, Term query, CancellationToken cancellationToken)
    {
        this.engine = engine;
        this.cancellationToken = cancellationToken;
        this.context = new PredicateContext(engine, this.bindings, cancellationToken);
        this.goals = new CallGoal(query, 0, null);
    }

    public Term ResolveDeep(Term term) => this.bindings.ResolveDeep(term);

    public bool NextSolution()
    {
        if (this.started && !this.BacktrackCatching())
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
            bool succeeded;
            try
            {
                succeeded = this.Step(goal) || this.Backtrack();
            }
            catch (PrologException exception)
            {
                if (!this.TryCatch(exception))
                {
                    throw;
                }
                succeeded = true;
            }
            if (!succeeded)
            {
                return false;
            }
        }
    }

    private bool BacktrackCatching()
    {
        try
        {
            return this.Backtrack();
        }
        catch (PrologException exception)
        {
            // Not an exception filter, because TryCatch changes the machine and disposes iterators.
            if (!this.TryCatch(exception))
            {
                throw;
            }
            return true;
        }
    }

    private bool Step(Goal goal)
    {
        this.faultContinuation = goal.Next;
        return goal switch
        {
            CallGoal call => this.StepCall(call),
            CutGoal cut => this.StepCut(cut),
            CatchExitGoal exit => this.StepCatchExit(exit),
        };
    }

    private bool StepCut(CutGoal cut)
    {
        this.CutTo(cut.Height);
        return true;
    }

    private bool StepCatchExit(CatchExitGoal exit)
    {
        // When the goal of catch/3 left no choice points, the catch choice point is not needed any more.
        if (this.choicePoints.Count > 0 && ReferenceEquals(this.choicePoints[^1], exit.ChoicePoint))
        {
            this.choicePoints.RemoveAt(this.choicePoints.Count - 1);
        }
        return true;
    }

    private bool StepCall(CallGoal goal)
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
            case Compound { ArgumentSpan.Length: 2 } compound when compound.Name == ",":
                this.goals = new CallGoal(compound.ArgumentSpan[0], cutBarrier, new CallGoal(compound.ArgumentSpan[1], cutBarrier, this.goals));
                return true;
            case Compound { ArgumentSpan.Length: 2 } compound when compound.Name == ";":
                this.StepDisjunction(compound.ArgumentSpan[0], compound.ArgumentSpan[1], cutBarrier);
                return true;
            case Compound { ArgumentSpan.Length: 2 } compound when compound.Name == "->":
                this.StepIfThenElse(compound.ArgumentSpan[0], compound.ArgumentSpan[1], null, cutBarrier);
                return true;
            case Compound { ArgumentSpan.Length: 1 } compound when compound.Name == "\\+":
                this.StepNegation(compound.ArgumentSpan[0]);
                return true;
            case Compound { ArgumentSpan.Length: 3 } compound when compound.Name == "catch":
                this.StepCatch(compound.ArgumentSpan[0], compound.ArgumentSpan[1], compound.ArgumentSpan[2]);
                return true;
            case Compound { ArgumentSpan.Length: >= 1 and <= MaxCallArity } compound when compound.Name == "call":
                this.goals = new CallGoal(this.BuildCallGoal(compound), this.choicePoints.Count, this.goals);
                return true;
            case Atom or Compound:
                return this.Call(term);
            default:
                throw PrologErrors.TypeError("callable", term);
        }
    }

    private void StepDisjunction(Term left, Term right, int cutBarrier)
    {
        if (left is Compound { Name: "->", ArgumentSpan.Length: 2 } ifThen)
        {
            this.StepIfThenElse(ifThen.ArgumentSpan[0], ifThen.ArgumentSpan[1], right, cutBarrier);
            return;
        }
        this.choicePoints.Add(new AlternativeChoicePoint(this.bindings.Mark, new CallGoal(right, cutBarrier, this.goals)));
        this.goals = new CallGoal(left, cutBarrier, this.goals);
    }

    // The condition is opaque to cut. The then and else branches are transparent to cut.
    private void StepIfThenElse(Term condition, Term then, Term? @else, int cutBarrier)
    {
        var height = this.choicePoints.Count;
        if (@else is not null)
        {
            this.choicePoints.Add(new AlternativeChoicePoint(this.bindings.Mark, new CallGoal(@else, cutBarrier, this.goals)));
        }
        this.goals = new CallGoal(condition, this.choicePoints.Count, new CutGoal(height, new CallGoal(then, cutBarrier, this.goals)));
    }

    // Runs as (Goal -> fail ; true).
    private void StepNegation(Term goal)
    {
        var height = this.choicePoints.Count;
        this.choicePoints.Add(new AlternativeChoicePoint(this.bindings.Mark, this.goals));
        this.goals = new CallGoal(goal, this.choicePoints.Count, new CutGoal(height, new CallGoal(failAtom, height, null)));
    }

    private void StepCatch(Term goal, Term catcher, Term recovery)
    {
        var choicePoint = new CatchChoicePoint(this.bindings.Mark, this.goals, catcher, recovery);
        this.choicePoints.Add(choicePoint);
        this.goals = new CallGoal(goal, this.choicePoints.Count, new CatchExitGoal(choicePoint, this.goals));
    }

    private Term BuildCallGoal(Compound call)
    {
        var target = this.bindings.Resolve(call.ArgumentSpan[0]);
        var extra = call.ArgumentSpan[1..];
        switch (target)
        {
            case Var:
                throw PrologErrors.InstantiationError();
            case Atom atom:
                return extra.IsEmpty ? atom : new Compound(atom.Name, extra);
            case Compound compound:
                return extra.IsEmpty ? compound : new Compound(compound.Name, [.. compound.ArgumentSpan, .. extra]);
            default:
                throw PrologErrors.TypeError("callable", target);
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
                    : new CallGoal(body, choicePoint.CutBarrier, choicePoint.Continuation);
                return true;
            }
        }
        return false;
    }

    // The choice point must be on top. It is removed and disposed when the iterator ends.
    private bool ResumeIterator(IteratorChoicePoint choicePoint)
    {
        this.faultContinuation = choicePoint.Continuation;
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
                AlternativeChoicePoint alternative => this.ResumeAlternative(alternative),
                CatchChoicePoint => this.Pop(),
            };
            if (resumed)
            {
                return true;
            }
        }
        return false;
    }

    private bool ResumeAlternative(AlternativeChoicePoint choicePoint)
    {
        this.choicePoints.RemoveAt(this.choicePoints.Count - 1);
        this.goals = choicePoint.Continuation;
        return true;
    }

    private bool Pop()
    {
        this.choicePoints.RemoveAt(this.choicePoints.Count - 1);
        return false;
    }

    // Looks for an active catch/3 whose catcher unifies with the ball, from the innermost one outward.
    private bool TryCatch(PrologException exception)
    {
        var ball = this.bindings.CopyResolved(exception.ErrorTerm);
        for (var goal = this.faultContinuation; goal is not null; goal = goal.Next)
        {
            if (goal is not CatchExitGoal exit)
            {
                continue;
            }
            var index = this.choicePoints.LastIndexOf(exit.ChoicePoint);
            if (index < 0)
            {
                continue;
            }
            this.CutTo(index + 1);
            this.choicePoints.RemoveAt(index);
            this.bindings.UndoTo(exit.ChoicePoint.Mark);
            if (this.bindings.Unify(ball, exit.ChoicePoint.Catcher))
            {
                this.goals = new CallGoal(exit.ChoicePoint.Recovery, this.choicePoints.Count, exit.ChoicePoint.Continuation);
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
