namespace CSProlog.Syntax.Test;

public class WriteTest
{
    private static string Output(string query)
    {
        var engine = new PrologEngine();
        var output = new StringWriter();
        engine.SetOutput(output);
        engine.Solve(query).ToList();
        return output.ToString();
    }

    [Test]
    public void WriteAndWriteq()
    {
        Output("write('hello world').").Is("hello world");
        Output("writeq('hello world').").Is("'hello world'");
        Output("writeq([a, 'B', 1]).").Is("[a,'B',1]");
        Output("writeq(f(x, y)).").Is("f(x,y)");
        Output("write(a), nl, write(b).").Is("a" + Environment.NewLine + "b");
    }

    [Test]
    public void Operators()
    {
        Output("writeq(1 + 2 * 3).").Is("1+2*3");
        Output("writeq((1 + 2) * 3).").Is("(1+2)*3");
        Output("writeq(1 - (2 - 3)).").Is("1-(2-3)");
        Output("writeq((a :- b, c)).").Is("a:-b,c");
        Output("writeq(f((a, b))).").Is("f((a,b))");
        Output("writeq(f((a :- b))).").Is("f((a:-b))");
        Output("writeq(\\+ a).").Is("\\+a");
        Output("writeq(a = b).").Is("a=b");
        Output("writeq(1 mod 2).").Is("1 mod 2");
        Output("writeq({a, b}).").Is("{a,b}");
        Output("writeq(- a).").Is("-a");
    }

    [Test]
    public void MinusAndNumbers()
    {
        Output("writeq(- 1).").Is("- 1");
        Output("writeq(-(-1)).").Is("- -1");
        Output("writeq(-(-(1))).").Is("- - 1");
        Output("writeq(1 - -1).").Is("1- -1");
        Output("writeq(-1).").Is("-1");
        Output("writeq(- (1 + 2)).").Is("-(1+2)");
    }

    [Test]
    public void Variables()
    {
        Output("writeq(f(X, Y, X)).").Is("f(_G1,_G2,_G1)");
        Output("writeq('$VAR'(1)), write(' '), writeq('$VAR'(27)).").Is("B B1");
    }

    [Test]
    public void WriteCanonical()
    {
        Output("write_canonical(1 + 'A').").Is("+(1,'A')");
        Output("write_canonical('$VAR'(1)).").Is("'$VAR'(1)");
    }

    [Test]
    public void FormatTerm()
    {
        var engine = new PrologEngine();
        engine.FormatTerm(new Compound("+", new Integer(1), new Atom("a b"))).Is("1+'a b'");
        engine.FormatTerm(new Compound("+", new Integer(1), new Atom("a b")), quoted: false).Is("1+a b");
    }

    [TestCase("f(X, 'A b', [1, 2|T], {x})")]
    [TestCase("a :- b, (c ; d -> e)")]
    [TestCase("- (1) + - - a")]
    [TestCase("1 - -1 - (2 - 3)")]
    [TestCase("f(;, '|', '[]', [], {}, '{}'(x))")]
    [TestCase("\\+ (a, b)")]
    public void RoundTrip(string text)
    {
        var engine = new PrologEngine();
        var original = engine.Solve($"Value = ({text}).").Single()["Value"];
        var written = engine.FormatTerm(original);
        var reread = engine.Solve($"Value = ({written}).").Single()["Value"];
        engine.FormatTerm(reread).Is(written);
    }
}
