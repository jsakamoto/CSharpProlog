using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class EngineTest
{
    // Terms are immutable, so reading a solution keeps the parts that need no change instead of copying them.
    [Test]
    public void Solution_SharesTheUnchangedPartsOfTheTerm()
    {
        var engine = new PrologEngine();
        var (x, y) = (new Var("X"), new Var("Y"));
        var ground = C("f", A("a"), Term.CreateList(I(1), I(2)));
        engine.Solve(C("=", x, ground)).Single()[x].IsSameReferenceAs(ground);

        var rest = Term.CreateList(I(2), I(3));
        var value = engine.Solve(And(C("=", x, C(".", y, rest)), C("=", y, I(1)))).Single()[x].IsInstanceOf<Compound>();
        value.Is(Term.CreateList(I(1), I(2), I(3)));
        value.Arguments[1].IsSameReferenceAs(rest);
    }

    private static PrologEngine CreateEngineWithNumbers()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("num", I(1)));
        engine.AddClause(C("num", I(2)));
        engine.AddClause(C("num", I(3)));
        return engine;
    }

    [Test]
    public void Fact_GroundQuery()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("human", A("socrates")));

        engine.Solve(C("human", A("socrates"))).Count().Is(1);
        engine.Solve(C("human", A("r2d2"))).Count().Is(0);
    }

    [Test]
    public void Fact_AtomQuery()
    {
        var engine = new PrologEngine();
        engine.AddClause(A("sunny"));
        engine.Solve(A("sunny")).Count().Is(1);
    }

    [Test]
    public void Facts_AllSolutionsInOrder()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("human", A("socrates")));
        engine.AddClause(C("human", A("plato")));

        var x = new Var("X");
        engine.Solve(C("human", x)).Select(s => s[x]).Is(A("socrates"), A("plato"));
    }

    [Test]
    public void RuleClause()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("human", A("socrates")));
        var x = new Var("X");
        engine.AddClause(Rule(C("mortal", x), C("human", x)));

        engine.Solve(C("mortal", A("socrates"))).Count().Is(1);
        engine.Solve(C("mortal", A("r2d2"))).Count().Is(0);
        var who = new Var("Who");
        engine.Solve(C("mortal", who)).Select(s => s[who]).Is(A("socrates"));
    }

    [Test]
    public void Conjunction()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("parent", A("tom"), A("bob")));
        engine.AddClause(C("parent", A("bob"), A("ann")));
        engine.AddClause(C("parent", A("bob"), A("pat")));
        var (x, y, z) = (new Var("X"), new Var("Y"), new Var("Z"));
        engine.AddClause(Rule(C("grandparent", x, z), And(C("parent", x, y), C("parent", y, z))));

        var who = new Var("Who");
        engine.Solve(C("grandparent", A("tom"), who)).Select(s => s[who]).Is(A("ann"), A("pat"));
    }

    [Test]
    public void Solution_ResolvesNestedBindings()
    {
        var engine = new PrologEngine();
        var (x, y) = (new Var("X"), new Var("Y"));
        var query = And(C("=", x, C("f", y, A("b"))), C("=", y, Term.CreateList(A("a"), I(1))));

        var solution = engine.Solve(query).Single();
        solution[x].Is(C("f", Term.CreateList(A("a"), I(1)), A("b")));
        solution[y].Is(Term.CreateList(A("a"), I(1)));
    }

    [Test]
    public void Solution_UnboundVariable_IsVar()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        var solution = engine.Solve(C("=", x, x)).Single();
        solution[x].IsInstanceOf<Var>();
    }

    [Test]
    public void Solution_VariableNotInQuery_Throws()
    {
        var engine = new PrologEngine();
        var solution = engine.Solve(A("true")).Single();
        Assert.Throws<KeyNotFoundException>(() => _ = solution[new Var("X")]);
    }

    [Test]
    public void TrueFailFalse()
    {
        var engine = new PrologEngine();
        engine.Solve(A("true")).Count().Is(1);
        engine.Solve(A("fail")).Count().Is(0);
        engine.Solve(A("false")).Count().Is(0);
    }

    [Test]
    public void Unify()
    {
        var engine = new PrologEngine();
        engine.Solve(C("=", A("a"), A("a"))).Count().Is(1);
        engine.Solve(C("=", A("a"), A("b"))).Count().Is(0);
        engine.Solve(C("=", C("f", I(1)), C("f", I(1)))).Count().Is(1);
        engine.Solve(C("=", C("f", I(1)), C("f", I(2)))).Count().Is(0);
        engine.Solve(C("=", C("f", I(1)), C("g", I(1)))).Count().Is(0);
        engine.Solve(C("=", C("f", I(1)), C("f", I(1), I(2)))).Count().Is(0);
    }

    [Test]
    public void ClauseVariables_AreFreshForEachCall()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.AddClause(C("same", x, x));
        var (a, b) = (new Var("A"), new Var("B"));

        var solution = engine.Solve(And(C("same", a, I(1)), C("same", b, I(2)))).Single();
        solution[a].Is(I(1));
        solution[b].Is(I(2));
    }

    [Test]
    public void Cut_InQuery()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(And(C("num", x), A("!"))).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void Cut_RemovesLaterClauses()
    {
        var engine = new PrologEngine();
        engine.AddClause(Rule(C("c", I(1)), A("!")));
        engine.AddClause(C("c", I(2)));
        var x = new Var("X");
        engine.Solve(C("c", x)).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void Cut_IsLocalToItsClause()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.AddClause(Rule(C("first", x), And(C("num", x), A("!"))));
        engine.AddClause(Rule(C("test", x), C("first", x)));
        engine.AddClause(C("test", I(4)));

        engine.Solve(C("test", x)).Select(s => s[x]).Is(I(1), I(4));
    }

    [Test]
    public void VariableGoal_IsCalledWithItsValue()
    {
        var engine = CreateEngineWithNumbers();
        var g = new Var("G");
        engine.AddClause(Rule(C("call_it", g), g));
        var x = new Var("X");

        engine.Solve(C("call_it", C("num", x))).Select(s => s[x]).Is(I(1), I(2), I(3));
    }

    [Test]
    public void VariableGoal_CutInsideIsLocal()
    {
        var engine = CreateEngineWithNumbers();
        var g = new Var("G");
        engine.AddClause(Rule(C("call_it", g), g));
        var x = new Var("X");

        engine.Solve(And(C("num", x), C("call_it", A("!")))).Select(s => s[x]).Is(I(1), I(2), I(3));
    }

    [Test]
    public void UnknownPredicate_ThrowsExistenceError()
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologException>(() => engine.Solve(A("foo")).ToList());
        exception.IsError(C("existence_error", A("procedure"), C("/", A("foo"), I(0))));
    }

    [Test]
    public void UnboundGoal_ThrowsInstantiationError()
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologException>(() => engine.Solve(new Var("G")).ToList());
        exception.IsError(A("instantiation_error"));
    }

    [Test]
    public void IntegerGoal_ThrowsTypeError()
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologException>(() => engine.Solve(I(1)).ToList());
        exception.IsError(C("type_error", A("callable"), I(1)));
    }

    [Test]
    public void AddClause_InvalidClause_Throws()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.AddClause(new Var("X"))).IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.AddClause(I(1))).IsError(C("type_error", A("callable"), I(1)));
        Assert.Throws<PrologException>(() => engine.AddClause(Rule(A("p"), I(1)))).IsError(C("type_error", A("callable"), I(1)));
        Assert.Throws<ArgumentNullException>(() => engine.AddClause(null!));
    }

    [Test]
    public void AddClause_ToBuiltinPredicate_ThrowsPermissionError()
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologException>(() => engine.AddClause(A("true")));
        exception.IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("true"), I(0))));
    }

    [Test]
    public void Solve_Null_ThrowsImmediately()
    {
        var engine = new PrologEngine();
        Assert.Throws<ArgumentNullException>(() => engine.Solve(null!));
    }

    [Test]
    public void ClausesAddedDuringSolve_AreNotSeenByRunningCall()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        var results = new List<Term>();
        foreach (var solution in engine.Solve(C("num", x)))
        {
            results.Add(solution[x]);
            engine.AddClause(C("num", I(99)));
        }
        results.Is(I(1), I(2), I(3));
    }

    [Test]
    public void DeepRecursion_DoesNotOverflowTheStack()
    {
        var engine = new PrologEngine();
        var (x, t, underscore) = (new Var("X"), new Var("T"), new Var("_"));
        engine.AddClause(C("last", Term.CreateList(x), x));
        engine.AddClause(Rule(C("last", C(".", underscore, t), x), C("last", t, x)));
        var list = Term.CreateList([.. Enumerable.Range(1, 100_000).Select(n => (Term)new Integer(n))]);

        var result = new Var("R");
        engine.Solve(C("last", list, result)).Select(s => s[result]).First().Is(I(100_000));
    }

    [Test]
    public void LongListResult_DoesNotOverflowTheStack()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        var list = Term.CreateList([.. Enumerable.Range(1, 100_000).Select(n => (Term)new Integer(n))]);

        engine.Solve(C("=", x, list)).Single()[x].Is(list);
    }
}
