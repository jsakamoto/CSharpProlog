using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class ClauseIndexTest
{
    [Test]
    public void ClausesWithVariableFirstArgument_KeepTheirPlace()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("p", A("a"), I(1)));
        engine.AddClause(C("p", new Var("X"), I(2)));
        engine.AddClause(C("p", A("b"), I(3)));
        engine.AddClause(C("p", A("a"), I(4)));

        var r = new Var("R");
        engine.Solve(C("p", A("a"), r)).Select(s => s[r]).Is(I(1), I(2), I(4));
        engine.Solve(C("p", A("b"), r)).Select(s => s[r]).Is(I(2), I(3));
        engine.Solve(C("p", A("c"), r)).Select(s => s[r]).Is(I(2));
        engine.Solve(C("p", new Var("K"), r)).Select(s => s[r]).Is(I(1), I(2), I(3), I(4));
    }

    [Test]
    public void TermsOfDifferentKinds_AreDifferentKeys()
    {
        var engine = new PrologEngine();
        Term[] keys = [A("f"), A("1"), I(1), F(1.0), F(0.0), F(-0.0), C("f", A("x")), C("f", A("x"), A("y")), C("g", A("x"))];
        for (var i = 0; i < keys.Length; i++)
        {
            engine.AddClause(C("p", keys[i], I(i)));
        }

        var r = new Var("R");
        for (var i = 0; i < keys.Length; i++)
        {
            engine.Solve(C("p", keys[i], r)).Select(s => s[r]).Is(I(i));
        }
        engine.Solve(C("p", C("f", new Var("Z")), r)).Select(s => s[r]).Is(I(6));
    }

    [Test]
    public void RunningCall_DoesNotSeeLaterChanges()
    {
        var engine = new PrologEngine();
        engine.AddClause(C("p", A("a"), I(1)));
        engine.AddClause(C("p", A("a"), I(2)));

        var r = new Var("R");
        var results = new List<Term>();
        foreach (var solution in engine.Solve(C("p", A("a"), r)))
        {
            results.Add(solution[r]);
            engine.AddClause(C("p", A("a"), I(3)));
        }
        results.Is(I(1), I(2));
    }

    // The index is updated with every change, and must always give what a search of all clauses gives.
    [Test]
    public void AssertAndRetract_KeepTheIndexRight()
    {
        var random = new Random(1);
        var engine = new PrologEngine();
        Term[] keys = [A("a"), A("b"), I(1), C("f", I(1))];
        var model = new List<(Term? Key, Integer Value)>();   // a null key is a variable
        engine.DeclareDynamic(new PredicateIndicator("p", 2));

        for (var step = 0; step < 3_000; step++)
        {
            var key = random.Next(keys.Length + 1) is var k && k < keys.Length ? keys[k] : null;
            var clause = C("p", key ?? new Var("K"), I(step));
            switch (random.Next(4))
            {
                case 0:
                    engine.Solve(C("assertz", clause)).Any();
                    model.Add((key, I(step)));
                    break;
                case 1:
                    engine.Solve(C("asserta", clause)).Any();
                    model.Insert(0, (key, I(step)));
                    break;
                default:
                    if (model.Count > 0)
                    {
                        var target = random.Next(model.Count);
                        var (targetKey, value) = model[target];
                        engine.Solve(C("retract", C("p", targetKey ?? new Var("K"), value))).First();
                        model.RemoveAt(target);
                    }
                    break;
            }

            var r = new Var("R");
            foreach (var wanted in keys)
            {
                engine.Solve(C("p", wanted, r)).Select(s => s[r]).Is(model.Where(m => m.Key is null || m.Key.Equals(wanted)).Select(m => (Term)m.Value));
            }
        }
    }
}
