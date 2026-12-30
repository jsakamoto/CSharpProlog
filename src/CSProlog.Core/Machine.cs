namespace CSProlog;

/// <summary>
/// Runs one query. It keeps goals and choice points in its own data, not on the C# call stack,
/// so it can stop after each step and go on later.
/// </summary>
internal sealed class Machine : IDisposable
{
    public const int MaxCallArity = 8;

    private const int StepsBetweenClockChecks = 16;

    private static readonly IReadOnlyList<Term> noArguments = [];
    private static readonly Atom failAtom = new("fail");
    private static readonly Atom trueAtom = new("true");

    private readonly PrologEngine engine;
    private readonly Bindings bindings;
    private readonly List<ChoicePoint> choicePoints = [];
    private readonly PredicateContext context;
    private readonly CancellationToken cancellationToken;
    private Goal? goals;
    private bool needBacktrack;
    private int currentDepth = 1;

    // A tracer report that did not finish at once. The machine waits for it, then applies its action and runs Resume.
    private PendingReport? pendingReport;

    // The traced call whose inside is skipped by TraceAction.Skip, until it exits or fails.
    private TraceBox? skipping;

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

    // Runs until a solution, the end, or the deadline (a Stopwatch timestamp). At the deadline it pauses, and the next call goes on.
    public MachineStatus Next(long? deadline)
    {
        var status = this.Run(deadline);
        if (status == MachineStatus.Solution)
        {
            this.needBacktrack = true;
        }
        return status;
    }

    // The tracer task that the machine waits for, when Next returned WaitingForTracer.
    public Task? PendingTracerTask => this.pendingReport?.Task;

    public void Dispose() => this.CutTo(0);

    private MachineStatus Run(long? deadline)
    {
        for (var steps = 1; ; steps++)
        {
            this.cancellationToken.ThrowIfCancellationRequested();
            // Check in every kind of iteration. A loop that alternates two kinds can keep one kind off every checked step.
            if (deadline is not null && (steps % StepsBetweenClockChecks) == 0 && System.Diagnostics.Stopwatch.GetTimestamp() >= deadline)
            {
                return MachineStatus.Paused;
            }
            try
            {
                if (this.pendingReport is { } pending)
                {
                    if (!pending.Task.IsCompleted)
                    {
                        return MachineStatus.WaitingForTracer;
                    }
                    this.pendingReport = null;
                    this.ApplyTraceAction(pending.Box, pending.Port, pending.Task.GetAwaiter().GetResult());
                    pending.Resume();
                    continue;
                }
                if (this.needBacktrack)
                {
                    this.needBacktrack = false;
                    if (!this.Backtrack())
                    {
                        return MachineStatus.NoMoreSolutions;
                    }
                    continue;
                }
                if (this.goals is null)
                {
                    return MachineStatus.Solution;
                }
                var goal = this.goals;
                this.goals = goal.Next;
                if (!this.Step(goal))
                {
                    this.needBacktrack = true;
                }
            }
            catch (PrologException exception)
            {
                // Not an exception filter, because TryCatch changes the machine and disposes iterators.
                if (!this.TryCatch(exception))
                {
                    throw;
                }
                this.needBacktrack = false;
            }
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
            TraceExitGoal exit => this.StepTraceExit(exit),
        };
    }

    private bool StepTraceExit(TraceExitGoal exit)
    {
        this.Report(TracePort.Exit, exit.Box, static () => { });
        return true;
    }

    // Reports a port to the tracer, then runs "resume". If the tracer doesn't answer at once,
    // the machine stops with WaitingForTracer, and runs "resume" after the answer comes.
    private void Report(TracePort port, TraceBox box, Action resume)
    {
        var tracer = this.engine.Tracer;
        var reported = tracer is not null
            && this.engine.IsTraced(box.Indicator)
            && (this.skipping is null || ReferenceEquals(box, this.skipping) || box.Depth <= this.skipping.Depth);
        if (!reported)
        {
            resume();
            return;
        }
        var answer = tracer!(new TraceEvent(port, this.Snapshot(box.Goal), box.Depth));
        if (answer.IsCompletedSuccessfully)
        {
            this.ApplyTraceAction(box, port, answer.Result);
            resume();
            return;
        }
        this.pendingReport = new PendingReport(answer.AsTask(), box, port, resume);
    }

    private void ApplyTraceAction(TraceBox box, TracePort port, TraceAction action)
    {
        if (ReferenceEquals(box, this.skipping) && port is TracePort.Exit or TracePort.Fail)
        {
            this.skipping = null;
        }
        switch (action)
        {
            case TraceAction.Skip when port is TracePort.Call or TracePort.Redo:
                this.skipping = box;
                break;
            case TraceAction.Leap:
                this.engine.TraceMode = false;
                break;
            case TraceAction.Abort:
                throw new OperationCanceledException("The tracer aborted the query.");
        }
    }

