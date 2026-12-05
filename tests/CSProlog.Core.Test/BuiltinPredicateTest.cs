using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class BuiltinPredicateTest
{
    [Test]
    public void Deterministic_Succeeds()
    {
        var engine = new PrologEngine();
        engine.DefineDeterministicPredicate("is_one", 1, (context, arguments) => context.Unify(arguments[0], I(1)));
        var x = new Var("X");

        engine.Solve(C("is_one", x)).Select(s => s[x]).Is(I(1));
        engine.Solve(C("is_one", I(2))).Count().Is(0);
    }

    [Test]
    public void Deterministic_SeesResolvedArguments()
    {
        var engine = new PrologEngine();
        engine.DefineDeterministicPredicate("is_atom", 1, (context, arguments) => context.Resolve(arguments[0]) is Atom);
        var x = new Var("X");

        engine.Solve(And(C("=", x, A("a")), C("is_atom", x))).Count().Is(1);
        engine.Solve(And(C("=", x, I(1)), C("is_atom", x))).Count().Is(0);
    }

    [Test]
    public void Deterministic_FailedUnifyLeavesNoBindings()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.DefineDeterministicPredicate("try_twice", 1, (context, arguments) =>
            !context.Unify(C("f", arguments[0], A("a")), C("f", I(1), A("b")))
            && context.Unify(arguments[0], I(2)));

        engine.Solve(C("try_twice", x)).Select(s => s[x]).Is(I(2));
    }

    [Test]
    public void Nondeterministic_GivesEachSolution()
    {
        var engine = new PrologEngine();
        engine.DefineNondeterministicPredicate("pick", 1, Pick);
        var x = new Var("X");

        engine.Solve(C("pick", x)).Select(s => s[x]).Is(I(1), I(2), I(3));
        engine.Solve(C("pick", I(2))).Count().Is(1);

        static IEnumerable<bool> Pick(PredicateContext context, IReadOnlyList<Term> arguments)
        {
            for (var i = 1; i <= 3; i++)
            {
                yield return context.Unify(arguments[0], new Integer(i));
            }
        }
    }

    [Test]
    public void Nondeterministic_IsDisposedByCut()
    {
        var engine = new PrologEngine();
        var tracker = new Tracker();
        engine.DefineNondeterministicPredicate("track", 1, tracker.Run);
        var x = new Var("X");

        engine.Solve(And(C("track", x), A("!"))).Select(s => s[x]).Is(I(1));
        tracker.Disposed.IsTrue();
    }

    [Test]
    public void Nondeterministic_IsDisposedWhenEnumerationStopsEarly()
    {
        var engine = new PrologEngine();
        var tracker = new Tracker();
        engine.DefineNondeterministicPredicate("track", 1, tracker.Run);
        var x = new Var("X");

        engine.Solve(C("track", x)).First()[x].Is(I(1));
        tracker.Disposed.IsTrue();
    }

    [Test]
    public void Expanding_RunsTheGoalItGives()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("num", I(1)));
        engine.AddClause(C("num", I(2)));
        engine.DefineExpandingPredicate("my_call", 1, (context, arguments) => arguments[0]);
        var x = new Var("X");

        engine.Solve(C("my_call", C("num", x))).Select(s => s[x]).Is(I(1), I(2));
        engine.Solve(And(C("num", x), C("my_call", A("!")))).Select(s => s[x]).Is(I(1), I(2));
    }

    [Test]
    public void DefinePredicate_Twice_Throws()
    {
        var engine = new PrologEngine();
        engine.DefineDeterministicPredicate("p", 1, (_, _) => true);
        Assert.Throws<InvalidOperationException>(() => engine.DefineDeterministicPredicate("p", 1, (_, _) => true));
        Assert.Throws<InvalidOperationException>(() => engine.DefineDeterministicPredicate("true", 0, (_, _) => true));
    }

    [Test]
    public void DefinePredicate_OverUserClauses_Throws()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("p", I(1)));
        Assert.Throws<InvalidOperationException>(() => engine.DefineDeterministicPredicate("p", 1, (_, _) => true));
    }

    [Test]
    public void AddClause_ToDefinedPredicate_ThrowsPermissionError()
    {
        var engine = new PrologEngine();
        engine.DefineDeterministicPredicate("p", 1, (_, _) => true);
        Assert.Throws<PrologException>(() => engine.AddClause(C("p", I(1))))
            .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A("p"), I(1))));
    }

    [Test]
    public void PrologException_FromPredicate_ComesOutOfSolve()
    {
        var engine = new PrologEngine();
        var errorTerm = C("error", A("my_error"), new Var("_"));
        engine.DefineDeterministicPredicate("boom", 0, (_, _) => throw new PrologException(errorTerm));

        Assert.Throws<PrologException>(() => engine.Solve(A("boom")).ToList()).ErrorTerm.IsSameReferenceAs(errorTerm);
    }

    private sealed class Tracker
    {
        public bool Disposed { get; private set; }

        public IEnumerable<bool> Run(PredicateContext context, IReadOnlyList<Term> arguments)
        {
            try
            {
                for (var i = 1; i <= 3; i++)
                {
                    yield return context.Unify(arguments[0], new Integer(i));
                }
            }
            finally
            {
                this.Disposed = true;
            }
        }
    }
}
