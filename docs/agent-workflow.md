# Agent workflow and token budget

How the coordinating Claude session works on this repo with background agents. Adopted 2026-11-28 by the owner after a day
with ~15 large parallel agents (200k–650k tokens each, ~5M in total) and heavy screenshot use.

## Current mode: no agents (owner, 2026-11-30)

**Until the owner lifts it, the coordinating session uses no background agents at all.** No Agent/subagent launches,
no worktree agents, no workflows. The coordinator does every task itself: code, art cutting and fitting, imports,
renders, tests, merges and releases. The rules below about agents only apply again once the owner re-enables agents.

Why: on 2026-11-30 a hero-head fitting round took over 30 minutes and hundreds of thousands of tokens for what was
mostly sprite placement, while a polygon cutout done inside the agent clipped two heads without being checked.

Working without agents:
- Do the smallest step, then look at the result before the next one (one still render, not a full set).
- Run targeted tests while working (`-testFilter <Class>`), and the full .NET + Unity EditMode suites once before pushing.
- Render GIFs and other heavy outputs only after the owner has approved the stills.

## Rules

1. **Small tasks inline.** A fix that takes a handful of tool calls (one file, a known spot, e.g. the boss rail shape) is
   done by the coordinator directly. Agents only for genuinely large work.
2. **At most 1–2 agents at a time.** No fan-out of 3–4 parallel agents. Multi-batch work (e.g. migrating screens to the UI
   kit) runs batch by batch, one agent after the other.
3. **Fewer screenshots.** One showcase run per change, zoomed crops only where the owner flagged something. No default
   full before/after sets; the coordinator looks at one representative image, not every file.
4. **Agents run targeted tests only; only the coordinator runs the full suites.** Agents run the test classes for what they
   touched (`-testFilter <Class>` for Unity EditMode, `--filter` for .NET), never the full .NET or Unity suites. The
   coordinator runs the full suites once after merging (owner 2026-11-30). Art and fit iterations render stills first; GIFs
   and other heavy renders come only once the stills are approved.
5. **Short briefs, short reports.** Briefs point at docs and files instead of restating them (`docs/design/*`, this file,
   `docs/ENGINEERING.md`); agents report in one short paragraph plus the commit sha and the paths that matter.
6. **Batched art imports.** Approved picks from the art session are collected and imported in one importer run, not one run
   per message.

## Test tiers (owner 2026-12-04)

1. **While working:** only the tests for the code touched — `dotnet test <project> --filter <Class>`, Unity
   `-testFilter <Class>`. Seconds, not minutes.
2. **Before a push, once:** Rules (~1 min), Sim default (~45 s), Server (~2 min), Unity EditMode (~2 min). Run them in
   parallel or in the background during a release build; never chain test → commit → push in one command (read the results
   first).
3. **Balance report, on request:** `ROGUESTARS_BALANCE_REPORT=1 dotnet test tools/RogueStars.Sim.Tests` runs the pacing and
   economy scenarios (`[ReportFact]` / `[ReportTheory]`; skipped otherwise). Their numbers are a report for the owner, never a
   gate to "fix" (see "Balance tests" below). The default sim run keeps only cheap guards: settle-path determinism, the
   simulation's determinism, the day-1 inventory, the daily track, features unlocking at their level.

Screenshots: one of the remaining explicit PlayMode scripts (docs/client.md "Screenshot scripts"); a one-off capture is added
to one of them or deleted once the owner has approved its pictures. Tests that only pin a layout, a position or a sprite name
are not added. Keep an eye on suite size and time: report test time with test results, and remove tests that a later change
made obsolete.

## Balance tests: report, never adjust (owner 2026-12-04)

A failing balance test (the sim suite `tools/RogueStars.Sim.Tests`, and any rules test that pins an economy number: prices,
reward amounts, curves, quest targets, quest days, stamina costs, odds, bands) is a **finding for the owner**, not a task.

- **Never** change content (targets, days, amounts, prices, curves, weights, unlock levels) to make a balance test pass.
- **Never** widen, loosen or move a test's band, threshold or expectation to make it pass.
- **Never** change the sim player's behaviour just to make a target reachable.
- Stop, and report: which test, the actual vs expected numbers, what caused it, and the options. Wait for the owner's explicit
  decision. If the owner names no option, nothing changes.
- A failing balance test blocks the push and the release until the owner has decided.
- Only a change the owner explicitly asked for (with its numbers) may move a balance number or a band; name the owner's
  decision and its date in the comment next to it.

## Still required

- Unity only with `-batchmode`, one instance machine-wide (wait while `pgrep -x Unity` finds one).
- While `scripts/release.sh` is in its `== build` phase (Unity building the AAB from the working tree), touch no repo files;
  from `== publish` on (the upload of the finished AAB) editing is fine (owner 2026-12-05).
- All tests green before anything is pushed; releases only with the owner's explicit OK. A red balance test is never made
  green by adjusting numbers (see "Balance tests" above): report it and wait.
