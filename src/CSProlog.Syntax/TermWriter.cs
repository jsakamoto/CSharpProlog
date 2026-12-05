using System.Text;

namespace CSProlog;

/// <summary>
/// Options for writing a term, as in <c>write_term/2</c>.
/// </summary>
internal readonly record struct WriteOptions(bool Quoted, bool IgnoreOps, bool NumberVars)
{
    public static WriteOptions Write => new(Quoted: false, IgnoreOps: false, NumberVars: true);

    public static WriteOptions Writeq => new(Quoted: true, IgnoreOps: false, NumberVars: true);

    public static WriteOptions Canonical => new(Quoted: true, IgnoreOps: true, NumberVars: false);
}

/// <summary>
/// Writes terms as Prolog text with operators. The text can be read back to the same term.
/// One writer gives the same name to the same unbound variable, such as <c>_G1</c>.
/// With <c>resolve</c>, it follows the bindings of a running query while it writes, so the term is not copied first.
/// </summary>
internal sealed class TermWriter(OperatorTable operators, WriteOptions options, IReadOnlyDictionary<Var, string>? variableNames = null, Func<Term, Term>? resolve = null)
{
    private readonly Dictionary<Var, string> generatedNames = [with(ReferenceEqualityComparer.Instance)];

    // The bound variables on the way from the top to the term being written. Meeting one again means the term is cyclic.
    private readonly HashSet<Var> expanding = [with(ReferenceEqualityComparer.Instance)];
    private StringBuilder builder = new();

    // Set after a prefix "-" or "+", so that a number that follows gets a space and is not read as a negative number.
    private bool spaceBeforeDigit;
    private bool spaceBeforeNext;

    public string Format(Term term, int maxPriority = 1200)
    {
        this.builder = new StringBuilder();
        this.spaceBeforeDigit = false;
        this.spaceBeforeNext = false;
        this.Write(term, maxPriority);
        return this.builder.ToString();
    }

    private void Emit(string text)
    {
        if (text.Length == 0)
        {
            return;
        }
        if (this.builder.Length > 0)
        {
            var last = this.builder[^1];
            var first = text[0];
            var glue = (IsSymbol(last) && IsSymbol(first))
                || (IsAlphanumeric(last) && IsAlphanumeric(first))
                || (this.spaceBeforeDigit && char.IsAsciiDigit(first))
                || this.spaceBeforeNext;
            if (glue)
            {
                this.builder.Append(' ');
            }
        }
        this.spaceBeforeDigit = false;
        this.spaceBeforeNext = false;
        this.builder.Append(text);
    }

    private static bool IsSymbol(char c) => Tokenizer.SymbolChars.Contains(c);

    private static bool IsAlphanumeric(char c) => char.IsLetterOrDigit(c) || c == '_';

    private string AtomText(string name) => options.Quoted ? TermFormatter.FormatAtomName(name) : name;

    private Term Resolve(Term term) => resolve is null ? term : resolve(term);

    // Marks a bound variable as being written, or throws type_error(acyclic_term) when it already is.
    private void Enter(Var variable)
    {
        if (!this.expanding.Add(variable))
        {
            throw PrologErrors.TypeError("acyclic_term", variable);
        }
    }

    private void Write(Term term, int maxPriority)
    {
        if (term is Var bound && this.Resolve(bound) is not Var)
        {
            this.Enter(bound);
            try
            {
                this.Write(this.Resolve(bound), maxPriority);
            }
            finally
            {
                this.expanding.Remove(bound);
            }
            return;
        }
        switch (this.Resolve(term))
        {
            case Var variable:
                this.Emit(this.NameOf(variable));
                break;
            case (Integer or Float) and var number:
                this.Emit(number.ToString());
                break;
            case Atom atom:
                this.WriteAtom(atom, maxPriority);
                break;
            case Compound compound:
                this.WriteCompound(compound, maxPriority);
                break;
        }
    }

    private string NameOf(Var variable)
    {
        if (variableNames is not null && variableNames.TryGetValue(variable, out var name))
        {
            return name;
        }
        if (!this.generatedNames.TryGetValue(variable, out name))
        {
            name = "_G" + (this.generatedNames.Count + 1);
            this.generatedNames.Add(variable, name);
        }
        return name;
    }

    private void WriteAtom(Atom atom, int maxPriority)
    {
        var text = this.AtomText(atom.Name);
        if (!options.IgnoreOps && operators.MaxPriority(atom.Name) > maxPriority)
        {
            this.Emit("(");
            this.Emit(text);
            this.Emit(")");
            return;
        }
        this.Emit(text);
    }

