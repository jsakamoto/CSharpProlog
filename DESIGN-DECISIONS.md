# Design Decisions

This file records design decisions for the rewrite of this Prolog engine and its C# API. The old implementation was hard to work with, so I rebuilt it from scratch. The rewrite was released as version 7, and it keeps growing without a deadline. In older entries, "the current code" means the old implementation.

Add an entry when a decision is made. Write what was decided and, if it was given, why. Do not write a reason that nobody stated. Move an item from "Open questions" to "Decisions" only after it is decided.

## Guiding principles

- **Start small.** Keep future extensions in mind, but do not add a design now if it can be added later without a breaking change. Decide now only the things that would be a breaking change to change later.
- **Target the latest .NET and C#.** The target is the latest .NET and C# as of December 2026, which are .NET 11 and C# 15. Use new language and runtime features actively.
- **Design from scratch.** The rewrite is designed from a clean slate. The current code in this repository is not a model to follow.
- **Avoid global state.** Avoid anything that works like a global variable, such as static mutable fields or registries shared by the whole process.
- **Works in Blazor WebAssembly.** The packages are also used inside Blazor WebAssembly. The GitHub Pages site has an introduction page, a playground (a CLI-like page where each line of Prolog text is passed to the engine and the results pile up), and help documents. So the packages must not depend on the file system, must work with trimming, and must not need reflection.
- **Async versions are first-class (added on 2026-12-12).** When a public API is added, consider its async version at the same time, not later. An API that runs Prolog goals, reads or writes outside the engine, or waits for the host or the user gets an async version that takes a `CancellationToken`, unless there is a reason not to. On a single thread, as in Blazor WebAssembly, a sync API that runs a goal can freeze the page with no way to stop it. `ConsultAsync` was missed at first for this reason, and was added in version 7.2.0. An API that only builds, reads, or writes terms in memory, such as `FormatTerm`, needs no async version.
- **License.** The rewrite is licensed under the Mozilla Public License 2.0 (MPL-2.0). The old implementation was LGPL v3, and its license file is kept in `legacy/`. The repository root has the MPL-2.0 `LICENSE` and a new `README.md`.

## Decisions

### All terms are built with `new` (2026-12-04)

Every kind of term is built with a constructor, such as `new Atom("socrates")` and `new Var("X")`. There are no static factory methods like `Atom.Of("socrates")`. A faster atom comparison (interning) can be added later inside the engine, without changing the API.

### No implicit conversions to terms (2026-12-04)

There is no implicit conversion from C# values to terms. This covers `string` to `Atom`, and also `int` or `double` to number terms.

### Variables have identity by instance (2026-12-04)

Two `new Var("X")` calls make two different variables. The name is only for display. A solution is read with the `Var` object as the key, such as `solution[X]`, so a typo in a variable name is a compile error. Identity by name is used only when Prolog text is parsed, where it follows the usual Prolog rule.

### Terms are immutable (2026-12-04)

Terms never change after they are made. The engine or the solution keeps variable bindings. So the same term object can be used in many queries safely. In the current code, a variable object holds its own binding and changes while a query runs.

### Queries return `IEnumerable<Solution>` (2026-12-04)

Asking for the next solution by backtracking is the same as moving to the next item in `foreach`. To get only the first solution, use `FirstOrDefault()`.

### No shorthand syntax for building terms (2026-12-04)

The following ideas to make term building shorter were rejected.

- Short factory functions imported with `using static`, such as `C("mortal", A("socrates"))`.
- Functor objects that build a term with an indexer, such as `human[X]`.
- Parsing Prolog text as a way to build terms in C# code, such as `Term.Parse("mortal(X)")`.
- An implicit conversion from `string` to `Atom`.

### The first set of term types (2026-12-04)

- The base of all terms is `Term`, declared as a C# 15 `closed class`. A closed class is abstract, and only types in the same assembly can derive from it directly, so users cannot make their own term types. A `switch` that handles every term type is exhaustive without a default arm. See "Term types use inheritance, not a union" below. (This replaces the first plan, which was an abstract class with an `internal` constructor.)
- The first concrete types are `Atom`, `Var`, `Compound`, and `Integer`. They derive from `Term`, and they are all `sealed`.
- `Integer` exposes its value as `BigInteger` from the start. Changing the property type later would be a breaking change. The engine may keep small values as `long` inside.
- Term types are not C# `record` types. A `record` adds public members such as `with` support, `Deconstruct`, a copy constructor, and its own `ToString` format, and those can never be removed. Each type is a `sealed class` that implements `IEquatable<T>` itself.
- Floating point numbers and strings come later, as new term types. Until then, the parser rejects float literals and double-quoted text such as `"abc"`. So the meaning of `"abc"` can be decided later without changing how existing code works. (Floats were added on 2026-12-05 as `Float`. See "Floats" below. The meaning of `"abc"` was decided on 2026-12-05. See "Double-quoted text" below.)
- Constructors start strict. For example, a `Compound` needs at least one argument, and a `Var` needs a name. Making a rule looser later is not a breaking change, but making it stricter is. `new Var()` without a name can be added later as a new overload.

### Names of atoms and variables (2026-12-04)

- An `Atom` accepts any string as its name, including names with spaces like `'Hello World'` and the empty atom `''`. These are valid atoms in Prolog.
- A `Var` name must be a name that reads as a variable when it is written out as Prolog text. So it starts with an uppercase letter or `_`, like `X` or `_Foo`, and the rest are letters, digits, or `_`. Names like `x`, `X-1`, or `My Var` are rejected. Allowing names such as lowercase ones would confuse readers, because in Prolog text they mean atoms, not variables. Which characters count as letters (ASCII only or Unicode) follows the rule of the Prolog parser, which is not designed yet.
- A name that breaks the rule throws `ArgumentException`. A null name throws `ArgumentNullException`.

### `Compound` constructor and members (2026-12-04)

```csharp
public Compound(string name, params ReadOnlySpan<Term> arguments)
public string Name { get; }
public IReadOnlyList<Term> Arguments { get; }
```

- **The name is a `string`.** In Prolog the name of a compound term is an atom, but taking an `Atom` would make every call longer, like `new Compound(new Atom("mortal"), X)`. If atom interning is added later, `Compound` can keep an interned `Atom` inside and still return a string from `Name`. Like an `Atom` name, any string is accepted.
- **Arguments are taken as `params ReadOnlySpan<Term>`.** With `params Term[]`, the compiler makes an array for each call, and `Compound` must copy it again, because terms are immutable and the caller could change the array later. With `params ReadOnlySpan<Term>`, a call like `new Compound("f", a, b)` makes no array on the heap, and `Compound` copies the arguments into its own array only once. A `Term[]` can still be passed. An overload that takes a `List<Term>` or similar can be added later.
- **`Compound` does not implement `IReadOnlyList<Term>` itself (2026-12-05).** A review suggested it, to save the read-only wrapper that each `Compound` makes for `Arguments`. The user rejected it, because a compound term is not a list of its arguments. Making the wrapper only when `Arguments` is first read was also not chosen, because the engine reads `Arguments` for every call of a builtin predicate, so it would save little.
- **Arguments are exposed as `IReadOnlyList<Term>`.** An interface leaves room to change how `Compound` stores its data inside, for example a long list kept as an array that returns the first element and the rest of the list when a cell's arguments are read. `ImmutableArray<Term>` would force an array inside.
- The property is named `Arguments`, not `Args`, because .NET naming rules avoid abbreviations. An `Arity` property is not added now. `Arguments.Count` does the same, and `Arity` can be added later without a breaking change.

### Term types use inheritance, not a union (2026-12-04)

The term types derive from `closed class Term`. A C# 15 union type, such as `public union Term(Atom, Var, Compound, Integer);`, was considered and not chosen.

```csharp
public closed class Term { ... }
public sealed class Atom : Term { ... }
public sealed class Var : Term { ... }
public sealed class Compound : Term { ... }
public sealed class Integer : Term { ... }
```

**How this was decided**

Both ways give an exhaustive `switch` and stop users from adding their own term types. They differ in these points.

