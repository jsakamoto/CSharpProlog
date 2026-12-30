using BenchmarkDotNet.Attributes;

namespace CSProlog.Benchmarks;

/// <summary>
/// The classic naive reverse of a list of 30 elements, which makes 496 predicate calls.
/// </summary>
[MemoryDiagnoser]
public class NaiveReverseBenchmark
{
    private PrologEngine engine = null!;

    private readonly Term goal = new Atom("bench");

    [GlobalSetup]
    public void Setup() => this.engine = Prolog.Load($"""
        app([], L, L).
        app([H|T], L, [H|R]) :- app(T, L, R).
        nrev([], []).
        nrev([H|T], R) :- nrev(T, RT), app(RT, [H], R).
        bench :- nrev([{string.Join(",", Enumerable.Range(1, 30))}], _).
        """);

    [Benchmark]
    public void NaiveReverse() => this.engine.SolveOnce(this.goal);
}
