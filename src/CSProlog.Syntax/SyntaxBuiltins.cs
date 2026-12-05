namespace CSProlog;

/// <summary>
/// Builtin predicates of the syntax package, for operators, output, and DCG.
/// </summary>
internal static class SyntaxBuiltins
{
    public static void Register(PrologEngine engine)
    {
        engine.DefineDeterministicPredicate("op", 3, Op);
        engine.DefineNondeterministicPredicate("current_op", 3, CurrentOp);
        engine.DefineDeterministicPredicate("write", 1, static (context, arguments) => Write(context, arguments[0], WriteOptions.Write));
        engine.DefineDeterministicPredicate("print", 1, static (context, arguments) => Write(context, arguments[0], WriteOptions.Writeq));
        engine.DefineDeterministicPredicate("writeq", 1, static (context, arguments) => Write(context, arguments[0], WriteOptions.Writeq));
        engine.DefineDeterministicPredicate("write_canonical", 1, static (context, arguments) => Write(context, arguments[0], WriteOptions.Canonical));
        engine.DefineDeterministicPredicate("write_term", 2, static (context, arguments) => Write(context, arguments[0], ReadWriteOptions(context, arguments[1])));
        engine.DefineDeterministicPredicate("nl", 0, static (context, _) =>
        {
            context.GetState<SyntaxState>().Output.WriteLine();
            return true;
        });
        engine.DefineDeterministicPredicate("tab", 1, Tab);
        engine.DefineExpandingPredicate("phrase", 2, static (context, arguments) => Phrase(context, arguments[0], arguments[1], new Atom(Atom.EmptyListName)));
        engine.DefineExpandingPredicate("phrase", 3, static (context, arguments) => Phrase(context, arguments[0], arguments[1], arguments[2]));
        engine.DefineDeterministicPredicate("discontiguous", 1, static (_, _) => true);
        engine.DefineDeterministicPredicate("listing", 0, static (context, _) => Listing(context, null));
        engine.DefineDeterministicPredicate("listing", 1, static (context, arguments) => Listing(context, arguments[0]));
        engine.DefineExpandingPredicate("initialization", 1, static (_, arguments) => arguments[0]);

        var state = engine.GetState<SyntaxState>();
        engine.DefineFlag("double_quotes", () => new Atom(state.DoubleQuotes), value =>
        {
            switch (value)
            {
                case Atom { Name: "codes" or "chars" or "atom" } atom:
                    state.DoubleQuotes = atom.Name;
                    return true;
                default:
                    return false;
            }
        });
    }

    // listing/0 lists all predicates defined by clauses. listing/1 takes Name/Arity, or a Name for all arities.
    private static bool Listing(PredicateContext context, Term? specification)
    {
        Func<PredicateIndicator, bool> selected = _ => true;
        if (specification is not null)
        {
            switch (context.Resolve(specification))
            {
                case Atom atom:
                    selected = indicator => indicator.Name == atom.Name;
                    break;
                case Compound { Name: "/", ArgumentSpan.Length: 2 } pair when context.Resolve(pair.ArgumentSpan[0]) is Atom name && context.Resolve(pair.ArgumentSpan[1]) is Integer arity:
                    selected = indicator => indicator.Name == name.Name && indicator.Arity == arity.Value;
                    break;
                case Var:
                    throw PrologErrors.InstantiationError();
                case var other:
                    throw PrologErrors.TypeError("predicate_indicator", context.ResolveDeep(other));
            }
        }
        var state = context.GetState<SyntaxState>();
        foreach (var (indicator, entry) in context.Engine.GetPredicates())
        {
            if (entry is UserPredicate { Clauses.IsEmpty: false } predicate && selected(indicator))
            {
                ListClauses(predicate, state);
            }
        }
        return true;
    }

    private static void ListClauses(UserPredicate predicate, SyntaxState state)
    {
        var output = state.Output;
        foreach (var clause in predicate.Clauses)
        {
            var (head, body) = (clause.Head, clause.Body);

            // Variables are named A, B, C, and so on, or _ when they appear only once, as other Prolog systems list them.
            var writer = new TermWriter(state.Operators, WriteOptions.Writeq, NameVariables(head, body));
            if (body is Atom { Name: "true" })
            {
                output.WriteLine(writer.Format(head) + ".");
                continue;
            }
            output.WriteLine(writer.Format(head) + " :-");
            var goals = Conjuncts(body).ToList();
            for (var i = 0; i < goals.Count; i++)
            {
                output.WriteLine("    " + writer.Format(goals[i], 999) + (i < goals.Count - 1 ? "," : "."));
            }
        }
        output.WriteLine();
    }

    // Names variables A, B, C, and so on, in the order they appear. A variable that appears only once is written as _.
    private static Dictionary<Var, string> NameVariables(Term head, Term body)
    {
        var counts = new Dictionary<Var, int>(ReferenceEqualityComparer.Instance);
        var order = new List<Var>();
        var pending = new Stack<Term>([body, head]);
        while (pending.TryPop(out var term))
        {
            switch (term)
            {
                case Var variable:
                    if (counts.TryGetValue(variable, out var count))
                    {
                        counts[variable] = count + 1;
                    }
                    else
                    {
                        counts[variable] = 1;
                        order.Add(variable);
                    }
                    break;
                case Compound compound:
                    for (var i = compound.ArgumentSpan.Length - 1; i >= 0; i--)
                    {
                        pending.Push(compound.ArgumentSpan[i]);
                    }
                    break;
            }
        }
        var names = new Dictionary<Var, string>(ReferenceEqualityComparer.Instance);
        var next = 0;
        foreach (var variable in order)
        {
            names[variable] = counts[variable] == 1 ? "_" : TermWriter.VariableName(next++);
        }
        return names;
    }

