using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

/// <summary>
/// Small whole programs that use many builtin predicates together.
/// </summary>
public class ProgramTest
{
    private static Term L(params Term[] items) => Term.CreateList(items);

    private static Compound Cell(Term head, Term tail) => new(".", head, tail);

    [Test]
    public void QuickSort()
    {
        var engine = new PrologEngine();
        var (x, xs, p, l, g, sl, sg, s) = (new Var("X"), new Var("Xs"), new Var("P"), new Var("L"), new Var("G"), new Var("SL"), new Var("SG"), new Var("S"));
        engine.AddClause(C("partition", L(), new Var("_"), L(), L()));
        engine.AddClause(Rule(C("partition", Cell(x, xs), p, Cell(x, l), g), And(C("=<", x, p), C("partition", xs, p, l, g))));
        engine.AddClause(Rule(C("partition", Cell(x, xs), p, l, Cell(x, g)), And(C(">", x, p), C("partition", xs, p, l, g))));
        engine.AddClause(C("qsort", L(), L()));
        engine.AddClause(Rule(C("qsort", Cell(p, xs), s), And(C("partition", xs, p, l, g),
            And(C("qsort", l, sl), And(C("qsort", g, sg), C("append", sl, Cell(p, sg), s))))));

        var result = new Var("R");
        engine.Solve(C("qsort", L(I(3), I(1), I(4), I(1), I(5), I(9), I(2), I(6)), result)).First()[result]
            .Is(L(I(1), I(1), I(2), I(3), I(4), I(5), I(6), I(9)));
    }

    [TestCase(6, 4)]
    [TestCase(8, 92)]
    public void Queens(int size, int expected)
    {
        var engine = new PrologEngine();
        var (n, ns, qs, unplaced, safe, q, rest, q1, d, d1, i) = (new Var("N"), new Var("Ns"), new Var("Qs"), new Var("Unplaced"), new Var("Safe"),
            new Var("Q"), new Var("Rest"), new Var("Q1"), new Var("D"), new Var("D1"), new Var("I"));
        engine.AddClause(Rule(C("queens", n, qs), And(C("findall", i, C("between", I(1), n, i), ns), C("place", ns, L(), qs))));
        engine.AddClause(C("place", L(), qs, qs));
        engine.AddClause(Rule(C("place", unplaced, safe, qs), And(C("select", q, unplaced, rest),
            And(C("\\+", C("attacks", q, safe, I(1))), C("place", rest, Cell(q, safe), qs)))));
        engine.AddClause(Rule(C("attacks", q, Cell(q1, new Var("_")), d), C("=:=", q, C("+", q1, d))));
        engine.AddClause(Rule(C("attacks", q, Cell(q1, new Var("_")), d), C("=:=", q, C("-", q1, d))));
        engine.AddClause(Rule(C("attacks", q, Cell(new Var("_"), qs), d), And(C("is", d1, C("+", d, I(1))), C("attacks", q, qs, d1))));

        var count = new Var("Count");
        var solutions = new Var("Solutions");
        var query = And(C("findall", qs, C("queens", I(size), qs), solutions), C("length", solutions, count));
        engine.Solve(query).Single()[count].Is(I(expected));
    }
}
