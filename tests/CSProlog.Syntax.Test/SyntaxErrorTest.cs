namespace CSProlog.Syntax.Test;

public class SyntaxErrorTest
{
    private static PrologSyntaxException QueryError(string query)
        => Assert.Throws<PrologSyntaxException>(() => new PrologEngine().Solve(query))!;

    private static string Description(PrologSyntaxException exception)
    {
        var error = exception.ErrorTerm.IsInstanceOf<Compound>();
        error.Name.Is("error");
        var formal = error.Arguments[0].IsInstanceOf<Compound>();
        formal.Name.Is("syntax_error");
        return formal.Arguments[0].IsInstanceOf<Atom>().Name;
    }

    [Test]
    public void UnclosedParenthesis()
    {
        var exception = QueryError("foo(a, b");
        exception.Line.Is(1);
        (exception is PrologException).IsTrue();
    }

    [Test]
    public void Position_IsOfTheBadToken()
    {
        var exception = QueryError("X = f(a b)");
        exception.Line.Is(1);
        exception.Column.Is(9);
    }

    [Test]
    public void UnterminatedQuotedAtom()
    {
        QueryError("X = 'abc");
    }

    [Test]
    public void DoubleQuotedTextIsNotSupportedYet()
    {
        Description(QueryError("X = \"abc\"")).Is("double_quoted_text_not_supported");
    }

    [TestCase(@"X = '\x\'")]
    [TestCase(@"X = '\xg\'")]
    public void HexadecimalEscapeWithoutDigits(string query)
    {
        Description(QueryError(query)).Is("undefined_escape_sequence");
    }

    [Test]
    public void FloatTooLarge()
    {
        var exception = QueryError("X = 1.0e400");
        Description(exception).Is("illegal_number");
        exception.Column.Is(5);
    }

    // A float needs digits on both sides of the dot, as in ISO Prolog.
    [TestCase("X = 1e10")]
    [TestCase("X = .5")]
    [TestCase("X = 1.e2")]
    public void NotAFloat(string query)
    {
        QueryError(query);
    }

    [Test]
    public void ErrorInConsult_HasItsLine()
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologSyntaxException>(() => engine.Consult("p(1).\np(2.\np(3)."))!;
        exception.Line.Is(2);
    }

    [Test]
    public void ErrorInConsult_KeepsClausesReadBefore()
    {
        var engine = new PrologEngine();
        Assert.Throws<PrologSyntaxException>(() => engine.Consult("p(1).\np(2"));
        engine.Solve("p(1).").Count().Is(1);
    }
}
