using System.Globalization;
using System.Text;

namespace CSProlog;

/// <summary>
/// Writes terms in the canonical Prolog syntax.
/// </summary>
internal static class TermFormatter
{
    private const string SymbolChars = @"+-*/\^<>=~:.?@#&$";

    public static string Format(Term term)
    {
        var builder = new StringBuilder();
        Append(builder, term);
        return builder.ToString();
    }

    public static string FormatAtomName(string name) => NeedsQuotes(name) ? Quote(name) : name;

    private static void Append(StringBuilder builder, Term term)
    {
        switch (term)
        {
            case Compound { IsListCell: true } cell:
                AppendList(builder, cell);
                break;
            case Compound compound:
                builder.Append(FormatAtomName(compound.Name)).Append('(');
                var arguments = compound.ArgumentSpan;
                for (var i = 0; i < arguments.Length; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }
                    Append(builder, arguments[i]);
                }
                builder.Append(')');
                break;
            default:
                builder.Append(term.ToString());
                break;
        }
    }

    private static void AppendList(StringBuilder builder, Compound cell)
    {
        builder.Append('[');
        Append(builder, cell.ArgumentSpan[0]);
        var tail = cell.ArgumentSpan[1];
        while (tail is Compound { IsListCell: true } next)
        {
            builder.Append(", ");
            Append(builder, next.ArgumentSpan[0]);
            tail = next.ArgumentSpan[1];
        }
        if (!(tail is Atom { Name: Atom.EmptyListName }))
        {
            builder.Append('|');
            Append(builder, tail);
        }
        builder.Append(']');
    }

    private static bool NeedsQuotes(string name)
    {
        if (name.Length == 0)
        {
            return true;
        }
        if (name is "[]" or "{}" or "!" or ";")
        {
            return false;
        }
        if (char.IsAsciiLetterLower(name[0]))
        {
            foreach (var c in name)
            {
                if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
                {
                    return true;
                }
            }
            return false;
        }
        if (name == ".")
        {
            return true;
        }
        foreach (var c in name)
        {
            if (!SymbolChars.Contains(c))
            {
                return true;
            }
        }
        return false;
    }

    private static string Quote(string name)
    {
        var builder = new StringBuilder(name.Length + 2).Append('\'');
        foreach (var c in name)
        {
            switch (c)
            {
                case '\'': builder.Append(@"\'"); break;
                case '\\': builder.Append(@"\\"); break;
                case '\n': builder.Append(@"\n"); break;
                case '\t': builder.Append(@"\t"); break;
                case '\r': builder.Append(@"\r"); break;
                default:
                    if (char.IsControl(c))
                    {
                        builder.Append(@"\x").Append(((int)c).ToString("X", CultureInfo.InvariantCulture)).Append('\\');
                    }
                    else
                    {
                        builder.Append(c);
                    }
                    break;
            }
        }
        return builder.Append('\'').ToString();
    }
}
