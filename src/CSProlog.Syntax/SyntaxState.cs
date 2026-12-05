namespace CSProlog;

/// <summary>
/// What the syntax package keeps for each engine.
/// </summary>
internal sealed class SyntaxState
{
    public OperatorTable Operators { get; } = new();

    public TextWriter Output { get; set; } = Console.Out;

    // The value of the double_quotes flag: "codes", "chars", or "atom".
    public string DoubleQuotes { get; set; } = "codes";

    // Gets the state of the engine. The first time, it adds the state and the predicates of the syntax package.
    public static SyntaxState Of(PrologEngine engine)
    {
        if (engine.TryGetState<SyntaxState>(out var state))
        {
            return state;
        }
        state = new SyntaxState();
        engine.AddState(state);
        SyntaxBuiltins.Register(engine);
        return state;
    }
}
