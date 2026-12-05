using System.Diagnostics;
using Toolbelt;
using Toolbelt.Diagnostics;

namespace CSProlog.Cli.Test;

/// <summary>
/// Starts the built CLI as a separate process, with the given text as its standard input.
/// </summary>
internal static class CliRunner
{
#if DEBUG
    private const string Configuration = "Debug";
#else
    private const string Configuration = "Release";
#endif

    private static readonly string cliPath = Path.Combine(
        FileIO.FindContainerDirToAncestor("*.slnx"), "src", "CSProlog.Cli", "bin", Configuration, "net11.0", "csprolog.dll");

    public static async Task<(int ExitCode, string Output)> RunAsync(string input, string arguments = "", string? workingDirectory = null)
    {
        var startInfo = new ProcessStartInfo("dotnet", $"\"{cliPath}\" {arguments}")
        {
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = XProcess.Start(startInfo);
        await process.Process.StandardInput.WriteAsync(input);
        process.Process.StandardInput.Close();

        var exited = process.WaitForExitAsync();
        if (await Task.WhenAny(exited, Task.Delay(TimeSpan.FromSeconds(30))) != exited)
        {
            Assert.Fail("The CLI did not exit in time. Output so far:\n" + process.Output);
        }
        return (process.ExitCode ?? -1, process.Output.ReplaceLineEndings("\n"));
    }
}
