namespace CSProlog;

/// <summary>
/// Runs one query. It keeps goals and choice points in its own data, not on the C# call stack,
/// so it can stop after each step and go on later.
/// </summary>
internal sealed class Machine : IDisposable
{
    public const int MaxCallArity = 8;

    private const int StepsBetweenClockChecks = 256;

    private static readonly IReadOnlyList<Term> noArguments = [];
    private static readonly Atom failAtom = new("fail");
    private static readonly Atom trueAtom = new("true");

    private readonly PrologEngine engine;
    private readonly Bindings bindings;
    private readonly List<ChoicePoint> choicePoints = [];
    private readonly PredicateContext context;
    private readonly CancellationToken cancellationToken;
    private Goal? goals;
    private bool backtrackFirst;

    // The goals that follow the work that may throw now. A catch is active while its exit marker is in them.
    private Goal? faultContinuation;

    public Machine(PrologEngine engine, Term query, CancellationToken cancellationToken)
    {
        this.engine = engine;
        this.bindings = new Bindings(engine);
        this.cancellationToken = cancellationToken;
        this.context = new PredicateContext(engine, this.bindings, cancellationToken);
        this.goals = new CallGoal(query, 0, null);
    }

    public Term ResolveDeep(Term term) => this.bindings.ResolveDeep(term);

    public bool NextSolution() => this.Next(null) == MachineStatus.Solution;

    // Runs until a solution, the end, or the deadline (a Stopwatch timestamp). At the deadline it pauses, and the next call goes on.
    public MachineStatus Next(long? deadline)
    {
        if (this.backtrackFirst)
        {
            this.backtrackFirst = false;
            if (!this.BacktrackCatching())
            {
                return MachineStatus.NoMoreSolutions;
            }
        }
        var status = this.Run(deadline);
        this.backtrackFirst = status == MachineStatus.Solution;
        return status;
    }

    public void Dispose() => this.CutTo(0);

