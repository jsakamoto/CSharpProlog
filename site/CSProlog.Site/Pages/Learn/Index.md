---
url: /learn
title: Learn Prolog - C#Prolog
$layout: CSProlog.Site.Layout.LearnLayout
---
# Learn Prolog

This is a tutorial of Prolog for programmers who have never used it. If you write JavaScript or TypeScript, you already know enough to start.

Prolog is different from the languages you use every day. You don't tell the computer what to do step by step. You tell it what is true, and then you ask questions. This tutorial shows how that works, one small step at a time.

## Run the examples in the page

Every page has boxes like the one below. You can edit the text in a box and run it right in this page. Nothing is sent to a server. Press **Run** to try it.

```prolog-run
likes(alice, prolog).
likes(bob, typescript).

?- likes(alice, What).
```

Chapter 1 explains how the boxes work.

## What you will build

The tutorial ends with two programs.

- **Conway's Game of Life.** Cells on a board live and die by a few simple rules. You will write those rules in Prolog almost as they are written in English.
- **A Markdown to HTML converter.** It reads headings, paragraphs, lists, and emphasis, and writes HTML. You will write the grammar of Markdown, and Prolog reads the text with it.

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

**Goal 1. The Game of Life**

11. [The board](learn/life-board)
12. [The rules](learn/life-rules)
13. [Running and drawing](learn/life-running)

**Text and grammar rules**

14. [Grammar rules](learn/dcg)
15. [Text as characters](learn/characters)

**Goal 2. Markdown to HTML**

16. [The document as a term](learn/markdown-document)
17. [Reading blocks](learn/markdown-blocks)
18. [Reading inside a line](learn/markdown-inline)
19. [Writing HTML](learn/markdown-html)

**Appendix**

- [C#Prolog and other Prolog systems](learn/differences)
