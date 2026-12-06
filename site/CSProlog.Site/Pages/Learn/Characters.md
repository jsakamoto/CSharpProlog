---
url: /learn/characters
title: Text as characters - Learn Prolog - C#Prolog
$layout: CSProlog.Site.Layout.LearnLayout
---
# 15. Text as characters

In chapter 14, a sentence was a list of words. To read real text, such as Markdown, we need to go down one more level, to single characters.

## Atoms and lists of characters

In C#Prolog, a piece of text is an atom in single quotes, such as `'Hello, world'`. `atom_chars/2` turns an atom into a list of characters, and back. Each character is an atom of length one.

```prolog-run
?- atom_chars('Hi there', Cs).
?- atom_chars(A, [o, k]).
?- atom_length('Hello', N).
?- atom_concat(abc, def, A).
```

A few more things about quoted atoms.

- `\n` in a quoted atom is a new line.
- To put a single quote in an atom, write it twice, as in `'it''s'`.
- A backslash at the end of a line continues the atom on the next line. The new line itself is not part of the atom.

```prolog-run
?- atom_chars('a\nb', Cs).
?- X = 'it''s', atom_length(X, N).
?- X = 'one \
two'.
```

You can also write text in double quotes, such as `"hi"`. As the ISO standard says, C#Prolog reads it as a list of character codes by default. Codes are numbers, so they are hard to read. The directive `:- set_prolog_flag(double_quotes, chars).` makes the clauses and queries after it read double quotes as a list of characters instead.

```prolog-run
?- X = "hi".

:- set_prolog_flag(double_quotes, chars).

?- X = "hi".
```

A line that starts with `:-` is a **directive**. It runs a goal while the text is read. The box shows the directive after `|:`. This mark means an input that is not a query. It is not a part of the directive. Other Prolog systems don't agree on what double quotes mean. For example, SWI-Prolog reads them as its own string type. So this tutorial uses quoted atoms and `atom_chars/2`, which work the same everywhere.

## Numbers and characters

`number_chars/2` turns a list of characters into a number, and back.

```prolog-run
?- number_chars(N, ['4', '2']).
?- number_chars(3.5, Cs).
```

Note that `'4'` in quotes is the character, and `4` without quotes is the number.

## Reading digits with a grammar

Grammar rules work on any list, so they work on a list of characters too. Here is a grammar for an integer.

```prolog-run
digit(D) --> [D], { D @>= '0', D @=< '9' }.

digits([D | Ds]) --> digit(D), digits(Ds).
digits([D]) --> digit(D).

integer(N) --> digits(Ds), { number_chars(N, Ds) }.

?- atom_chars('2026', _Cs), phrase(integer(N), _Cs).
?- atom_chars('20x6', _Cs), phrase(integer(N), _Cs).
```

- `digit//1` reads one character, and checks in braces that it is between `'0'` and `'9'`. `@>=` and `@=<` compare two terms in the standard order, like `@<` in chapter 8. For characters, that is alphabetical order, and the digits come in the right order.
- `digits//1` reads one or more digits. The first clause tries to read as many as it can.
- `integer//1` turns the digits into a number in braces.

## A small calculator

Now let's read a sum such as `12 + 30 + 5`, and compute it.

```prolog-run
digit(D) --> [D], { D @>= '0', D @=< '9' }.

digits([D | Ds]) --> digit(D), digits(Ds).
digits([D]) --> digit(D).

integer(N) --> digits(Ds), { number_chars(N, Ds) }.

% Any number of spaces
spaces --> [' '], spaces.
spaces --> [].

sum(S) --> integer(N), spaces, ['+'], spaces, sum(S0), { S is N + S0 }.
sum(N) --> integer(N).

calc(Text, Value) :- atom_chars(Text, Cs), phrase(sum(Value), Cs).

?- calc('12 + 30 + 5', V).
?- calc('7', V).
?- calc('1 + + 2', V).
```

The last query fails, because `1 + + 2` is not a sum.

This grammar doesn't work in the other direction. `is/2` in braces needs known values, as chapter 7 showed. `number_chars/2` needs either the number or the characters to be known. A grammar that computes is a parser only. The Markdown reader of chapters 17 and 18 is a parser only too, and chapter 19 writes the output with a second grammar.

## Try it

1. Add `-` to the calculator. Note that `10 - 2 - 3` should be 5. What does your version give, and why?
2. Write a grammar `word//1` that reads one or more lowercase letters, and gives the word as an atom. Use it to read `'hello world'` as `[hello, world]`.

```prolog-run
letter(C) --> [C], { C @>= a, C @=< z }.

letters([C | Cs]) --> letter(C), letters(Cs).
letters([C]) --> letter(C).

?- atom_chars(hello, _Cs), phrase(letters(Ls), _Cs).
```
