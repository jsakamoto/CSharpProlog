namespace CSProlog;

/// <summary>
/// One operator definition, such as <c>op(500, yfx, +)</c>.
/// </summary>
internal readonly record struct OperatorDefinition(int Priority, string Type)
{
    // The highest priorities of the left and right arguments.
    public (int Left, int Right) ArgumentPriorities => this.Type switch
    {
        "xfx" => (this.Priority - 1, this.Priority - 1),
        "xfy" => (this.Priority - 1, this.Priority),
        "yfx" => (this.Priority, this.Priority - 1),
        "fy" or "yf" => (this.Priority, this.Priority),
        _ => (this.Priority - 1, this.Priority - 1),
    };
}

/// <summary>
/// The operators of one engine. <c>op/3</c> changes it, so it is kept per engine.
/// </summary>
internal sealed class OperatorTable
{
    private readonly Dictionary<string, OperatorDefinition> prefix = [];
    private readonly Dictionary<string, OperatorDefinition> infix = [];
    private readonly Dictionary<string, OperatorDefinition> postfix = [];

    public OperatorTable()
    {
        this.Add(1200, "xfx", ":-", "-->");
        this.Add(1200, "fx", ":-", "?-");
        this.Add(1150, "fx", "dynamic", "discontiguous", "initialization");
        this.Add(1100, "xfy", ";", "|");
        this.Add(1050, "xfy", "->");
        this.Add(1000, "xfy", ",");
        this.Add(900, "fy", "\\+");
        this.Add(700, "xfx", "=", "\\=", "==", "\\==", "@<", "@>", "@=<", "@>=", "=..", "is", "=:=", "=\\=", "<", ">", "=<", ">=");
        this.Add(600, "xfy", ":");
        this.Add(500, "yfx", "+", "-", "/\\", "\\/", "xor");
        this.Add(400, "yfx", "*", "/", "//", "rem", "mod", "div", "<<", ">>");
        this.Add(200, "xfx", "**");
        this.Add(200, "xfy", "^");
        this.Add(200, "fy", "-", "+", "\\");
    }

    public static bool IsPrefixType(string type) => type is "fx" or "fy";

    public static bool IsInfixType(string type) => type is "xfx" or "xfy" or "yfx";

    public static bool IsPostfixType(string type) => type is "xf" or "yf";

    public OperatorDefinition? Prefix(string name) => this.prefix.TryGetValue(name, out var definition) ? definition : null;

    public OperatorDefinition? Infix(string name) => this.infix.TryGetValue(name, out var definition) ? definition : null;

    public OperatorDefinition? Postfix(string name) => this.postfix.TryGetValue(name, out var definition) ? definition : null;

    public bool IsOperator(string name) => this.prefix.ContainsKey(name) || this.infix.ContainsKey(name) || this.postfix.ContainsKey(name);

    public int MaxPriority(string name)
        => Math.Max(this.Prefix(name)?.Priority ?? 0, Math.Max(this.Infix(name)?.Priority ?? 0, this.Postfix(name)?.Priority ?? 0));

    public bool HasInfixOrPostfix(string name, string type)
        => IsInfixType(type) ? this.postfix.ContainsKey(name) : IsPostfixType(type) && this.infix.ContainsKey(name);

    // Priority 0 removes the operator.
    public void Add(int priority, string type, params string[] names)
    {
        var table = IsPrefixType(type) ? this.prefix : IsInfixType(type) ? this.infix : this.postfix;
        foreach (var name in names)
        {
            if (priority == 0)
            {
                table.Remove(name);
            }
            else
            {
                table[name] = new(priority, type);
            }
        }
    }

    public IEnumerable<(string Name, OperatorDefinition Definition)> All()
        => this.prefix.Concat(this.infix).Concat(this.postfix).Select(pair => (pair.Key, pair.Value)).ToList();
}
