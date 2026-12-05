namespace CSProlog.Cli;

/// <summary>
/// The exception that <c>halt/0</c> and <c>halt/1</c> throw to end the CLI. It is not a Prolog error, so <c>catch/3</c> does not catch it.
/// </summary>
internal sealed class HaltException(int exitCode) : Exception($"halt({exitCode})")
{
    public int ExitCode { get; } = exitCode;
}

/// <summary>
/// Predicates that only the CLI has, because they use the file system or end the process.
/// </summary>
internal static class CliBuiltins
{
    public static void Register(PrologEngine engine)
    {
        engine.DefineDeterministicPredicate("consult", 1, static (context, arguments) => ConsultAll(context, arguments[0]));
        engine.DefineDeterministicPredicate(".", 2, static (context, arguments) => ConsultAll(context, new Compound(".", arguments[0], arguments[1])));
        engine.DefineDeterministicPredicate("halt", 0, static (_, _) => throw new HaltException(0));
        engine.DefineDeterministicPredicate("halt", 1, static (context, arguments) => context.Resolve(arguments[0]) switch
        {
            Integer code => throw new HaltException((int)code.Value),
            Var => throw PrologErrors.InstantiationError(),
            var other => throw PrologErrors.TypeError("integer", context.ResolveDeep(other)),
        });
    }

    // Reads the file and consults it. A name without an extension also tries ".pl".
    public static void ConsultFile(PrologEngine engine, string name)
    {
        var path = Path.GetFullPath(name);
        if (!File.Exists(path) && Path.GetExtension(path) == "" && File.Exists(path + ".pl"))
        {
            path += ".pl";
        }
        if (!File.Exists(path))
        {
            throw new PrologException(new Compound("error", new Compound("existence_error", new Atom("source_sink"), new Atom(name)), new Var("_")));
        }
        engine.Consult(File.ReadAllText(path));
    }

    // consult(File), consult([File, ...]), and [File, ...].
    private static bool ConsultAll(PredicateContext context, Term files)
    {
        var resolved = context.Resolve(files);
        IEnumerable<Term> names = resolved is Compound { IsListCell: true } ? ListShape.RequireProper(context, resolved) : [resolved];
        foreach (var item in names)
        {
            var name = context.Resolve(item) switch
            {
                Atom atom => atom.Name,
                Var => throw PrologErrors.InstantiationError(),
                var other => throw PrologErrors.TypeError("atom", context.ResolveDeep(other)),
            };
            ConsultFile(context.Engine, name);
        }
        return true;
    }
}