1. **A union can hold nothing.** The compiler turns a union into a struct that keeps its content in one `object?` property named `Value`. So `default(Term)`, or an item of `new Term[3]`, is a `Term` with a null content. Nullable reference type annotations do not apply to a struct, so the compiler gives no warning. The engine would have to handle a null content in every `Term` it gets, and a `switch` without a `null` arm could throw `SwitchExpressionException`. With inheritance, null still exists, but nullable reference type annotations warn about it.
2. **Shared behavior.** All terms share behavior, such as `ToString` in Prolog syntax, equality, and hash codes. With inheritance, each type overrides a virtual method of `Term`. A union has no virtual dispatch, so it would need a `switch` in the union body, or the same method written in each class.
3. **What each feature is for.** Unions are meant to combine existing types that are not related, such as a result that is either a success or a failure. Every Prolog term really is a term, so inheritance fits.

Adding a new term type later (such as a float or a string) has the same effect either way. A user's exhaustive `switch` gets a warning, not an error. A `switch` without a default arm throws at run time when it meets the new type.

### Lists are nested `Compound` cells, in the ISO style (2026-12-04)

A list is a chain of cells. Each cell is a `Compound` named `'.'` with two arguments, the first element and the rest of the list. The empty list is the plain atom `[]`. There is no dedicated list type. So `[a, b, c]` is `new Compound(".", a, new Compound(".", b, new Compound(".", c, new Atom("[]"))))` in C#.

- With only one way to represent a list, unification and builtin predicates that take terms apart (such as `functor/3` and `arg/3`) need no special code for lists. Partial lists like `[a|T]` and terms like `[a|b]` fit as they are.
- The API only promises that a cell is a `Compound`. So how `Compound` stores its data inside (for example, a long list kept as an array) can change later without changing the API.
- The SWI-Prolog 7 style (cell name `'[|]'`, and `[]` as a special constant that is not an atom) was not chosen. It would need a new term type for the empty list.
- A helper to build lists from C# is decided separately. See "Lists are built with `Term.CreateList`" below. A helper that reads the elements of a list does not build a term, so the rule that all terms are built with `new` does not apply to it.

### Lists are built with `Term.CreateList` (2026-12-04)

The API to build a list from C# is a static method on the base class, `Term.CreateList(params Term[] items)`. Its return type is `Term`, and zero items are allowed. There is no hurry to implement it.

```csharp
var list = Term.CreateList(new Atom("foo"), new Atom("bar"));   // [foo, bar]
var empty = Term.CreateList();                                   // []
```

**How this was decided**

1. The first idea was `Compound.CreateList(...)`, a static method on `Compound`.
2. The empty list is the atom `[]`, not a `Compound`. So there were two choices.
   - Return `Compound` and reject zero items. The return type matches the class name. But a caller that converts a C# collection that may be empty has to check for that and use `new Atom("[]")` itself. Changing the return type to `Term` later would be a breaking change.
   - Return `Term` and allow zero items. The caller needs no check. But a method on `Compound` that sometimes returns an `Atom` looks odd.
3. Returning `Term` was chosen, because collections that are converted to lists are often empty in real use. To remove the odd look, the method was moved to the base class `Term`.

**Exception to the `new` rule**

This method is an exception to the rule that all terms are built with `new`. It is accepted because it is not a second way to build a term type that already has a constructor, as `Atom.Of` would be. It builds a structure of many cells at once.

**Left for later**

An overload that takes a tail, for partial lists like `[a, b | T]`, can be added later without a breaking change. Because a `params` parameter must come last, it will need a different signature, such as `CreateList(IEnumerable<Term> items, Term tail)`.

### Builtin predicates: who can define them (2026-12-04)

- The goal is a public API, so that library users can define their own predicates in C#.
- We also want to split the library into several NuGet packages, such as a core Prolog package and a package that adds predicates to read JSON. Add-in packages add their predicates to the engine with the same API.
- At first, the API is `internal`, and our own packages see it through `InternalsVisibleTo`. We expect to change the API while we build things, and an internal API can change without breaking users. It becomes public when it is stable.
- Because of this, an add-in package depends on one exact version of the core package, such as `[1.2.3]`. If the internal API of the core package changes, an older add-in package would stop working with it.
- The entry point that turns on an add-in package (for example, an extension method that registers the JSON predicates to an engine) is called by users, so it is public API. Its shape is decided when the JSON package is made.

### Builtin predicates: shape of a C# predicate (2026-12-04)

The user left this design to Claude. It is internal for now, so it may change.

```csharp
internal delegate bool DeterministicPredicate(
    PredicateContext context, IReadOnlyList<Term> arguments);

internal delegate IEnumerable<bool> NondeterministicPredicate(
    PredicateContext context, IReadOnlyList<Term> arguments);
```

- A predicate gets a `PredicateContext` along with its arguments. Terms are immutable and the engine keeps the bindings, so the predicate needs the engine to read the current value of a variable and to unify. At first, `PredicateContext` gives only `Resolve(Term)` (follow bindings to the current value) and `Unify(Term, Term)` (returns `true` on success). More can be added later.
- A deterministic predicate returns `true` for success and `false` for failure.
- A nondeterministic predicate is a C# iterator. Each `yield return` is one try. `true` means a solution was found. `false` means this try failed, so the engine undoes its bindings and calls `MoveNext` right away. When backtracking comes back to the predicate, the engine undoes the bindings and calls `MoveNext` for the next solution. The predicate fails when the iterator ends. When a cut removes the predicate's choice point, the engine disposes the iterator.
- `arguments` is an `IReadOnlyList<Term>`, the same type as `Compound.Arguments`.
- Control constructs such as `,`, `;`, `->`, `!`, `call/N`, `catch/3`, and `findall/3` are not defined this way. They are part of the engine core.

```csharp
// Example of a nondeterministic predicate (between/3); getting low and high is omitted.
IEnumerable<bool> Between(PredicateContext context, IReadOnlyList<Term> arguments)
{
    for (var i = low; i <= high; i++)
    {
        yield return context.Unify(arguments[2], new Integer(i));
    }
}
```

### Builtin predicates: registration (2026-12-04)

Predicates are registered explicitly in code, one by one. There is no discovery by attributes or reflection. It looks convenient at first, but it causes bigger problems later.

Predicates are registered to each engine instance, not to anything shared by the whole process. So each engine can have a different set of add-ins, and there is no global state.

### Builtin predicates: errors (2026-12-04)

A C# predicate reports an error, such as a wrong type of argument, by throwing a C# exception (a `PrologException`, name not final) that holds a Prolog error term like `type_error(atom, 123)`. The engine turns it into a Prolog exception, which Prolog code can catch with `catch/3`.

### All builtin predicates are written in C# (2026-12-04)

Builtin predicates are written in C#, even ones that could be written in Prolog, such as `append/3` and `member/2`. The engine does not load Prolog source at startup. This keeps the cold start short, and writing the internals in Prolog is not a goal.

### The engine can pause and resume, ready for async (2026-12-04)

Async support will surely be needed. The plan is to make the engine ready for it now, and to add the async APIs later.

- **Now.** The engine does not run Prolog by C# recursive calls. It keeps the goals and choice points in its own data structures and runs them in one loop. So it can pause at any predicate call and resume later. This also avoids a C# stack overflow on deep Prolog recursion.
- **Later.** An API to define async predicates. Adding it is not a breaking change, because the predicate API is internal at first.
- **Added on 2026-12-04.** `PrologEngine.SolveAsync` returns `IAsyncEnumerable<Solution>`. It runs the machine for about 15 milliseconds, then gives control back with `await Task.Yield()`, so that on a single thread (as in Blazor WebAssembly) the UI keeps working and a stop button can cancel the query. It was added before the parser package because of the Blazor WebAssembly use.
- If the engine were built on C# recursive calls, it could not pause while it waits for an async predicate. Adding async later would then mean rebuilding the engine core.

### Prolog text is handled by a separate package (2026-12-04)

The core engine package knows nothing about Prolog syntax. A separate package parses Prolog text and passes the result to the engine. With it, users can load a program from a string (like `ConsultFromString` in the current code) and run a query written as a Prolog text string.

This does not go against "No shorthand syntax for building terms". That decision is about building terms in C# code. This package is for loading Prolog programs and queries written as text.

### The core engine and the parser package (2026-12-04)

```csharp
// Image of the parser package API (names not final)
engine.Consult("human(socrates). mortal(X) :- human(X).");

foreach (var solution in engine.Solve("mortal(Who)."))
{
    Console.WriteLine(solution["Who"]);
}
```

