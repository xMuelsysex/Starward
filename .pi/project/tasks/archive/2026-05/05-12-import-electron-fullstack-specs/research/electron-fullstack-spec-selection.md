# Research: electron-fullstack spec selection for Starward

- Source: `https://github.com/mindfold-ai/marketplace/tree/8f53c947a81de299a95d2c83effb8a1f9a51996e/specs/electron-fullstack`
- Date: 2026-05-12
- Scope: documentation/spec migration

## Source Areas Reviewed

Reviewed the external spec tree at the provided commit, focusing on files whose rules can transfer across stacks:

- `guides/pre-implementation-checklist.md`
- `guides/code-reuse-thinking-guide.md`
- `guides/bug-root-cause-thinking-guide.md`
- `guides/db-schema-change-guide.md`
- `guides/transaction-consistency-guide.md`
- `guides/semantic-change-checklist.md`
- `backend/database.md`
- `backend/environment.md`
- `backend/logging.md`
- `backend/quality.md`
- `shared/code-quality.md`
- `shared/git-conventions.md`
- `shared/timestamp.md`
- `big-question/transaction-silent-failure.md`
- `big-question/timestamp-precision.md`
- `big-question/css-flex-centering.md`
- `big-question/global-keyboard-hooks.md`
- `big-question/bluetooth-hid-device.md`

Some fetches hit transient GitHub EOF/500 errors, so the review used a mix of GitHub web pages and raw file reads. The stable conclusions are based on content successfully retrieved and on the local Starward spec tree.

## Useful Guidance To Adapt

### Search Before Writing

External guidance emphasizes searching before adding constants, helpers, types, and behavior. This maps well to Starward if translated to `rg` searches across C#, XAML, SQL, resources, config keys, and generated MVVM references.

Target files:

- `.pi/project/spec/guides/pre-implementation-checklist.md`
- `.pi/project/spec/guides/code-reuse-thinking-guide.md`
- `.pi/project/spec/shared/code-quality.md`

### Semantic Change Mapping

The external semantic-change checklist is valuable when a field's meaning changes across database, services, UI, types, tests, and IPC. For Starward, the equivalent layers are SQLite/Dapper, C# models/services, XAML/MVVM state, config/registry, gRPC, file import/export, and logs.

Target files:

- `.pi/project/spec/guides/semantic-change-checklist.md`
- `.pi/project/spec/guides/cross-layer-thinking-guide.md`

### Database Migration Completeness

The external Drizzle/SQLite migration checklist is useful conceptually but must be rewritten for Starward's ordered SQL + `PRAGMA USER_VERSION` migration path.

Target files:

- `.pi/project/spec/backend/database.md`
- `.pi/project/spec/guides/db-schema-change-guide.md`

### Transaction Helper Failure Contract

The external "transaction helper silently returns" pitfall is already mostly adapted locally. The useful addition is to require required helper functions to either throw or return an explicit checked result, and to keep optional side effects clearly documented.

Target files:

- `.pi/project/spec/backend/error-handling.md`
- `.pi/project/spec/guides/transaction-consistency-guide.md`
- `.pi/project/spec/big-question/transaction-silent-failure.md`

### Timestamp Unit Precision

The external timestamp docs focus on Unix milliseconds vs seconds in Drizzle. The useful portable rule is that numeric time units must be explicit and boundary-normalized, and persisted unit changes require migration and caller review.

Target files:

- `.pi/project/spec/shared/timestamp.md`
- `.pi/project/spec/big-question/timestamp-precision.md`

### Environment Initialization Ordering

The external Electron path-isolation doc has a transferable lesson: path/environment setup must happen before dependent services or WebView runtimes initialize. For Starward this maps to `AppConfig`, portable/removable mode, registry/config loading, and WebView2 user data setup.

Target files:

- `.pi/project/spec/backend/environment.md`
- `.pi/project/spec/guides/pre-implementation-checklist.md`

### Visual vs Mathematical Centering

The external CSS flex centering pitfall is already translated locally to XAML visual-centering guidance. No additional active rule is needed beyond ensuring it remains WinUI-specific.

Target files:

- `.pi/project/spec/big-question/css-flex-centering.md`
- `.pi/project/spec/frontend/css-design.md`

## Guidance Rejected For Active Starward Specs

The following external rules should not become active Starward implementation guidance:

- Electron main/renderer IPC handler registration, browser API restrictions, `contextBridge`, or `net.fetch`.
- React hooks, React Query, DOM, CSS/Tailwind, TypeScript component/file naming.
- Drizzle, Prisma, generated migration commands, `better-sqlite3`, JavaScript ORM schemas.
- `electron-log`, `console.log` replacements based on JavaScript logging APIs.
- `pnpm`, npm, Vite, Forge, Electron native-module packaging, asar/fuses, `.node` module copying.
- Node HID/uiohook implementation instructions. Only the high-level Windows input cautions are useful.

## Recommended Integration Strategy

Do not copy external files into `.pi/project/spec/`. Merge useful concepts into the current Starward active docs and keep existing retired template-residue files marked as retired.

Documentation-only validation should include:

- `python .trellis/scripts/task.py validate 05-12-import-electron-fullstack-specs`
- Link/path sanity checks for modified `.pi/project/spec/` files.

