---
url: /learn/arithmetic
title: Arithmetic - Learn Prolog - C#Prolog
$layout: CSProlog.Site.Layout.LearnLayout
---
# 7. Arithmetic

Chapter 5 showed that `1 + 2` is only a term. To compute it, you ask for it with `is/2`.

## is

`X is Expression` computes the expression and unifies the result with `X`.

```prolog-run
?- X = 1 + 2.
?- X is 1 + 2.
?- X is 2 * (3 + 4).
?- X is 7 / 2.
?- X is 7 // 2.
?- X is 7 mod 2.
?- X is max(3, 8) - abs(-2).
?- X is sqrt(16).
```

- `/` always gives a float, such as `3.5` or `2.0`.
- `//` divides integers and drops the fraction.
- `mod` gives the remainder.
- `^` raises a number to a power. Integers have no size limit, so `X is 2 ^ 100` gives the exact integer. `**` does the same, but always gives a float.

## The right side must be known

`is/2` computes the right side right away. All of its variables must already have values.

```prolog-run
?- X = 5, Y is X * 2.
?- Y is X * 2, X = 5.
```

The second query gives an error, `instantiation_error`. When Prolog reaches `is`, `X` has no value yet, so there is nothing to compute. Unlike the relations in earlier chapters, arithmetic works only in one direction.

The box shows the error as `ERROR: error(instantiation_error,_G1)`. This is not a crash. It is like an exception in JavaScript. It stops the query, and the box goes on with the next input. The error itself is a term with two arguments.

- The first one says what kind of error it is, here `instantiation_error`.
- The second one is a place for more details. C#Prolog leaves it empty, so you see a variable that has no value, with a name such as `_G1`. You can ignore it.

## Comparing numbers

| Goal | True when |
| --- | --- |
| `X =:= Y` | the values are equal |
| `X =\= Y` | the values are different |
| `X < Y` | `X` is less than `Y` |
| `X > Y` | `X` is greater than `Y` |
| `X =< Y` | `X` is less than or equal to `Y` |
| `X >= Y` | `X` is greater than or equal to `Y` |

Both sides are computed, so they can be expressions. Note that "less than or equal" is `=<`, not `<=`.

```prolog-run
?- 1 + 2 =:= 3.
?- 1 + 2 = 3.
?- 10 / 4 > 2.
?- 3 =< 3.
```

`1 + 2 =:= 3` is true, because it compares values. `1 + 2 = 3` is false, because it compares terms.

## Counting with recursion

Now you can write the length of a list.

```prolog
len([], 0).
len([_ | T], N) :- len(T, N0), N is N0 + 1.
```

The empty list has length 0. Any other list is one longer than its tail. Note the order in the second clause. `len(T, N0)` must come first, so that `N0` has a value when `is` needs it.

```prolog-run
len([], 0).
len([_ | T], N) :- len(T, N0), N is N0 + 1.

sum([], 0).
sum([X | T], S) :- sum(T, S0), S is S0 + X.

?- len([a, b, c], N).
?- sum([10, 20, 12], S).
```

## Accumulators

`len/2` above first walks to the end of the list, then adds 1 on the way back. Another way is to carry the count so far in an extra argument, called an **accumulator**.

```prolog-run
len(List, N) :- len(List, 0, N).

len([], N, N).
len([_ | T], N0, N) :- N1 is N0 + 1, len(T, N1, N).

?- len([a, b, c], N).
```

`len/2` and `len/3` are different predicates, because the numbers of arguments are different. `len/3` counts as it goes down the list. When the list is empty, the count so far is the answer. This is like a `for` loop with a counter variable.

## Numbers in a range

`between(Low, High, X)` gives each integer from `Low` to `High`, one per answer.

```prolog-run
?- between(1, 3, X).
?- between(1, 10, X), X * X > 20.
```

In the second query, the first answer is the first number whose square is greater than 20. `between/3` makes the candidates, and the comparison tests them. Chapter 8 builds on this idea.

## Try it

1. The box below has `max_list/2`. Write `min_list/2` in the same way, with the `min` function.
2. Write `range(Low, High, List)`, which gives `[Low, ..., High]`. For example `range(1, 4, L)` gives `L = [1, 2, 3, 4]`.
3. Ask `?- X is 2 ^ 100.` and `?- X is 2 ** 100.` and compare the results.

```prolog-run
max_list([X], X).
max_list([X | T], M) :- max_list(T, M0), M is max(X, M0).

?- max_list([3, 9, 2], M).
```
