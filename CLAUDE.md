# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

C#Prolog: a Prolog interpreter written in C#, originally by John Pool (2007-2015), published on NuGet as `CSProlog` (LGPL v3). The main branch is `vnext/master`. Older documentation, including release notes before v5, lives only in `README (2007-2014).pdf` / `.doc`. The `Docu/` folder holds third-party reference papers, not project docs.

## Planned rewrite

A rewrite of the engine and its C# API is being designed, without a deadline. [DESIGN-DECISIONS.md](DESIGN-DECISIONS.md) records the decisions and the open questions for it. Read it before discussing the new design, and update it whenever a design decision is made in the conversation. The architecture notes below describe the current code, not the rewrite.

## Build and test

- `CSProlog/CSProlog.csproj` is SDK-style and multi-targets `netstandard1.4` and `net35`. `dotnet build CSProlog/CSProlog.csproj` works with current SDKs (NETSDK1215 warning about old .NET Standard is expected). A Release build also produces the NuGet package (`GeneratePackageOnBuild`).
- Tests are xUnit in `CSProlog.Core.Test` (targets `netcoreapp3.1`, references the `netstandard1.4` build). The 3.1 runtime is usually not installed, so roll forward:
  - All tests: `DOTNET_ROLL_FORWARD=Major dotnet test CSProlog.Core.Test`
  - One test: `DOTNET_ROLL_FORWARD=Major dotnet test CSProlog.Core.Test --filter "FullyQualifiedName~HelpTest"`
- `PLd`, `PLw`, `PLx` are legacy non-SDK projects targeting .NET Framework 3.5 (console REPL, WinForms sample, embedding sample). `PL.NETcore` is the cross-platform console REPL (`netcoreapp2.0`, uses the `ReadLine` package). CI (`appveyor.yml`) builds the whole `CSProlog.sln` on a Visual Studio 2019 image and runs `dotnet test` in `CSProlog.Core.Test`.

## Architecture

Everything lives in namespace `Prolog`. Almost all engine types are nested classes of one huge `partial class PrologEngine` that is spread over every file in `CSProlog/` (terms, parser, predicate table, builtins, IO). Search by nested type name rather than by file name.

- **Public API** (`ExternalUsage.cs`): `ConsultFromString`, `GetFirstSolution`, `GetAllSolutions`, and the top-level `SolutionSet` / `Solution` / `Variable` result types. Note that `PrologEngine.Solution` and `PrologEngine.Variable` (nested, in `Engine.cs` / `DerivedTerms.cs`) are different types from these top-level ones.
- **Solver** (`Engine.cs`): goal execution with choice points (`ChoicePoint`), variable binding trail (`VarStack`), cut, catch/throw. Goals are executed as `TermNode` chains (`TermNodeList.cs`).
- **Terms**: `BaseTerm` (`BaseTerm.cs`, arithmetic in `TermArithmetic.cs`) with subclasses in `DerivedTerms.cs` (atoms, variables, compound, list, DCG, numbers, strings, date/time, file terms, SQL) and `DerivedTermsExotic.cs` (JSON, int ranges, DB connections, complex numbers). `ListPatternTerm.cs` implements list pattern matching.
- **Predicate storage** (`PredStorage.cs`, `PredDescr.cs`, `CrossRefTable.cs`): `PredicateTable` holds clauses, first-argument indexing (`#if arg1index`), profiling, spy points, and the `help` lookup.
- **Operators** (`Operator.cs`): operator and bracket tables consumed by the parser.

### Builtin predicates (three places must agree)

1. `Bootstrap.cs` contains `PredefinedPredicates`, a Prolog source string that is consulted when the engine starts. Some predicates there are plain Prolog. Native ones are declared as `head :== biName.`
2. `biName` is parsed into the `BI` enum (`Builtins.cs`) with `Enum.Parse` in `TermNodeList.cs`. An unknown name is only reported at startup as "Bootstrap.cs: unknown BI enum value".
3. The implementation is a `case BI.biName:` in the big `switch` in `Builtins.cs`.

Help text for `help/1` comes from the embedded resource `CsPrologHelp.resx`.

### Parsers (generated code)

`CSProlog/PG/` holds parsers produced by an LL(1) parser generator (`pg4main.exe`, run via `go.bat` / `jgo.bat`) from `PL.grm` (Prolog) and `JSON.grm`, using `Parser.tpl`.

- `PL.cs` and `JSON.cs` are generated. Change the `.grm` and regenerate rather than hand-editing them.
- `PrologParser.cs` and `JsonParser.cs` are the hand-written partial halves of the same parser classes. `BaseParser.cs` is the shared runtime.
- `PrologParserEx.cs` and `JsonParserEx.cs` are excluded from compilation in the csproj.

### Target-specific code

Code differs between targets through conditional compilation. `NETSTANDARD` is defined for `netstandard1.4`, and `mswindows` / `net35` for `net35`. `Internet.cs` and `SimpleDOMParser.cs` are excluded from the `netstandard1.4` build, so features depending on them (and many `#if !NETSTANDARD` blocks, for example SQL and config-file settings) exist only in the `net35` build. Changes must compile for both targets.