    // The goal with its current bindings. A cyclic term is shown without following its bindings.
    private Term Snapshot(Term goal)
    {
        try
        {
            return this.bindings.ResolveDeep(goal);
        }
        catch (PrologException)
        {
            return this.bindings.Resolve(goal);
        }
    }

    private CallGoal NewCallGoal(Term term, int cutBarrier, Goal? next) => new(term, cutBarrier, next, this.currentDepth);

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
        this.currentDepth = goal.Depth;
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
                this.goals = this.NewCallGoal(compound.ArgumentSpan[0], cutBarrier, this.NewCallGoal(compound.ArgumentSpan[1], cutBarrier, this.goals));
                return true;
            case Compound { ArgumentSpan.Length: 2 } compound when compound.Name == ";":
                this.StepDisjunction(compound.ArgumentSpan[0], compound.ArgumentSpan[1], cutBarrier);
                return true;
            case Compound { ArgumentSpan.Length: 2 } compound when compound.Name == "->":
                this.StepIfThenElse(compound.ArgumentSpan[0], compound.ArgumentSpan[1], null, cutBarrier);
                return true;
            case Compound { ArgumentSpan.Length: 1 } compound when compound.Name is "\\+" or "not":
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
                this.goals = this.NewCallGoal(this.BuildCallGoal(compound), this.choicePoints.Count, this.goals);
                return true;
            case Atom or Compound:
                return this.Call(term, goal.Depth);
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
        this.choicePoints.Add(new AlternativeChoicePoint(this.bindings.Mark, this.NewCallGoal(right, cutBarrier, this.goals)));
        this.goals = this.NewCallGoal(left, cutBarrier, this.goals);
    }

    // The condition is opaque to cut. The then and else branches are transparent to cut.
    private void StepIfThenElse(Term condition, Term then, Term? @else, int cutBarrier)
    {
        var height = this.choicePoints.Count;
        if (@else is not null)
        {
            this.choicePoints.Add(new AlternativeChoicePoint(this.bindings.Mark, this.NewCallGoal(@else, cutBarrier, this.goals)));
        }
        this.goals = this.NewCallGoal(condition, this.choicePoints.Count, new CutGoal(height, this.NewCallGoal(then, cutBarrier, this.goals)));
    }

    // Runs as (Goal -> fail ; true).
    private void StepNegation(Term goal)
    {
        var height = this.choicePoints.Count;
        this.choicePoints.Add(new AlternativeChoicePoint(this.bindings.Mark, this.goals));
        this.goals = this.NewCallGoal(goal, this.choicePoints.Count, new CutGoal(height, this.NewCallGoal(failAtom, height, this.goals)));
    }

    private void StepFindall(Term template, Term goal, Term bag)
    {
        ListShape.RequireListOrPartialList(this.context, bag);
        var choicePoint = new FindallChoicePoint(this.bindings.Mark, this.goals, template, bag);
        this.choicePoints.Add(choicePoint);
        this.goals = this.NewCallGoal(goal, this.choicePoints.Count, new FindallCollectGoal(choicePoint, this.goals));
    }

    private bool StepFindallCollect(FindallCollectGoal collect)
    {
        collect.ChoicePoint.Results.Add(this.bindings.CopyResolved(collect.ChoicePoint.Template));
        return false;
    }

    // Runs as findall(Witness-Template, Goal, Pairs), then groups the pairs by the witness (the free variables of Goal).
    private void StepBagof(Term template, Term goal, Term bag, string kind)
    {
        ListShape.RequireListOrPartialList(this.context, bag);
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
        this.goals = this.NewCallGoal(query, this.choicePoints.Count, this.goals);
    }

    private void StepCatch(Term goal, Term catcher, Term recovery)
    {
        var choicePoint = new CatchChoicePoint(this.bindings.Mark, this.goals, catcher, recovery, this.currentDepth);
        this.choicePoints.Add(choicePoint);
        this.goals = this.NewCallGoal(goal, this.choicePoints.Count, new CatchExitGoal(choicePoint, this.goals));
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

    private bool Call(Term goal, int depth)
    {
        var indicator = PredicateIndicator.Of(goal);
        if (!this.engine.TryGetPredicate(indicator, out var entry))
        {
            throw PrologErrors.ExistenceError(indicator);
        }
        if (entry is ControlConstruct || indicator.Name.StartsWith('$') || !this.engine.IsTraced(indicator))
        {
            return this.Call(goal, entry, depth, null);
        }

        // A traced call is a box. The choice point below it reports Fail, and the goal after it reports Exit.
        var box = new TraceBox(goal, indicator, depth);
        this.choicePoints.Add(new TraceFailChoicePoint(this.bindings.Mark, box));
        this.goals = new TraceExitGoal(box, this.goals);
        this.Report(TracePort.Call, box, () =>
        {
            if (!this.Call(goal, entry, depth, box))
            {
                this.needBacktrack = true;
            }
        });
        return true;
    }

    private bool Call(Term goal, PredicateEntry entry, int depth, TraceBox? box)
    {
        var indicator = PredicateIndicator.Of(goal);
        var arguments = goal is Compound compound ? compound.Arguments : noArguments;
        return entry switch
        {
            DeterministicBuiltin builtin => builtin.Predicate(this.context, arguments),
            NondeterministicBuiltin builtin => this.CallIterator(builtin, arguments, box),
            UserPredicate predicate => this.CallClauses(predicate, goal, depth, box),
            ExpandingBuiltin builtin => this.CallExpanding(builtin, arguments),
            ControlConstruct => throw new InvalidOperationException($"The control construct {indicator.Name}/{indicator.Arity} must be handled by the machine."),
        };
    }

    private bool CallExpanding(ExpandingBuiltin builtin, IReadOnlyList<Term> arguments)
    {
        this.goals = this.NewCallGoal(builtin.Predicate(this.context, arguments), this.choicePoints.Count, this.goals);
        return true;
    }

    private bool CallIterator(NondeterministicBuiltin builtin, IReadOnlyList<Term> arguments, TraceBox? box)
    {
        var choicePoint = new IteratorChoicePoint(this.bindings.Mark, this.goals, builtin.Predicate(this.context, arguments).GetEnumerator(), box);
        this.choicePoints.Add(choicePoint);
        return this.ResumeIterator(choicePoint);
    }

    private bool CallClauses(UserPredicate predicate, Term goal, int depth, TraceBox? box)
    {
        var clauses = goal is Compound compound && this.bindings.Resolve(compound.ArgumentSpan[0]) is var first and not Var
            ? predicate.FindClauses(first)
            : predicate.Clauses;
        if (clauses.IsEmpty)
        {
            return false;
        }
        // With only one clause, there is nothing to go back to. A failure leaves bindings, which backtracking undoes.
        if (clauses.Count == 1)
        {
            return this.TryClause(clauses[0], goal, this.choicePoints.Count, depth, this.goals);
        }
        var choicePoint = new ClauseChoicePoint(this.bindings.Mark, this.goals, goal, clauses, this.choicePoints.Count, depth, box);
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
            if (this.TryClause(clause, choicePoint.Goal, choicePoint.CutBarrier, choicePoint.Depth, choicePoint.Continuation))
            {
                return true;
            }
            this.bindings.UndoTo(choicePoint.Mark);
        }
        return false;
    }

    // When the head of the clause matches the goal, the body comes before the continuation.
    private bool TryClause(Clause clause, Term goal, int cutBarrier, int depth, Goal? continuation)
    {
        if (!clause.TryEnter(this.bindings, goal, out var body))
        {
            return false;
        }
        this.goals = body is Atom { Name: "true" }
            ? continuation
            : new CallGoal(body, cutBarrier, continuation, depth + 1);
        return true;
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
                ClauseChoicePoint { Box: { } box } clauses => this.Redo(box, () => this.ResumeClauses(clauses)),
                IteratorChoicePoint { Box: { } box } iterator => this.Redo(box, () => this.ResumeIterator(iterator)),
                TraceFailChoicePoint fail => this.ReportFail(fail),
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

    // Reports Redo, then tries the next alternative of the traced call. Returns true, because the work goes on after the report.
    private bool Redo(TraceBox box, Func<bool> resume)
    {
        this.Report(TracePort.Redo, box, () =>
        {
            if (!resume())
            {
                this.needBacktrack = true;
            }
        });
        return true;
    }

    private bool ReportFail(TraceFailChoicePoint choicePoint)
    {
        this.choicePoints.RemoveAt(this.choicePoints.Count - 1);
        this.Report(TracePort.Fail, choicePoint.Box, () => this.needBacktrack = true);
        return true;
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
        // A ball about a cyclic term, such as type_error(acyclic_term, X) with X = f(X), cannot be copied, so it is used as it is.
        Term ball;
        try
        {
            ball = this.bindings.CopyResolved(exception.ErrorTerm);
        }
        catch (PrologException)
        {
            ball = exception.ErrorTerm;
        }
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
            this.StopSkippingIfTheBoxIsGone();
            this.bindings.UndoTo(exit.ChoicePoint.Mark);
            if (this.bindings.Unify(ball, exit.ChoicePoint.Catcher))
            {
                this.goals = new CallGoal(exit.ChoicePoint.Recovery, this.choicePoints.Count, exit.ChoicePoint.Continuation, exit.ChoicePoint.Depth);
                return true;
            }
        }
        return false;
    }

    // An exception can leave the skipped call without its Exit or Fail port. The Fail choice point is then gone too.
    private void StopSkippingIfTheBoxIsGone()
    {
        if (this.skipping is { } box && !this.choicePoints.Exists(choicePoint => choicePoint is TraceFailChoicePoint fail && ReferenceEquals(fail.Box, box)))
        {
            this.skipping = null;
        }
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
    WaitingForTracer,
}

/// <summary>
/// A tracer report that the machine waits for.
/// </summary>
internal sealed record PendingReport(Task<TraceAction> Task, TraceBox Box, TracePort Port, Action Resume);
