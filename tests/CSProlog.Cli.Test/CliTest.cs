using Toolbelt;

namespace CSProlog.Cli.Test;

public class CliTest
{
    [Test]
    public async Task Version()
    {
        var (exitCode, output) = await CliRunner.RunAsync("", "--version");
        exitCode.Is(0);
        output.Trim().Is("7.0.0");
    }

    [Test]
    public async Task Help()
    {
        var (exitCode, output) = await CliRunner.RunAsync("", "--help");
        exitCode.Is(0);
        output.Contains("--input-mode", StringComparison.Ordinal).IsTrue();
    }

    [Test]
    public async Task UnknownOption_Fails()
    {
        var (exitCode, output) = await CliRunner.RunAsync("", "--no-such-option");
        exitCode.Is(1);
        output.Contains("--no-such-option", StringComparison.Ordinal).IsTrue();
    }

    [Test]
    public async Task Query_ShowsAllAnswers()
    {
        var (exitCode, output) = await CliRunner.RunAsync("member(X, [a, b]).\n");
        exitCode.Is(0);
        output.Is("X = a ;\nX = b ;\nfalse.");
    }

    [Test]
    public async Task Query_WithoutAnswers()
    {
        var (_, output) = await CliRunner.RunAsync("fail.\n");
        output.Is("false.");
    }

    [Test]
    public async Task Query_OverSeveralLines()
    {
        var (_, output) = await CliRunner.RunAsync("X =\n  1\n  .\n");
        output.Is("X = 1 ;\nfalse.");
    }

    [Test]
    public async Task Query_Output()
    {
        var (_, output) = await CliRunner.RunAsync("write(hello), nl.\n");
        output.Is("hello\ntrue ;\nfalse.");
    }

    [Test]
    public async Task Errors_AreShownAndTheSessionGoesOn()
    {
        var (exitCode, output) = await CliRunner.RunAsync("foo(.\nundefined_thing.\nX = 1.\n");
        exitCode.Is(0);
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines[0].StartsWith("ERROR: syntax error", StringComparison.Ordinal).IsTrue();
        lines[1].Is("ERROR: error(existence_error(procedure,undefined_thing/0),_G1)");
        lines[2].Is("X = 1 ;");
    }

    [Test]
    public async Task Halt_EndsTheSession()
    {
        var (exitCode, output) = await CliRunner.RunAsync("halt(3).\nwrite(never).\n");
        exitCode.Is(3);
        output.Contains("never", StringComparison.Ordinal).IsFalse();
        (await CliRunner.RunAsync("halt.\n")).ExitCode.Is(0);
    }

    [Test]
    public async Task FilesOnTheCommandLine_AreConsulted()
    {
        using var directory = new WorkDirectory();
        File.WriteAllText(Path.Combine(directory, "family.pl"), "parent(tom, bob).\nparent(bob, ann).\ngrandparent(X, Z) :- parent(X, Y), parent(Y, Z).\n");
        var (_, output) = await CliRunner.RunAsync("grandparent(tom, Who).\n", "family.pl", directory);
        output.Is("Who = ann ;\nfalse.");
    }

    [Test]
    public async Task ConsultPredicates()
    {
        using var directory = new WorkDirectory();
        File.WriteAllText(Path.Combine(directory, "a.pl"), "a(1).\n");
        File.WriteAllText(Path.Combine(directory, "b.pl"), "b(2).\n");
        var (_, output) = await CliRunner.RunAsync("consult(a).\n[b].\na(X), b(Y).\nconsult(missing).\n", "", directory);
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Take(6).Is("true ;", "false.", "true ;", "false.", "X = 1, Y = 2 ;", "false.");
        lines[6].Is("ERROR: error(existence_error(source_sink,missing),_G1)");
    }

    [Test]
    public async Task ConsultMode()
    {
        var input = "human(socrates).\nhuman(plato).\n?- human(X).\n:- dynamic(p/1).\n";
        var (_, output) = await CliRunner.RunAsync(input, "--input-mode consult");
        output.Is("Added 1 clause to human/1.\nAdded 1 clause to human/1.\nX = socrates ;\nX = plato ;\nfalse.");
    }

    [Test]
    public async Task InvalidInputMode_Fails()
    {
        var (exitCode, _) = await CliRunner.RunAsync("", "--input-mode foo");
        exitCode.Is(1);
    }

    [Test]
    public async Task Trace_ShowsThePortsWithoutWaiting()
    {
        var (_, output) = await CliRunner.RunAsync("trace.\nmember(X, [a]).\n");
        output.Is("""
            true ;
            false.
               Call: (1) member(_G1,[a])
               Exit: (1) member(a,[a])
            X = a ;
               Redo: (1) member(_G1,[a])
               Fail: (1) member(_G1,[a])
            false.
            """.ReplaceLineEndings("\n"));
    }
}
