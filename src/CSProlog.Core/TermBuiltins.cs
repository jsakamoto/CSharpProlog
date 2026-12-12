using System.Numerics;

namespace CSProlog;

/// <summary>
/// Builtin predicates that check, compare, take apart, and build terms.
/// </summary>
internal static class TermBuiltins
{
    public static void Register(PrologEngine engine)
    {
        DefineTypeCheck(engine, "var", static term => term is Var);
        DefineTypeCheck(engine, "nonvar", static term => term is not Var);
        DefineTypeCheck(engine, "atom", static term => term is Atom);
        DefineTypeCheck(engine, "integer", static term => term is Integer);
        DefineTypeCheck(engine, "float", static term => term is Float);
        DefineTypeCheck(engine, "number", static term => term is Integer or Float);
        DefineTypeCheck(engine, "atomic", static term => term is Atom or Integer or Float);
        DefineTypeCheck(engine, "compound", static term => term is Compound);
        DefineTypeCheck(engine, "callable", static term => term is Atom or Compound);
        engine.DefineDeterministicPredicate("is_list", 1, static (context, arguments) => ListShape.IsProperList(context, arguments[0]));
        engine.DefineDeterministicPredicate("ground", 1, static (context, arguments) => !TermWalker.ContainsVariable(context.ResolveDeep(arguments[0])));

        engine.DefineDeterministicPredicate("==", 2, static (context, arguments) => context.Compare(arguments[0], arguments[1]) == 0);
        engine.DefineDeterministicPredicate("\\==", 2, static (context, arguments) => context.Compare(arguments[0], arguments[1]) != 0);
        engine.DefineDeterministicPredicate("\\=", 2, static (context, arguments) => !context.IsUnifiable(arguments[0], arguments[1]));
        engine.DefineDeterministicPredicate("@<", 2, static (context, arguments) => context.Compare(arguments[0], arguments[1]) < 0);
        engine.DefineDeterministicPredicate("@>", 2, static (context, arguments) => context.Compare(arguments[0], arguments[1]) > 0);
        engine.DefineDeterministicPredicate("@=<", 2, static (context, arguments) => context.Compare(arguments[0], arguments[1]) <= 0);
        engine.DefineDeterministicPredicate("@>=", 2, static (context, arguments) => context.Compare(arguments[0], arguments[1]) >= 0);
        engine.DefineDeterministicPredicate("compare", 3, Compare);

        engine.DefineDeterministicPredicate("functor", 3, Functor);
        engine.DefineDeterministicPredicate("arg", 3, Arg);
        engine.DefineDeterministicPredicate("=..", 2, Univ);
        engine.DefineDeterministicPredicate("copy_term", 2, static (context, arguments) => context.Unify(context.CopyResolved(arguments[0]), arguments[1]));
        engine.DefineDeterministicPredicate("term_variables", 2, TermVariables);
    }

    private static bool TermVariables(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        ListShape.RequireListOrPartialList(context, arguments[1]);
        var variables = TermWalker.CollectVariables(context.ResolveDeep(arguments[0]));
        return context.Unify(arguments[1], ListShape.Build(variables));
    }

    private static void DefineTypeCheck(PrologEngine engine, string name, Func<Term, bool> check)
        => engine.DefineDeterministicPredicate(name, 1, (context, arguments) => check(context.Resolve(arguments[0])));

    private static bool Compare(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var order = context.Resolve(arguments[0]);
        switch (order)
        {
            case Var:
                break;
            case Atom { Name: "<" or "=" or ">" }:
                break;
            case Atom:
                throw PrologErrors.DomainError("order", order);
            default:
                throw PrologErrors.TypeError("atom", order);
        }
        var result = context.Compare(arguments[1], arguments[2]);
        return context.Unify(order, new Atom(result < 0 ? "<" : result > 0 ? ">" : "="));
    }

