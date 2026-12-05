---
url: /docs/csharp-api
title: C# API - CSProlog
$layout: CSProlog.Site.Layout.DocsLayout
---
# C# API

The `CSProlog.Core` package has the engine and the term types. All public types are in the `CSProlog` namespace.

## Terms

A Prolog term is one of four C# types, which all derive from `Term`. Terms never change after they are made.

| Type | Example | Prolog |
| --- | --- | --- |
| `Atom` | `new Atom("socrates")` | `socrates` |
| `Var` | `new Var("X")` | `X` |
| `Integer` | `new Integer(42)` | `42` |
| `Compound` | `new Compound("human", new Atom("socrates"))` | `human(socrates)` |

- An atom can have any name, such as `new Atom("Hello World")`.
- A variable name must start with an uppercase letter or an underscore.
- Two `Var` objects are different variables, even if they have the same name. Keep the object in a C# variable to use it again.
- `Integer` holds a `BigInteger`, so it can be of any size.
- A compound term needs at least one argument.

`Term.CreateList` builds a Prolog list.

```csharp
var list = Term.CreateList(new Atom("a"), new Atom("b")); // [a, b]
var empty = Term.CreateList();                            // []
```

A list is a chain of compound terms named `'.'`, as in ISO Prolog, and the empty list is the atom `[]`.

## Adding clauses

`AddClause` adds a fact, or a rule written as the compound term `:-(Head, Body)`.

```csharp
var engine = new PrologEngine();
var x = new Var("X");

engine.AddClause(new Compound("human", new Atom("socrates")));
engine.AddClause(new Compound(":-", new Compound("mortal", x), new Compound("human", x)));
```

## Running queries

`Solve` runs a query and returns `IEnumerable<Solution>`. A solution reads the value of a variable by the `Var` object.

```csharp
var who = new Var("Who");
foreach (var solution in engine.Solve(new Compound("mortal", who)))
{
    Console.WriteLine(solution[who]); // socrates
}
```

- Each step of the `foreach` loop backtracks into the query and finds the next solution.
- To get only the first solution, use `FirstOrDefault()`. To check whether there is a solution, use `Any()`.
- A variable that has no value gives a `Var`.

## Errors

A Prolog error comes out of `Solve` as a `PrologException`. Its `ErrorTerm` holds the error term, such as `error(existence_error(procedure, foo/0), _)`. Prolog code can catch the same error with `catch/3`.

```csharp
try
{
    engine.Solve(new Atom("foo")).ToList();
}
catch (PrologException exception)
{
    Console.WriteLine(exception.ErrorTerm);
}
```

## Cancelling a query

`Solve` takes a `CancellationToken`. When the token is cancelled, the next step of the enumeration throws `OperationCanceledException`.

```csharp
using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
foreach (var solution in engine.Solve(query, cancellation.Token))
{
    // ...
}
```

## Running queries without blocking the UI

`SolveAsync` returns `IAsyncEnumerable<Solution>`. It runs the query for a short time, then gives control back to the caller, again and again. On a single thread, as in Blazor WebAssembly, the UI keeps working during a long query, and a stop button can cancel it.

```csharp
await foreach (var solution in engine.SolveAsync(query, cancellationToken))
{
    // ...
}
```

## The occurs check

By default, unification has no occurs check, as in most Prolog systems. So `X = f(X)` makes a cyclic term. Turn on the occurs check to prevent cyclic terms. It costs some speed.

```csharp
var engine = new PrologEngine { OccursCheck = true };
```

Prolog code can also change it with `set_prolog_flag(occurs_check, true)`. A change takes effect right away, even in a running query.
