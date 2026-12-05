---
url: /docs/builtin-predicates
title: Builtin predicates - CSProlog
$layout: CSProlog.Site.Layout.DocsLayout
---
# Builtin predicates

The predicates below behave as in ISO Prolog, unless the notes say something else. Errors are thrown as ISO error terms, such as `type_error(integer, foo)`.

## Control

| Predicates | Notes |
| --- | --- |
| `,/2`, `;/2`, `->/2`, `!/0` | Conjunction, disjunction, if-then-else, and cut. |
| `\+/1` | Negation as failure. |
| `call/1` to `call/8` | Calls a goal, adding the extra arguments to it. A cut inside it stays inside it. |
| `once/1`, `ignore/1`, `forall/2` | |
| `true/0`, `fail/0`, `false/0` | |
| `catch/3`, `throw/1` | |

## All solutions

| Predicates | Notes |
| --- | --- |
| `findall/3` | |
| `bagof/3`, `setof/3` | Free variables group the solutions, and `^` marks variables that do not. |

## Unification and comparison

| Predicates | Notes |
| --- | --- |
| `=/2`, `\=/2` | |
| `unify_with_occurs_check/2` | |
| `==/2`, `\==/2` | |
| `@</2`, `@>/2`, `@=</2`, `@>=/2`, `compare/3` | The standard order of terms. |

## Type checks

`var/1`, `nonvar/1`, `atom/1`, `integer/1`, `number/1`, `atomic/1`, `compound/1`, `callable/1`, `is_list/1`.

## Arithmetic

| Predicates | Notes |
| --- | --- |
| `is/2` | |
| `=:=/2`, `=\=/2`, `</2`, `>/2`, `=</2`, `>=/2` | |
| `between/3` | |

The arithmetic functions are `+`, `-`, `*`, `//`, `mod`, `rem`, `div`, `min`, `max`, `abs`, `sign`, `^`, `/\`, `\/`, `xor`, `\`, `<<`, and `>>`. Arithmetic works on integers only for now, so `/` and `**` are not available yet.

## Terms

`functor/3`, `arg/3`, `=../2`, `copy_term/2`.

## Database

| Predicates | Notes |
| --- | --- |
| `assertz/1`, `assert/1`, `asserta/1` | |
| `retract/1` | |
| `abolish/1` | |
| `clause/2` | |
| `current_predicate/1` | |
| `dynamic/1` | Makes a predicate with no clauses, so that a call fails instead of throwing an error. |

All predicates defined by clauses can be changed with `assert` and `retract`. A running call sees the clauses that existed when it started.

## Atoms and characters

`atom_length/2`, `atom_concat/3`, `sub_atom/5`, `atom_chars/2`, `atom_codes/2`, `char_code/2`, `number_chars/2`, `number_codes/2`.

Lengths and positions count Unicode code points.

## Lists

`append/3`, `member/2`, `memberchk/2`, `length/2`, `reverse/2`, `nth0/3`, `nth1/3`, `last/2`, `select/3`, `msort/2`, `sort/2`, `keysort/2`.

`append/3`, `member/2`, `memberchk/2`, `reverse/2`, `nth0/3`, `nth1/3`, `last/2`, and `select/3` are library predicates. If your program defines its own clauses for one of them, your definition replaces it.

## Flags

`current_prolog_flag/2`, `set_prolog_flag/2`. The flags are `occurs_check` (which can be changed), `bounded`, `max_arity`, and `integer_rounding_function`.

## Debugging

`trace/0`, `notrace/0`, `spy/1`, `nospy/1`. `spy/1` and `nospy/1` take `Name/Arity`, `Name` for all arities, or a list of them. They only choose which calls are reported. The host shows the report, such as the [command line tool](docs/cli) or the playground. In a C# app without a tracer, they do nothing. See [C# API](docs/csharp-api).

## In the CSProlog.Syntax package

| Predicates | Notes |
| --- | --- |
| `op/3`, `current_op/3` | |
| `write/1`, `print/1`, `writeq/1`, `write_canonical/1`, `write_term/2` | `write_term/2` takes `quoted/1`, `ignore_ops/1`, and `numbervars/1`. |
| `nl/0`, `tab/1` | |
| `phrase/2`, `phrase/3` | |
| `discontiguous/1`, `initialization/1` | |
| `listing/0`, `listing/1` | `listing/1` takes `Name` or `Name/Arity`. `listing/0` lists all user predicates. |

## In the command line tool only

`consult/1`, `[File]`, `halt/0`, `halt/1`. See [Command line tool](docs/cli).
