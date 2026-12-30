# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

C#Prolog: a Prolog interpreter written in C#, originally by John Pool (2007-2015), published on NuGet as `CSProlog` (LGPL v3).

In text that people read, write the name as "C#Prolog". Use `CSProlog` only for identifiers such as package IDs and namespaces, and `CSharpProlog` only in the repository URL. See "How the name is written" in [DESIGN-DECISIONS.md](DESIGN-DECISIONS.md).

`legacy/` keeps the documents of the old implementation for historical reasons: its `README.md`, `README.txt`, `LICENSE` (LGPL v3), `README (2007-2014).pdf` / `.doc` (the only place with release notes before v5), and `Docu/` (third-party reference papers, not project docs). They do not describe the rewrite.

The rewrite is licensed under the Mozilla Public License 2.0 (`LICENSE` at the repository root). The root `README.md` describes the rewrite.

## The rewrite

The engine and its C# API were rewritten from scratch, and released on NuGet as version 7. The work continues without a deadline on the `vnext7/main` branch, where the old implementation has been removed. The old code is still on `vnext/master` and in the git history, but it is not a model for the rewrite. [DESIGN-DECISIONS.md](DESIGN-DECISIONS.md) records the decisions and the open questions for it. Read it before discussing the new design, and update it whenever a design decision is made in the conversation.

## Build and test

- `dotnet build` and `dotnet test` at the repository root build and test `CSProlog.slnx`. The target is `net11.0`.
- `global.json` makes `dotnet test` run on Microsoft.Testing.Platform, so VSTest options such as `--logger` do not work. To run some of the tests, use `--filter` with a filter expression, such as `dotnet test --filter "FullyQualifiedName~CSProlog.Test.EngineTest"` or `dotnet test --filter "Name~Cut"`.
- The build enforces the code style in `.editorconfig`. `this.` qualification and `var` everywhere are warnings when missing.
- `dotnet build -c Release` also creates the NuGet packages (`CSProlog`, `CSProlog.Core`, `CSProlog.Syntax`) in `dist/`. Use it instead of `dotnet pack` on the solution, which failed with NU5026 because packing also runs during the build. The shared package settings, the version, and the target that puts the newest block of `RELEASE-NOTES.txt` into the package release notes are in `src/Directory.Build.props`. When editing `RELEASE-NOTES.txt`, never write "v." followed by a digit inside an item, because that target would cut the notes there.

## Layout

- `src/CSProlog` is the `CSProlog` meta package. It has no code and depends on `CSProlog.Core` and `CSProlog.Syntax`.
- `src/CSProlog.Core` is the core engine package (`CSProlog.Core`, namespace `CSProlog`). Internal APIs, such as defining builtin predicates and per-engine state, are visible to `tests/CSProlog.Core.Test` through `InternalsVisibleTo`.
- `site/CSProlog.Site` is the GitHub Pages site (home page, playground, documents, and the "Learn Prolog" tutorial), a Blazor WebAssembly app that is not packed. The documents are Markdown files in `Pages/Docs`, and the tutorial pages are in `Pages/Learn`, both turned into Razor components by MD2RazorGenerator, with code blocks highlighted by Prismizor (`PrismizorCodeBlock`). A code block with the language `prolog-run` becomes a runnable area (`PrologCell`), which runs its text with `PrologScript` of `CSProlog.Interaction`. `LearnPagesTest` checks the answers of every runnable area of the tutorial. `Playground.razor.ts` is compiled by Microsoft.TypeScript.MSBuild, and the csproj adds the compiled `.razor.js` as content so that it is published even on a clean checkout. Run the site with `dotnet run --project site/CSProlog.Site`. `.github/workflows/gh-pages.yml` publishes it with `-p:GHPages=true` (PublishSPAforGitHubPages.Build) and prerenders it (BlazorWasmPreRendering.Build). It runs when `vnext7/main` is pushed, and also by hand.
- `src/CSProlog.Interaction` is the shared logic of the CLI and the playground (`PrologSession`, not packed). `src/CSProlog.Cli` is the CLI (`CSProlog.Cli`, a .NET tool with the command and assembly name `csprolog`). Its file and `halt` predicates are in `CliBuiltins`, and `LineEditor` wraps PrettyPrompt for line editing on a terminal. `tests/CSProlog.Cli.Test` starts the built `csprolog.dll` as a separate process with XProcess, and checks its output.
- `src/CSProlog.Syntax` is the parser package (`CSProlog.Syntax`). It reads and writes Prolog text (`Tokenizer`, `PrologReader`, `TermWriter`, `OperatorTable`), translates DCG rules (`Dcg`), and adds `Consult`, `Solve(string)`, and other extension methods in `PrologSyntax`. It uses the internal APIs of the core package through `InternalsVisibleTo`, and keeps its per-engine state in `SyntaxState`. Its tests are in `tests/CSProlog.Syntax.Test`.
- `tests/CSProlog.Core.Test` holds NUnit tests with ChainingAssertion (`.Is(...)`). `TestTerms` has short helpers to build terms in tests.
- `benchmarks/CSProlog.Benchmarks` holds BenchmarkDotNet benchmarks of the engine (not packed). Run them with `dotnet run -c Release --project benchmarks/CSProlog.Benchmarks -p:GeneratePackageOnBuild=false -- --filter '*'`, which takes several minutes. Without that property, the Release build overwrites the packages in `dist/`. Don't build or test while they measure.
- Builtin predicates are registered in `CoreBuiltins.Register`, grouped by file (`TermBuiltins`, `Arithmetic`, `AllSolutions`, `DatabaseBuiltins`, `AtomBuiltins`, `ListBuiltins`, `TraceBuiltins`). Control constructs (`,`, `;`, `->`, `\+`, `call/N`, `catch/3`, `findall/3`, `bagof/3`, `setof/3`, and others) are run directly by `Machine.StepCall`, and are registered only so that nobody can redefine them.
- `PrologEngine.Solve` runs a `Machine`, which keeps goals (`Goal`) and choice points (`ChoicePoint`) in its own data instead of the C# call stack. Bindings and the trail live in `Bindings`, not in `Var`, because terms are immutable. A call finds the clauses by the first argument (`ClauseIndex`), and matches each head without copying the clause (`Clause.TryEnter` with `ClausePattern`). `PrologEngine.Tracer` receives the ports of traced calls (`Tracing.cs`). The machine tracks a traced call with `TraceBox`, `TraceExitGoal`, and `TraceFailChoicePoint`.