    private static bool Functor(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var term = context.Resolve(arguments[0]);
        switch (term)
        {
            case Compound compound:
                return context.Unify(arguments[1], new Atom(compound.Name)) && context.Unify(arguments[2], new Integer(compound.ArgumentSpan.Length));
            case Atom or Integer or Float:
                return context.Unify(arguments[1], term) && context.Unify(arguments[2], new Integer(0));
        }

        var name = context.Resolve(arguments[1]);
        var arity = RequireNonNegativeInteger(context, arguments[2]);
        if (name is Var)
        {
            throw PrologErrors.InstantiationError();
        }
        if (arity == 0)
        {
            return name is Atom or Integer or Float ? context.Unify(term, name) : throw PrologErrors.TypeError("atomic", context.ResolveDeep(name));
        }
        return name switch
        {
            Atom atom => context.Unify(term, new Compound(atom.Name, [.. Enumerable.Range(0, arity).Select(_ => (Term)new Var("_"))])),
            Compound => throw PrologErrors.TypeError("atomic", context.ResolveDeep(name)),
            _ => throw PrologErrors.TypeError("atom", name),
        };
    }

    private static bool Arg(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var index = context.Resolve(arguments[0]);
        var term = context.Resolve(arguments[1]);
        if (index is Var || term is Var)
        {
            throw PrologErrors.InstantiationError();
        }
        if (term is not Compound compound)
        {
            throw PrologErrors.TypeError("compound", context.ResolveDeep(term));
        }
        if (index is not Integer integer)
        {
            throw PrologErrors.TypeError("integer", context.ResolveDeep(index));
        }
        if (integer.Value.Sign < 0)
        {
            throw PrologErrors.DomainError("not_less_than_zero", integer);
        }
        return integer.Value >= 1 && integer.Value <= compound.ArgumentSpan.Length
            && context.Unify(arguments[2], compound.ArgumentSpan[(int)integer.Value - 1]);
    }

    private static bool Univ(PredicateContext context, IReadOnlyList<Term> arguments)
    {
        var term = context.Resolve(arguments[0]);
        switch (term)
        {
            case Compound compound:
                return context.Unify(arguments[1], ListShape.Build([new Atom(compound.Name), .. compound.ArgumentSpan]));
            case Atom or Integer or Float:
                return context.Unify(arguments[1], ListShape.Build([term]));
        }

        var shape = ListShape.Of(context, arguments[1]);
        if (shape.IsPartial)
        {
            throw PrologErrors.InstantiationError();
        }
        if (!shape.IsProper)
        {
            throw PrologErrors.TypeError("list", context.ResolveDeep(arguments[1]));
        }
        if (shape.Items.Count == 0)
        {
            throw PrologErrors.DomainError("non_empty_list", shape.Tail);
        }
        var head = context.Resolve(shape.Items[0]);
        if (head is Var)
        {
            throw PrologErrors.InstantiationError();
        }
        if (shape.Items.Count == 1)
        {
            return head is Atom or Integer or Float ? context.Unify(term, head) : throw PrologErrors.TypeError("atomic", context.ResolveDeep(head));
        }
        return head switch
        {
            Atom atom => context.Unify(term, new Compound(atom.Name, [.. shape.Items.Skip(1)])),
            Compound => throw PrologErrors.TypeError("atomic", context.ResolveDeep(head)),
            _ => throw PrologErrors.TypeError("atom", head),
        };
    }

    // For an arity. A count or a position, which can be larger, uses RequireNonNegative instead.
    public static int RequireNonNegativeInteger(PredicateContext context, Term term)
    {
        var value = RequireNonNegative(context, term);
        return value <= int.MaxValue ? (int)value : throw PrologErrors.RepresentationError("max_arity");
    }

    public static BigInteger RequireNonNegative(PredicateContext context, Term term)
    {
        var value = context.Resolve(term);
        return value switch
        {
            Var => throw PrologErrors.InstantiationError(),
            Integer { Value.Sign: < 0 } negative => throw PrologErrors.DomainError("not_less_than_zero", negative),
            Integer integer => integer.Value,
            _ => throw PrologErrors.TypeError("integer", context.ResolveDeep(value)),
        };
    }
}
