namespace CSProlog.Syntax.Test;

public class DoubleQuotesTest
{
    private static Atom A(string name) => new(name);

    private static Integer I(int value) => new(value);

    private static Term Value(PrologEngine engine, string query) => engine.Solve(query).Single()["X"];

    [Test]
    public void Codes_ByDefault()
    {
        var engine = new PrologEngine();
        Value(engine, "X = \"abc\".").Is(Term.CreateList(I('a'), I('b'), I('c')));
        Value(engine, "current_prolog_flag(double_quotes, X).").Is(A("codes"));
    }

    [Test]
    public void Chars()
    {
        var engine = new PrologEngine();
        engine.Solve("set_prolog_flag(double_quotes, chars).").Count().Is(1);
        Value(engine, "X = \"abc\".").Is(Term.CreateList(A("a"), A("b"), A("c")));
    }

    [Test]
    public void TheFlag_BelongsToOneEngine()
    {
        var engine = new PrologEngine();
        var other = new PrologEngine();
        engine.Solve("set_prolog_flag(double_quotes, chars).").Count().Is(1);
        Value(other, "X = \"ab\".").Is(Term.CreateList(I('a'), I('b')));
        Value(other, "current_prolog_flag(double_quotes, X).").Is(A("codes"));
    }

    [Test]
    public void Atom()
    {
        var engine = new PrologEngine();
        engine.Solve("set_prolog_flag(double_quotes, atom).").Count().Is(1);
        Value(engine, "X = \"Hello World\".").Is(A("Hello World"));
        Value(engine, "X = \"\".").Is(A(""));
    }

    [Test]
    public void EmptyText_IsTheEmptyList()
    {
        Value(new PrologEngine(), "X = \"\".").Is(A("[]"));
    }

    [Test]
    public void Escapes_AndDoubledQuotes()
    {
        Value(new PrologEngine(), "X = \"a\\n\"\"'\".").Is(Term.CreateList(I('a'), I('\n'), I('"'), I('\'')));
    }

    [Test]
    public void LettersOutsideTheBmp_AreOneCodeEach()
    {
        Value(new PrologEngine(), "X = \"\U0001F600\".").Is(Term.CreateList(I(0x1F600)));
    }

    [Test]
    public void Directive_ChangesHowLaterTextIsRead()
    {
        var engine = new PrologEngine();
        engine.Consult("""
            before("ab").
            :- set_prolog_flag(double_quotes, chars).
            after("ab").
            """);
        Value(engine, "before(X).").Is(Term.CreateList(I('a'), I('b')));
        Value(engine, "after(X).").Is(Term.CreateList(A("a"), A("b")));
    }

    [Test]
    public void Phrase_WithDoubleQuotedText()
    {
        var engine = new PrologEngine();
        engine.Consult("""
            greeting --> "hello", " ", name.
            name --> "world".
            name --> "prolog".
            """);
        engine.Solve("phrase(greeting, \"hello prolog\").").Count().Is(1);
        engine.Solve("phrase(greeting, \"hello there\").").Count().Is(0);
    }

    [Test]
    public void OtherValues_AreDomainErrors()
    {
        var exception = Assert.Throws<PrologException>(() => new PrologEngine().Solve("set_prolog_flag(double_quotes, string).").ToList())!;
        exception.ErrorTerm.IsInstanceOf<Compound>().Arguments[0]
            .Is(new Compound("domain_error", A("flag_value"), new Compound("+", A("double_quotes"), A("string"))));
    }
}
