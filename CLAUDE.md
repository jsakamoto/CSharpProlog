# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

C#Prolog: a Prolog interpreter written in C#, originally by John Pool (2007-2015), published on NuGet as `CSProlog` (LGPL v3). Older documentation, including release notes before v5, lives only in `README (2007-2014).pdf` / `.doc`. The `Docu/` folder holds third-party reference papers, not project docs.

## Planned rewrite

The engine and its C# API are being rewritten from scratch, without a deadline. The work goes on the `vnext7` branch, where the old implementation has been removed. The old code is still on `vnext/master` and in the git history, but it is not a model for the rewrite. [DESIGN-DECISIONS.md](DESIGN-DECISIONS.md) records the decisions and the open questions for it. Read it before discussing the new design, and update it whenever a design decision is made in the conversation.
