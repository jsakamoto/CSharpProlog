using System.Globalization;
using System.Numerics;
using System.Text;

namespace CSProlog;

internal enum TokenKind
{
    Name,
    Variable,
    Number,
    DoubleQuoted,
    Punctuation,
    End,
    EndOfText,
}

/// <summary>
/// One token of Prolog text. <see cref="LayoutBefore"/> tells whether spaces or comments came before it,
/// which matters for <c>f(</c> against <c>f (</c>, and <c>-1</c> against <c>- 1</c>.
/// </summary>
internal readonly record struct Token(TokenKind Kind, string Text, Term? Number, bool Quoted, bool LayoutBefore, int Line, int Column)
{
    public bool IsPunctuation(string text) => this.Kind == TokenKind.Punctuation && this.Text == text;
}

/// <summary>
/// Splits Prolog text into tokens.
/// </summary>
internal sealed class Tokenizer(string text)
{
    public const string SymbolChars = @"+-*/\^<>=~:.?@#&$";

    private int position;
    private int line = 1;
    private int lineStart;

    // The offsets where the last token starts and ends.
    public int TokenStart { get; private set; }

    public int Position => this.position;

    public Token Next()
    {
        var layout = this.SkipLayout();
        this.TokenStart = this.position;
        var (startLine, startColumn) = (this.line, this.Column);
        if (this.position >= text.Length)
        {
            return new(TokenKind.EndOfText, "", null, false, layout, startLine, startColumn);
        }

        Token Make(TokenKind kind, string value, Term? number = null, bool quoted = false)
            => new(kind, value, number, quoted, layout, startLine, startColumn);

        var c = text[this.position];
        if (char.IsAsciiDigit(c))
        {
            return Make(TokenKind.Number, "", this.ReadNumber());
        }
        if (char.IsAsciiLetterUpper(c) || c == '_')
        {
            return Make(TokenKind.Variable, this.ReadWhile(static ch => char.IsAsciiLetterOrDigit(ch) || ch == '_'));
        }
        if (this.RuneAt(this.position) is { } first && Rune.IsLetter(first))
        {
            return Make(TokenKind.Name, this.ReadName());
        }
        switch (c)
        {
            case '\'':
                return Make(TokenKind.Name, this.ReadQuoted('\''), quoted: true);
            case '"':
                return Make(TokenKind.DoubleQuoted, this.ReadQuoted('"'), quoted: true);
            case '`':
                throw this.Error("back_quoted_text_not_supported", startLine, startColumn);
            case '(' or ')' or '[' or ']' or '{' or '}' or ',' or '|':
                this.position++;
                return Make(TokenKind.Punctuation, c.ToString());
            case '!' or ';':
                this.position++;
                return Make(TokenKind.Name, c.ToString());
        }
        if (SymbolChars.Contains(c))
        {
            if (c == '.' && this.IsEndAfterDot())
            {
                this.position++;
                return Make(TokenKind.End, ".");
            }
            return Make(TokenKind.Name, this.ReadWhile(static ch => SymbolChars.Contains(ch)));
        }
        throw this.Error("illegal_character", startLine, startColumn);
    }

    private int Column => this.position - this.lineStart + 1;

    private PrologSyntaxException Error(string description, int line, int column) => new(description, line, column);

    private PrologSyntaxException Error(string description) => new(description, this.line, this.Column);

    private char? Peek(int offset = 0) => this.position + offset < text.Length ? text[this.position + offset] : null;

    // An end token is a '.' followed by layout, a '%' comment, or the end of the text.
    private bool IsEndAfterDot() => this.Peek(1) is null or '%' || char.IsWhiteSpace(this.Peek(1)!.Value);

    private void Advance()
    {
        if (text[this.position] == '\n')
        {
            this.line++;
            this.lineStart = this.position + 1;
        }
        this.position++;
    }

    private bool SkipLayout()
    {
        var skipped = false;
        while (this.position < text.Length)
        {
            var c = text[this.position];
            if (char.IsWhiteSpace(c))
            {
                this.Advance();
            }
            else if (c == '%')
            {
                while (this.position < text.Length && text[this.position] != '\n')
                {
                    this.Advance();
                }
            }
            else if (c == '/' && this.Peek(1) == '*')
            {
                var (startLine, startColumn) = (this.line, this.Column);
                this.position += 2;
                while (!(this.Peek() == '*' && this.Peek(1) == '/'))
                {
                    if (this.position >= text.Length)
                    {
                        throw this.Error("unterminated_block_comment", startLine, startColumn);
                    }
                    this.Advance();
                }
                this.position += 2;
            }
            else
            {
                break;
            }
            skipped = true;
        }
        return skipped;
    }

    // Letters outside the BMP take two UTF-16 code units, so a name is read by code points.
    private Rune? RuneAt(int index)
        => index < text.Length && Rune.DecodeFromUtf16(text.AsSpan(index), out var rune, out _) == System.Buffers.OperationStatus.Done ? rune : null;

    private string ReadName()
    {
        var start = this.position;
        while (this.RuneAt(this.position) is { } rune && (Rune.IsLetterOrDigit(rune) || rune.Value == '_'))
        {
            this.position += rune.Utf16SequenceLength;
        }
        return text[start..this.position];
    }

    private string ReadWhile(Func<char, bool> predicate)
    {
        var start = this.position;
        while (this.position < text.Length && predicate(text[this.position]))
        {
            this.position++;
        }
        return text[start..this.position];
    }

