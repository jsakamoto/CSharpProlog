using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class DatabaseTest
{
    private static PrologEngine CreateEngineWithNumbers()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("p", I(1)));
        engine.AddClause(C("p", I(2)));
        engine.AddClause(C("p", I(3)));
        return engine;
    }

    private static List<Term> All(PrologEngine engine, string name)
    {
        var x = new Var("X");
        return [.. engine.Solve(C(name, x)).Select(s => s[x])];
    }

    [Test]
    public void Assert_AddsAtEndOrFront()
    {
        var engine = CreateEngineWithNumbers();
        engine.Solve(C("assertz", C("p", I(4)))).Count().Is(1);
        engine.Solve(C("asserta", C("p", I(0)))).Count().Is(1);
        engine.Solve(C("assert", C("p", I(5)))).Count().Is(1);
        All(engine, "p").Is(I(0), I(1), I(2), I(3), I(4), I(5));
    }

    [Test]
    public void Assert_StoresCurrentBindings()
    {
        var engine = new PrologEngine();
        var (x, y) = (new Var("X"), new Var("Y"));
        engine.Solve(And(C("=", x, I(1)), C("assertz", C("q", x)))).Count().Is(1);
        engine.Solve(C("assertz", C("r", y))).Count().Is(1);
        All(engine, "q").Is(I(1));
        engine.Solve(C("r", A("anything"))).Count().Is(1);
    }

    [Test]
    public void Assert_Rule()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(C("assertz", Rule(C("big", x), And(C("p", x), C(">", x, I(1)))))).Count().Is(1);
        All(engine, "big").Is(I(2), I(3));
    }

    [Test]
    public void Assert_Errors()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(C("assertz", new Var("X"))).ToList()).IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("assertz", I(1))).ToList()).IsError(C("type_error", A("callable"), I(1)));
        Assert.Throws<PrologException>(() => engine.Solve(C("asserta", A("true"))).ToList())
            .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("true"), I(0))));
    }

    [Test]
    public void Retract_RemovesMatchingClauses()
    {
        var engine = CreateEngineWithNumbers();
        engine.Solve(C("retract", C("p", I(2)))).Count().Is(1);
        All(engine, "p").Is(I(1), I(3));
        engine.Solve(C("retract", C("p", I(9)))).Count().Is(0);
        engine.Solve(C("retract", C("unknown", I(9)))).Count().Is(0);
    }

    [Test]
    public void Retract_IsNondeterministic()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(C("retract", C("p", x))).Select(s => s[x]).Is(I(1), I(2), I(3));
        engine.Solve(C("p", x)).Count().Is(0);
    }

    [Test]
    public void Retract_Rule()
    {
        var engine = new PrologEngine();
        var (x, body) = (new Var("X"), new Var("Body"));
        engine.AddClause(Rule(C("r", x), C("p", x)));
        engine.Solve(C("retract", C("r", x))).Count().Is(0);
        engine.Solve(C("retract", Rule(C("r", x), body))).Single()[body].IsInstanceOf<Compound>().Name.Is("p");
    }

    [Test]
    public void Retract_DuringIteration_UsesLogicalUpdateView()
    {
        var engine = CreateEngineWithNumbers();
        var (x, l) = (new Var("X"), new Var("L"));
        var removeOthers = C(";", C("->", C("=:=", x, I(1)), And(C("retract", C("p", I(2))), C("retract", C("p", I(3))))), A("true"));
        engine.Solve(C("findall", x, And(C("p", x), removeOthers), l)).Single()[l].Is(Term.CreateList(I(1), I(2), I(3)));
        engine.Solve(C("p", x)).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void Retract_Builtin_ThrowsPermissionError()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(C("retract", A("true"))).ToList())
            .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("true"), I(0))));
    }

    [Test]
    public void RetractAll_RemovesClausesWhoseHeadMatches()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.AddClause(C("q", I(1), A("a")));
        engine.AddClause(Rule(C("q", I(2), A("b")), A("true")));
        engine.AddClause(C("q", I(3), A("a")));
        engine.Solve(C("retractall", C("q", x, A("a")))).Count().Is(1);
        engine.Solve(C("q", x, new Var("Y"))).Select(s => s[x]).Is(I(2));
        engine.Solve(C("retractall", C("q", new Var("_"), new Var("_")))).Count().Is(1);
        engine.Solve(C("q", x, new Var("Y"))).Count().Is(0);
    }

    [Test]
    public void RetractAll_DoesNotBindTheArgument()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(C("retractall", C("p", x))).Single()[x].IsInstanceOf<Var>();
        engine.Solve(C("retractall", C("p", I(9)))).Count().Is(1);
    }

    [Test]
    public void RetractAll_MakesAnUnknownPredicateDynamic()
    {
        var engine = new PrologEngine();
        engine.Solve(C("retractall", C("unknown", I(1)))).Count().Is(1);
        engine.Solve(C("unknown", new Var("X"))).Count().Is(0);
    }

    [Test]
    public void RetractAll_Errors()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(C("retractall", new Var("X"))).ToList()).IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("retractall", I(1))).ToList()).IsError(C("type_error", A("callable"), I(1)));
        Assert.Throws<PrologException>(() => engine.Solve(C("retractall", A("true"))).ToList())
            .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("true"), I(0))));
    }

    [Test]
    public void Abolish()
    {
        var engine = CreateEngineWithNumbers();
        engine.Solve(C("abolish", C("/", A("p"), I(1)))).Count().Is(1);
        Assert.Throws<PrologException>(() => engine.Solve(C("p", new Var("X"))).ToList())
            .IsError(C("existence_error", A("procedure"), C("/", A("p"), I(1))));
        Assert.Throws<PrologException>(() => engine.Solve(C("abolish", A("foo"))).ToList())
            .IsError(C("type_error", A("predicate_indicator"), A("foo")));
        Assert.Throws<PrologException>(() => engine.Solve(C("abolish", new Var("X"))).ToList())
            .IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("abolish", C("/", A("true"), I(0)))).ToList())
            .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("true"), I(0))));
    }

    [Test]
    public void Clause_ReadsClauses()
    {
        var engine = CreateEngineWithNumbers();
        var (x, b) = (new Var("X"), new Var("B"));
        engine.AddClause(Rule(C("r", x), C("p", x)));
        engine.Solve(C("clause", C("p", x), b)).Select(s => (s[x], s[b])).Is((I(1), A("true")), (I(2), A("true")), (I(3), A("true")));
        engine.Solve(C("clause", C("r", A("a")), b)).Single()[b].Is(C("p", A("a")));
        engine.Solve(C("clause", C("unknown", x), b)).Count().Is(0);
    }

    [Test]
    public void Clause_Errors()
    {
        var engine = new PrologEngine();
        var b = new Var("B");
        Assert.Throws<PrologException>(() => engine.Solve(C("clause", new Var("H"), b)).ToList()).IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("clause", I(1), b)).ToList()).IsError(C("type_error", A("callable"), I(1)));
        Assert.Throws<PrologException>(() => engine.Solve(C("clause", A("true"), b)).ToList())
            .IsError(C("permission_error", A("access"), A("private_procedure"), C("/", A("true"), I(0))));
    }

    [Test]
    public void CurrentPredicate()
    {
        var engine = CreateEngineWithNumbers();
        engine.AddClause(C("q", I(1), I(2)));
        var (n, a) = (new Var("N"), new Var("A"));
        engine.Solve(C("current_predicate", C("/", A("p"), I(1)))).Count().Is(1);
        engine.Solve(C("current_predicate", C("/", A("true"), I(0)))).Count().Is(0);
        engine.Solve(C("current_predicate", C("/", n, a))).Select(s => (s[n], s[a])).Is((A("p"), I(1)), (A("q"), I(2)));
        Term[] notIndicators = [A("foo"), C("/", A("foo"), A("a")), C("/", I(42), I(1)), C("/", A("foo"), I(-1))];
        foreach (var pattern in notIndicators)
        {
            Assert.Throws<PrologException>(() => engine.Solve(C("current_predicate", pattern)).ToList())
                .IsError(C("type_error", A("predicate_indicator"), pattern));
        }
    }

    [Test]
    public void CurrentPredicate_FindsAPredicateWithNoClauses()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(And(C("dynamic", C("/", A("p"), I(1))), C("current_predicate", C("/", A("p"), I(1))))).Count().Is(1);
        engine.AddClause(C("q", I(1)));
        engine.Solve(And(C("retract", C("q", x)), C("current_predicate", C("/", A("q"), I(1))))).Count().Is(1);
        engine.Solve(And(C("abolish", C("/", A("q"), I(1))), C("current_predicate", C("/", A("q"), I(1))))).Count().Is(0);
    }
}

