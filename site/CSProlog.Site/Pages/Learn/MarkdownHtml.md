---
url: /learn/markdown-html
title: Writing HTML - Learn Prolog - C#Prolog
$layout: CSProlog.Site.Layout.LearnLayout
---
# 19. Writing HTML

The last step turns the term into HTML. You already know the tool for it. A grammar can write text as well as read it.

## Writing text with a grammar

`phrase/2` with an unknown list writes a sentence, as you saw in chapter 14. So the HTML writer is a grammar whose output is a list of characters.

```prolog
% Writes the characters of an atom.
word(A) --> { atom_chars(A, Cs) }, chars(Cs).

chars([]) --> [].
chars([C | Cs]) --> [C], chars(Cs).

% Writes an element, with its content between the tags.
element(Tag, Content) --> ['<'], word(Tag), ['>'], Content, ['<', '/'], word(Tag), ['>'].
```

`element//2` takes the content as an argument. `Content` is a grammar rule, such as `word(hello)`, and `element//2` runs it between the tags. Passing a rule to another rule is like passing a callback to a function in JavaScript.

```prolog-run
word(A) --> { atom_chars(A, Cs) }, chars(Cs).

chars([]) --> [].
chars([C | Cs]) --> [C], chars(Cs).

element(Tag, Content) --> ['<'], word(Tag), ['>'], Content, ['<', '/'], word(Tag), ['>'].

?- phrase(element(p, word(hello)), _Cs), atom_chars(Html, _Cs).
?- phrase(element(ul, element(li, word(one))), _Cs), atom_chars(Html, _Cs).
```

## Escaping

Text such as `a < b` must be written as `a &lt; b` in HTML, or the browser reads `<` as the start of a tag.

```prolog
escaped(A) --> { atom_chars(A, Cs) }, escaped_chars(Cs).

escaped_chars([]) --> [].
escaped_chars([C | Cs]) --> escape(C), escaped_chars(Cs).

escape('<') --> !, word('&lt;').
escape('>') --> !, word('&gt;').
escape('&') --> !, word('&amp;').
escape(C) --> [C].
```

The cuts make sure that `<` is written only as `&lt;`, and never as itself through the last clause.

## Blocks and inlines

The writer follows the shape of the term, with one rule for each kind of node. Compare it with `plain_text/2` in chapter 16. It is the same walk over the tree, but it writes HTML instead of plain text.

```prolog
html_blocks([]) --> [].
html_blocks([B | Bs]) --> html_block(B), ['\n'], html_blocks(Bs).

html_block(h(N, I)) --> { heading_tag(N, Tag) }, element(Tag, html_inlines(I)).
html_block(p(I)) --> element(p, html_inlines(I)).
html_block(ul(Items)) --> element(ul, html_items(Items)).

heading_tag(1, h1).
heading_tag(2, h2).
heading_tag(3, h3).
heading_tag(4, h4).
heading_tag(5, h5).
heading_tag(6, h6).

html_items([]) --> [].
html_items([I | Is]) --> element(li, html_inlines(I)), html_items(Is).

html_inlines([]) --> [].
html_inlines([I | Is]) --> html_inline(I), html_inlines(Is).

html_inline(text(A)) --> escaped(A).
html_inline(code(A)) --> element(code, escaped(A)).
html_inline(strong(I)) --> element(strong, html_inlines(I)).
html_inline(em(I)) --> element(em, html_inlines(I)).
```

## The converter

Here is the whole converter, the reader of chapters 17 and 18 and the writer of this chapter. `md_html/2` reads the Markdown into a term, then writes the term as HTML. Change the sample and run it again.

```prolog-run
md_html(Markdown, Html) :-
    atom_chars(Markdown, Cs),
    phrase(blocks(Blocks), Cs),
    phrase(html_blocks(Blocks), Hs),
    atom_chars(Html, Hs).

% ---- Reading Markdown ----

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

% ---- Writing HTML ----

html_blocks([]) --> [].
html_blocks([B | Bs]) --> html_block(B), ['\n'], html_blocks(Bs).

html_block(h(N, I)) --> { heading_tag(N, Tag) }, element(Tag, html_inlines(I)).
html_block(p(I)) --> element(p, html_inlines(I)).
html_block(ul(Items)) --> element(ul, html_items(Items)).

heading_tag(1, h1).
heading_tag(2, h2).
heading_tag(3, h3).
heading_tag(4, h4).
heading_tag(5, h5).
heading_tag(6, h6).

html_items([]) --> [].
html_items([I | Is]) --> element(li, html_inlines(I)), html_items(Is).

html_inlines([]) --> [].
html_inlines([I | Is]) --> html_inline(I), html_inlines(Is).

html_inline(text(A)) --> escaped(A).
html_inline(code(A)) --> element(code, escaped(A)).
html_inline(strong(I)) --> element(strong, html_inlines(I)).
html_inline(em(I)) --> element(em, html_inlines(I)).

element(Tag, Content) --> ['<'], word(Tag), ['>'], Content, ['<', '/'], word(Tag), ['>'].

escaped(A) --> { atom_chars(A, Cs) }, escaped_chars(Cs).

escaped_chars([]) --> [].
escaped_chars([C | Cs]) --> escape(C), escaped_chars(Cs).

escape('<') --> !, word('&lt;').
escape('>') --> !, word('&gt;').
escape('&') --> !, word('&amp;').
escape(C) --> [C].

word(A) --> { atom_chars(A, Cs) }, chars(Cs).

chars([]) --> [].
chars([C | Cs]) --> [C], chars(Cs).

% ---- The sample text ----

sample('# Learn Prolog\n\
\n\
Prolog turns **Markdown** into *HTML*.\n\
\n\
- write `a < b` safely\n\
- in a few rules\n\
\n\
## What you used\n\
\n\
Facts, rules, **recursion**, and *grammar rules*.\n\
').

?- sample(_T), md_html(_T, _Html), write(_Html).
```

## What you built

The converter is about 80 lines of Prolog, and it has no loops and no string indexes. Look back at what each part used.

- The reader is a grammar of Markdown (chapters 14 and 15), with cuts where Markdown takes the longest reading (chapters 9 and 17).
- The term in the middle is plain data, so you can ask questions about it, as in chapter 16.
- The writer is a grammar of HTML that follows the shape of the term. It is recursion over a tree (chapters 4 and 6).

## Try it

1. Add a block for code, three backticks on a line, then lines of code, then three backticks. Write it as `<pre><code>...</code></pre>`.
2. Add ordered lists, lines that start with `1. `, with the term `ol(Items)` and the tag `ol`.
3. If you added links in chapter 18, write them as `<a href="url">text</a>`. You will need a version of `element//2` that writes an attribute.

```prolog-run
word(A) --> { atom_chars(A, Cs) }, chars(Cs).

chars([]) --> [].
chars([C | Cs]) --> [C], chars(Cs).

element(Tag, Content) --> ['<'], word(Tag), ['>'], Content, ['<', '/'], word(Tag), ['>'].

?- phrase(element(pre, element(code, word('x = 1'))), _Cs), atom_chars(_Html, _Cs), write(_Html).
```

You have reached the end of the tutorial. The appendix lists what is different in C#Prolog from other Prolog systems, and what to read next.
