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
        engine.DefineDeterministicPredicate("tab", 1, static (context, arguments) =>
        {
            context.GetState<SyntaxState>().Output.Write(new string(' ', (int)Arithmetic.Evaluate(context, arguments[0])));
            return true;
        });
        engine.DefineExpandingPredicate("phrase", 2, static (context, arguments) => Phrase(context, arguments[0], arguments[1], new Atom(Atom.EmptyListName)));
        engine.DefineExpandingPredicate("phrase", 3, static (context, arguments) => Phrase(context, arguments[0], arguments[1], arguments[2]));
        engine.DefineDeterministicPredicate("discontiguous", 1, static (_, _) => true);
        engine.DefineExpandingPredicate("initialization", 1, static (_, arguments) => arguments[0]);
    }

    private static bool Write(PredicateContext context, Term term, WriteOptions options)
    {
        var state = context.GetState<SyntaxState>();
        state.Output.Write(new TermWriter(state.Operators, options).Format(context.ResolveDeep(term)));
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
        if (priority is not (Var or Integer))
        {
            throw PrologErrors.DomainError("operator_priority", context.ResolveDeep(priority));
        }
        var type = context.Resolve(arguments[1]);
        if (type is not (Var or Atom))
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