    private Term ReadNumber()
    {
        if (text[this.position] == '0' && this.Peek(1) is { } marker)
        {
            switch (marker)
            {
                case '\'':
                    this.position += 2;
                    return new Integer(this.ReadCharacterCode());
                case 'x' or 'o' or 'b' when this.Peek(2) is { } first && IsDigit(first, Radix(marker)):
                    this.position += 2;
                    return new Integer(this.ReadDigits(Radix(marker)));
            }
        }
        var (startLine, startColumn, start) = (this.line, this.Column, this.position);
        this.SkipDecimalDigits();

        // A float needs a digit after the dot, so "X = 1." ends with the integer 1.
        if (!(this.Peek() == '.' && this.Peek(1) is { } next && char.IsAsciiDigit(next)))
        {
            return new Integer(BigInteger.Parse(text.AsSpan(start, this.position - start), NumberStyles.None, CultureInfo.InvariantCulture));
        }
        this.position++;
        this.SkipDecimalDigits();
        if (this.Peek() is 'e' or 'E')
        {
            var sign = this.Peek(1) is '+' or '-' ? 1 : 0;
            if (this.Peek(1 + sign) is { } digit && char.IsAsciiDigit(digit))
            {
                this.position += 1 + sign;
                this.SkipDecimalDigits();
            }
        }
        var number = double.Parse(text.AsSpan(start, this.position - start), NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture);
        return double.IsFinite(number) ? new Float(number) : throw this.Error("illegal_number", startLine, startColumn);

        static int Radix(char marker) => marker switch
        {
            'x' => 16,
            'o' => 8,
            _ => 2,
        };
    }

    private static bool IsDigit(char c, int radix) => DigitValue(c) < radix;

    private static int DigitValue(char c)
        => char.IsAsciiDigit(c) ? c - '0' : char.IsAsciiLetter(c) ? char.ToLowerInvariant(c) - 'a' + 10 : int.MaxValue;

    private void SkipDecimalDigits()
    {
        while (this.Peek() is { } c && char.IsAsciiDigit(c))
        {
            this.position++;
        }
    }

    private BigInteger ReadDigits(int radix)
    {
        var value = BigInteger.Zero;
        while (this.Peek() is { } c && IsDigit(c, radix))
        {
            value = (value * radix) + DigitValue(c);
            this.position++;
        }
        return value;
    }

    // Reads the character after 0', such as 0'a, 0'\n, or 0''' (a quote).
    private BigInteger ReadCharacterCode()
    {
        if (this.Peek() is not { } c)
        {
            throw this.Error("unexpected_end_of_text");
        }
        if (c == '\\')
        {
            var escaped = this.ReadEscape();
            return escaped.Value;
        }
        if (c == '\'' && this.Peek(1) == '\'')
        {
            this.position += 2;
            return '\'';
        }
        var rune = Rune.GetRuneAt(text, this.position);
        this.position += rune.Utf16SequenceLength;
        return rune.Value;
    }

    private string ReadQuoted(char quote)
    {
        var (startLine, startColumn) = (this.line, this.Column);
        this.position++;

        // Most quoted atoms have no escape and no doubled quote, so their text is taken as it is.
        var length = text.AsSpan(this.position).IndexOfAny(quote, '\\', '\n');
        if (length >= 0 && text[this.position + length] == quote && this.Peek(length + 1) != quote)
        {
            var plain = text.Substring(this.position, length);
            this.position += length + 1;
            return plain;
        }
        var builder = new StringBuilder();
        while (true)
        {
            if (this.position >= text.Length)
            {
                throw this.Error("unterminated_quoted", startLine, startColumn);
            }
            var c = text[this.position];
            if (c == quote)
            {
                if (this.Peek(1) == quote)
                {
                    builder.Append(quote);
                    this.position += 2;
                    continue;
                }
                this.position++;
                return builder.ToString();
            }
            if (c == '\\')
            {
                // A backslash at the end of a line continues the quoted text on the next line.
                if (this.Peek(1) == '\n')
                {
                    this.position++;
                    this.Advance();
                    continue;
                }
                builder.Append(this.ReadEscape().ToString());
                continue;
            }
            if (c == '\n')
            {
                throw this.Error("unterminated_quoted", startLine, startColumn);
            }
            builder.Append(c);
            this.position++;
        }
    }

    private Rune ReadEscape()
    {
        this.position++;
        if (this.Peek() is not { } c)
        {
            throw this.Error("unexpected_end_of_text");
        }
        this.position++;
        switch (c)
        {
            case 'n': return new('\n');
            case 't': return new('\t');
            case 'r': return new('\r');
            case 'a': return new('\a');
            case 'b': return new('\b');
            case 'f': return new('\f');
            case 'v': return new('\v');
            case '0' when this.Peek() is not { } next || !char.IsAsciiDigit(next): return new('\0');
            case '\\' or '\'' or '"' or '`': return new(c);
            case 'x':
                return this.ReadEscapedCode(16);
            default:
                if (c is >= '0' and <= '7')
                {
                    this.position--;
                    return this.ReadEscapedCode(8);
                }
                throw this.Error("undefined_escape_sequence");
        }
    }

    // Reads \xHH..\ or \NNN\, where the closing backslash is required.
    private Rune ReadEscapedCode(int radix)
    {
        var start = this.position;
        var value = this.ReadDigits(radix);
        if (this.position == start || this.Peek() != '\\')
        {
            throw this.Error("undefined_escape_sequence");
        }
        this.position++;
        return value <= 0x10FFFF && Rune.IsValid((int)value) ? new Rune((int)value) : throw this.Error("illegal_character_code");
    }

    internal static string Describe(Token token) => token.Kind switch
    {
        TokenKind.EndOfText => "end of text",
        TokenKind.End => "end of clause",
        TokenKind.Number => token.Number!.ToString(),
        _ => token.Text,
    };
}
