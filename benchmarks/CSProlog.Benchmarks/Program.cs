using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

// A Release build of the libraries also writes NuGet packages to dist/, which a benchmark must not overwrite.
// The mutator covers every job that BenchmarkDotNet builds. Pass the same property to "dotnet run" too.
var config = DefaultConfig.Instance.AddJob(Job.Default.WithArguments([new MsBuildArgument("/p:GeneratePackageOnBuild=false")]).AsMutator());

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