    private void WriteCompound(Compound compound, int maxPriority)
    {
        var arguments = compound.ArgumentSpan;
        if (compound.IsListCell)
        {
            this.WriteList(compound);
            return;
        }
        if (options.NumberVars && compound.Name == "$VAR" && arguments.Length == 1 && this.Resolve(arguments[0]) is Integer { Value.Sign: >= 0 } number && number.Value < int.MaxValue)
        {
            this.Emit(VariableName((int)number.Value));
            return;
        }
        if (options.NumberVars && compound.Name == "$VAR" && arguments.Length == 1 && this.Resolve(arguments[0]) is Atom { Name: "_" })
        {
            this.Emit("_");
            return;
        }
        if (!options.IgnoreOps)
        {
            if (compound.Name == "{}" && arguments.Length == 1)
            {
                this.Emit("{");
                this.Write(arguments[0], 1200);
                this.Emit("}");
                return;
            }
            if (arguments.Length == 2 && operators.Infix(compound.Name) is { } infix)
            {
                this.WriteInfix(compound, infix, maxPriority);
                return;
            }
            if (arguments.Length == 1 && operators.Prefix(compound.Name) is { } prefix)
            {
                this.WritePrefix(compound, prefix, maxPriority);
                return;
            }
            if (arguments.Length == 1 && operators.Postfix(compound.Name) is { } postfix)
            {
                this.WritePostfix(compound, postfix, maxPriority);
                return;
            }
        }
        this.Emit(this.AtomText(compound.Name));
        this.builder.Append('(');
        for (var i = 0; i < arguments.Length; i++)
        {
            if (i > 0)
            {
                this.builder.Append(',');
            }
            this.Write(arguments[i], 999);
        }
        this.builder.Append(')');
    }

    private void WriteInfix(Compound compound, OperatorDefinition definition, int maxPriority)
    {
        var open = definition.Priority > maxPriority;
        if (open)
        {
            this.Emit("(");
        }
        var (left, right) = definition.ArgumentPriorities;
        this.WriteOperand(compound.ArgumentSpan[0], left);
        if (compound.Name == ",")
        {
            this.builder.Append(',');
        }
        else if (IsAlphanumeric(compound.Name[0]))
        {
            this.builder.Append(' ').Append(this.AtomText(compound.Name)).Append(' ');
        }
        else
        {
            this.Emit(this.AtomText(compound.Name));
        }
        this.WriteOperand(compound.ArgumentSpan[1], right);
        if (open)
        {
            this.Emit(")");
        }
    }

    private void WritePrefix(Compound compound, OperatorDefinition definition, int maxPriority)
    {
        var open = definition.Priority > maxPriority;
        if (open)
        {
            this.Emit("(");
        }
        this.Emit(this.AtomText(compound.Name));
        var operand = this.Resolve(compound.ArgumentSpan[0]);

        // "- (a,b)" needs the space. Without it, "-(a,b)" would be read as a term with two arguments.
        this.spaceBeforeNext = operand is Compound { Name: ",", ArgumentSpan.Length: 2 } || this.IsOperatorAtom(operand);
        this.spaceBeforeDigit = compound.Name is "-" or "+";
        this.Write(operand, definition.ArgumentPriorities.Right);
        if (open)
        {
            this.Emit(")");
        }
    }

    private bool IsOperatorAtom(Term term) => this.Resolve(term) is Atom atom && operators.IsOperator(atom.Name);

    // The name that numbervars gives to '$VAR'(N): A, B, ..., Z, A1, B1, and so on.
    public static string VariableName(int number)
        => ((char)('A' + (number % 26))).ToString() + (number >= 26 ? (number / 26).ToString(System.Globalization.CultureInfo.InvariantCulture) : "");

    // An operator atom next to an operator gets parentheses. Without them, "(-)+a" would be written "- +a" and read as -(+(a)).
    private void WriteOperand(Term operand, int maxPriority)
    {
        if (this.IsOperatorAtom(operand))
        {
            this.Emit("(");
            this.Emit(this.AtomText(((Atom)this.Resolve(operand)).Name));
            this.Emit(")");
            return;
        }
        this.Write(operand, maxPriority);
    }

    private void WritePostfix(Compound compound, OperatorDefinition definition, int maxPriority)
    {
        var open = definition.Priority > maxPriority;
        if (open)
        {
            this.Emit("(");
        }
        this.WriteOperand(compound.ArgumentSpan[0], definition.ArgumentPriorities.Left);
        this.Emit(this.AtomText(compound.Name));
        if (open)
        {
            this.Emit(")");
        }
    }

    // A loop, not recursion, follows the tail, so a long list does not overflow the stack. A bound tail variable is
    // marked like in Write, so that a cyclic list such as L = [a|L] throws instead of looping forever.
    private void WriteList(Compound cell)
    {
        var tailVariables = new List<Var>();
        try
        {
            this.Emit("[");
            this.Write(cell.ArgumentSpan[0], 999);
            var tail = this.ResolveTail(cell.ArgumentSpan[1], tailVariables);
            while (tail is Compound { IsListCell: true } next)
            {
                this.builder.Append(',');
                this.Write(next.ArgumentSpan[0], 999);
                tail = this.ResolveTail(next.ArgumentSpan[1], tailVariables);
            }
            if (tail is not Atom { Name: Atom.EmptyListName })
            {
                this.builder.Append('|');
                this.Write(tail, 999);
            }
            this.builder.Append(']');
        }
        finally
        {
            foreach (var variable in tailVariables)
            {
                this.expanding.Remove(variable);
            }
        }
    }

    private Term ResolveTail(Term tail, List<Var> tailVariables)
    {
        if (tail is Var variable && this.Resolve(variable) is not Var)
        {
            this.Enter(variable);
            tailVariables.Add(variable);
        }
        return this.Resolve(tail);
    }
}
