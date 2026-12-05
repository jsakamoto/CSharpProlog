---
url: /learn/markdown-inline
title: Reading inside a line - Learn Prolog - C#Prolog
$layout: CSProlog.Site.Layout.LearnLayout
---
# 18. Reading inside a line

The blocks are ready. Now let's read the inside of a line, the emphasis and the code, and build the inlines of chapter 16.

## Reading up to a marker

Emphasis and code start with a marker, and end with the same marker. `upto(C, Cs)` reads characters up to the next `C`, and gives the characters before it.

```prolog
upto(C, []) --> [C], !.
upto(C, [X | Xs]) --> [X], upto(C, Xs).
```

For `**`, we need a version that looks for two markers in a row.

```prolog
upto2(C, []) --> [C, C], !.
upto2(C, [X | Xs]) --> [X], upto2(C, Xs).
```

The cuts stop at the first marker that is found. Without them, Prolog could also try a later marker, and `*a* and *b*` could be read as one emphasis with `a* and *b` inside.

## The inlines

`inlines//1` tries the kinds of inlines in order.

```prolog
inlines([]) --> eos, !.
inlines([strong(I) | Is]) --> ['*', '*'], upto2('*', Cs), { phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([em(I) | Is]) --> ['*'], upto('*', Cs), { Cs \= [], phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([code(A) | Is]) --> ['`'], upto('`', Cs), !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(A) | Is]) --> plain(Cs), { Cs \= [] }, !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(C) | Is]) --> [C], inlines(Is).

plain([C | Cs]) --> [C], { C \== '*', C \== '`' }, plain(Cs).
plain([]) --> [].
```

- At the end of the line, there are no more inlines.
- `**` starts strong emphasis. The text up to the next `**` is read again with `inlines//1`, so that it can hold code or emphasis too. This is recursion inside recursion.
- `*` starts emphasis, in the same way. It must not be empty.
- `` ` `` starts code. The code is not read again, because Markdown inside code is plain text.
- Plain text is the longest run of characters without a marker. `C \== '*'` is true when `C` is not the same term as `'*'`. It is the opposite of `==` from chapter 10, and it never unifies.
- If nothing else works, the character is text. This handles a `*` with no closing marker, such as in `2 * 3`.

The order of the clauses matters here. `**` must come before `*`, or `**bold**` would be read as an empty emphasis.

```prolog-run
inline_line(Text, Inlines) :- atom_chars(Text, Cs), phrase(inlines(Inlines), Cs).

inlines([]) --> eos, !.
inlines([strong(I) | Is]) --> ['*', '*'], upto2('*', Cs), { phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([em(I) | Is]) --> ['*'], upto('*', Cs), { Cs \= [], phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([code(A) | Is]) --> ['`'], upto('`', Cs), !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(A) | Is]) --> plain(Cs), { Cs \= [] }, !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(C) | Is]) --> [C], inlines(Is).

plain([C | Cs]) --> [C], { C \== '*', C \== '`' }, plain(Cs).
plain([]) --> [].

upto(C, []) --> [C], !.
upto(C, [X | Xs]) --> [X], upto(C, Xs).

upto2(C, []) --> [C, C], !.
upto2(C, [X | Xs]) --> [X], upto2(C, Xs).

eos([], []).

?- inline_line('Prolog turns **Markdown** into *HTML*.', I).
?- inline_line('write `a < b` safely', I).
?- inline_line('**use `is/2`** for math', I).
?- inline_line('2 * 3 is 6', I).
```

The third query shows code inside strong emphasis. The last one shows a lone `*` as text.

## Blocks with inlines

Now replace `atom_chars/2` in the block grammar of chapter 17 with `inlines//1`. The blocks get inlines instead of plain atoms, and the reader is complete.

