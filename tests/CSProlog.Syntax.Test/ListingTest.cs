namespace CSProlog.Syntax.Test;

public class ListingTest
{
    private static string Listing(string program, string query)
    {
        var engine = new PrologEngine();
        var output = new StringWriter();
        engine.SetOutput(output);
        engine.Consult(program);
        engine.Solve(query).ToList();
        return output.ToString().ReplaceLineEndings("\n");
    }

    [Test]
    public void FactsAndRules()
    {
        var output = Listing("""
            human(socrates).
            human('Hello World').
            mortal(X) :- human(X), \+ god(X).
            """, "listing(human/1), listing(mortal).");
        output.Is("""
            human(socrates).
            human('Hello World').

            mortal(A) :-
                human(A),
                \+god(A).


            """.ReplaceLineEndings("\n"));
    }

    [Test]
    public void AllUserPredicates()
    {
        var output = Listing("p(1).\nq :- p(_).\n", "listing.");
        output.Is("p(1).\n\nq :-\n    p(_).\n\n");
    }

    [Test]
    public void UnknownPredicate_ListsNothing()
    {
        Listing("p(1).", "listing(nothing/0).").Is("");
    }
}
