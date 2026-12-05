namespace CSProlog;

/// <summary>
/// A term read from Prolog text, with the named variables in it, in the order they first appear.
/// </summary>
internal sealed record ReadResult(Term Term, IReadOnlyList<(string Name, Var Variable)> Variables);

/// <summary>
/// Reads terms from Prolog text, using the operator table and the double_quotes flag of the engine. Variables with the same name in one term are the same variable.
/// </summary>
internal sealed class PrologReader(string text, SyntaxState state)
{
    private readonly Tokenizer tokenizer = new(text);
    private readonly Dictionary<string, Var> variables = [];
    private readonly List<(string Name, Var Variable)> variableList = [];
    private Token? peeked;

    // Reads the next clause, which must end with a period. Gives null at the end of the text.
    // Consulting does not need the names of the variables, so only ReadQuery gives them.
    public Term? ReadClause()
    {
        if (this.Peek().Kind == TokenKind.EndOfText)
        {
            return null;
        }
        var term = this.ReadTerm();
        this.Expect(TokenKind.End, "end_of_clause_expected");
        return term;
    }

    // Reads one query. The final period can be left out.
    public ReadResult ReadQuery()
    {
        var term = this.ReadTerm();
        if (this.Peek().Kind == TokenKind.End)
        {
            this.Next();
        }
        this.Expect(TokenKind.EndOfText, "end_of_clause_expected");
        return new(term, [.. this.variableList]);
    }

    private Term ReadTerm()
    {
        this.variables.Clear();
        this.variableList.Clear();
        return this.Parse(1200).Term;
    }

    private Token Peek() => this.peeked ??= this.tokenizer.Next();

    private Token Next()
    {
        var token = this.Peek();
        this.peeked = null;
        return token;
    }

    private void Expect(TokenKind kind, string description)
    {
        var token = this.Next();
        if (token.Kind != kind)
        {
            throw Error(description, token);
        }
    }

    private void ExpectPunctuation(string punctuation, string description)
    {
        var token = this.Next();
        if (!token.IsPunctuation(punctuation))
        {
            throw Error(description, token);
        }
    }

    private static PrologSyntaxException Error(string description, Token token) => new(description, token.Line, token.Column);

    private (Term Term, int Priority) Parse(int maxPriority)
    {
        var (left, leftPriority) = this.ParsePrimary(maxPriority);
        return this.ParseInfix(left, leftPriority, maxPriority);
    }

    private (Term Term, int Priority) ParsePrimary(int maxPriority)
    {
        var token = this.Next();
        switch (token.Kind)
        {
            case TokenKind.Number:
                return (token.Number!, 0);
            case TokenKind.Variable:
                return (this.GetVariable(token.Text), 0);
            case TokenKind.DoubleQuoted:
                return (this.DoubleQuotedText(token.Text), 0);
            case TokenKind.Name:
                return this.ParseName(token, maxPriority);
            case TokenKind.Punctuation when token.Text == "(":
                var (inner, _) = this.Parse(1200);
                this.ExpectPunctuation(")", "close_parenthesis_expected");
                return (inner, 0);
            case TokenKind.Punctuation when token.Text == "[":
                if (this.Peek().IsPunctuation("]"))
                {
                    this.Next();
                    return this.ParseName(token with { Kind = TokenKind.Name, Text = Atom.EmptyListName }, maxPriority);
                }
                return (this.ParseList(), 0);
            case TokenKind.Punctuation when token.Text == "{":
                if (this.Peek().IsPunctuation("}"))
                {
                    this.Next();
                    return this.ParseName(token with { Kind = TokenKind.Name, Text = "{}" }, maxPriority);
                }
                var (body, _) = this.Parse(1200);
                this.ExpectPunctuation("}", "close_curly_expected");
                return (new Compound("{}", body), 0);
            case TokenKind.EndOfText:
                throw Error("unexpected_end_of_text", token);
            case TokenKind.End:
                throw Error("unexpected_end_of_clause", token);
            default:
                throw Error("term_expected", token);
        }
    }

