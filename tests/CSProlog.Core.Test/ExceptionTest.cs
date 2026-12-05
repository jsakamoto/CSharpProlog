using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class ExceptionTest
{
    private static Compound Catch(Term goal, Term catcher, Term recovery) => new("catch", goal, catcher, recovery);

    private static Compound Throw(Term ball) => new("throw", ball);

    private static PrologEngine CreateEngineWithNumbers()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("num", I(1)));
        engine.AddClause(C("num", I(2)));
        engine.AddClause(C("num", I(3)));
        return engine;
    }

    [Test]
    public void Catch_UnifiesTheBall()
    {
        var engine = new PrologEngine();
        var e = new Var("E");
        engine.Solve(Catch(Throw(A("my")), e, A("true"))).Single()[e].Is(A("my"));
    }

    [Test]
    public void Catch_RunsRecovery()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(Catch(Throw(A("a")), A("a"), C("=", x, A("recovered")))).Single()[x].Is(A("recovered"));
    }

    [Test]
    public void Catch_NotMatching_Propagates()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(Catch(Throw(A("a")), A("b"), A("true"))).ToList())
            .ErrorTerm.Is(A("a"));
    }

    [Test]
    public void Catch_Nested()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        var query = Catch(Catch(Throw(A("a")), A("b"), A("true")), A("a"), C("=", x, A("caught")));
        engine.Solve(query).Single()[x].Is(A("caught"));
    }

    [Test]
    public void Catch_UndoesBindingsOfTheGoal()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(Catch(And(C("=", x, I(1)), Throw(A("oops"))), A("oops"), A("true"))).Single()[x].IsInstanceOf<Var>();
    }

    [Test]
    public void Catch_BallIsCopiedWithItsBindings()
    {
        var engine = new PrologEngine();
        var (x, y, b) = (new Var("X"), new Var("Y"), new Var("B"));
        var goal = And(C("=", x, C("f", y)), And(C("=", y, I(1)), Throw(x)));
        engine.Solve(Catch(goal, b, A("true"))).Single()[b].Is(C("f", I(1)));
    }

    [Test]
    public void Catch_BuiltinErrors()
    {
        var engine = new PrologEngine();
        var pi = new Var("PI");
        var catcher = C("error", C("existence_error", A("procedure"), pi), new Var("_"));
        engine.Solve(Catch(A("undefined_thing"), catcher, A("true"))).Single()[pi].Is(C("/", A("undefined_thing"), I(0)));

        var instantiation = C("error", A("instantiation_error"), new Var("_"));
        engine.Solve(Catch(Throw(new Var("Ball")), instantiation, A("true"))).Count().Is(1);
    }

    [Test]
    public void Catch_GoalCanBacktrack()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(Catch(C("num", x), new Var("_"), A("true"))).Select(s => s[x]).Is(I(1), I(2), I(3));
    }

    [Test]
    public void Catch_CutInsideIsLocal()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(Catch(And(C("num", x), A("!")), new Var("_"), A("true"))).Select(s => s[x]).Is(I(1));
        engine.Solve(And(C("num", x), Catch(A("!"), new Var("_"), A("true")))).Select(s => s[x]).Is(I(1), I(2), I(3));
    }

    [Test]
    public void Catch_DoesNotCatchAfterTheGoalHasExited()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        Assert.Throws<PrologException>(() => engine.Solve(And(Catch(A("true"), new Var("_"), A("true")), Throw(A("x")))).ToList())
            .ErrorTerm.Is(A("x"));
        Assert.Throws<PrologException>(() => engine.Solve(And(Catch(C("num", x), new Var("_"), A("true")), Throw(A("x")))).ToList())
            .ErrorTerm.Is(A("x"));
    }

    [Test]
    public void Catch_ErrorWhenBacktrackingIntoABuiltin()
    {
        var engine = new PrologEngine();
        engine.DefineNondeterministicPredicate("boom_later", 0, BoomLater);
        engine.Solve(Catch(And(A("boom_later"), A("fail")), A("oops"), A("true"))).Count().Is(1);

        static IEnumerable<bool> BoomLater(PredicateContext context, IReadOnlyList<Term> arguments)
        {
            yield return true;
            throw new PrologException(new Atom("oops"));
        }
    }

    [Test]
    public void Catch_AroundNegationAndIfThenElse()
    {
        var engine = new PrologEngine();
        engine.Solve(Catch(C("\\+", Throw(A("x"))), A("x"), A("true"))).Count().Is(1);
        engine.Solve(Catch(C("->", Throw(A("x")), A("true")), A("x"), A("true"))).Count().Is(1);
        engine.Solve(Catch(C("once", Throw(A("x"))), A("x"), A("true"))).Count().Is(1);
    }

    [Test]
    public void Throw_UncaughtBallIsResolved()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        Assert.Throws<PrologException>(() => engine.Solve(And(C("=", x, C("f", A("foo"))), Throw(x))).ToList())
            .ErrorTerm.Is(C("f", A("foo")));
    }
}
