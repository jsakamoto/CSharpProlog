using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class OccursCheckTest
{
    [Test]
    public void OffByDefault()
    {
        var engine = new PrologEngine();
        engine.OccursCheck.IsFalse();
        var x = new Var("X");
        engine.Solve(C("\\+", C("=", x, C("f", x)))).Count().Is(0);
        engine.Solve(C("current_prolog_flag", A("occurs_check"), A("false"))).Count().Is(1);
    }

    [Test]
    public void Property_TurnsItOn()
    {
        var engine = new PrologEngine { OccursCheck = true };
        var (x, y) = (new Var("X"), new Var("Y"));
        engine.Solve(C("=", x, C("f", x))).Count().Is(0);
        engine.Solve(C("=", x, C("f", y))).Count().Is(1);
        engine.AddClause(C("p", x, C("f", x)));
        engine.Solve(C("p", y, y)).Count().Is(0);
        engine.Solve(C("current_prolog_flag", A("occurs_check"), A("true"))).Count().Is(1);
    }

    [Test]
    public void Flag_TakesEffectRightAway()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        engine.Solve(And(C("set_prolog_flag", A("occurs_check"), A("true")), C("=", x, C("f", x)))).Count().Is(0);
        engine.OccursCheck.IsTrue();
        engine.Solve(C("set_prolog_flag", A("occurs_check"), A("false"))).Count().Is(1);
        engine.OccursCheck.IsFalse();
    }

    [Test]
    public void PropertyChange_TakesEffectInARunningQuery()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        var answers = 0;
        foreach (var _ in engine.Solve(C("between", I(1), I(2), new Var("N"))))
        {
            engine.OccursCheck = true;
            answers++;
        }
        answers.Is(2);
        engine.Solve(C("=", x, C("f", x))).Count().Is(0);
    }
}

public class PrologFlagTest
{
    [Test]
    public void CurrentPrologFlag()
    {
        var engine = new PrologEngine();
        engine.Solve(C("current_prolog_flag", A("bounded"), A("false"))).Count().Is(1);
        var (f, v) = (new Var("F"), new Var("V"));
        engine.Solve(C("current_prolog_flag", f, v)).Select(s => s[f]).Contains(A("occurs_check")).IsTrue();
        Assert.Throws<PrologException>(() => engine.Solve(C("current_prolog_flag", A("no_such_flag"), v)).ToList())
            .IsError(C("domain_error", A("prolog_flag"), A("no_such_flag")));
    }

    [Test]
    public void SetPrologFlag_Errors()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologException>(() => engine.Solve(C("set_prolog_flag", new Var("F"), A("true"))).ToList())
            .IsError(A("instantiation_error"));
        Assert.Throws<PrologException>(() => engine.Solve(C("set_prolog_flag", A("foo"), A("true"))).ToList())
            .IsError(C("domain_error", A("prolog_flag"), A("foo")));
        Assert.Throws<PrologException>(() => engine.Solve(C("set_prolog_flag", A("occurs_check"), A("maybe"))).ToList())
            .IsError(C("domain_error", A("flag_value"), C("+", A("occurs_check"), A("maybe"))));
        Assert.Throws<PrologException>(() => engine.Solve(C("set_prolog_flag", A("bounded"), A("true"))).ToList())
            .IsError(C("permission_error", A("modify"), A("flag"), A("bounded")));
    }
}
