using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace CSProlog;

/// <summary>
/// A Prolog engine that holds a database of clauses and answers queries.
/// </summary>
public sealed class PrologEngine
{
    // How long SolveAsync runs before it gives control back. Short enough to keep a UI smooth.
    private const long AsyncSliceMilliseconds = 15;

    private readonly Dictionary<PredicateIndicator, PredicateEntry> predicates = [];
    private readonly Dictionary<Type, object> states = [];
    private readonly List<PrologFlag> flags = [];

    /// <summary>
    /// Initializes a new engine with the core builtin predicates.
    /// </summary>
    public PrologEngine() => CoreBuiltins.Register(this);

    /// <summary>
    /// Gets or sets whether unification does the occurs check, so that a variable is never bound to a term that contains it.
    /// It is off by default, as in most Prolog systems. A change takes effect right away, even in a running query.
    /// </summary>
    public bool OccursCheck { get; set; }

    /// <summary>
    /// Gets or sets the function that receives the ports of the procedure box model, which traced calls pass through.
    /// Prolog code chooses what is traced with <c>trace/0</c> and <c>spy/1</c>. The engine waits for the returned task,
    /// so a host can wait for the user before going on. When it is <see langword="null"/>, nothing is traced.
    /// </summary>
    public Func<TraceEvent, ValueTask<TraceAction>>? Tracer { get; set; }

    // Turned on by trace/0. When it is off, only the spy points are traced.
    internal bool TraceMode { get; set; }

    // Spy points by name and arity, and by name only (for all arities).
    internal HashSet<PredicateIndicator> SpyPoints { get; } = [];

    internal HashSet<string> SpyNames { get; } = [];

    internal bool IsTraced(PredicateIndicator indicator)
        => this.Tracer is not null && (this.TraceMode || this.SpyPoints.Contains(indicator) || this.SpyNames.Contains(indicator.Name));

    /// <summary>
    /// Adds a fact, or a rule in the form <c>:-(Head, Body)</c>, to the end of the database.
    /// </summary>
    /// <param name="clause">The clause to add.</param>
    public void AddClause(Term clause)
    {
        ArgumentNullException.ThrowIfNull(clause);
        this.AddClause(clause, atEnd: true);
    }

    /// <summary>
    /// Runs the query and returns its solutions one by one. Moving to the next solution backtracks into the query.
    /// </summary>
    /// <param name="query">The goal to solve.</param>
    /// <param name="cancellationToken">A token to stop the query.</param>
    public IEnumerable<Solution> Solve(Term query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return this.SolveCore(query, cancellationToken);
    }

    /// <summary>
    /// Runs the query and returns its solutions one by one, giving control back to the caller from time to time.
    /// On a single thread, such as in Blazor WebAssembly, this keeps the UI working during a long query.
    /// </summary>
    /// <param name="query">The goal to solve.</param>
    /// <param name="cancellationToken">A token to stop the query.</param>
    public IAsyncEnumerable<Solution> SolveAsync(Term query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return this.SolveAsyncCore(query, cancellationToken);
    }

    internal void AddClause(Term clause, bool atEnd)
    {
        var (head, body) = SplitClause(clause);
        if (!IsCallableBody(body))
        {
            throw PrologErrors.TypeError("callable", body);
        }
        var indicator = PredicateIndicator.Of(head);
        if (!this.predicates.TryGetValue(indicator, out var entry) || entry.IsLibrary)
        {
            entry = new UserPredicate();
            this.predicates[indicator] = entry;
        }
        if (entry is not UserPredicate predicate)
        {
            throw PrologErrors.PermissionError("modify", "static_procedure", indicator.ToTerm());
        }
        var newClause = new Clause(head, body);
        predicate.Clauses = atEnd ? predicate.Clauses.Add(newClause) : predicate.Clauses.Insert(0, newClause);
    }

    // Splits a clause into its head and body, and checks that the head is callable.
    internal static (Term Head, Term Body) SplitClause(Term clause)
    {
        var (head, body) = clause is Compound { Name: ":-", ArgumentSpan.Length: 2 } rule
            ? (rule.ArgumentSpan[0], rule.ArgumentSpan[1])
            : (clause, new Atom("true"));
        return head switch
        {
            Var => throw PrologErrors.InstantiationError(),
            Atom or Compound => (head, body),
            _ => throw PrologErrors.TypeError("callable", head),
        };
    }

    internal bool RemovePredicate(PredicateIndicator indicator) => this.predicates.Remove(indicator);

    internal List<KeyValuePair<PredicateIndicator, PredicateEntry>> GetPredicates() => [.. this.predicates];

    internal void DefineControlConstruct(string name, int arity) => this.Define(name, arity, new ControlConstruct());

