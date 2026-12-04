namespace CSProlog;

/// <summary>
/// One solution of a query, which holds the values of the variables in the query.
/// </summary>
public sealed class Solution
{
    private readonly IReadOnlyDictionary<Var, Term> values;

    internal Solution(IReadOnlyDictionary<Var, Term> values) => this.values = values;

    /// <summary>
    /// Gets the value of a variable in the query. An unbound variable gives a variable.
    /// </summary>
    /// <param name="variable">A variable that appears in the query.</param>
    public Term this[Var variable] => this.values[variable];
}