- **Adding clauses from C#.** The core engine has a public API to add facts and rules as terms, such as `engine.AddClause(Term)`. The parser package adds the clauses it parses through this API too.
- **Reading a text query by variable name.** A query from text has no `Var` objects in the user's C# code, so `solution[X]` cannot be used. The parser package's `Solve(string)` returns its own solution type that reads results by variable name, such as `solution["Who"]`. Inside, it holds the core `Solution` and a table from variable names to `Var` objects. The core `Solution` has no lookup by name, because in a query built in C#, two `new Var("X")` calls make two different variables with the same name, so a name does not point to one variable.
- **The operator table.** `op/3` changes how later text is parsed and printed, so the operator table belongs to the parser package. It is kept per engine instance, not as global state. The parser package cannot add fields to the engine class, so the core engine provides a place where add-in packages keep their own state per engine.
- **Printing terms.** `Term.ToString` in the core does not know operators, and prints only the canonical form, such as `+(1, 2)`. Operator-aware output, such as `1 + 2`, comes from the parser package. The parser package registers `write/1`, `writeq/1`, and `read/1` as add-in predicates.
- **Syntax errors.** When `Consult` or `Solve(string)` gets text with a syntax error, the parser package throws an exception.

### Per-engine state for add-in packages (2026-12-04)

The user left this design to Claude. It is part of the internal add-in API, so it may change.

```csharp
// In the core engine (internal, visible to our packages through InternalsVisibleTo)
internal void AddState<T>(T state) where T : class;              // throws if a T is already there
internal T GetState<T>() where T : class;                        // throws if no T is there
internal bool TryGetState<T>([NotNullWhen(true)] out T? state) where T : class;
```

- Each engine instance keeps a table from a type to one object of that type. This is like `IFeatureCollection` in ASP.NET Core.
- Each add-in package uses its own `internal` class as the type, such as `OperatorTable` in the parser package. Other packages cannot name that type, so they cannot read or change the state.
- The add-in package's registration method creates the state and calls `AddState`. Its predicates read it with `GetState`. `PredicateContext` gives the same methods, so a predicate such as `op/3` can reach the state of its engine.
- Calling `AddState` twice for the same type throws. This catches an add-in package that is registered twice to the same engine.
- Not chosen. A `ConditionalWeakTable<Engine, ...>` in each add-in package. It needs a static table shared by the whole process, which goes against "Avoid global state".

### Syntax errors (2026-12-04)

The user left this design to Claude.

```csharp
public class PrologException : Exception                 // core package
{
    public Term ErrorTerm { get; }                       // such as error(type_error(atom, 123), _)
}

public class PrologSyntaxException : PrologException     // parser package
{
    public int Line { get; }      // 1-based
    public int Column { get; }    // 1-based
}
```

- `PrologSyntaxException` derives from `PrologException`, the exception that C# predicates throw to report a Prolog error (see "Builtin predicates: errors"). Its `ErrorTerm` is the ISO syntax error term, `error(syntax_error(Description), _)`. So a C# caller can catch `PrologSyntaxException` to get the position, or catch `PrologException` for every Prolog error. When `read/1` meets a syntax error inside Prolog code, the engine turns it into a Prolog exception like any other `PrologException`, and Prolog code can catch it with `catch/3`.
- `PrologException` is public, because a Prolog exception that nobody catches comes out of `Solve` to the C# caller as a `PrologException`. It is not sealed, so that add-in packages can derive from it.
- The position is the start of the error. `Line` and `Column` are 1-based. `Column` counts UTF-16 code units (the same as a `string` index), and a tab counts as one. An end position, a character offset, and a source name (such as a file name) can be added later without a breaking change.
- `Consult` stops at the first syntax error. Clauses read before the error stay added. It cannot be all-or-nothing anyway, because directives such as `:- op(...)` run while the text is being read, and they change how the rest of the text is parsed.

### A CLI on top of the packages (2026-12-04)

There is also a C#Prolog CLI (console application), built on the core engine and the parser package.

- It is an interactive console like the ones that common Prolog systems have.
- Add-in packages can be added by an option when it starts.
- It has a command history.
- It is shipped as a .NET tool, so it can be installed as a .NET tool and also run with the `dnx` command.

### The CLI turns on add-in packages that ship with it (2026-12-04)

The CLI references our add-in packages, such as the JSON package, from the start. A startup option such as `--addin json` makes the CLI call the registration method of that add-in package explicitly. The CLI does not load add-in assemblies at run time.

- The add-in API is internal for now, so only our own packages can be add-ins. Loading other people's add-ins would have nothing to load.
- Loading at run time needs reflection to find the registration method. That goes against the idea of "no discovery by attributes or reflection".
- Loading at run time does not work with Native AOT. This way, the CLI can still use Native AOT for a faster start.
- Loading add-ins at run time can be added later as a new startup option, when the add-in API becomes public. A new CLI option is not a breaking change.

### Queries can be cancelled from the start (2026-12-04)

The core engine supports cancelling a query from its first version. The CLI needs it to stop a long or endless query with Ctrl+C.

- `Solve` takes a `CancellationToken`, for example as an optional parameter `CancellationToken cancellationToken = default`.
- The engine checks the token in its main loop. When the token is cancelled, the next step of the enumeration throws `OperationCanceledException`.
- `PredicateContext` also gives the token, so that a C# predicate that runs for a long time can check it.

### Arithmetic is integer only until floats come (2026-12-04, replaced by "Floats" on 2026-12-05)

There is no floating point term type yet (see "The first set of term types"), so arithmetic works on integers only.

- `/` and `**` are not available yet. In ISO Prolog, they can give a float. For now, `X is 1 / 2` throws `type_error(evaluable, (/)/2)`.
- They are added when floats come. Code that used to get an error then gets a value, and code that worked keeps working, so this is not a breaking change.
- `^` with a negative exponent gives an integer only for `1` and `-1`. Other cases throw `type_error(float, Base)`, as ISO says.

### Floats (2026-12-05)

The user chose these.

- **A new term type `Float`.** It is a `sealed class` next to `Integer`, and holds a C# `double` (an IEEE 754 64-bit float), like the floats of ISO Prolog and SWI-Prolog. `decimal` and decimals of any precision were not chosen, because they are not ISO Prolog floats.
- **`/` always gives a float, as in ISO Prolog.** `7 / 2` is `3.5`, and `4 / 2` is `2.0`, not `2`. SWI-Prolog gives an integer when the division has no remainder, but this was not chosen, to stay with ISO as other parts of the engine do.
- **Standard order.** Numbers are compared by value. When an integer and a float have the same value, the float comes first, as in SWI-Prolog. So `1.0 @< 1` and `1 @< 1.5` are both true.
- **Errors.** Division by zero, overflow, and a result that is not a number throw `evaluation_error(zero_divisor)`, `evaluation_error(float_overflow)`, and `evaluation_error(undefined)`. A float term is never infinity or NaN.

These were decided by Claude while implementing, without stopping to ask.