    internal void DefineDeterministicPredicate(string name, int arity, DeterministicPredicate predicate, bool library = false)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        this.Define(name, arity, new DeterministicBuiltin(predicate) { IsLibrary = library });
    }

    internal void DefineNondeterministicPredicate(string name, int arity, NondeterministicPredicate predicate, bool library = false)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        this.Define(name, arity, new NondeterministicBuiltin(predicate) { IsLibrary = library });
    }

    internal void DefineExpandingPredicate(string name, int arity, ExpandingPredicate predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        this.Define(name, arity, new ExpandingBuiltin(predicate));
    }

    internal void DeclareDynamic(PredicateIndicator indicator)
    {
        if (!this.predicates.TryGetValue(indicator, out var entry) || entry.IsLibrary)
        {
            this.predicates[indicator] = new UserPredicate();
        }
        else if (entry is not UserPredicate)
        {
            throw PrologErrors.PermissionError("modify", "static_procedure", indicator.ToTerm());
        }
    }

    internal bool TryGetPredicate(PredicateIndicator indicator, [NotNullWhen(true)] out PredicateEntry? entry) => this.predicates.TryGetValue(indicator, out entry);

    // The flags in the order current_prolog_flag/2 lists them.
    internal IReadOnlyList<PrologFlag> Flags => this.flags;

    internal void DefineFlag(string name, Func<Term> getValue, Func<Term, bool>? setValue = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(getValue);
        if (this.FindFlag(name) is not null)
        {
            throw new InvalidOperationException($"The flag '{name}' is already defined on this engine.");
        }
        this.flags.Add(new(name, getValue, setValue));
    }

    internal PrologFlag? FindFlag(string name) => this.flags.Find(flag => flag.Name == name);

    internal void AddState<T>(T state) where T : class
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!this.states.TryAdd(typeof(T), state))
        {
            throw new InvalidOperationException($"A state of type '{typeof(T)}' is already added to this engine.");
        }
    }

    internal T GetState<T>() where T : class
        => this.TryGetState<T>(out var state) ? state : throw new InvalidOperationException($"No state of type '{typeof(T)}' is added to this engine.");

    internal bool TryGetState<T>([NotNullWhen(true)] out T? state) where T : class
    {
        if (this.states.TryGetValue(typeof(T), out var value))
        {
            state = (T)value;
            return true;
        }
        state = null;
        return false;
    }

    private IEnumerable<Solution> SolveCore(Term query, CancellationToken cancellationToken)
    {
        var variables = TermWalker.CollectVariables(query);
        using var machine = new Machine(this, query, cancellationToken);
        while (true)
        {
            var status = machine.Next(null);
            if (status == MachineStatus.WaitingForTracer)
            {
                // The tracer did not answer at once. This blocks the thread, so a host that waits for the user should use SolveAsync.
                machine.PendingTracerTask!.WaitAsync(cancellationToken).GetAwaiter().GetResult();
                continue;
            }
            if (status == MachineStatus.NoMoreSolutions)
            {
                yield break;
            }
            yield return CreateSolution(machine, variables);
        }
    }

    private async IAsyncEnumerable<Solution> SolveAsyncCore(Term query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var variables = TermWalker.CollectVariables(query);
        using var machine = new Machine(this, query, cancellationToken);
        while (true)
        {
            var status = machine.Next(Stopwatch.GetTimestamp() + Stopwatch.Frequency * AsyncSliceMilliseconds / 1000);
            if (status == MachineStatus.Paused)
            {
                await Task.Yield();
                continue;
            }
            if (status == MachineStatus.WaitingForTracer)
            {
                await machine.PendingTracerTask!.WaitAsync(cancellationToken);
                continue;
            }
            if (status == MachineStatus.NoMoreSolutions)
            {
                yield break;
            }
            yield return CreateSolution(machine, variables);
        }
    }

    private static Solution CreateSolution(Machine machine, List<Var> variables)
    {
        var values = new Dictionary<Var, Term>(variables.Count);
        foreach (var variable in variables)
        {
            values.Add(variable, machine.ResolveDeep(variable));
        }
        return new Solution(values);
    }

    private void Define(string name, int arity, PredicateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentOutOfRangeException.ThrowIfNegative(arity);
        if (!this.predicates.TryAdd(new PredicateIndicator(name, arity), entry))
        {
            throw new InvalidOperationException($"The predicate {name}/{arity} is already defined.");
        }
    }

    private static bool IsCallableBody(Term body)
    {
        var pending = new Stack<Term>();
        pending.Push(body);
        while (pending.TryPop(out var term))
        {
            switch (term)
            {
                case Compound { Name: ",", ArgumentSpan.Length: 2 } conjunction:
                    pending.Push(conjunction.ArgumentSpan[1]);
                    pending.Push(conjunction.ArgumentSpan[0]);
                    break;
                case Var or Atom or Compound:
                    break;
                default:
                    return false;
            }
        }
        return true;
    }
}
