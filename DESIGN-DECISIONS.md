# Design Decisions

This file records design decisions for a rewrite of this Prolog engine and its C# API. The current implementation is old and its structure is hard to work with, so I plan to rebuild it. There is no deadline. The decisions below apply to the rewrite, not to the current code.

Add an entry when a decision is made. Write what was decided and, if it was given, why. Do not write a reason that nobody stated. Move an item from "Open questions" to "Decisions" only after it is decided.

## Guiding principles

- **Start small.** Keep future extensions in mind, but do not add a design now if it can be added later without a breaking change. Decide now only the things that would be a breaking change to change later.
- **Target the latest .NET and C#.** The target is the latest .NET and C# as of December 2026, which are .NET 11 and C# 15. Use new language and runtime features actively.
- **Design from scratch.** The rewrite is designed from a clean slate. The current code in this repository is not a model to follow.
- **Avoid global state.** Avoid anything that works like a global variable, such as static mutable fields or registries shared by the whole process.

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
- Floating point numbers and strings come later, as new term types. Until then, the parser rejects float literals and double-quoted text such as `"abc"`. So the meaning of `"abc"` can be decided later without changing how existing code works.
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
- **Later.** An API to define async predicates, and a query method that returns `IAsyncEnumerable<Solution>`. Adding them is not a breaking change. The predicate API is internal at first, and the async query method is a new method.
- If the engine were built on C# recursive calls, it could not pause while it waits for an async predicate. Adding async later would then mean rebuilding the engine core.

## Open questions

None at the moment.