    private static IEnumerable<Term> Conjuncts(Term body)
    {
        while (body is Compound { Name: ",", ArgumentSpan.Length: 2 } conjunction)
        {
            yield return conjunction.ArgumentSpan[0];
            body = conjunction.ArgumentSpan[1];
        }
        yield return body;
    }

    private static bool Tab(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var count = Arithmetic.EvaluateInteger(context, arguments[0]);
        if (count.Sign < 0)
        {
            throw PrologErrors.DomainError("not_less_than_zero", new Integer(count));
        }
        if (count > int.MaxValue)
        {
            throw PrologErrors.RepresentationError("max_integer");
        }
        context.GetState<SyntaxState>().Output.Write(new string(' ', (int)count));
        return true;
    }

    private static bool Write(PredicateContext context, Term term, WriteOptions options)
    {
        var state = context.GetState<SyntaxState>();
        state.Output.Write(new TermWriter(state.Operators, options, resolve: context.Resolve).Format(term));
        return true;
    }

    private static WriteOptions ReadWriteOptions(PredicateContext context, Term list)
    {
        var options = new WriteOptions(Quoted: false, IgnoreOps: false, NumberVars: false);
        foreach (var item in ListShape.RequireProper(context, list))
        {
            var option = context.Resolve(item);
            if (option is Var)
            {
                throw PrologErrors.InstantiationError();
            }
            var value = option is Compound { ArgumentSpan.Length: 1 } compound ? context.Resolve(compound.ArgumentSpan[0]) as Atom : null;
            var flag = value?.Name switch
            {
                "true" => true,
                "false" => false,
                _ => throw PrologErrors.DomainError("write_option", context.ResolveDeep(option)),
            };
            options = ((Compound)option).Name switch
            {
                "quoted" => options with { Quoted = flag },
                "ignore_ops" => options with { IgnoreOps = flag },
                "numbervars" => options with { NumberVars = flag },
                _ => throw PrologErrors.DomainError("write_option", context.ResolveDeep(option)),
            };
        }
        return options;
    }

    private static Term Phrase(PredicateContext context, Term body, Term list, Term rest)
    {
        var goal = context.ResolveDeep(body);
        if (goal is Var)
        {
            throw PrologErrors.InstantiationError();
        }
        var (start, end) = (new Var("S0"), new Var("S"));
        return new Compound(",", new Compound("=", start, list), new Compound(",", new Compound("=", end, rest), Dcg.TranslateBody(goal, start, end)));
    }

    private static bool Op(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var priority = context.Resolve(arguments[0]);
        var type = context.Resolve(arguments[1]);
        var names = context.Resolve(arguments[2]);
        if (priority is Var || type is Var || names is Var)
        {
            throw PrologErrors.InstantiationError();
        }
        if (priority is not Integer integer)
        {
            throw PrologErrors.TypeError("integer", context.ResolveDeep(priority));
        }
        if (integer.Value < 0 || integer.Value > 1200)
        {
            throw PrologErrors.DomainError("operator_priority", integer);
        }
        if (type is not Atom typeAtom)
        {
            throw PrologErrors.TypeError("atom", context.ResolveDeep(type));
        }
        var specifier = typeAtom.Name;
        if (!OperatorTable.IsPrefixType(specifier) && !OperatorTable.IsInfixType(specifier) && !OperatorTable.IsPostfixType(specifier))
        {
            throw PrologErrors.DomainError("operator_specifier", typeAtom);
        }

        var nameList = names is Atom { Name: not Atom.EmptyListName } single ? [single] : ListShape.RequireProper(context, names);
        var operators = context.GetState<SyntaxState>().Operators;
        foreach (var item in nameList)
        {
            var name = context.Resolve(item) switch
            {
                Atom atom => atom.Name,
                Var => throw PrologErrors.InstantiationError(),
                var other => throw PrologErrors.TypeError("atom", context.ResolveDeep(other)),
            };
            if (name == ",")
            {
                throw PrologErrors.PermissionError("modify", "operator", new Atom(name));
            }
            if (name is "[]" or "{}" || (name == "|" && integer.Value != 0 && (!OperatorTable.IsInfixType(specifier) || integer.Value < 1001)))
            {
                throw PrologErrors.PermissionError("create", "operator", new Atom(name));
            }
            if (integer.Value != 0 && operators.HasInfixOrPostfix(name, specifier))
            {
                throw PrologErrors.PermissionError("create", "operator", new Atom(name));
            }
            operators.Add((int)integer.Value, specifier, name);
        }
        return true;
    }

    private static IEnumerable<bool> CurrentOp(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var priority = context.Resolve(arguments[0]);
        if (priority is not (Var or Integer) || (priority is Integer integer && (integer.Value.Sign < 0 || integer.Value > 1200)))
        {
            throw PrologErrors.DomainError("operator_priority", context.ResolveDeep(priority));
        }
        var type = context.Resolve(arguments[1]);
        if (type is not (Var or Atom) || (type is Atom { Name: var specifier }
            && !OperatorTable.IsPrefixType(specifier) && !OperatorTable.IsInfixType(specifier) && !OperatorTable.IsPostfixType(specifier)))
        {
            throw PrologErrors.DomainError("operator_specifier", context.ResolveDeep(type));
        }
        var name = context.Resolve(arguments[2]);
        if (name is not (Var or Atom))
        {
            throw PrologErrors.TypeError("atom", context.ResolveDeep(name));
        }
        foreach (var (operatorName, definition) in context.GetState<SyntaxState>().Operators.All())
        {
            yield return context.Unify(priority, new Integer(definition.Priority))
                && context.Unify(type, new Atom(definition.Type))
                && context.Unify(name, new Atom(operatorName));
        }
    }
}
