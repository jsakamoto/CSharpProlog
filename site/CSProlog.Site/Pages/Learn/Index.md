---
url: /learn
title: Learn Prolog - C#Prolog
$layout: CSProlog.Site.Layout.LearnLayout
---
# No loops? No assignment? How?!

Welcome to **Learn Prolog**. Get ready, because Prolog breaks the rules you know.

- There are **no `for` loops** and **no `while` loops**.
- There are variables, but **you can't assign a new value to them**.
- There are **no return values**.
- And you will not often write an `if`.

> **Wait. Then how can anyone write a program at all?!**

That is the mystery this tutorial solves, one small step at a time. If you write JavaScript or TypeScript, you already know enough to start. Welcome to a new world of programming!

<p><a class="btn btn-primary" href="learn/introduction">Start chapter 1</a></p>

## First, a surprise

The two lines of `join` below join two lists. Press **Run**. The first question is the usual one, so press **Done**. The second question asks **backwards**. Which two lists make this one? Press **Next answer** again and again.

```prolog-run
join([], Ys, Ys).
join([X|Xs], Ys, [X|Zs]) :- join(Xs, Ys, Zs).

?- join([a, b], [c], Whole).
?- join(Front, Back, [a, b, c]).
```

You never wrote how to split a list. You only said what joining means, and you got the splitting for free.

## A puzzle solver with no loop

Paint three houses in a row, so that all three have different colors. Don't write how to search. Just write what a good answer looks like, and let Prolog find all of them.

```prolog-run
color(red). color(green). color(blue).

paint(A, B, C) :-
    color(A), color(B), color(C),
    A \= B, B \= C, A \= C.

?- paint(Left, Middle, Right).
```

You can edit the text in every box and run it right in the page. Nothing is sent to a server. Can you add a fourth color and see what happens?

## Mysteries you will solve

| The mystery | Where you solve it |
| --- | --- |
| How do you choose without writing `if`? | [Chapter 3, Rules](learn/rules) |
| How do you repeat without a loop? | [Chapter 4, Recursion](learn/recursion) |
| What good is a variable that you can't assign to? | [Chapter 5, Terms and unification](learn/terms-and-unification) |
| How can one rule work backwards? | [Chapter 6, Lists](learn/lists) |
| Who does all the searching? | [Chapter 8, Searching by backtracking](learn/backtracking) |

## Where your journey ends

You will not stop at small examples. You will build two real programs.

**Conway's Game of Life.** Cells live and die by a few simple rules, and shapes start to move. You will write those rules in Prolog almost as they are written in English.

```text
 . # .          . . .
 . . #    =>    # . #
 # # #          . # #
 . . .          . # .
```

**A Markdown to HTML converter.** It reads headings, paragraphs, lists, and emphasis. You will write the grammar of Markdown, and Prolog reads the text with it. It has no loops and no string indexes.

```text
# Hello             <h1>Hello</h1>
I *love* it.   =>   <p>I <em>love</em> it.</p>
```

Ready? The first step takes only a few minutes.

<p><a class="btn btn-primary" href="learn/introduction">Start the adventure</a></p>

## Contents

**How Prolog thinks**

1. [Introduction](learn/introduction)
2. [Facts and queries](learn/facts-and-queries)
3. [Rules](learn/rules)
4. [Recursion](learn/recursion)
5. [Terms and unification](learn/terms-and-unification)
6. [Lists](learn/lists)
7. [Arithmetic](learn/arithmetic)

**Search and control**

8. [Searching by backtracking](learn/backtracking)
9. [Negation and cut](learn/negation-and-cut)
10. [Collecting solutions](learn/collecting-solutions)

**Project 1. The Game of Life**

11. [The board](learn/life-board)
12. [The rules](learn/life-rules)
13. [Running and drawing](learn/life-running)

**Text and grammar rules**

14. [Grammar rules](learn/dcg)
15. [Text as characters](learn/characters)

**Project 2. Markdown to HTML**

16. [The document as a term](learn/markdown-document)
17. [Reading blocks](learn/markdown-blocks)
18. [Reading inside a line](learn/markdown-inline)
19. [Writing HTML](learn/markdown-html)

**Appendix**

- [C#Prolog and other Prolog systems](learn/differences)
