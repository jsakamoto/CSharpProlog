namespace CSProlog.Syntax.Test;

public class TextQueryTest
{
    [Test]
    public void Solution_ReadsByVariableName()
    {
        var engine = new PrologEngine();
        var solution = engine.Solve("X = f(Y), Y = 1.").Single();
        solution["X"].Is(new Compound("f", new Integer(1)));
        solution["Y"].Is(new Integer(1));
        solution.VariableNames.Is("X", "Y");
        Assert.Throws<KeyNotFoundException>(() => _ = solution["Z"]);
    }

    [Test]
    public void Solution_HidesVariablesStartingWithUnderscore()
    {
        var engine = new PrologEngine();
        engine.Solve("_Hidden = 1, X = 2.").Single().VariableNames.Is("X");
    }

    [Test]
    public void Solution_ToString()
    {
        var engine = new PrologEngine();
        engine.Solve("X = 1 + 2, Y = 'a b'.").Single().ToString().Is("X = 1+2, Y = 'a b'");
        engine.Solve("true.").Single().ToString().Is("true");
        engine.Solve("X = X.").Single().ToString().Is("true");
        engine.Solve("X = Y.").Single().ToString().Is("X = Y");
        engine.Solve("length(L, 2).").First().ToString().Is("L = [_G1,_G2]");
    }

    [Test]
    public async Task SolveAsync()
    {
        var engine = new PrologEngine();
        var values = new List<string>();
        await foreach (var solution in engine.SolveAsync("between(1, 3, X)."))
        {
            values.Add(solution.ToString());
        }
        values.Is("X = 1", "X = 2", "X = 3");
    }

    [Test]
    public void OperatorTable_IsPerEngine()
    {
        var engine1 = new PrologEngine();
        var engine2 = new PrologEngine();
        engine1.Solve("op(700, xfx, likes).").Count().Is(1);
        engine1.Solve("X = (a likes b).").Count().Is(1);
        Assert.Throws<PrologSyntaxException>(() => engine2.Solve("X = (a likes b)."));
    }

    [Test]
    public void Op_Errors()
    {
        var engine = new PrologEngine();
        ErrorFormal(engine, "op(1201, xfx, foo).").Is("domain_error(operator_priority, 1201)");
        ErrorFormal(engine, "op(700, abc, foo).").Is("domain_error(operator_specifier, abc)");
        ErrorFormal(engine, "op(700, xfx, ',').").Is("permission_error(modify, operator, ',')");
        ErrorFormal(engine, "op(X, xfx, foo).").Is("instantiation_error");
    }

    [Test]
    public void CurrentOp()
    {
        var engine = new PrologEngine();
        engine.Solve("current_op(P, T, mod).").Single().ToString().Is("P = 400, T = yfx");
        engine.Solve("current_op(200, xfy, Op).").Select(s => s["Op"].ToString()).Contains("^").IsTrue();
    }

    [TestCase("current_op(1201, xfx, foo).", "domain_error(operator_priority, 1201)")]
    [TestCase("current_op(-1, xfx, foo).", "domain_error(operator_priority, -1)")]
    [TestCase("current_op(a, xfx, foo).", "domain_error(operator_priority, a)")]
    [TestCase("current_op(P, abc, foo).", "domain_error(operator_specifier, abc)")]
    [TestCase("current_op(P, 1, foo).", "domain_error(operator_specifier, 1)")]
    [TestCase("current_op(P, T, 1).", "type_error(atom, 1)")]
    public void CurrentOp_Errors(string query, string formal)
    {
        ErrorFormal(new PrologEngine(), query).Is(formal);
    }

    private static string ErrorFormal(PrologEngine engine, string query)
    {
        var exception = Assert.Throws<PrologException>(() => engine.Solve(query).ToList())!;
        return exception.ErrorTerm.IsInstanceOf<Compound>().Arguments[0].ToString();
    }
}
