namespace CSProlog;

/// <summary>
/// The shape of a term in a clause, made once when the clause is added. A call follows it,
/// so that it builds only the terms that it needs.
/// </summary>
internal closed class ClausePattern;

/// <summary>
/// A term without variables, which all calls share.
/// </summary>
internal sealed class ConstantPattern(Term term) : ClausePattern
{
    public Term Term { get; } = term;
}

/// <summary>
/// A variable of the clause, by its index in the clause.
/// </summary>
internal sealed class VariablePattern(int index) : ClausePattern
{
    public int Index { get; } = index;
}

/// <summary>
/// A compound term that has a variable somewhere inside.
/// </summary>
internal sealed class CompoundPattern(string name, ClausePattern[] arguments) : ClausePattern
{
    public string Name { get; } = name;

    public ClausePattern[] Arguments { get; } = arguments;
}
