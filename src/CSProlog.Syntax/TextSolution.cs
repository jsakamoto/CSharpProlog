namespace CSProlog;

/// <summary>
/// One solution of a query written as Prolog text. It reads the values of the variables by their names.
/// </summary>
public sealed class TextSolution
{
    private readonly OperatorTable operators;
    private readonly IReadOnlyList<(string Name, Var Variable)> variables;

    internal TextSolution(OperatorTable operators, IReadOnlyList<(string Name, Var Variable)> variables, Solution solution)
    {
        this.operators = operators;
        this.variables = variables;
        this.Solution = solution;
        this.VariableNames = [.. variables.Select(pair => pair.Name).Where(name => !name.StartsWith('_'))];
    }

    /// <summary>
    /// Gets the value of a variable in the query by its name.
    /// </summary>
    /// <param name="variableName">The name of the variable, such as <c>X</c>.</param>
    public Term this[string variableName]
    {
        get
        {
            foreach (var (name, variable) in this.variables)
            {
                if (name == variableName)
                {
                    return this.Solution[variable];
                }
            }
            throw new KeyNotFoundException($"The query has no variable named '{variableName}'.");
        }
    }

    /// <summary>
    /// Gets the names of the variables in the query, in the order they appear. Names that start with an underscore are left out.
    /// </summary>
    public IReadOnlyList<string> VariableNames { get; }

    /// <summary>
    /// Gets the solution in the core form, which reads values by <see cref="Var"/> objects.
    /// </summary>
    public Solution Solution { get; }

    /// <summary>
    /// Returns the solution as Prolog text, such as <c>X = 1, Y = f(a)</c>, or <c>true</c> when there is nothing to show.
    /// </summary>
    public override string ToString()
    {
        var names = new Dictionary<Var, string>(ReferenceEqualityComparer.Instance);
        foreach (var (name, variable) in this.variables)
        {
            names[variable] = name;
        }
        var writer = new TermWriter(this.operators, WriteOptions.Writeq, names);
        var parts = new List<string>();
        foreach (var (name, variable) in this.variables)
        {
            var value = this.Solution[variable];
            if (name.StartsWith('_') || ReferenceEquals(value, variable))
            {
                continue;
            }
            parts.Add($"{name} = {writer.Format(value)}");
        }
        return parts.Count == 0 ? "true" : string.Join(", ", parts);
    }
}
