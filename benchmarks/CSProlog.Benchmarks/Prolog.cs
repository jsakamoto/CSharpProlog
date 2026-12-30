namespace CSProlog.Benchmarks;

internal static class Prolog
{
    public static PrologEngine Load(string program)
    {
        var engine = new PrologEngine();
        engine.Consult(program);
        return engine;
    }

    // A failing goal would be measured as a very fast one, so it stops the benchmark instead.
    public static void SolveOnce(this PrologEngine engine, Term goal)
    {
        if (!engine.Solve(goal).Any())
        {
            throw new InvalidOperationException($"The goal failed: {goal}");
        }
    }
}