public class DynamicDeclarationTest
{
    [Test]
    public void Dynamic_MakesAnEmptyPredicateThatFails()
    {
        var engine = new PrologEngine();
        engine.Solve(C("dynamic", C("/", A("p"), I(1)))).Count().Is(1);
        engine.Solve(C("p", new Var("X"))).Count().Is(0);
        engine.Solve(C("dynamic", C(",", C("/", A("q"), I(0)), C("/", A("r"), I(2))))).Count().Is(1);
        engine.Solve(A("q")).Count().Is(0);
        engine.Solve(C("dynamic", Term.CreateList(C("/", A("s"), I(1))))).Count().Is(1);
        engine.Solve(C("s", I(1))).Count().Is(0);
    }

    [Test]
    public void Dynamic_KeepsExistingClauses()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("p", I(1)));
        engine.Solve(C("dynamic", C("/", A("p"), I(1)))).Count().Is(1);
        engine.Solve(C("p", I(1))).Count().Is(1);
    }

    [Test]
    public void Dynamic_Errors()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(C("dynamic", C("/", A("true"), I(0)))).ToList())
            .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("true"), I(0))));
        Assert.Throws<PrologException>(() => engine.Solve(C("dynamic", A("foo"))).ToList())
            .IsError(C("type_error", A("predicate_indicator"), A("foo")));
    }
}
