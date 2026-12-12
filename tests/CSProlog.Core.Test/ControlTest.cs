using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class ControlTest
{
    private static PrologEngine CreateEngineWithNumbers()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("num", I(1)));
        engine.AddClause(C("num", I(2)));
        engine.AddClause(C("num", I(3)));
        return engine;
    }

    private static Compound Or(Term left, Term right) => new(";", left, right);

    private static Compound IfThen(Term condition, Term then) => new("->", condition, then);

    [Test]
    public void Disjunction_GivesBothBranches()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(Or(C("=", x, I(1)), C("=", x, I(2)))).Select(s => s[x]).Is(I(1), I(2));
    }

    [Test]
    public void Disjunction_CutInBranchCutsTheClause()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.AddClause(Rule(C("t", x), Or(And(C("=", x, I(1)), A("!")), C("=", x, I(2)))));
        engine.AddClause(C("t", I(3)));
        engine.Solve(C("t", x)).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void Disjunction_CutAfterItCutsBothBranches()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.AddClause(Rule(C("t", x), And(Or(C("=", x, I(1)), C("=", x, I(2))), A("!"))));
        engine.Solve(C("t", x)).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void IfThenElse_ChoosesABranch()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(Or(IfThen(A("true"), C("=", x, A("a"))), C("=", x, A("b")))).Select(s => s[x]).Is(A("a"));
        engine.Solve(Or(IfThen(A("fail"), C("=", x, A("a"))), C("=", x, A("b")))).Select(s => s[x]).Is(A("b"));
    }

    [Test]
    public void IfThenElse_ConditionGivesOnlyItsFirstSolution()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(Or(IfThen(C("num", x), A("true")), A("true"))).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void IfThenElse_ThenBranchCanBacktrack()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(Or(IfThen(A("true"), C("num", x)), A("true"))).Select(s => s[x]).Is(I(1), I(2), I(3));
    }

    [Test]
    public void IfThen_WithoutElse()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(IfThen(A("fail"), A("true"))).Count().Is(0);
        engine.Solve(IfThen(C("num", x), A("true"))).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void IfThenElse_CutInConditionIsLocal()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.AddClause(Rule(C("t", x), Or(IfThen(And(A("!"), A("fail")), A("true")), C("=", x, A("else")))));
        engine.AddClause(C("t", A("other")));
        engine.Solve(C("t", x)).Select(s => s[x]).Is(A("else"), A("other"));
    }

    [Test]
    public void IfThenElse_CutInBranchesCutsTheClause()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.AddClause(Rule(C("t", x), Or(IfThen(A("true"), And(A("!"), C("=", x, I(1)))), A("true"))));
        engine.AddClause(C("t", I(2)));
        engine.AddClause(Rule(C("u", x), Or(IfThen(A("fail"), A("true")), And(A("!"), C("=", x, I(1))))));
        engine.AddClause(C("u", I(2)));

        engine.Solve(C("t", x)).Select(s => s[x]).Is(I(1));
        engine.Solve(C("u", x)).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void Negation()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(C("\\+", A("fail"))).Count().Is(1);
        engine.Solve(C("\\+", A("true"))).Count().Is(0);
        engine.Solve(And(C("\\+", C("=", x, I(1))), A("true"))).Count().Is(0);
        engine.Solve(C("\\+", C("\\+", C("=", x, I(1))))).Single()[x].IsInstanceOf<Var>();
    }

    [Test]
    public void Not_IsNegation()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(C("not", A("fail"))).Count().Is(1);
        engine.Solve(C("not", A("true"))).Count().Is(0);
        engine.Solve(C("not", C("num", I(4)))).Count().Is(1);
        engine.Solve(C("not", C("=", x, I(1)))).Count().Is(0);
        engine.Solve(C("not", C("not", C("=", x, I(1))))).Single()[x].IsInstanceOf<Var>();
    }

    [Test]
    public void Not_CutInsideIsLocal()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(And(C("num", x), C("not", And(A("!"), A("fail"))))).Select(s => s[x]).Is(I(1), I(2), I(3));
    }

    [Test]
    public void Repeat_SucceedsOnEveryRedo()
    {
        var engine = new PrologEngine();
        engine.Solve(A("repeat")).Take(5).Count().Is(5);
    }

    [Test]
    public void Repeat_LoopEndsWithACut()
    {
        var engine = new PrologEngine();
        var (n, m, l) = (new Var("N"), new Var("M"), new Var("L"));
        engine.AddClause(C("counter", I(0)));
        // repeat, retract(counter(N)), M is N + 1, assertz(counter(M)), M >= 3, !
        var loop = And(A("repeat"), And(C("retract", C("counter", n)), And(C("is", m, C("+", n, I(1))), And(C("assertz", C("counter", m)), And(C(">=", m, I(3)), A("!"))))));
        engine.Solve(loop).Single()[m].Is(I(3));
        engine.Solve(C("findall", n, C("counter", n), l)).Single()[l].Is(Term.CreateList(I(3)));
    }

    [Test]
    public void Call_AddsArguments()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(C("call", C("num", x))).Select(s => s[x]).Is(I(1), I(2), I(3));
        engine.Solve(C("call", A("num"), x)).Select(s => s[x]).Is(I(1), I(2), I(3));
        engine.Solve(C("call", A("="), x, A("a"))).Single()[x].Is(A("a"));
        engine.Solve(C("call", C("=", x), A("a"))).Single()[x].Is(A("a"));
    }

    [Test]
    public void Call_CutInsideIsLocal()
    {
        var engine = CreateEngineWithNumbers();
        var x = new Var("X");
        engine.Solve(And(C("num", x), C("call", A("!")))).Select(s => s[x]).Is(I(1), I(2), I(3));
        engine.Solve(C("call", And(C("num", x), A("!")))).Select(s => s[x]).Is(I(1));
    }

    [Test]
    public void Call_Errors()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(C("call", new Var("G"))).ToList()).IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("call", I(1))).ToList()).IsError(C("type_error", A("callable"), I(1)));
        Assert.Throws<PrologException>(() => engine.Solve(C("call", I(1), A("a"))).ToList()).IsError(C("type_error", A("callable"), I(1)));
    }

    [Test]
    public void ControlConstructs_CannotBeRedefined()
    {
        var engine = new PrologEngine();
        foreach (var head in new[] { C(";", A("a"), A("b")), C("->", A("a"), A("b")), C("\\+", A("a")), C("not", A("a")), C("call", A("a")), C("catch", A("a"), A("b"), A("c")) })
        {
            Assert.Throws<PrologException>(() => engine.AddClause(head))
                .IsError(C("permission_error", A("modify"), A("static_procedure"), C("/", A(head.Name), I(head.Arguments.Count))));
        }
    }
}