    private MachineStatus Run(long? deadline)
    {
        for (var steps = 1; ; steps++)
        {
            this.cancellationToken.ThrowIfCancellationRequested();
            if (this.goals is null)
            {
                return MachineStatus.Solution;
            }
            if (deadline is not null && (steps % StepsBetweenClockChecks) == 0 && System.Diagnostics.Stopwatch.GetTimestamp() >= deadline)
            {
                return MachineStatus.Paused;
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
                return MachineStatus.NoMoreSolutions;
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
            FindallCollectGoal collect => this.StepFindallCollect(collect),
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
            case Compound { ArgumentSpan.Length: 1 } compound when compound.Name == "once":
                this.StepIfThenElse(compound.ArgumentSpan[0], trueAtom, null, this.choicePoints.Count);
                return true;
            case Compound { ArgumentSpan.Length: 1 } compound when compound.Name == "ignore":
                this.StepIfThenElse(compound.ArgumentSpan[0], trueAtom, trueAtom, this.choicePoints.Count);
                return true;
            case Compound { ArgumentSpan.Length: 2 } compound when compound.Name == "forall":
                // Runs as \+ (Condition, \+ Action).
                this.StepNegation(new Compound(",", compound.ArgumentSpan[0], new Compound("\\+", compound.ArgumentSpan[1])));
                return true;
            case Compound { ArgumentSpan.Length: 3 } compound when compound.Name == "findall":
                this.StepFindall(compound.ArgumentSpan[0], compound.ArgumentSpan[1], compound.ArgumentSpan[2]);
                return true;
            case Compound { ArgumentSpan.Length: 3 } compound when compound.Name is "bagof" or "setof":
                this.StepBagof(compound.ArgumentSpan[0], compound.ArgumentSpan[1], compound.ArgumentSpan[2], compound.Name);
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
        this.goals = new CallGoal(goal, this.choicePoints.Count, new CutGoal(height, new CallGoal(failAtom, height, this.goals)));
    }

    private void StepFindall(Term template, Term goal, Term bag)
    {
        this.RequireListOrPartialList(bag);
        var choicePoint = new FindallChoicePoint(this.bindings.Mark, this.goals, template, bag);
        this.choicePoints.Add(choicePoint);
        this.goals = new CallGoal(goal, this.choicePoints.Count, new FindallCollectGoal(choicePoint, this.goals));
    }

    private bool StepFindallCollect(FindallCollectGoal collect)
    {
        collect.ChoicePoint.Results.Add(this.bindings.CopyResolved(collect.ChoicePoint.Template));
        return false;
    }

    // Runs as findall(Witness-Template, Goal, Pairs), then groups the pairs by the witness (the free variables of Goal).
    private void StepBagof(Term template, Term goal, Term bag, string kind)
    {
        this.RequireListOrPartialList(bag);
        var existential = new HashSet<Var>(ReferenceEqualityComparer.Instance);
        var inner = this.bindings.Resolve(goal);
        while (inner is Compound { Name: "^", ArgumentSpan.Length: 2 } quantified)
        {
            existential.UnionWith(TermWalker.CollectVariables(this.bindings.ResolveDeep(quantified.ArgumentSpan[0])));
            inner = this.bindings.Resolve(quantified.ArgumentSpan[1]);
        }
        existential.UnionWith(TermWalker.CollectVariables(this.bindings.ResolveDeep(template)));
        var free = TermWalker.CollectVariables(this.bindings.ResolveDeep(inner)).Where(variable => !existential.Contains(variable)).ToArray();
        Term witness = free.Length == 0 ? new Atom("$w") : new Compound("$w", free);
        var pairs = new Var("Pairs");
        var query = new Compound(",",
            new Compound("findall", new Compound("-", witness, template), inner, pairs),
            new Compound(AllSolutions.GroupsPredicateName, witness, pairs, bag, new Atom(kind)));
        this.goals = new CallGoal(query, this.choicePoints.Count, this.goals);
    }

    private void RequireListOrPartialList(Term list)
    {
        var shape = ListShape.Of(this.context, list);
        if (!shape.IsProper && !shape.IsPartial)
        {
            throw PrologErrors.TypeError("list", this.bindings.ResolveDeep(list));
        }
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
            ExpandingBuiltin builtin => this.CallExpanding(builtin, arguments),
            ControlConstruct => throw new InvalidOperationException($"The control construct {indicator.Name}/{indicator.Arity} must be handled by the machine."),
        };
    }

    private bool CallExpanding(ExpandingBuiltin builtin, IReadOnlyList<Term> arguments)
    {
        this.goals = new CallGoal(builtin.Predicate(this.context, arguments), this.choicePoints.Count, this.goals);
        return true;
    }

    private bool CallIterator(NondeterministicBuiltin builtin, IReadOnlyList<Term> arguments)
    {
        var choicePoint = new IteratorChoicePoint(this.bindings.Mark, this.goals, builtin.Predicate(this.context, arguments).GetEnumerator());
        this.choicePoints.Add(choicePoint);
        return this.ResumeIterator(choicePoint);
    }

    private bool CallClauses(UserPredicate predicate, Term goal)
    {
        var clauses = predicate.Clauses;
        if (clauses.IsEmpty)
        {
            return false;
        }
        var choicePoint = new ClauseChoicePoint(this.bindings.Mark, this.goals, goal, clauses, this.choicePoints.Count);
        this.choicePoints.Add(choicePoint);
        return this.ResumeClauses(choicePoint);
    }

    // The choice point must be on top. It is removed when no alternative remains.
    private bool ResumeClauses(ClauseChoicePoint choicePoint)
    {
        while (choicePoint.NextIndex < choicePoint.Clauses.Count)
        {
            var clause = choicePoint.Clauses[choicePoint.NextIndex++];
            if (choicePoint.NextIndex == choicePoint.Clauses.Count)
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
                FindallChoicePoint findall => this.ResumeFindall(findall),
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

    private bool ResumeFindall(FindallChoicePoint choicePoint)
    {
        this.choicePoints.RemoveAt(this.choicePoints.Count - 1);
        if (!this.bindings.Unify(choicePoint.Bag, ListShape.Build(choicePoint.Results)))
        {
            return false;
        }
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

/// <summary>
/// What <see cref="Machine.Next"/> stopped at.
/// </summary>
internal enum MachineStatus
{
    Solution,
    NoMoreSolutions,
    Paused,
}
