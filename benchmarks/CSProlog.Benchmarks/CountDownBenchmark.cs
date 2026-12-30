using BenchmarkDotNet.Attributes;

namespace CSProlog.Benchmarks;

/// <summary>
/// Counts a number down to zero by recursion.
/// </summary>
[MemoryDiagnoser]
public class CountDownBenchmark
{
    private PrologEngine engine = null!;

    private Term goal = null!;

    [Params(1_000, 100_000)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        this.engine = Prolog.Load("""
            count(0).
            count(N) :- N > 0, M is N - 1, count(M).
            """);
        this.goal = new Compound("count", new Integer(this.Count));
    }

    [Benchmark]
    public void CountDown() => this.engine.SolveOnce(this.goal);
}