```prolog-run
md_blocks(Text, Blocks) :- atom_chars(Text, Cs), phrase(blocks(Blocks), Cs).

% Blocks
blocks(Bs) --> blank_lines, blocks1(Bs).
blocks1([]) --> eos.
blocks1([B | Bs]) --> block(B), blank_lines, blocks1(Bs).

blank_lines --> ['\n'], !, blank_lines.
blank_lines --> [].

block(h(N, I)) --> hashes(N), { N >= 1, N =< 6 }, [' '], line(Cs), { phrase(inlines(I), Cs) }.
block(ul(Items)) --> items(Items), { Items \= [] }.
block(p(I)) --> para_lines(Cs), { phrase(inlines(I), Cs) }.

hashes(N) --> ['#'], hashes(N0), { N is N0 + 1 }.
hashes(0) --> [].

items([I | Is]) --> ['-', ' '], !, line(Cs), { phrase(inlines(I), Cs) }, items(Is).
items([]) --> [].

para_lines(Cs) --> plain_line(L), para_rest(L, Cs).
para_rest(L, Cs) --> plain_line(L2), !, { append(L, [' ' | L2], L3) }, para_rest(L3, Cs).
para_rest(L, L) --> [].

plain_line(L) --> line(L), { L \= [], L \= ['#' | _], L \= ['-', ' ' | _] }.

line([]) --> ['\n'], !.
line([]) --> eos, !.
line([C | Cs]) --> [C], line(Cs).

% Inlines
inlines([]) --> eos, !.
inlines([strong(I) | Is]) --> ['*', '*'], upto2('*', Cs), { phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([em(I) | Is]) --> ['*'], upto('*', Cs), { Cs \= [], phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([code(A) | Is]) --> ['`'], upto('`', Cs), !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(A) | Is]) --> plain(Cs), { Cs \= [] }, !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(C) | Is]) --> [C], inlines(Is).

plain([C | Cs]) --> [C], { C \== '*', C \== '`' }, plain(Cs).
plain([]) --> [].

upto(C, []) --> [C], !.
upto(C, [X | Xs]) --> [X], upto(C, Xs).

upto2(C, []) --> [C, C], !.
upto2(C, [X | Xs]) --> [X], upto2(C, Xs).

eos([], []).

sample('# Learn Prolog\n\
\n\
Prolog turns **Markdown**\n\
into *HTML*.\n\
\n\
- write `a < b` safely\n\
- in a few rules\n\
').

?- sample(_T), md_blocks(_T, Blocks).
```

The answer is the term that chapter 16 wrote by hand. The reader is done.

## Try it

1. Add links, `[text](url)`, with the term `link(Inlines, Url)`. Read the text up to `]` with `upto//2`, then the URL up to `)`.
2. `snake_case_name` is plain text in Markdown, but `_text_` is emphasis. Add `_` as another emphasis marker. Does `snake_case_name` still come out as plain text?

```prolog-run
inline_line(Text, Inlines) :- atom_chars(Text, Cs), phrase(inlines(Inlines), Cs).

inlines([]) --> eos, !.
inlines([strong(I) | Is]) --> ['*', '*'], upto2('*', Cs), { phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([em(I) | Is]) --> ['*'], upto('*', Cs), { Cs \= [], phrase(inlines(I), Cs) }, !, inlines(Is).
inlines([code(A) | Is]) --> ['`'], upto('`', Cs), !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(A) | Is]) --> plain(Cs), { Cs \= [] }, !, { atom_chars(A, Cs) }, inlines(Is).
inlines([text(C) | Is]) --> [C], inlines(Is).

plain([C | Cs]) --> [C], { C \== '*', C \== '`' }, plain(Cs).
plain([]) --> [].

upto(C, []) --> [C], !.
upto(C, [X | Xs]) --> [X], upto(C, Xs).

upto2(C, []) --> [C, C], !.
upto2(C, [X | Xs]) --> [X], upto2(C, Xs).

eos([], []).

?- inline_line('see [the docs](docs/cli)', I).
```
