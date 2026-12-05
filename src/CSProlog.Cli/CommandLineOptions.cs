using System.Diagnostics.CodeAnalysis;

namespace CSProlog.Cli;

/// <summary>
/// The options given on the command line.
/// </summary>
internal sealed record CommandLineOptions(IReadOnlyList<string> Files, InputMode InputMode, bool ShowHelp, bool ShowVersion)
{
    public const string HelpText = """
        Usage: csprolog [options] [files...]

        Starts an interactive Prolog console. The files are consulted first.

        Options:
          --input-mode <query|consult>  How input that does not start with "?- " is treated.
                                        query (the default) runs it as a query.
                                        consult adds it to the database.
          --help                        Shows this help.
          --version                     Shows the version.
        """;

    public static bool TryParse(string[] args, [NotNullWhen(true)] out CommandLineOptions? options, [NotNullWhen(false)] out string? error)
    {
        var files = new List<string>();
        var inputMode = InputMode.Query;
        var (showHelp, showVersion) = (false, false);
        options = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help" or "-h" or "-?":
                    showHelp = true;
                    break;
                case "--version":
                    showVersion = true;
                    break;
                case "--input-mode":
                    var value = i + 1 < args.Length ? args[++i] : null;
                    switch (value)
                    {
                        case "query":
                            inputMode = InputMode.Query;
                            break;
                        case "consult":
                            inputMode = InputMode.Consult;
                            break;
                        default:
                            error = $"The value of --input-mode must be \"query\" or \"consult\", but it was \"{value}\".";
                            return false;
                    }
                    break;
                case var option when option.StartsWith('-'):
                    error = $"Unknown option: {option}";
                    return false;
                case var file:
                    files.Add(file);
                    break;
            }
        }
        options = new(files, inputMode, showHelp, showVersion);
        error = null;
        return true;
    }
}
