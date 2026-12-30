using BenchmarkDotNet.Attributes;

namespace CSProlog.Benchmarks;

/// <summary>
/// Finds all 92 solutions of the 8 queens puzzle by backtracking.
/// </summary>
[MemoryDiagnoser]
public class QueensBenchmark
{
    private PrologEngine engine = null!;

    private readonly Term goal = new Atom("bench");

    [GlobalSetup]
    public void Setup() => this.engine = Prolog.Load("""
        place([], Qs, Qs).
        place(Unplaced, Placed, Qs) :- sel(Q, Unplaced, Rest), safe(Q, Placed, 1), place(Rest, [Q|Placed], Qs).
        sel(X, [X|T], T).
        sel(X, [H|T], [H|R]) :- sel(X, T, R).
        safe(_, [], _).
        safe(Q, [Q1|Qs], D) :- Q =\= Q1 + D, Q =\= Q1 - D, D1 is D + 1, safe(Q, Qs, D1).
        bench :- findall(Qs, place([1,2,3,4,5,6,7,8], [], Qs), All), length(All, 92).
        """);

    [Benchmark]
    public void EightQueens() => this.engine.SolveOnce(this.goal);
}
