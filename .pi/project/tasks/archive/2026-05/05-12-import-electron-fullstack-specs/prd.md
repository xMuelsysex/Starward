# Import useful electron-fullstack specs

## Goal

Review the external `mindfold-ai/marketplace` `specs/electron-fullstack` guidelines at commit `8f53c947a81de299a95d2c83effb8a1f9a51996e`, select the parts that are useful for Starward, and adapt them into this repository's `.pi/project/spec/` documents.

## Requirements

* Read the external spec set as source material, not as a template to copy wholesale.
* Preserve Starward's actual stack in active specs: C#/.NET, WinUI 3/XAML, CommunityToolkit.Mvvm, SQLite/Dapper, Serilog/`ILogger<T>`, ASP.NET Core gRPC over Windows named pipes.
* Import only portable engineering guidance, such as:
  * search-before-writing and code reuse checks;
  * semantic-change dependency mapping;
  * database migration and transaction consistency checks;
  * timestamp unit precision and boundary normalization;
  * environment/path initialization ordering;
  * explicit throw/result contracts for required write helpers.
* Reject or retire guidance that is Electron/React/Node/TypeScript-specific, including:
  * Electron IPC and browser/main-process boundaries;
  * React hooks, React Query, Tailwind, browser CSS, DOM APIs;
  * Drizzle/Prisma/better-sqlite3/pnpm/Vite/Forge native-module packaging;
  * npm lint/typecheck/test commands as Starward quality gates.
* Update indexes when a spec's active guidance changes.
* Persist research notes explaining what was imported and what was rejected.
* Keep changes documentation-only.

## Acceptance Criteria

* [x] Research artifact records reviewed external areas, adopted guidance, and rejected guidance.
* [x] `.pi/project/spec/` active docs contain the useful adapted rules in Starward terms.
* [x] No active spec tells agents to use Electron, React, TypeScript, pnpm/npm, Drizzle, Prisma, Vite, Forge, or better-sqlite3 for Starward implementation.
* [x] Task `implement.jsonl` and `check.jsonl` contain real context entries and validate.
* [x] Documentation links/paths touched by this task are valid.

## Out of Scope

* Changing source code.
* Replacing the entire `.pi/project/spec/` tree with the external template.
* Removing retired template-residue files unless they conflict with active guidance.
* Committing changes.

## Notes

The existing Starward spec tree already contains many adapted equivalents. Prefer tightening those files over adding duplicated documents.
