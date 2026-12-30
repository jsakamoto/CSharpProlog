using System.Text;
using BenchmarkDotNet.Attributes;

namespace CSProlog.Benchmarks;

/// <summary>
/// Calls the last clause of a predicate that has many clauses, once.
/// </summary>
[MemoryDiagnoser]
public class ManyClausesBenchmark
{
    private PrologEngine engine = null!;

    private Term factGoal = null!;

    private Term ruleGoal = null!;

    [Params(10, 100, 1000)]
    public int ClauseCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var program = new StringBuilder();
        // Facts without variables are not copied on a call, but rules with variables are.
        for (var i = 1; i <= this.ClauseCount; i++)
        {
            program.AppendLine($"fact(k{i}, v{i}).");
        }
        for (var i = 1; i <= this.ClauseCount; i++)
        {
            program.AppendLine($"rule(k{i}, V) :- V = v{i}.");
        }
        this.engine = Prolog.Load(program.ToString());
        this.factGoal = new Compound("fact", new Atom($"k{this.ClauseCount}"), new Var("V"));
        this.ruleGoal = new Compound("rule", new Atom($"k{this.ClauseCount}"), new Var("V"));
    }

    [Benchmark]
    public void LastFact() => this.engine.SolveOnce(this.factGoal);

    [Benchmark]
    public void LastRule() => this.engine.SolveOnce(this.ruleGoal);
}
