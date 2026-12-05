# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

C#Prolog: a Prolog interpreter written in C#, originally by John Pool (2007-2015), published on NuGet as `CSProlog` (LGPL v3).

`legacy/` keeps the documents of the old implementation for historical reasons: its `README.md`, `README.txt`, `LICENSE` (LGPL v3), `README (2007-2014).pdf` / `.doc` (the only place with release notes before v5), and `Docu/` (third-party reference papers, not project docs). They do not describe the rewrite.

The rewrite will be licensed under the Mozilla Public License 2.0. A new `LICENSE` and `README.md` for the repository root are not written yet.

## Planned rewrite

The engine and its C# API are being rewritten from scratch, without a deadline. The work goes on the `vnext7` branch, where the old implementation has been removed. The old code is still on `vnext/master` and in the git history, but it is not a model for the rewrite. [DESIGN-DECISIONS.md](DESIGN-DECISIONS.md) records the decisions and the open questions for it. Read it before discussing the new design, and update it whenever a design decision is made in the conversation.

## Build and test

- `dotnet build` and `dotnet test` at the repository root build and test `CSProlog.slnx`. The target is `net11.0`.
- `global.json` makes `dotnet test` run on Microsoft.Testing.Platform, so VSTest options such as `--logger` do not work. To run some of the tests, use `--filter` with a filter expression, such as `dotnet test --filter "FullyQualifiedName~CSProlog.Test.EngineTest"` or `dotnet test --filter "Name~Cut"`.
- The build enforces the code style in `.editorconfig`. `this.` qualification and `var` everywhere are warnings when missing.

## Layout

- `src/CSProlog.Core` is the core engine package (`CSProlog.Core`, namespace `CSProlog`). Internal APIs, such as defining builtin predicates and per-engine state, are visible to `tests/CSProlog.Core.Test` through `InternalsVisibleTo`.
- `src/CSProlog.Syntax` is the parser package (`CSProlog.Syntax`). It reads and writes Prolog text (`Tokenizer`, `PrologReader`, `TermWriter`, `OperatorTable`), translates DCG rules (`Dcg`), and adds `Consult`, `Solve(string)`, and other extension methods in `PrologSyntax`. It uses the internal APIs of the core package through `InternalsVisibleTo`, and keeps its per-engine state in `SyntaxState`. Its tests are in `tests/CSProlog.Syntax.Test`.
- `tests/CSProlog.Core.Test` holds NUnit tests with ChainingAssertion (`.Is(...)`). `TestTerms` has short helpers to build terms in tests.
- Builtin predicates are registered in `CoreBuiltins.Register`, grouped by file (`TermBuiltins`, `Arithmetic`, `AllSolutions`, `DatabaseBuiltins`, `AtomBuiltins`, `ListBuiltins`). Control constructs (`,`, `;`, `->`, `\+`, `call/N`, `catch/3`, `findall/3`, `bagof/3`, `setof/3`, and others) are run directly by `Machine.StepCall`, and are registered only so that nobody can redefine them.
- `PrologEngine.Solve` runs a `Machine`, which keeps goals (`Goal`) and choice points (`ChoicePoint`) in its own data instead of the C# call stack. Bindings and the trail live in `Bindings`, not in `Var`, because terms are immutable.
