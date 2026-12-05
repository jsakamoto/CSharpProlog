namespace CSProlog.Cli.Test;

// The keys on a terminal. The tests that start the CLI redirect its input, so they never reach these paths.
public class KeyCommandsTest
{
    private static ConsoleKeyInfo Key(char keyChar, ConsoleKey key) => new(keyChar, key, shift: false, alt: false, control: false);

    private static ConsoleKeyInfo Key(char keyChar) => Key(keyChar, ConsoleKey.NoName);

    [TestCase(';')]
    [TestCase('n')]
    [TestCase(' ')]
    public void AfterAnAnswer_NextAnswer(char keyChar) => KeyCommands.ToNextAnswer(Key(keyChar)).Is(true);

    [TestCase('.')]
    [TestCase('c')]
    [TestCase('a')]
    public void AfterAnAnswer_Stop(char keyChar) => KeyCommands.ToNextAnswer(Key(keyChar)).Is(false);

    [Test]
    public void AfterAnAnswer_EnterStops() => KeyCommands.ToNextAnswer(Key('\r', ConsoleKey.Enter)).Is(false);

    [TestCase('x')]
    [TestCase('s')]
    public void AfterAnAnswer_OtherKeysMeanNothing(char keyChar) => KeyCommands.ToNextAnswer(Key(keyChar)).IsNull();

    [TestCase('c', TraceAction.Continue)]
    [TestCase(' ', TraceAction.Continue)]
    [TestCase('s', TraceAction.Skip)]
    [TestCase('l', TraceAction.Leap)]
    [TestCase('a', TraceAction.Abort)]
    public void AtATracedPort(char keyChar, TraceAction expected) => KeyCommands.ToTraceAction(Key(keyChar)).Is(expected);

    [Test]
    public void AtATracedPort_EnterContinues() => KeyCommands.ToTraceAction(Key('\r', ConsoleKey.Enter)).Is(TraceAction.Continue);

    [Test]
    public void AtATracedPort_OtherKeysMeanNothing() => KeyCommands.ToTraceAction(Key('x')).IsNull();

    [Test]
    public void ReadKey_GivesTheKeyWhenOneIsThere()
    {
        var polls = 0;
        KeyCommands.ReadKey(() => ++polls >= 3, () => Key(';'), CancellationToken.None).KeyChar.Is(';');
        polls.Is(3);
    }

    // Ctrl+C cancels the token while the CLI waits for a key after an answer or at a traced port.
    [Test]
    public void ReadKey_StopsWaitingWhenTheTokenIsCancelled()
    {
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        Assert.Throws<OperationCanceledException>(() => KeyCommands.ReadKey(() => false, () => throw new InvalidOperationException(), source.Token));
    }
}

// Enter on a terminal runs the input only when this says that it is complete.
public class InputCompletionTest
{
    [TestCase("member(X, [a, b]).")]
    [TestCase("X = 1 .  ")]
    [TestCase("X =\n  1\n  .")]
    [TestCase("member(X, [a, b]). % first two members")]
    public void Complete(string input) => Repl.IsComplete(input).IsTrue();

    [TestCase("member(X, [a, b])")]
    [TestCase("X =\n  1")]
    [TestCase("X = 'a.")]
    public void NotComplete(string input) => Repl.IsComplete(input).IsFalse();
}