- **The constructor is strict.** `new Float(double.NaN)` and infinities throw `ArgumentOutOfRangeException`, so that a `Float` from C# follows the same rule as one from arithmetic.
- **`0.0` and `-0.0`.** They are equal in arithmetic (`0.0 =:= -0.0`), but they are different terms. They do not unify, `0.0 == -0.0` fails, and `-0.0` comes first in the standard order. This is the same as SWI-Prolog.
- **Exact comparison of an integer and a float.** `=:=`, `<`, and the standard order compare the exact values. An integer is not turned into a float first, so `2^53 + 1 > 2.0^53` is true, although `2^53 + 1` becomes `2.0^53` as a float.
- **`/` with integers too large for a `double`.** The integers are divided as integers first, and only the quotient becomes a float. So `10^400 / 10^399` is `10.0`, not `float_overflow`, and `10^400 / 0` is `zero_divisor`. (Added after a Copilot review on 2026-12-05.)
- **`**` always gives a float**, as in ISO Prolog, so `2 ** 3` is `8.0`. `^` gives an integer for two integers, and a float when one of them is a float.
- **`truncate`, `round`, `ceiling`, and `floor` also take an integer**, and give it back as it is. ISO throws `type_error(float, X)` for an integer, but SWI-Prolog accepts it. `round` rounds a half away from zero, so `round(-2.5)` is `-3`, as in SWI-Prolog and GNU Prolog.
- **Functions.** `float`, `float_integer_part`, `float_fractional_part`, `sqrt`, `sin`, `cos`, `tan`, `asin`, `acos`, `atan/1`, `atan/2`, `atan2/2`, `exp`, `log/1`, and the constants `pi` and `e`. Integer-only functions, such as `//`, `mod`, and `/\`, throw `type_error(integer, X)` for a float. `log(0)` and `atan2(0, 0)` throw `evaluation_error(undefined)`.
- **Text of a float.** A float is written with the shortest digits that read back to the same value, and always with a fraction, such as `1.0`, `0.1`, and `-0.0`. When the exponent is 15 or more, or -5 or less, it is written with an exponent, such as `1.0e15` and `1.0e-5`, as in SWI-Prolog.
- **Reading a float.** As in ISO Prolog, a float needs digits on both sides of the dot. `1.5`, `1.0e10`, and `1.5E-3` are floats. `1e10` is not, and `X = 1.` ends the clause with the integer `1`. A float too large for a `double`, such as `1.0e400`, is the syntax error `illegal_number`.

### Double-quoted text (2026-12-05)

The user chose these.

- **The meaning of `"abc"` follows the ISO Prolog flag `double_quotes`.** Its values are `codes` (a list of character codes), `chars` (a list of one-character atoms), and `atom`. All of them are made of the existing term types, so no new term type is needed for this.
- **The default is `codes`**, the ISO default. SWI-Prolog reads `"abc"` as its own string type by default, but this was not chosen.
- **A string type is not added now.** It can be added later as a new value of `double_quotes`, such as `string`. Making it the default then would change what `"abc"` means, so it would be a breaking change.

These were decided by Claude while implementing, without stopping to ask.

- **Each engine keeps its own table of flags.** The core engine had one fixed table of flags. Now each `PrologEngine` keeps a list of flags, and an add-in package adds its own flags to it with the internal `DefineFlag`. The parser package adds `double_quotes`, and keeps its value in `SyntaxState`, because only the reader uses it. `current_prolog_flag/2` lists the flags in the order they were added, so `double_quotes` exists only after the parser package is used on the engine.
- **The flag is read when the text is parsed, not when it is tokenized.** So `:- set_prolog_flag(double_quotes, chars).` in a consulted text changes how the clauses after it are read, as `op/3` does.
- **Escapes.** Double-quoted text uses the same escapes as a quoted atom, and `""` inside it is one `"`. A character outside the BMP is one code or one char, not two UTF-16 code units.

### The goal of the core package (2026-12-04)

The core package is complete when it has enough ISO builtin predicates for common Prolog programs to run on the parser package and the CLI. That means these groups.

- **The machine and control constructs.** `,`, `;`, `->`, `\+`, `!`, `call/N`, `once/1`, `ignore/1`, `forall/2`.
- **Exceptions.** `catch/3` and `throw/1`.
- **Integer arithmetic.** `is/2` and the comparisons.
- **Type checks and term comparison.** Such as `var/1`, `==/2`, `@</2`, and `compare/3`.
- **Taking terms apart and building them.** `functor/3`, `arg/3`, `=../2`, `copy_term/2`.
- **All solutions.** `findall/3`, `bagof/3`, `setof/3`.
- **Changing the database.** `assertz/1`, `asserta/1`, `retract/1`, `abolish/1`, `clause/2`, `current_predicate/1`.
- **Atoms and characters.** `atom_length/2`, `atom_concat/3`, `sub_atom/5`, `atom_chars/2`, `atom_codes/2`, `char_code/2`, `number_chars/2`, `number_codes/2`.
- **Lists.** `append/3`, `member/2`, `memberchk/2`, `length/2`, `reverse/2`, `nth0/3`, `nth1/3`, `last/2`, `select/3`, `msort/2`, `sort/2`, `keysort/2`.

Floats, strings, input and output, and operators are outside this goal. Floats and strings come later, and input, output, and operators belong to the parser package. (Floats were added on 2026-12-05.)

### Details decided while building the core (2026-12-04)

These were decided by Claude while implementing, without stopping to ask.

- **Library predicates can be replaced.** The list predicates that are not ISO builtins (`append/3`, `member/2`, `memberchk/2`, `reverse/2`, `nth0/3`, `nth1/3`, `last/2`, `select/3`) are library predicates. When user code adds clauses for one of them, the user predicate replaces it, as in SWI-Prolog. Other builtin predicates throw `permission_error` instead.
- **All user predicates are dynamic.** Every predicate defined by clauses can be changed with `assert` and `retract`, whether it was added by `AddClause` or by `assertz/1`. There is no `dynamic` declaration yet. (`dynamic/1` was added later. See "Core additions for the parser package".) A predicate whose clauses were all retracted fails when called. `abolish/1` removes it, so a call then throws `existence_error`.
- **Logical update view.** A running call sees the clauses that existed when it started, even if clauses are added or retracted later. Each predicate keeps its clauses in an immutable list.
- **Order of variables.** The standard order puts variables in the order in which one query first compares them. ISO only asks for a fixed order, and this needs no global counter. Backtracking forgets the order of the variables first compared after the choice point, so that a failure-driven loop does not make the table grow. (Added on 2026-12-05.)
- **Characters are code points.** Lengths and positions in atom predicates count Unicode code points, so an emoji counts as one character.
- **Numbers from text.** `number_codes/2` and `number_chars/2` read integers such as `42`, `-7`, `0x1F`, `0o17`, and `0b101`, after optional leading layout. Other text throws `syntax_error(illegal_number)`. (Floats such as `1.5` and `-1.0e10` were added on 2026-12-05.)

### Details decided while fixing the bugs found in the review (2026-12-05)

- **`tab/1`.** A negative count throws `domain_error(not_less_than_zero, N)`, as other builtin predicates do for a negative count. This was chosen by the user. A count larger than an `int` throws `representation_error(max_integer)`.
- **Counts and positions larger than an `int`.** `atom_length/2` and `sub_atom/5` have no answer for them, because no atom is that long. `length/2` throws `resource_error(memory)` when it would have to build a list that long. `representation_error(max_arity)` is used only for an arity, such as in `functor/3`.
- **`^` with a large exponent.** `0`, `1`, and `-1` give their value for any exponent. Another base with an exponent larger than an `int` throws `resource_error(memory)`.
- **`current_predicate/1`.** It also finds a predicate that has no clauses, such as one made by `dynamic/1` or one whose clauses were all retracted, as SWI-Prolog does. `abolish/1` removes it.
- **Messages after consulting.** `PrologSession.Consult` compares the clause objects before and after, not their numbers, so retracting one clause and adding another gives both messages.
- **Writing operator atoms.** An atom that is an operator gets parentheses when it is an operand of an infix or postfix operator, such as `(-)+a`, as in SWI-Prolog.
- **Ctrl+C while the CLI waits for a key.** After an answer and at a traced port, the CLI waits for a key without blocking, so Ctrl+C stops the query at once.

### More builtin predicates for control, terms, and the database (2026-12-12)