    private (Term Term, int Priority) ParseName(Token token, int maxPriority)
    {
        var name = token.Text;
        var next = this.Peek();

        // A name followed directly by "(" is a compound term.
        if (next.IsPunctuation("(") && !next.LayoutBefore)
        {
            this.Next();
            return (Compound.CreateOwned(name, this.ParseArguments(")")), 0);
        }

        // "-" followed directly by a number is a negative number.
        if (name == "-" && !token.Quoted && next.Kind == TokenKind.Number && !next.LayoutBefore)
        {
            this.Next();
            return (Negate(next.Number!), 0);
        }

        if (state.Operators.Prefix(name) is { } prefix && CanStartTerm(next) && !this.IsInfixOperatorThatEndsTheOperand(next))
        {
            var priority = Math.Min(prefix.Priority, maxPriority);
            var argumentPriority = prefix.Type == "fy" ? priority : priority - 1;
            var (argument, _) = this.Parse(argumentPriority);
            return (new Compound(name, argument), priority);
        }
        return (new Atom(name), 0);
    }

    // The flag is read for each text, so a directive that changes it affects the clauses after it.
    private Term DoubleQuotedText(string text) => state.DoubleQuotes switch
    {
        "atom" => new Atom(text),
        "chars" => ListShape.Build(text.EnumerateRunes().Select(static rune => (Term)new Atom(rune.ToString()))),
        _ => ListShape.Build(text.EnumerateRunes().Select(static rune => (Term)new Integer(rune.Value))),
    };

    private static Term Negate(Term number) => number switch
    {
        Float value => new Float(-value.Value),
        _ => new Integer(-((Integer)number).Value),
    };

    // In "- = x", the "-" is an atom, because "=" is an infix operator that cannot start an operand.
    private bool IsInfixOperatorThatEndsTheOperand(Token next)
        => next.Kind == TokenKind.Name
        && state.Operators.Infix(next.Text) is not null
        && state.Operators.Prefix(next.Text) is null;

    private static bool CanStartTerm(Token token) => token.Kind switch
    {
        TokenKind.Number or TokenKind.Variable or TokenKind.Name or TokenKind.DoubleQuoted => true,
        TokenKind.Punctuation => token.Text is "(" or "[" or "{",
        _ => false,
    };

    private Term[] ParseArguments(string close)
    {
        var arguments = new List<Term>();
        while (true)
        {
            var (argument, _) = this.Parse(999);
            arguments.Add(argument);
            var token = this.Next();
            if (token.IsPunctuation(","))
            {
                continue;
            }
            if (token.IsPunctuation(close))
            {
                return [.. arguments];
            }
            throw Error("comma_or_close_expected", token);
        }
    }

    private Term ParseList()
    {
        var items = new List<Term>();
        Term tail = new Atom(Atom.EmptyListName);
        while (true)
        {
            var (item, _) = this.Parse(999);
            items.Add(item);
            var token = this.Next();
            if (token.IsPunctuation(","))
            {
                continue;
            }
            if (token.IsPunctuation("|"))
            {
                (tail, _) = this.Parse(999);
                this.ExpectPunctuation("]", "close_bracket_expected");
                break;
            }
            if (token.IsPunctuation("]"))
            {
                break;
            }
            throw Error("comma_or_close_expected", token);
        }
        for (var i = items.Count - 1; i >= 0; i--)
        {
            tail = new Compound(".", items[i], tail);
        }
        return tail;
    }

    private (Term Term, int Priority) ParseInfix(Term left, int leftPriority, int maxPriority)
    {
        while (true)
        {
            var token = this.Peek();
            var name = token.Kind switch
            {
                TokenKind.Name => token.Text,
                TokenKind.Punctuation when token.Text is "," or "|" => token.Text,
                _ => null,
            };
            if (name is null)
            {
                break;
            }
            if (state.Operators.Infix(name) is { } infix && infix.Priority <= maxPriority && leftPriority <= infix.ArgumentPriorities.Left)
            {
                this.Next();
                var (right, _) = this.Parse(infix.ArgumentPriorities.Right);
                left = new Compound(name == "|" ? ";" : name, left, right);
                leftPriority = infix.Priority;
                continue;
            }
            if (state.Operators.Postfix(name) is { } postfix && postfix.Priority <= maxPriority && leftPriority <= postfix.ArgumentPriorities.Left)
            {
                this.Next();
                left = new Compound(name, left);
                leftPriority = postfix.Priority;
                continue;
            }
            break;
        }
        return (left, leftPriority);
    }

    private Var GetVariable(string name)
    {
        if (name == "_")
        {
            return new Var("_");
        }
        if (!this.variables.TryGetValue(name, out var variable))
        {
            variable = new Var(name);
            this.variables.Add(name, variable);
            this.variableList.Add((name, variable));
        }
        return variable;
    }
}
