using System.Reflection;

namespace CSProlog.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (!CommandLineOptions.TryParse(args, out var options, out var error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine("Run \"csprolog --help\" to see the options.");
            return 1;
        }
        if (options.ShowHelp)
        {
            Console.WriteLine(CommandLineOptions.HelpText);
            return 0;
        }
        if (options.ShowVersion)
        {
            Console.WriteLine(Version);
            return 0;
        }
        return await new Repl(options).RunAsync();
    }

    public static string Version
    {
        get
        {
            var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
            return version.Split('+')[0];
        }
    }
}
