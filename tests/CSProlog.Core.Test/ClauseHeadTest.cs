using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class ClauseHeadTest
{
    [Test]
    public void VariableGoalInBody_KeepsCutInside()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        var g = new Var("G");
        engine.AddClause(C("q", I(1)));
        engine.AddClause(C("q", I(2)));
        engine.AddClause(Rule(C("conjunction", g, x), And(C("q", x), g)));
        engine.AddClause(Rule(C("disjunction", g, x), C(";", And(C("=", x, I(1)), g), C("=", x, I(2)))));

        var result = new Var("R");
        engine.Solve(C("conjunction", A("!"), result)).Select(s => s[result]).Is(I(1), I(2));
        engine.Solve(C("disjunction", A("!"), result)).Select(s => s[result]).Is(I(1), I(2));
    }

    [Test]
    public void FailedHead_LeavesNoBindings()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("p", A("x"), A("y"), A("first")));
        engine.AddClause(C("p", new Var("Z"), A("z"), A("second")));

        var a = new Var("A");
        var which = new Var("W");
        var solution = engine.Solve(C("p", a, A("z"), which)).Single();

        solution[which].Is(A("second"));
        solution[a].IsInstanceOf<Var>();
    }

    [Test]
    public void LongListWithVariablesInHead_DoesNotOverflowTheStack()
    {
        var engine = new PrologEngine();
        var variables = Term.CreateList([.. Enumerable.Range(0, 100_000).Select(i => (Term)new Var("X"))]);
        var numbers = Term.CreateList([.. Enumerable.Range(0, 100_000).Select(i => (Term)I(i))]);
        engine.AddClause(C("p", variables, variables));

        var result = new Var("R");
        engine.Solve(C("p", numbers, result)).Single()[result].Is(numbers);
        engine.Solve(C("p", result, numbers)).Single()[result].Is(numbers);
    }

    [Test]
    public void OccursCheck_AppliesToHead()
    {
        var engine = new PrologEngine { OccursCheck = true };
        var x = new Var("X");
        engine.AddClause(C("p", x, C("f", x)));

        var a = new Var("A");
        engine.Solve(C("p", a, a)).Any().IsFalse();
    }

    // Head matching skips the copy of the head, but must give the same result as copying the head and then unifying.
    [Test]
    public void TryEnter_IsTheSameAsRenameThenUnify()
    {
        var random = new Random(1);
        var engine = new PrologEngine();
        var successes = 0;
        for (var trial = 0; trial < 20_000; trial++)
        {
            var headVariables = new[] { new Var("X"), new Var("Y") };
            var goalVariables = new[] { new Var("A"), new Var("B") };
            var head = C("p", RandomTerm(random, headVariables, 2), RandomTerm(random, headVariables, 2));
            var goal = C("p", RandomTerm(random, goalVariables, 2), RandomTerm(random, goalVariables, 2));
            var clause = new Clause(head, C("b", headVariables[0], headVariables[1]));

            var expected = new Bindings(engine);
            var (renamedHead, renamedBody) = clause.Rename();
            var expectedSuccess = expected.Unify(goal, renamedHead);

            var actual = new Bindings(engine);
            var actualSuccess = clause.TryEnter(actual, goal, out var body);

            var message = $"{goal} against {head}";
            Assert.That(actualSuccess, Is.EqualTo(expectedSuccess), message);
            if (!expectedSuccess)
            {
                continue;
            }
            successes++;
            Assert.That(
                Describe(actual, C("r", goal, body!)),
                Is.EqualTo(Describe(expected, C("r", goal, renamedBody))),
                message);
        }
        successes.Is(n => n > 1_000);
    }

    private static Term RandomTerm(Random random, Var[] variables, int depth) => random.Next(depth > 0 ? 6 : 4) switch
    {
        0 => A("a"),
        1 => I(1),
        2 or 3 => variables[random.Next(variables.Length)],
        4 => C("f", RandomTerm(random, variables, depth - 1)),
        _ => C("g", RandomTerm(random, variables, depth - 1), RandomTerm(random, variables, depth - 1)),
    };

    // The term as text, with variables numbered by first appearance. A cyclic term is only reported as cyclic.
    private static string Describe(Bindings bindings, Term term)
    {
        var numbers = new Dictionary<Var, int>(ReferenceEqualityComparer.Instance);
        string Text(Term t) => t switch
        {
            Var variable => numbers.TryGetValue(variable, out var number) ? $"_{number}" : $"_{numbers[variable] = numbers.Count}",
            Compound compound => $"{compound.Name}({string.Join(",", compound.Arguments.Select(Text))})",
            _ => t.ToString()!,
        };
        try
        {
            return Text(bindings.ResolveDeep(term));
        }
        catch (PrologException)
        {
            return "cyclic";
        }
    }
}
