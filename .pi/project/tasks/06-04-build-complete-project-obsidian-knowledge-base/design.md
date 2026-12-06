# Complete Project Obsidian Knowledge Base - Design

## Scope

Build a durable Obsidian vault under `docs/knowledge/` that covers Starward project history from the earliest available git commit and Trellis task artifacts to the current worktree state.

## Inputs

- Git history:
  - `git log --reverse --date=short --stat --name-only`
  - commit subjects, dates, touched files, and notable diffs when needed.
- Trellis tasks:
  - `.pi/project/tasks/`
  - `.pi/project/tasks/archive/**`
  - task metadata, PRDs, designs, implement plans, validation notes, research notes.
- Existing Trellis knowledge:
  - `.pi/project/spec/**`
  - `.pi/project/workspace/Muelsyse/journal-1.md`
- Current Obsidian vault:
  - `docs/knowledge/README.md`
  - `docs/knowledge/00-Index.md`
  - existing notes from 2026-06-04.

## Non-inputs

- Do not read or write deprecated local memory folders.
- Do not use external services unless local history is insufficient for a specific fact.
- Do not include secrets, tokens, local private account data, or raw logs containing sensitive content.

## Output Structure

```text
docs/knowledge/
  00-Index.md
  README.md
  Project Timeline/
    Git Timeline.md
    Trellis Task Timeline.md
    Release and Feature Timeline.md
  Long-term Memory/
    Project Architecture Memory.md
    Game Identity and Capability Memory.md
    HoYoPlay Memory.md
    Hypergryph and Arknights Memory.md
    Gacha and Data Import Memory.md
    Launcher Install Update Memory.md
    UI Navigation and WinUI Memory.md
    Database and Persistence Memory.md
    Testing and Validation Memory.md
  Study Notes/
    2023-2025 Project Evolution Notes.md
    2026-04 Trellis and Arknights Foundation Notes.md
    2026-05 Arknights Feature Expansion Notes.md
    2026-06 Hypergryph Endfield Skland Notes.md
    2026-07 Endfield Skland Completion Notes.md
  Sources/
    Commit Index.md
    Task Index.md
    Spec Index.md
```

## Summarization Rules

- Timeline notes can be broad and chronological.
- Long-term memory notes must be durable and domain-oriented.
- Study notes should capture lessons, gotchas, and why implementation decisions mattered.
- Avoid copying whole PRDs or diffs; cite task paths and source files instead.
- For each domain, capture:
  - source-of-truth files;
  - invariants;
  - forbidden shortcuts;
  - validation commands;
  - representative commits/tasks.

## Risk Controls

- Write only under `docs/knowledge/` and current Trellis task docs.
- Use scoped grep/find to avoid Windows `NUL` reserved-name issue in repo root.
- Keep generated notes reviewable; prefer multiple domain notes over one huge file.
- Run a final obsolete-memory-reference search before completion.
- Run `git diff --check -- docs/knowledge .pi/project/tasks/06-04-build-complete-project-obsidian-knowledge-base` before completion.
