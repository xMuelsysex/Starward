# Starward Engineering Notes Index

This is the project-local Obsidian-compatible knowledge base for Starward. It contains snapshots of git history, archived project tasks, project specs, and curated engineering notes. It is self-contained.

## Start Here

- [[Project Timeline/Release and Feature Timeline]] — curated project evolution.
- [[Project Timeline/Git Timeline]] — chronological visible git history.
- [[Project Timeline/Trellis Task Timeline]] — historical project task timeline (legacy filename).
- [[Sources/Commit Index]] — commit-history snapshot generated from git; see its recorded cutoff.
- [[Sources/Task Index]] — archived project task index; current work is tracked in `.pi/tasks/`.
- [[Sources/Spec Index]] — project spec file index; `.pi/project/spec/README.md` is the current entry point.

## Long-term Memory

- [[Long-term Memory/Project Architecture Memory]]
- [[Long-term Memory/Game Identity and Capability Memory]]
- [[Long-term Memory/HoYoPlay Memory]]
- [[Long-term Memory/Hypergryph and Arknights Memory]]
- [[Long-term Memory/Gacha and Data Import Memory]]
- [[Long-term Memory/Launcher Install Update Memory]]
- [[Long-term Memory/UI Navigation and WinUI Memory]]
- [[Long-term Memory/Database and Persistence Memory]]
- [[Long-term Memory/Testing and Validation Memory]]
- [[Long-term Memory/2026-06-04 Starward Hypergryph Memory]]

## Study Notes

- [[Study Notes/What to Learn from Starward]]
- [[Study Notes/Starward Technical Key Points]]
- [[Study Notes/2023-2025 Project Evolution Notes]]
- [[Study Notes/2026-04 Trellis and Arknights Foundation Notes]]
- [[Study Notes/2026-05 Arknights Feature Expansion Notes]]
- [[Study Notes/2026-06 Hypergryph Endfield Skland Notes]]
- [[Study Notes/2026-06-04 Hypergryph and Skland Engineering Notes]]
- [[Study Notes/2026-07 Endfield Skland Completion Notes]]

## Maintenance Rules

- Keep raw generated indexes under `Sources/`.
- Keep durable invariants under `Long-term Memory/`.
- Keep time-bounded lessons under `Study Notes/`.
- Keep detailed executable contracts in `.pi/project/spec/`; Obsidian notes summarize and point back.
- When a feature changes provider/capability/security boundaries, update both the relevant project spec and the matching Obsidian memory note.
