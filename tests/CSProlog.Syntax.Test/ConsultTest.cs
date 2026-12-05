namespace CSProlog.Syntax.Test;

public class ConsultTest
{
    [Test]
    public void FactsAndRules()
    {
        var engine = new PrologEngine();
        engine.Consult("""
            human(socrates).
            human(plato).
            mortal(X) :- human(X).
            """);
        engine.Solve("mortal(Who).").Select(s => s["Who"].ToString()).Is("socrates", "plato");
        engine.Solve("mortal(zeus).").Count().Is(0);
    }

    [Test]
    public void OperatorDirective_ChangesHowLaterTextIsRead()
    {
        var engine = new PrologEngine();
        engine.Consult("""
            :- op(700, xfx, likes).
            john likes mary.
            """);
        engine.Solve("john likes Who.").Single()["Who"].Is(new Atom("mary"));
        engine.Solve("X = likes(a, b).").Single()["X"].Is(new Compound("likes", new Atom("a"), new Atom("b")));
    }

    [Test]
    public void FailingDirective_Throws()
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologException>(() => engine.Consult(":- fail."))!;
        exception.ErrorTerm.IsInstanceOf<Compound>().Name.Is("directive_failed");
    }

    [Test]
    public void Initialization_RunsAfterLoading()
    {
        var engine = new PrologEngine();
        engine.Consult("""
            :- initialization(assertz(done(yes))).
            :- dynamic(done/1).
            p(1).
            """);
        engine.Solve("done(X).").Single()["X"].Is(new Atom("yes"));
    }

    [Test]
    public void DynamicDirective()
    {
        var engine = new PrologEngine();
        engine.Consult(":- dynamic counter/1.");
        engine.Solve("counter(X).").Count().Is(0);
    }

    [Test]
    public void Dcg()
    {
        var engine = new PrologEngine();
        engine.Consult("""
            greeting --> [hello], name.
            name --> [world].
            name --> [prolog].
            digits([D|T]) --> digit(D), digits(T).
            digits([D]) --> digit(D).
            digit(D) --> [D], { integer(D) }.
            """);
        engine.Solve("phrase(greeting, [hello, world]).").Count().Is(1);
        engine.Solve("phrase(greeting, [hello, there]).").Count().Is(0);
        engine.Solve("phrase(greeting, [hello|Rest], []).").Select(s => s["Rest"].ToString()).Is("[world]", "[prolog]");
        engine.Solve("phrase(digits(Ds), [1, 2, 3]).").First()["Ds"].ToString().Is("[1, 2, 3]");
    }

    [Test]
    public void Dcg_ControlConstructs()
    {
        var engine = new PrologEngine();
        engine.Consult("""
            ab --> ([a] ; [b]), !, rest.
            rest --> [].
            rest --> [c], rest.
            notx --> \+ [x], [_].
            """);
        engine.Solve("phrase(ab, [b, c, c]).").Count().Is(1);
        engine.Solve("phrase(notx, [y]).").Count().Is(1);
        engine.Solve("phrase(notx, [x]).").Count().Is(0);
        engine.Solve("phrase(([a], [b]), [a, b]).").Count().Is(1);
    }

    [Test]
    public void Dcg_PushbackIsNotSupported()
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologException>(() => engine.Consult("p, [x] --> q."))!;
        var error = exception.ErrorTerm.IsInstanceOf<Compound>();
        error.Name.Is("error");
        error.Arguments[0].Is(new Compound("representation_error", new Atom("dcg_pushback")));
    }
}
