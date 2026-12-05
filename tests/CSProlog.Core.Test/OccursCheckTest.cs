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
        var (n, x) = (new Var("N"), new Var("X"));

        // The second answer exists only when X = f(X) fails, that is, when the occurs check is on.
        var query = And(C("between", I(1), I(2), n), C(";", C("->", C("==", n, I(1)), A("true")), C("\\+", C("=", x, C("f", x)))));
        var answers = new List<Term>();
        foreach (var solution in engine.Solve(query))
        {
            answers.Add(solution[n]);
            engine.OccursCheck = true;
        }
        answers.Is(I(1), I(2));
    }

    [Test]
    public void WithoutPropertyChange_TheRunningQueryKeepsTheOccursCheckOff()
    {
        var engine = new PrologEngine();
        var (n, x) = (new Var("N"), new Var("X"));
        var query = And(C("between", I(1), I(2), n), C(";", C("->", C("==", n, I(1)), A("true")), C("\\+", C("=", x, C("f", x)))));
        engine.Solve(query).Select(s => s[n]).Is(I(1));
    }
}

public class PrologFlagTest
{
    [Test]
    public void DefinedFlags_BelongToOneEngine_AndAreListedInOrder()
    {
        var engine = new PrologEngine();
        var other = new PrologEngine();
        Term value = A("one");
        engine.DefineFlag("test_first", () => value, newValue =>
        {
            value = newValue;
            return true;
        });
        engine.DefineFlag("test_second", () => A("fixed"));

        var (f, v) = (new Var("F"), new Var("V"));
        engine.Solve(C("current_prolog_flag", f, v)).Select(s => s[f]).TakeLast(2).Is(A("test_first"), A("test_second"));
        engine.Solve(C("set_prolog_flag", A("test_first"), A("two"))).Count().Is(1);
        engine.Solve(C("current_prolog_flag", A("test_first"), v)).Single()[v].Is(A("two"));

        Assert.Throws<PrologException>(() => other.Solve(C("current_prolog_flag", A("test_first"), v)).ToList())
            .IsError(C("domain_error", A("prolog_flag"), A("test_first")));
    }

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