The user chose to add `repeat/0` (issue #56) together with `not/1`, `retractall/1`, `ground/1`, and `term_variables/2`. These details were decided by Claude while implementing.

- **`not/1` is a control construct**, run by the machine in the same way as `\+/1`, so it cannot be redefined. ISO Prolog does not have `not/1`, but SWI-Prolog also treats it as a system predicate. DCG rules do not treat `not` specially, as in SWI-Prolog.
- **`retractall/1` on an unknown predicate makes it dynamic**, as ISO Prolog and SWI-Prolog do, so a later call fails instead of throwing `existence_error`. On a builtin or library predicate it throws `permission_error`, as `retract/1` does.
- **`ground/1` and `term_variables/2` on a cyclic term** throw `type_error(acyclic_term, X)`, as copying and resolving do. SWI-Prolog accepts cyclic terms here.

### The library packages declare trimming and Native AOT compatibility (2026-12-05)

`CSProlog.Core` and `CSProlog.Syntax` set `IsAotCompatible`. So the trimmer can trim them, for example when a Blazor WebAssembly app is published, and the build warns about code that does not work with trimming or Native AOT.

### The CSProlog meta package (2026-12-04)

The existing NuGet package ID `CSProlog` is used for a meta package that references `CSProlog.Core` and `CSProlog.Syntax`. Its version 7 and later contain the rewrite, so users of version 6 get the new implementation by updating the package, with code changes. The README is written as if version 7 of the three packages were already released. The meta package is the project `src/CSProlog`.

### The parser package (2026-12-04)

These were decided by Claude while implementing the parser package, without stopping to ask.

- **Name.** The package is `CSProlog.Syntax`. Its public types are in the namespace `CSProlog`, like the core package.
- **Public API.** Extension methods on `PrologEngine` in the class `PrologSyntax`. `Consult(string)`, `ConsultAsync(string)` (added on 2026-12-12, see "Directives without blocking"), `Solve(string)`, `SolveAsync(string)`, `FormatTerm(Term, bool quoted)`, and `SetOutput(TextWriter)`. `Solve(string)` returns `TextSolution`, which reads values by variable name, lists the visible variable names (names that start with `_` are hidden), and has `ToString()` such as `X = 1, Y = f(_G1)`.
- **Registration.** The first call of any of these methods adds the syntax state and the predicates of the package to that engine. No separate registration call is needed for now. A public registration method can be added later without a breaking change.
- **Output.** `write/1`, `writeq/1`, `print/1`, `write_canonical/1`, `write_term/2`, `nl/0`, and `tab/1` write to one `TextWriter` per engine. It is `Console.Out` until `SetOutput` changes it. There are no streams yet.
- **No `read/1` yet.** It was planned for this package, but it needs input streams, which do not exist yet.
- **Directives.** `Consult` runs `:- Goal` and `?- Goal` once while reading. A failing directive throws a `PrologException` with the ball `directive_failed(Goal)`. `:- initialization(Goal)` runs after the whole text is read. `dynamic/1` and `discontiguous/1` are accepted.
- **Directives without blocking (2026-12-12, version 7.2.0).** `Consult` runs each directive with `Solve`, so a directive that never ends, such as `:- repeat, fail.`, froze a Blazor WebAssembly page and could not be stopped. `ConsultAsync(string, CancellationToken)` runs each directive with `SolveAsync` instead, so it gives control back from time to time and can be cancelled. The clauses read before a cancelled directive stay added, as with an error. `Consult` and `ConsultAsync` share the code that reads the text and adds the clauses, which yields each directive for the caller to run before the rest of the text is read. `PrologSession.ConsultAsync` reports a cancel by `ConsultResult.IsCanceled`, with the messages about the clauses added before it. The playground and the runnable areas of the tutorial use it, and show their Stop button while a directive runs. The CLI still uses `Consult`.
- **DCG.** `Head --> Body` rules are translated into clauses, with `phrase/2` and `phrase/3`. Pushback (`Head, List --> Body`) is not supported yet.
- **Tokens.** Variables start with an ASCII uppercase letter or `_`, followed by ASCII letters, digits, or `_`, the same rule as `Var`. Unquoted atoms can use Unicode letters, such as `café`. Integers can be written as `42`, `0x1F`, `0o17`, `0b101`, and `0'a`. Floats are written as `1.5` or `1.0e10` (added on 2026-12-05). Back-quoted text is a syntax error for now. Double-quoted text follows the `double_quotes` flag (added on 2026-12-05, see "Double-quoted text").
- **`|` as an infix operator.** `(a | b)` is read as `;(a, b)`.
- **A prefix operator over the limit is read anyway (2026-12-05).** When a prefix operator has a higher priority than its place allows, the reader lowers it to the limit instead of giving a syntax error. So `X = \+a` is read as `X = (\+a)`, as in SWI-Prolog, although ISO needs the parentheses. A side effect is that `p p a` is also read as `p(p(a))` after `op(500, fx, p)`, which ISO rejects. The user chose to keep this, so that `X = \+a`, which SWI-Prolog users often write, keeps working.
- **Writing.** Operators are written without spaces, except alphanumeric ones such as `mod`, and a space is added only where two tokens would run together, such as `1- -1`. Unbound variables are written as `_G1`, `_G2`, and so on.

### Core additions for the parser package (2026-12-04)

- **Expanding predicates.** A new internal kind of C# predicate gives a goal to run in its place, like `call/1`. The parser package uses it for `phrase/2` and `phrase/3`.
- **`dynamic/1`.** It is in the core package. It makes a predicate with no clauses, so a call fails instead of throwing `existence_error`.
- **Cyclic terms.** By default, unification has no occurs check, as in ISO Prolog, so `X = f(X)` makes a cyclic term. Copying or resolving such a term (for example, reading the solution) throws `type_error(acyclic_term, X)`, instead of overflowing the C# stack, which would end the whole process. `unify_with_occurs_check/2` is added.

### The occurs check can be turned on and off (2026-12-04)

The user chooses whether unification does the occurs check, because it costs speed.

- `PrologEngine.OccursCheck` turns it on and off from C#. It is off by default, as in most Prolog systems.
- `set_prolog_flag(occurs_check, true)` and `current_prolog_flag/2` do the same from Prolog. Prolog flags were added for this, with the read-only flags `bounded`, `max_arity`, and `integer_rounding_function`.
- A change takes effect right away, even in a running query. Every unification reads the setting, including clause heads, `=/2`, and unification inside C# predicates.
- When it is off, the cost is one check of a boolean value for each unification. When it is on, each binding of a variable also checks that the variable does not occur in the term.
- The playground can turn it on to be safe from cyclic terms.
- The SWI-Prolog value `error`, which throws an error instead of failing, can be added later without a breaking change.

### Playground input (2026-12-04)

By default, the playground passes what the user types to `Consult`. Input that starts with `?- ` is a query instead.

- The playground page itself checks for `?- ` and passes the query to `Solve(string)`, so that it can show answers such as `X = 1` and the next solutions. `Consult` alone would run `?- Goal.` once as a directive and show no answers.
- After consulting, the playground shows what was added, such as "Added 1 clause to member/2". Without it, a query typed without `?- ` would silently become a clause, and could even replace a library predicate such as `member/2`.
- This differs from the usual Prolog top level, where every input is a query. It suits the playground, which has no files to consult.

### Shared interaction project (2026-12-04)

The logic that the CLI and the playground share is in a project named `CSProlog.Interaction`. It decides whether input is a clause to add or a query, makes the messages about added clauses, and shows the answers one by one with the choice to go to the next one.

- It is not in the parser package. The parser package reads and writes Prolog text, and people who only embed Prolog in their own apps do not need the interaction logic.
- It is a project in this repository, not a published NuGet package (`IsPackable` is `false`). The CLI and the playground use it by project reference. The .NET tool package of the CLI includes its assembly, and the published playground app includes it too. So the playground app must also be in this repository.
- It can be published on NuGet later, if other people want to build their own consoles or playgrounds with it. That is not a breaking change.

### The CLI in detail (2026-12-04)

- **Package ID and command name.** The package ID is `CSProlog.Cli`, and the command name is `csprolog`. `dnx CSProlog.Cli` runs it without installing. NuGet IDs ignore case, so `dnx csprolog.cli` also works. The ID `csprolog` cannot be used, because it would clash with the `CSProlog` meta package.
- **Top level.** It works like the SWI-Prolog top level. The prompt is `?- `, a query can span several lines until it ends with a period, each answer is shown like `X = 1`, `;` (one key) shows the next answer and Enter stops, `false.` means no answer, an exception is shown as an error, and `halt.` or the end of input ends it.
- **Input mode.** `--input-mode consult` makes the CLI work like the playground. Input is consulted, and input that starts with `?- ` is a query. The prompt is `|: ` in this mode, and the CLI shows what was added. `--input-mode query` (the default) treats all input as queries.
- **Files.** `consult/1` and `[file].` read files. They are defined only in the CLI, because the core and parser packages do not depend on the file system.
- **Startup options.** At first, only files to consult, `--input-mode`, `--help`, and `--version`. `--addin` comes with the first add-in package.
- **Redirected input.** When the input is not a terminal, the CLI shows no prompt, waits for no key, and shows all answers of each query.
- **History file.** `~/.csprolog/history`.
- **Projects and tests.** `src/CSProlog.Cli` for the CLI and `src/CSProlog.Interaction` for the shared logic, with tests in `tests/CSProlog.Cli.Test` (which start the CLI with XProcess) and `tests/CSProlog.Interaction.Test`.

### CLI details decided while building it (2026-12-04)

These were decided by Claude while implementing the CLI, without stopping to ask.

- **Shared API.** `PrologSession` in `CSProlog.Interaction` has `InputMode`, `Classify(string)` (query or text to consult, without the `?- ` prefix), and `Consult(string)`. `Consult` returns a `ConsultResult` with the messages about added and removed clauses, such as `Added 1 clause to human/1.`, and the Prolog error if one happened. Clauses read before an error stay added, so the messages tell about them too.
- **Answers with redirected input.** Each answer is printed as `X = 1 ;`, and `false.` comes after the last one, as when you press `;` until the end in SWI-Prolog.
- **Errors.** A syntax error is shown as `ERROR: syntax error: Description (line L, column C)`. Other errors are shown as `ERROR: ` and the error term, such as `ERROR: error(existence_error(procedure,foo/0),_G1)`.
- **`halt/0` and `halt/1`.** They throw a C# exception that is not a Prolog error, so `catch/3` does not catch them. The exit code of the CLI is the argument of `halt/1`.
- **`[File]`.** It works because the CLI defines the predicate `./2`, which consults each file in the list. A file name without an extension also tries `.pl`.
- **Ctrl+C.** It stops a running query and shows `% Execution aborted`. At the prompt, PrettyPrompt handles it.
- **Line editing.** On a terminal, the CLI reads input with PrettyPrompt (see "Line editing with PrettyPrompt"). With redirected input, it reads lines with `Console.ReadLine`.
- **`dnx` and options.** `dnx` itself has options such as `--version` and `--help`, so `dnx CSProlog.Cli --version` runs the option of `dnx`. `dnx CSProlog.Cli -- --version` passes it to the CLI. This was checked with the local package.

### Line editing with PrettyPrompt (2026-12-04)

The CLI uses [PrettyPrompt](https://www.nuget.org/packages/PrettyPrompt/) for line editing and the command history on a terminal.

- It was chosen because it is maintained (version 7.0.0 was released in November 2026), it has the same license as this project (MPL-2.0), and it supports history, input over several lines, and Ctrl+C.
- The history is saved to `~/.csprolog/history`.
- Enter inserts a new line until the input is complete, so a query over several lines is one entry in the history. The input is complete when its last token is an end token, a period that is not inside a quoted atom or a comment (`PrologSession.IsComplete`). Ctrl+D ends the CLI, also in the middle of an input over several lines. Ctrl+C at the prompt clears the input, and Ctrl+C while a query runs stops it.
- Other candidates were UglyPrompt, InteractiveReadLine, ReadLine (not updated since 2018), and RadLine (still a preview, with no new features accepted).

### The GitHub Pages site (2026-12-04)

- **Structure.** One Blazor WebAssembly app, `site/CSProlog.Site`, has the home page, the playground, and the documents. It is published for GitHub Pages with PublishSPAforGitHubPages.Build, and prerendered at publish time with BlazorWasmPreRendering.Build, so search engines get static HTML.
- **Documents.** Markdown files in `Pages/Docs`, in English, turned into Razor components by MD2RazorGenerator. Code blocks are highlighted by Prismizor, including Prolog code. The first documents are the overview, getting started, the C# API, Prolog text, the builtin predicates, the command line tool, and moving from version 6.
- **Look.** Like the ASP.NET Core home page, with its fonts (Open Sans for text, Space Grotesk for headings, under the SIL Open Font License, served from the site) but its purple is changed to the plum of the package icon (`#682a7b`). The package icon (`.assets/nupkg-icon.png`) is also the mark in the header, the icon beside the heading of the home page, and the favicon. The site project links the file as `wwwroot/nupkg-icon.png`, so the packages and the site share one file. The link keeps the file name and sets the `ContentRoot` metadata to `.assets`, because the development server looks for a static web asset under its content root, not at its linked path. The favicon has a relative URL, so it follows the `<base>` element that is rewritten for GitHub Pages. No CSS framework. The color mode follows the system by default. The user can pick light or dark by hand, and the choice is kept in the local storage, as on the Prismizor home page. The colors of code blocks come from a small CSS file of our own, because the theme files of Prism.js cannot follow a mode picked by hand. The color tokens are registered with `@property` and animated, so a change of the color mode fades instead of flashing.
- **Playground.** It is a section of the home page (`#try-it`), and since 2026-12-12 also a page of its own (see "A playground page with its inputs in the URL"). It uses `PrologSession` in consult mode with the occurs check on. It shows the added clauses, each answer with "Next answer" and "Done" buttons, `write/1` output, and errors, and it has "Stop", "Load an example", and "Reset" buttons. "Reset" also clears the transcript and leaves only the line "The database was reset." (decided on 2026-12-12). Enter runs the input when it is complete, by the same rule as the CLI (`PrologSession.IsComplete`). The TypeScript side asks .NET through a `DotNetObjectReference`, so the rule has one implementation. While an answer is shown, entering only `;` or `.` does the same as the "Next answer" or "Done" button. With no open query, `;` is read as normal input and gives a syntax error, as in a Prolog top level. Otherwise, and with Shift+Enter, Enter adds a new line. The input box is as high as the "Run" button at first, and grows with its lines by `field-sizing: content`. Only this key handling needs JavaScript, so it is in `Playground.razor.ts`, written in TypeScript. The transcript stays scrolled to the newest entry by CSS (`flex-direction: column-reverse`), and the input box gets the focus with `FocusAsync()`, so neither needs JavaScript.
- **Shared error format.** `PrologSession.FormatError` formats errors the same way for the CLI and the playground.
- **Deployment.** `.github/workflows/gh-pages.yml` runs when `vnext7/main` is pushed, and also by hand (`workflow_dispatch`), as decided on 2026-12-05. A push trigger for the release branch will be added when version 7 is released.

### How the name is written (2026-12-05)

The name follows the way John Pool used it in the original versions.

- **C#Prolog** is the name people read, with no space. It is used in page titles, the header of the site, the README, the documents, and the CLI banner. John Pool wrote it this way in his documents, in the copyright line of every source file, and in the banner of his consoles.
- **CSProlog** is used for identifiers, such as the NuGet package IDs, the namespace, the assembly names, and the `csprolog` command. John Pool also used `CsProlog` for file names, such as `CsProlog.dll`, where `#` cannot be used.
- **CSharpProlog** is used only in the URL of the GitHub repository and its site. John Pool created the repository with that name in 2015.
- "Prolog for .NET" on the home page is a tagline beside the name, not a name.
- Search engines often ignore `#`, so "C#Prolog" can be read as "C Prolog", and C-Prolog is a different, older Prolog system. So the first mention on a page says "C#Prolog (`CSProlog` on NuGet)" where it fits, and the meta description of the site lists all three spellings. Hashtags use `#CSharpProlog`.

### A Prolog tutorial on the site (2026-12-05)

The site will have a Prolog tutorial, written like a textbook, for readers who are new to Prolog, such as front-end web developers.

- **Two goals.** The tutorial ends by building two programs, Conway's Game of Life and a converter from a small part of Markdown to HTML. Both are things that readers like to see working, and neither feels like solving a puzzle. Small versions of both already run on the current engine with its builtin predicates only.
- **The chapters show what makes Prolog different.** The goals alone do not show it well. The Game of Life is a step by step simulation, and the Markdown converter uses cuts, so neither runs backwards. So the chapters in the middle use small examples that show relations asked in both directions (such as `append/3` and a family tree), backtracking, and a DCG that both reads and writes text. Puzzles are fine there.
- **No new builtin predicates for now.** Readers may expect `maplist/N` and `format/2` from other Prolog systems, but both goals run without them. `maplist/N` could be added at any time as an expanding predicate, though `DefineExpandingPredicate` would need a way to mark it as a library predicate, because tutorials often ask readers to write their own `maplist/3`. A full `format/2` waits for streams, which are not decided yet.
- **19 chapters in English.** The user chose to let readers learn thoroughly, rather than to shorten the tutorial. There is no Japanese version for now. The chapters are these.
  - How Prolog thinks. (1) Introduction, (2) facts and queries, with package dependencies as the example, (3) rules, (4) recursion, (5) terms and unification, (6) lists, (7) arithmetic.
  - Search and control. (8) Searching by backtracking, (9) negation and cut, (10) collecting solutions.
  - The Game of Life. (11) The board, (12) the rules, (13) running and drawing.
  - Text with DCGs. (14) Introduction to DCGs, (15) text as a list of characters.
  - Markdown to HTML. (16) The document as a term, (17) reading blocks, (18) reading inside a line, (19) writing HTML.
  - An appendix tells the differences from other Prolog systems, and what to read next.
- **Examples run inside the page.** Where readers should try something, the text has a runnable area in the page, somewhat like a cell of a Jupyter notebook, instead of a link to the playground.
- **The examples are tested.** `LearnPagesTest` in `tests/CSProlog.Interaction.Test` runs every runnable area of the tutorial pages, asking for up to 10 answers of each query, and compares the transcript with `LearnPages/<page>.txt` there. When it differs, the new transcript is written next to it as `<page>.actual.txt` (ignored by git), so that it can be reviewed and copied over the expected file.
- **A runnable area (2026-12-05).** It is one text box with clauses and `?-` queries, filled in beforehand and editable. Run uses a new engine and handles the text one input at a time, up to each final period, like the CLI with `--input-mode consult` (`PrologScript` in `CSProlog.Interaction`). The text box is disabled until all queries are finished. After an answer the reader asks for the next one or ends the query, and Stop ends the whole run. In Markdown, a code block with the language `prolog-run` becomes a runnable area.
- **A separate "Learn Prolog" section (2026-12-05).** The user chose to keep the tutorial out of the documents. It has its own pages under `/learn`, a "Learn" link in the site header, and a "Learn Prolog" button on the home page. The Markdown files are in `Pages/Learn`. `LearnChapters` lists the pages in reading order, and `LearnLayout` shows them grouped by part, with links to the previous and next pages. A start page lists the chapters, and an appendix lists what C#Prolog doesn't have yet compared with other Prolog systems.
- **Each runnable area stands alone.** A run starts from an empty database, so the later chapters repeat the code of the earlier ones in their runnable areas. Queries use variables that start with `_`, such as `_Cs`, for values the reader doesn't need to see, because the answers don't show them.
- **The Markdown converter keeps text as atoms.** In the term of a document, plain text is `text(Atom)` and code is `code(Atom)`, not lists of characters, so that the answers in the runnable areas stay readable.

### A playground page with its inputs in the URL (2026-12-12)

The user asked for a page of its own for the playground, whose URL can be shared or bookmarked to show Prolog code to others.

- **A separate page.** `/playground` (`PlaygroundPage.razor`) has the same `Playground` component as the home page, with `KeepInputsInUrl` on. The "Playground" link in the site header goes there. The "Try it" section of the home page stays, and does not change its URL.
- **What the URL keeps.** The input box is cleared after each run, so the URL keeps the history of the inputs instead: every clause and query sent since the last reset, and the text in the input box. Entering only `;` or `.` after an answer is not kept. "Load an example" adds the example clauses to the history, and "Reset" clears it.
- **Always in the URL.** The URL changes with every input and every key typed, by `history.replaceState`, so it adds no entry to the browser history. The user can copy the URL from the address bar at any time. A "Copy link" button also copies it.
- **When the page opens from such a URL.** The clauses are added again in order, but no query is run, because a query could run for ever. If the last input was a query and the input box was empty, that query goes back to the input box, so that it runs with one key. A query in the middle is shown in the transcript without answers, so its side effects, such as `assert/1`, are lost. The clauses are consulted with `ConsultAsync`, so the Stop button can stop a directive that never ends. Then the rest of the inputs are not loaded, but they stay in the URL.
- **When only the fragment changes.** Pasting another URL of the page in the address bar, going back, or clicking "Playground" in the header on the page does not load the page again. So the component watches `NavigationManager.LocationChanged`. When the fragment differs from the one it wrote last, it stops a running query, resets the database, clears the transcript, and loads the inputs of the new URL.
- **Format.** The URL has `#code=` followed by the inputs, joined by NUL (U+0000) with the text in the input box last, encoded in UTF-8, compressed with Deflate, and written in Base64url (`PlaygroundLink`). The user chose the fragment over a query parameter, because a fragment is not sent to the server, so only the URL limit of the browser applies, which is about 2 MB in Chrome. Compressing keeps the URL short. The example of "Load an example" with its query, about 150 characters, takes 110 characters in the URL, while percent-encoding would make it longer than the text, because Prolog text has many parentheses, commas, and spaces. A decompressed text over 1 MB is refused.

### Debugging: the engine reports, the host decides (2026-12-04)

Debugging must not assume a CLI. Printing each step, stopping, and waiting for a key make sense only in a console, not in a C# app or a Blazor page that embeds the engine.

- The core engine only reports each port of the procedure box model (Call, Exit, Redo, and Fail) to the host, with the goal and the depth of the call. It neither prints nor stops by itself.
- The host receives the reports through a property of the engine.

```csharp
public Func<TraceEvent, ValueTask<TraceAction>>? Tracer { get; set; }
```

- The returned `TraceAction` tells the engine what to do next, such as going on, skipping the inside of the call, or aborting. The function can wait, so the CLI can wait for a key and the playground can wait for a button, without freezing the page.
- A `Func` property was chosen over an interface, which is more work to implement, and over an event that returns a task, which allows several listeners and then needs a rule to combine their answers. One engine needs only one tracer. A host that also wants a log can do both in one function.
- `ValueTask` was chosen over `Task`, because the tracer is called very often and usually answers at once.
- Prolog predicates such as `trace/0` and `spy/1` only choose which ports are reported.
- The CLI uses this to give the usual step-by-step tracing of Prolog systems.

Decided on the same day, for the first version.

- **`trace/0` without a tracer does nothing.** Without `Tracer`, no port is reported, so `trace/0` only turns the trace mode on. The parser package does not write a trace of its own.
- **First scope.** The engine part, the predicates `trace/0`, `notrace/0`, `spy/1`, and `nospy/1`, the step-by-step tracing in the CLI, and `listing/0` and `listing/1` in the parser package.
- **The playground only records the trace.** It shows each port in the transcript and goes on, up to 1000 ports a query. Buttons to go step by step can come later.

How it works now.

- `TraceAction` has four values. `Continue` goes on. `Skip` hides the ports inside the call until it exits or fails. `Leap` turns the trace mode off and goes on until a spy point. `Abort` stops the query with `OperationCanceledException`, the same as cancelling it.
- A port is reported when `Tracer` is set and the trace mode is on, or the predicate has a spy point. `spy/1` takes `Name/Arity`, `Name` for all arities, or a list of them.
- Control constructs, such as `,/2`, `;/2`, `!/0`, and `call/N`, and predicates whose name starts with `$` are not reported. The predicates they call are reported.
- The depth of a goal of the query is 1, and the goals in the body of a clause are one deeper than the call of the clause.
- When the tracer does not answer at once, `SolveAsync` waits for it without blocking. `Solve` blocks the thread until it answers. A host that waits for the user, such as a UI, should use `SolveAsync`.
- The machine keeps the box of a traced call (`TraceBox`), a goal that reports Exit (`TraceExitGoal`), and a choice point that reports Fail (`TraceFailChoicePoint`) in its own data, so tracing adds no C# recursion.
### Clause heads are matched without copying (2026-12-30)

A call used to copy the whole clause with new variables, and then unify the head with the goal. Now the head is compared with the goal first, and only the terms that are needed are built.

- When a clause is added, its terms are turned into patterns (`ClausePattern`), which mark the variables and the parts without variables.
- A variable in the head stands for the value of the goal, so it needs no new variable and no binding.
- The body is built only when the head matches.
- A variable used as a goal in a body, such as `G` in `p(G) :- q, G.`, acts like `call/1`, so a cut in it stays inside it. The pattern of the body writes it as `call(G)`, because the variable is replaced with its value. `clause/2` and `listing/0` still show the clause as it was added.

In the benchmarks, the naive reverse of a list became about 3.5 times faster, and the other programs about 1.5 to 2 times faster.

Each try of a clause with variables makes an array for the values of its variables, even when the head then fails. Making the array only when the first variable is met was tried and not chosen. It saved memory when many clauses fail before a variable, but the naive reverse and countdown benchmarks became about 20% or more slower.

### Clauses are indexed by the first argument (2026-12-30)

A call whose first argument is not a variable tries only the clauses whose first argument can match it. When only one clause is left, no choice point is made. In the benchmarks, a call of the last one of 1000 clauses became about 60 to 120 times faster.

These details were decided by Claude while implementing.

- **Keys.** A compound term has its name and number of arguments as the key. An atom or a number is its own key. A clause with a variable as the first argument is used for every key, in its place among the other clauses.
- **The index is changed together with the clauses** (`ClauseIndex`), by `AddClause`, `assert`, and `retract`. It is not built at the first call, so running a query never writes to it.
- **The logical update view stays.** The clause lists of the index are immutable, so a running call keeps the list it got.
- **Cost.** Adding or removing a clause whose first argument is a variable changes the list of every key. A predicate with many keys and many such clauses is slow to build.
- **Only calls use it.** `retract/1`, `retractall/1`, and `clause/2` still look at every clause.
- **Tracing.** A traced call no longer reports Redo when no other clause can match its first argument. It reports only Fail.

### Details decided while fixing the bugs found in a code review (2026-12-30)

GitHub Copilot found these in a review of the core package. The user chose to fix them, and these details were decided by Claude while implementing.

- **`nth0/3` and `nth1/3` extend a partial list on backtracking**, as `member/2` does. So `nth0(I, L, E)` has endless answers.
- **`reverse/2` also works from its second argument**, when the first is a partial list and the second is a proper list, as in SWI-Prolog.
- **The atom and number conversion predicates** (`atom_chars/2`, `atom_codes/2`, `number_chars/2`, and `number_codes/2`) throw `type_error(list, L)` when the second argument is neither a list nor a partial list.
- **`current_predicate/1`** throws `type_error(predicate_indicator, PI)` when the name is not an atom or a variable, or the arity is not a non-negative integer or a variable.

## Open questions

### Stream input and output (2026-12-04, not decided)

Today no predicate of the core or parser package reads or writes a file. Only the CLI has `consult/1` and `[File]`. Output goes only to the writer that the host sets with `SetOutput`. `open/3`, `close/1`, `read/1`, `read_term/2`, `get_char/1`, and `peek_char/1` are not implemented.

The idea is to add ISO stream input and output. It is not decided whether to do it.

- **Files in Blazor WebAssembly.** `File.Open` and the other .NET file APIs work there too, on the in-memory file system of emscripten (MEMFS). So the same C# code works in the CLI and in the browser. The files are lost when the page reloads, so files have little use in the playground.
- **The streams matter more than files.** With streams, Prolog code can use `current_output/1` and `set_output/1`, and the writer given to `SetOutput` can become `user_output`. `read/1` can read terms from `user_input`, so a program can ask the user for input in the CLI. Output to a string, such as `with_output_to/2` and `format/2`, can be built on the same layer later.
- **Opening files should be allowed only by the host.** A server app that runs Prolog code written by its users must not let that code read and write files by default. The host should turn file access on, as the CLI does. This matches why `consult/1` is only in the CLI today.
- **Another idea is a separate package for files.** The predicates that open files, such as `open/3` and `open/4`, go into their own package, such as `CSProlog.Files`. They exist only when the app references the package and registers them on the engine in its own code, as the CLI does with `CliBuiltins.Register`. This is safer than an option on the engine, because without the registration the predicates do not exist at all. `consult/1` of the CLI could move there, so that other hosts can use it too. The name `CSProlog.IO` was also thought of, but it sounds like it holds all input and output, such as `write/1`.
- **Even then, the stream layer stays in the parser package.** `user_input`, `user_output`, `current_output/1`, `set_output/1`, `read/1`, and `close/1` touch no file, so they are safe in any host. `write/1` is in the parser package and must write to the stream chosen by `set_output/1`, so streams must be managed in the same package. `read/1` needs `PrologReader`, which is there too.

Questions to settle before starting.

- How a stream is shown as a term. A compound such as `'$stream'(1)`, or a new kind of term next to `Atom`, `Integer`, `Var`, and `Compound`.
- Where it goes. `read/1` needs the reader of Prolog text, so the parser package looks natural.
- How the host allows opening files. An option on the engine, or a separate package that the app registers.
- With a separate package, how it adds an opened file to the streams of the parser package. Through internal APIs with `InternalsVisibleTo`, as today, or through a public API for extensions.
- With a separate package, whether the `CSProlog` meta package includes it. Including it is still safe, because nothing is added without the registration, but it adds a dependency to apps that use no files.
- Details such as the text encoding, line endings, and the end of a file.
- How the host gives input and takes output without blocking, as "Async versions are first-class" asks. In the playground, `read/1` must wait for the user without freezing the page, so a sync `TextReader` is not enough there.

A suggested order, if it is done. First `user_input`, `user_output`, and `read/1`. Then the predicates that open files.

### Using more than one CPU core (2026-12-30, not decided)

The engine runs one query on one thread. The question is whether it can use many cores to run Prolog faster, mainly in the CLI. Blazor WebAssembly usually has only one thread, so this would not make the playground faster.

Terms are immutable and each query keeps its own bindings, so queries do not share variable values. This makes running in parallel easier. There are two ideas.

- **Many queries at once.** A C# app runs separate queries on one engine, for example with `Parallel.ForEach`. From reading the code, this should work today if nothing changes the engine while they run, such as `assert/1`, `retract/1`, `op/3`, or `set_prolog_flag/2`. It is not tested or guaranteed.
- **Parallel search inside one query.** A new predicate lets Prolog code choose the goals that run in parallel, like `first_solution/3` of SWI-Prolog. Each goal runs on its own machine with its own bindings. The first answer is used, and the other goals are cancelled.

Running every branch in parallel automatically has these problems.

- Prolog gives answers in the order of the clauses. If the fastest branch wins, the first answer can change from run to run.
- Side effects of a branch, such as `write/1` and `assert/1`, cannot be undone.
- A branch that a cut would remove may already be running.
- Most branches are very short, so starting them on other threads can cost more than running them.

Making one core faster may help more, so it was started first. See "Clause heads are matched without copying" and "Clauses are indexed by the first argument". The programs to measure the speed are in `benchmarks/CSProlog.Benchmarks`.

Questions to settle before starting.

- Which predicates to add, such as only the first answer, or also all answers of many goals.
- Whether the answer is from the goal that finishes first, or from the first goal in the list that succeeds.
- What a goal that runs in parallel may do, such as `assert/1` and `write/1`.
- How to keep the database safe when one query changes it while others run.
- What the new predicates do on a single thread.

A suggested order, if it is done. First make benchmarks and make one core faster. Then test and guarantee many queries at once. Then add the predicates for parallel search.

## Known limitations

Limits of the current implementation that are known and not fixed yet. Remove an item when it is fixed.

- **Deeply nested terms that are not lists.** Copying or resolving a term, such as reading the value of a solution or renaming a clause, walks the term by C# recursion (`TermWalker.Map`). Reading and writing Prolog text in the parser package (`PrologReader` and `TermWriter`) also use recursion. Lists are handled by a loop, so long lists are safe. But a term nested very deeply in another way, such as `s(s(s(...)))` with tens of thousands of levels, can overflow the C# stack.
- **Memory in deep recursion.** The binding of a variable is kept until backtracking removes it, even when nothing can backtrack there. So a long recursion without backtracking, such as a loop that counts down a large number, keeps using more memory.
- **Deeply nested arithmetic expressions.** `is/2` and the arithmetic comparisons evaluate an expression by C# recursion (`Arithmetic.Evaluate`). An expression nested tens of thousands of levels deep can overflow the C# stack. This is the same kind of problem as the item above.
- **`select/3` with two partial lists.** `select(X, List, Rest)` works when `List` or `Rest` is a proper list. When both are partial lists, it throws `instantiation_error`, while other Prolog systems give an endless series of answers.
- **Other operations on cyclic terms.** Only copying and resolving detect cyclic terms. Unifying two cyclic terms, comparing them, or walking a cyclic list (for example `length/2` on `L = [a|L]`) can run forever. Turning on the occurs check (`PrologEngine.OccursCheck`) prevents cyclic terms entirely.
- **Redo is reported only where the next answer comes from.** When backtracking resumes a choice point inside a call, Redo is reported for the call that owns the choice point, not for the calls around it. Other Prolog systems report Redo for each box on the way in.
- **No Exception port.** When an error passes through a traced call, the tracer gets no report for it.
