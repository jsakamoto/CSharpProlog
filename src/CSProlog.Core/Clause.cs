using System.Diagnostics.CodeAnalysis;

namespace CSProlog;

/// <summary>
/// A clause in the database, kept as its head and body.
/// </summary>
internal sealed class Clause
{
    private readonly ClausePattern[] headArguments;
    private readonly ClausePattern body;
    // The variables of the clause. A VariablePattern is an index into this.
    private readonly Var[] variables;

    public Clause(Term head, Term body)
    {
        this.Head = head;
        this.Body = body;
        var indexes = new Dictionary<Var, int>(ReferenceEqualityComparer.Instance);
        this.headArguments = head is Compound compound
            ? [.. compound.Arguments.Select(argument => TermWalker.ContainsVariable(argument) ? Compile(argument, indexes) : new ConstantPattern(argument))]
            : [];
        this.body = TermWalker.ContainsVariable(body) ? CompileBody(body, indexes) : new ConstantPattern(body);
        this.variables = [.. indexes.OrderBy(pair => pair.Value).Select(pair => pair.Key)];
    }

    public Term Head { get; }

    public Term Body { get; }

    // Null when the head has no arguments.
    public Term? FirstArgument => this.Head is Compound compound ? compound.ArgumentSpan[0] : null;

    // A copy with fresh variables, for builtins that need the whole clause. Parts without variables are shared.
    public (Term Head, Term Body) Rename()
    {
        if (this.variables.Length == 0)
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

    // Unifies the head with a goal of the same predicate, and on success gives the body with fresh variables.
    // The head is not copied first. A failure may leave bindings, which the caller must undo.
    public bool TryEnter(Bindings bindings, Term goal, [NotNullWhen(true)] out Term? body)
    {
        var slots = this.variables.Length == 0 ? [] : new Term?[this.variables.Length];
        if (goal is Compound compound)
        {
            var arguments = compound.ArgumentSpan;
            for (var i = 0; i < this.headArguments.Length; i++)
            {
                if (!this.Match(bindings, this.headArguments[i], arguments[i], slots))
                {
                    body = null;
                    return false;
                }
            }
        }
        body = this.Build(this.body, slots);
        return true;
    }

    // Loops along the last argument, so that a long list does not overflow the stack.
    private bool Match(Bindings bindings, ClausePattern pattern, Term term, Term?[] slots)
    {
        while (true)
        {
            var value = bindings.Resolve(term);
            switch (pattern)
            {
                case ConstantPattern constant:
                    return bindings.Unify(value, constant.Term);
                case VariablePattern variable:
                    if (slots[variable.Index] is { } bound)
                    {
                        return bindings.Unify(value, bound);
                    }
                    if (value is Var)
                    {
                        return bindings.Unify(value, this.Build(variable, slots));
                    }
                    // The clause variable just stands for the value, so no new variable or binding is needed.
                    slots[variable.Index] = value;
                    return true;
                case CompoundPattern compoundPattern:
                    if (value is Var)
                    {
                        return bindings.Unify(value, this.BuildCompound(compoundPattern, slots));
                    }
                    var patterns = compoundPattern.Arguments;
                    if (value is not Compound compound || compound.ArgumentSpan.Length != patterns.Length || compound.Name != compoundPattern.Name)
                    {
                        return false;
                    }
                    for (var i = 0; i < patterns.Length - 1; i++)
                    {
                        if (!this.Match(bindings, patterns[i], compound.ArgumentSpan[i], slots))
                        {
                            return false;
                        }
                    }
                    pattern = patterns[^1];
                    term = compound.ArgumentSpan[^1];
                    break;
            }
        }
    }

    private Term Build(ClausePattern pattern, Term?[] slots) => pattern switch
    {
        ConstantPattern constant => constant.Term,
        VariablePattern variable => slots[variable.Index] ??= Var.CreateFresh(this.variables[variable.Index]),
        CompoundPattern compound => this.BuildCompound(compound, slots),
    };

    // Loops along the last argument. A compound is made before its last argument is set, and nobody reads it until then.
    private Compound BuildCompound(CompoundPattern pattern, Term?[] slots)
    {
        var arguments = new Term[pattern.Arguments.Length];
        var result = Compound.CreateOwned(pattern.Name, arguments);
        while (true)
        {
            var patterns = pattern.Arguments;
            for (var i = 0; i < patterns.Length - 1; i++)
            {
                arguments[i] = this.Build(patterns[i], slots);
            }
            if (patterns[^1] is not CompoundPattern next)
            {
                arguments[^1] = this.Build(patterns[^1], slots);
                return result;
            }
            var nextArguments = new Term[next.Arguments.Length];
            arguments[^1] = Compound.CreateOwned(next.Name, nextArguments);
            arguments = nextArguments;
            pattern = next;
        }
    }

    // A variable goal in a body acts like call/1, so it becomes call/1 before the variable is replaced with its value.
    private static ClausePattern CompileBody(Term goal, Dictionary<Var, int> indexes) => goal switch
    {
        Var variable => new CompoundPattern("call", [Compile(variable, indexes)]),
        Compound { Name: "," or ";" or "->", ArgumentSpan.Length: 2 } control
            => Combine(control, [CompileBody(control.ArgumentSpan[0], indexes), CompileBody(control.ArgumentSpan[1], indexes)]),
        _ => Compile(goal, indexes),
    };

    private static ClausePattern Compile(Term term, Dictionary<Var, int> indexes)
    {
        var spine = new Stack<Compound>();
        while (term is Compound next)
        {
            spine.Push(next);
            term = next.ArgumentSpan[^1];
        }
        ClausePattern pattern;
        if (term is Var variable)
        {
            if (!indexes.TryGetValue(variable, out var index))
            {
                index = indexes.Count;
                indexes.Add(variable, index);
            }
            pattern = new VariablePattern(index);
        }
        else
        {
            pattern = new ConstantPattern(term);
        }
        while (spine.TryPop(out var compound))
        {
            var source = compound.ArgumentSpan;
            var arguments = new ClausePattern[source.Length];
            for (var i = 0; i < source.Length - 1; i++)
            {
                arguments[i] = Compile(source[i], indexes);
            }
            arguments[^1] = pattern;
            pattern = Combine(compound, arguments);
        }
        return pattern;
    }

    private static ClausePattern Combine(Compound compound, ClausePattern[] arguments)
        => Array.TrueForAll(arguments, argument => argument is ConstantPattern)
            ? new ConstantPattern(compound)
            : new CompoundPattern(compound.Name, arguments);
}
