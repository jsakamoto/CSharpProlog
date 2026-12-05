namespace CSProlog;

/// <summary>
/// Turns DCG rules (<c>Head --> Body</c>) and DCG bodies into ordinary clauses and goals.
/// </summary>
internal static class Dcg
{
    public static Term TranslateRule(Compound rule)
    {
        var head = rule.ArgumentSpan[0];
        if (head is Compound { Name: ",", ArgumentSpan.Length: 2 })
        {
            throw new PrologException(new Compound("error", new Compound("representation_error", new Atom("dcg_pushback")), new Var("_")));
        }
        var (start, end) = (new Var("S0"), new Var("S"));
        return new Compound(":-", AddArguments(head, start, end), TranslateBody(rule.ArgumentSpan[1], start, end));
    }

    public static Term TranslateBody(Term body, Term start, Term end)
    {
        switch (body)
        {
            case Var:
                return new Compound("phrase", body, start, end);
            case Compound { Name: ",", ArgumentSpan.Length: 2 } conjunction:
                var middle = new Var("S1");
                return new Compound(",", TranslateBody(conjunction.ArgumentSpan[0], start, middle), TranslateBody(conjunction.ArgumentSpan[1], middle, end));
            case Compound { Name: ";" or "|", ArgumentSpan.Length: 2 } disjunction:
                return new Compound(";", TranslateBody(disjunction.ArgumentSpan[0], start, end), TranslateBody(disjunction.ArgumentSpan[1], start, end));
            case Compound { Name: "->", ArgumentSpan.Length: 2 } ifThen:
                var afterCondition = new Var("S1");
                return new Compound("->", TranslateBody(ifThen.ArgumentSpan[0], start, afterCondition), TranslateBody(ifThen.ArgumentSpan[1], afterCondition, end));
            case Compound { Name: "\\+", ArgumentSpan.Length: 1 } negation:
                return new Compound(",", new Compound("\\+", TranslateBody(negation.ArgumentSpan[0], start, new Var("_"))), new Compound("=", start, end));
            case Compound { Name: "{}", ArgumentSpan.Length: 1 } goal:
                return new Compound(",", goal.ArgumentSpan[0], new Compound("=", start, end));
            case Compound { Name: "call", ArgumentSpan.Length: >= 1 } call:
                return new Compound("call", [.. call.ArgumentSpan, start, end]);
            case Atom { Name: "!" }:
                return new Compound(",", body, new Compound("=", start, end));
            case Atom { Name: Atom.EmptyListName }:
                return new Compound("=", start, end);
            case Compound { IsListCell: true }:
                return new Compound("=", start, AppendTail(body, end));
            case Atom or Compound:
                return AddArguments(body, start, end);
            default:
                throw new PrologException(new Compound("error", new Compound("type_error", new Atom("callable"), body), new Var("_")));
        }
    }

    private static Term AddArguments(Term nonterminal, Term start, Term end) => nonterminal switch
    {
        Atom atom => new Compound(atom.Name, start, end),
        Compound compound => new Compound(compound.Name, [.. compound.ArgumentSpan, start, end]),
        Var => throw new PrologException(new Compound("error", new Atom("instantiation_error"), new Var("_"))),
        _ => throw new PrologException(new Compound("error", new Compound("type_error", new Atom("callable"), nonterminal), new Var("_"))),
    };

    // Turns the terminal list [a, b] into [a, b|Tail].
    private static Term AppendTail(Term list, Term tail)
    {
        var items = new List<Term>();
        var current = list;
        while (current is Compound { IsListCell: true } cell)
        {
            items.Add(cell.ArgumentSpan[0]);
            current = cell.ArgumentSpan[1];
        }
        if (current is not Atom { Name: Atom.EmptyListName })
        {
            throw new PrologException(new Compound("error", new Compound("type_error", new Atom("list"), list), new Var("_")));
        }
        var result = tail;
        for (var i = items.Count - 1; i >= 0; i--)
        {
            result = new Compound(".", items[i], result);
        }
        return result;
    }
}
