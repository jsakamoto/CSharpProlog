using System.Collections.Concurrent;
using static CSProlog.Test.TestTerms;

namespace CSProlog.Test;

public class SolveAsyncTest
{
    [Test]
    public async Task SolveAsync_GivesTheSameSolutions()
    {
        var engine = new PrologEngine();
        var x = new Var("X");
        var values = new List<Term>();
        await foreach (var solution in engine.SolveAsync(C("between", I(1), I(3), x)))
        {
            values.Add(solution[x]);
        }
        values.Is(I(1), I(2), I(3));
    }

    [Test]
    public void SolveAsync_Null_ThrowsImmediately()
    {
        var engine = new PrologEngine();
        Assert.Throws<ArgumentNullException>(() => engine.SolveAsync(null!));
    }

    [Test]
    public async Task SolveAsync_PrologErrorsComeOut()
    {
        var engine = new PrologEngine();
        var exception = await Assert.ThrowsAsync<PrologException>(async () =>
        {
            await foreach (var _ in engine.SolveAsync(A("undefined_thing")))
            {
            }
        });
        exception!.IsError(C("existence_error", A("procedure"), C("/", A("undefined_thing"), I(0))));
    }

    // On a single thread, as in Blazor WebAssembly, an endless query must still let other work run,
    // so that a stop button (here a timer) can cancel it.
    [Test]
    public void SolveAsync_LetsOtherWorkRunOnTheSameThread()
    {
        var engine = new PrologEngine();
        engine.AddClause(Rule(A("loop"), A("loop")));
        var cancelled = SingleThread.Run(async () =>
        {
            using var source = new CancellationTokenSource();
            var stopper = StopLaterAsync(source);
            try
            {
                await foreach (var _ in engine.SolveAsync(A("loop"), source.Token))
                {
                }
                return false;
            }
            catch (OperationCanceledException)
            {
                await stopper;
                return true;
            }
        }, TimeSpan.FromSeconds(10));
        cancelled.IsTrue();

        static async Task StopLaterAsync(CancellationTokenSource source)
        {
            await Task.Delay(50);
            source.Cancel();
        }
    }

    // The machine must check the time also in a loop where running a goal and backtracking take turns.
    [TestCase("length")]
    [TestCase("between")]
    public async Task SolveAsync_GivesControlBackInALoopThatBacktracks(string generator)
    {
        var n = new Var("N");
        var generate = generator == "length" ? C("length", new Var("L"), n) : C("between", I(1), I(int.MaxValue), n);
        using var source = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await using var answers = new PrologEngine().SolveAsync(And(generate, C("<", n, I(0))), source.Token).GetAsyncEnumerator();

        var next = answers.MoveNextAsync();
        next.IsCompleted.IsFalse();

        source.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await next);
    }

    private static class SingleThread
    {
        public static T Run<T>(Func<Task<T>> body, TimeSpan timeout)
        {
            var previous = SynchronizationContext.Current;
            var context = new Context();
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                var task = body();
                task.ContinueWith(_ => context.Complete(), TaskScheduler.Default);
                context.RunUntilComplete(timeout);
                return task.IsCompleted ? task.GetAwaiter().GetResult() : throw new TimeoutException("The work on the single thread did not finish.");
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        private sealed class Context : SynchronizationContext
        {
            private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> queue = [];

            public override void Post(SendOrPostCallback d, object? state)
            {
                try
                {
                    this.queue.Add((d, state));
                }
                catch (InvalidOperationException)
                {
                    // The single thread has finished. Run late work, such as a timer, elsewhere.
                    ThreadPool.QueueUserWorkItem(_ => d(state));
                }
            }

            public void Complete() => this.queue.CompleteAdding();

            public void RunUntilComplete(TimeSpan timeout)
            {
                using var source = new CancellationTokenSource(timeout);
                try
                {
                    foreach (var (callback, state) in this.queue.GetConsumingEnumerable(source.Token))
                    {
                        callback(state);
                    }
                }
                catch (OperationCanceledException)
                {
                }
            }
        }
    }
}
