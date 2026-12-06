# Research: Electron Fullstack Spec Import Review

- Query: Review `mindfold-ai/marketplace/specs/electron-fullstack` at commit `8f53c947a81de299a95d2c83effb8a1f9a51996e` and decide which rules are useful for Starward.
- Scope: mixed
- Date: 2026-05-12

## Findings

### Source Files Reviewed

Source root: <https://github.com/mindfold-ai/marketplace/tree/8f53c947a81de299a95d2c83effb8a1f9a51996e/specs/electron-fullstack>

Reviewed the source tree by GitHub HTML/raw content. GitHub REST tree API was unavailable due anonymous rate limiting, so this review used raw file URLs and existing Starward spec files.

Source files reviewed:

| Source file | Description | Starward disposition |
| --- | --- | --- |
| `README.md` | Electron guideline index and stack declaration | Reject stack specifics; useful only as an index shape. |
| `frontend/index.md` | React/Electron renderer guidance | Mostly reject; keep checklist/navigation style only. |
| `frontend/directory-structure.md` | React feature/module/CSS layout | Reject path conventions; adapt "feature vs shared component" idea to WinUI folders. |
| `frontend/components.md` | HTML semantics, empty state centering, scrollbar handling, toast patterns | Reject HTML/CSS mechanics; adapt "use native component semantics" to WinUI controls/dialogs. |
| `frontend/state-management.md` | React context/session/layout/tabs patterns | Reject React Context/hooks; adapt "restore state at startup" and "state owner must survive navigation" to WinUI services/pages. |
| `frontend/hooks.md` | React Query and custom hooks | Reject. |
| `frontend/ipc-electron.md` | `window.api`, preload, IPC typing, refresh subscription | Reject Electron API; adapt boundary typing/event-refresh idea to gRPC named-pipe contracts and `WeakReferenceMessenger`. |
| `frontend/css-design.md` | CSS organization, tokens, Tailwind/BEM | Reject implementation; maybe adapt resource-token idea to XAML resources only. |
| `frontend/type-safety.md` | TypeScript/Zod/path aliases | Reject TS tooling; adapt external data validation principle to C# DTO/nullability/source-gen JSON. |
| `frontend/react-pitfalls.md` | React state/dependency pitfalls | Reject React-specific details. Only general "state lifecycle matters when views unmount" applies. |
| `frontend/electron-browser-api-restrictions.md` | Browser APIs failing in Electron renderer | Reject API list; adapt "desktop dialogs/toasts should use project-native UI" if not already covered. |
| `frontend/quality.md` | npm/pnpm lint/typecheck workflow | Reject commands; adapt "run closest build/type validation" already present. |
| `backend/index.md` | Electron main-process backend index | Reject stack; useful as source of backend doc categories. |
| `backend/directory-structure.md` | Electron main/shared/test IPC structure | Reject layout; adapt "thin boundary handlers, business logic in services" to gRPC controllers/services. |
| `backend/api-module.md` | TS schema/procedure/lib module structure | Reject concrete layout; adapt "schema/contract, handler, business logic separation" to `.proto`, controller, service/helper. |
| `backend/api-patterns.md` | CRUD transactions, cursor pagination, external API calls, fat handler anti-pattern | Adapt transaction/pagination/fat-handler ideas; reject Zod/Drizzle/Electron `net.fetch`. |
| `backend/database.md` | Drizzle + SQLite setup, schema, timestamp, migrations | Reject Drizzle/better-sqlite3; adapt SQLite principles that match Dapper: WAL, indexes, migrations, batch lookup, transaction semantics. |
| `backend/logging.md` | Structured logging plus Electron native module packaging | Adapt structured/scoped log-level guidance; reject Electron Forge/Vite/native module packaging. |
| `backend/error-handling.md` | Error categories, transaction rollback, validation, external dependency handling | Strongly useful after translating to C# exceptions/result/UI messages. |
| `backend/pagination.md` | Cursor vs offset pagination | Useful for large user-facing lists; translate SQL/Dapper examples to SQLite query patterns. |
| `backend/environment.md` | Dev/prod Electron data isolation | Reject Electron specifics; Starward already has portable/removable/local path rules. |
| `backend/type-safety.md` | TS no non-null, Zod, unions, explicit returns | Reject blanket `!` ban and TS rules; adapt "external input needs explicit validation". |
| `backend/macos-permissions.md` | macOS permission APIs | Reject. Starward is Windows desktop. |
| `backend/text-input.md` | Node text input module setup | Reject. Starward uses Windows/input packages. |
| `backend/quality.md` | Vite import aliases and package-manager rules | Reject. |
| `shared/index.md` | Mandatory shared TS/Electron quality checklist | Reject stack; useful as cross-cutting spec structure. |
| `shared/typescript.md` | TypeScript best practices | Reject tooling; adapt explicit exported API/contract clarity where useful. |
| `shared/code-quality.md` | Search first, no `any`, no non-null assertions, naming, errors | Adapt search-first/reuse/error clarity; reject TS naming and blanket no-null assertion rule. |
| `shared/git-conventions.md` | Commit message format | Potentially useful only if it matches current repo convention; not relevant to stack import. |
| `shared/timestamp.md` | Unix milliseconds through Electron stack | Partially useful: document Starward's actual timestamp formats and forbid silent seconds/ms semantic changes. Do not blindly impose Unix ms everywhere. |
| `shared/pnpm-electron-setup.md` | pnpm/Electron packaging | Reject. |
| `guides/index.md` | Thinking-guide index | Adapt to Starward stack labels. |
| `guides/pre-implementation-checklist.md` | Search constants/types/UI patterns before coding | Useful after C# path translation. |
| `guides/cross-layer-thinking-guide.md` | Layer/data-flow/boundary checklist | Strongly useful after replacing UI/State/IPC/Main with WinUI/code-behind/service/gRPC/SQLite. |
| `guides/code-reuse-thinking-guide.md` | Search before new helpers/types/constants; extract at repeated use threshold | Strongly useful after replacing TS paths with C#/XAML/resource paths. |
| `guides/bug-root-cause-thinking-guide.md` | Root-cause debugging flow | Intended to review, but raw fetch failed once with SSL error. Existing Starward guide already has an equivalent. |
| `guides/db-schema-change-guide.md` | Schema change checklist/migrations | Useful as checklist shape; translate to `PRAGMA USER_VERSION` and Dapper models. |
| `guides/transaction-consistency-guide.md` | Multiple data paths, rollback/debug methodology | Strongly useful. |
| `guides/semantic-change-checklist.md` | Search every read/write/display before semantic changes | Strongly useful. |
| `big-question/index.md` | Electron pitfalls index | Reject most entries; keep only issue-catalog format. |
| `big-question/native-module-packaging.md` | Electron Forge/Vite native module packaging | Reject. |
| `big-question/native-module-complex-deps.md` | Node native deps packaging | Reject. |
| `big-question/ipc-handler-registration.md` | IPC handler registration chain failures | Reject Electron API; adapt concept to gRPC controller registration and client factory if recurring. |
| `big-question/network-stack-differences.md` | Node fetch vs Electron net.fetch | Reject; Starward uses `HttpClient`, gRPC, and proxy decisions. |
| `big-question/transaction-silent-failure.md` | Transaction helper logs/returns and lets transaction commit | Strongly useful; translate to C# Dapper transaction helpers. |
| `big-question/react-usestate-function.md` | React setter function pitfall | Reject. |
| `big-question/css-flex-centering.md` | CSS centering pitfall | Reject. |
| `big-question/timestamp-precision.md` | Seconds vs milliseconds precision mismatch | Useful as semantic-change warning; translate to Starward's actual time fields/converters. |
| `big-question/bluetooth-hid-device.md` | Node HID integration | Reject. |
| `big-question/global-keyboard-hooks.md` | `uiohook-napi` keyboard hooks | Reject. Starward has Windows/game-input packages. |

### Starward Code Patterns Observed

Starward actual stack is already documented in `.pi/project/spec/README.md`: C#/.NET, WinUI 3 XAML, CommunityToolkit.Mvvm, `Microsoft.Extensions.DependencyInjection`, Serilog/`ILogger<T>`, Dapper + `Microsoft.Data.Sqlite`, ASP.NET Core gRPC over Windows named pipes.

Concrete patterns that should govern adaptation:

- Service registration and logging are centralized in `src/Starward/AppConfig.ServiceProvider.cs:48` through `src/Starward/AppConfig.ServiceProvider.cs:105`. App service retrieval intentionally uses `GetService<T>()!` and `GetLogger<T>()!` at `src/Starward/AppConfig.ServiceProvider.cs:109` and `src/Starward/AppConfig.ServiceProvider.cs:115`.
- SQLite access goes through `DatabaseService.CreateConnection()` at `src/Starward/Features/Database/DatabaseService.cs:42`; app database path setup and initialization are in `src/Starward/Features/Database/DatabaseService.cs:51`.
- Dapper type handlers are registered in `src/Starward/Features/Database/DatabaseService.cs:30`, and schema migration uses `PRAGMA USER_VERSION` as shown at `src/Starward/Features/Database/DatabaseService.cs:68`, `src/Starward/Features/Database/DatabaseService.cs:332`, and `src/Starward/Features/Database/DatabaseService.cs:1051`.
- Existing code already uses explicit Dapper transactions for atomic writes, e.g. `src/Starward/Features/PlayTime/PlayTimeService.cs:123`.
- RPC is ASP.NET Core gRPC over named pipes, not Electron IPC. Server pipe setup is in `src/Starward.RPC/Program.cs:76`, gRPC registration in `src/Starward.RPC/Program.cs:92`, and service mapping in `src/Starward.RPC/Program.cs:129`.
- The RPC client uses a named-pipe `SocketsHttpHandler` while addressing `http://localhost`, with proxy disabled at `src/Starward.RPC/RpcClientFactory.cs:59`.
- Named-pipe connection construction is in `src/Starward.RPC/NamedPipesConnectionFactory.cs:21`.
- WinUI page lifecycle flows through `PageBase`, which wires `Loaded`/`Unloaded` at `src/Starward/Frameworks/PageBase.cs:23`, invokes hooks at `src/Starward/Frameworks/PageBase.cs:31`, and exposes overridable `OnLoaded()`/`OnUnloaded()` at `src/Starward/Frameworks/PageBase.cs:62`.
- Feature pages commonly resolve services/loggers in code-behind and use MVVM source-generator attributes, e.g. `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:39`, `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:90`, and `src/Starward/Features/GameLauncher/GameLauncherPage.xaml.cs:128`.

### Useful Rules To Adapt

Adapt these as Starward-specific spec improvements, not direct copy:

- **Search before adding or changing shared concepts.** The source `guides/code-reuse-thinking-guide.md` and `guides/semantic-change-checklist.md` reinforce a useful habit: search existing values, helpers, models, resources, and queries before adding new ones. Starward already has this in `.pi/project/spec/shared/code-quality.md`; consider strengthening examples for C# constants, XAML resources, localization keys, setting keys, table columns, and `.proto` message fields.
- **Cross-layer data-flow checklist.** The source `guides/cross-layer-thinking-guide.md` is useful if translated to Starward layers: WinUI XAML/code-behind, CommunityToolkit observable state, services, RPC controllers/clients, `.proto`, Dapper/SQLite, file system, Windows APIs, and external APIs. It should emphasize boundary formats, nullability, cancellation, localization, diagnostics, and old data compatibility.
- **Transaction helper contract.** The source `backend/error-handling.md`, `guides/transaction-consistency-guide.md`, and `big-question/transaction-silent-failure.md` are directly relevant. Starward should keep documenting that helpers inside required database/RPC/download/user-visible operations must throw or return an explicitly checked result, never just log and let the outer operation commit.
- **Cursor pagination for large user-facing lists.** The source `backend/pagination.md` is useful as a performance principle. Translate examples to Dapper/SQLite using stable ordering, indexes, `LIMIT + 1`, and cursor fields such as timestamp plus id/position. Do not require cursor pagination for small settings/admin lists.
- **Structured logging and level discipline.** The source `backend/logging.md` maps well to Starward's Serilog/`ILogger<T>` stack. Keep structured message templates and appropriate levels, but use the existing setup in `AppConfig.ServiceProvider` and `Starward.RPC/Program.cs`.
- **Boundary handlers should stay thin.** The source "fat IPC handler" anti-pattern can be translated to "fat gRPC controller/code-behind event handler" warnings: controllers should validate/shape RPC boundaries and delegate work to services/helpers; UI handlers should not own persistence protocols when a service already exists.
- **External dependency failure categories.** The source error categories are useful after translation: data-integrity failures should fail fast or abort transactions, expected user input problems should surface controlled messages, optional cleanup/probes can log debug or fallback, and external network/RPC failures should log enough context without exposing raw stack traces to normal UI.
- **Timestamp semantic-change discipline.** The source timestamp docs are useful as a warning about seconds vs milliseconds drift, but Starward should document actual field formats instead of importing a universal Unix-ms rule. Any change to a persisted timestamp/`DateTimeOffset`/API time format should update migrations, Dapper handlers, converters, display formatting, and old-row compatibility.
- **State ownership across navigation.** The React unmounting warning can be translated to WinUI: if a state must survive navigation or page unload, keep it in a service, `AppConfig` setting, shared message owner, cache, or navigation host rather than transient page fields.
- **Refresh/event subscription discipline.** The source IPC refresh-subscription idea maps to `WeakReferenceMessenger`, timers, and service events. Pages registering for updates in `OnLoaded()` must unregister in `OnUnloaded()` as Starward examples already do.
- **Native UI for dialogs/toasts.** The browser API restriction document is not directly applicable, but the principle holds: use WinUI dialogs, windows, in-app toast/helpers, and file dialog helpers instead of browser/Electron APIs.

### Rules To Reject As Electron / React / Node Specific

Reject these for active Starward guidance:

- Electron renderer/main/preload model: `window.api`, `contextBridge`, `ipcRenderer`, IPC channels, Electron `net.fetch`, Electron browser API restrictions, Electron security assumptions.
- React-specific rules: components as TSX, hooks, React Context, React Query, `useState` function-value behavior, `useMemo` dependency stability, DOM semantics, HTML accessibility examples, CSS flex/Tailwind/BEM/scrollbar-gutter mechanics.
- Node/TypeScript tooling: `npm`, `pnpm`, Vite aliases, TS `import type`, Zod as universal schema system, `any` rules, TS discriminated unions as a C# convention, TypeScript file naming.
- Drizzle / better-sqlite3 / Prisma migration instructions. Starward uses Dapper + `Microsoft.Data.Sqlite` and in-code `PRAGMA USER_VERSION` migration SQL.
- Electron Forge/native module packaging: `asar`, `AutoUnpackNativesPlugin`, fuses, copying `.node` packages, `better-sqlite3` externals, Node HID/global keyboard packages.
- macOS permission guidance. Starward is Windows desktop and uses Windows APIs, registry, named pipes, admin checks, WebView2, and Windows App SDK.
- Blanket bans from the template that conflict with Starward reality: "never use non-null assertions" does not map to C# `!` usage here, and "never empty catch" conflicts with accepted fallback/cleanup patterns already documented in Starward specs.
- JavaScript-style service response conventions such as always returning `{ success: false }` should not become a C# service convention. Starward should use local C# patterns: exceptions, result objects only where already present/appropriate, UI messages, logging, and fallback defaults.

### Recommended Target `.pi/project/spec` Files

Recommended updates if the import proceeds:

| Target spec | Recommended addition |
| --- | --- |
| `.pi/project/spec/README.md` | Keep the current "actual stack" warning prominent. Add a note that imported Electron template docs must be treated as source material, not active guidance. |
| `.pi/project/spec/shared/code-quality.md` | Add stronger C# examples for search-first/reuse-before-new: setting keys, XAML resources, localization keys, Dapper table/column names, `.proto` members, services, helpers. |
| `.pi/project/spec/guides/cross-layer-thinking-guide.md` | Replace remaining Electron layer terms with Starward data flow: WinUI XAML/code-behind -> service -> RPC client/controller -> `.proto` -> Dapper/SQLite -> external API/Windows API. Include boundary-format questions. |
| `.pi/project/spec/guides/code-reuse-thinking-guide.md` | Translate source search commands from `--type ts` to C#/XAML/resource searches and add Starward directories: `src/Starward`, `src/Starward.Core`, `src/Starward.RPC`, `.pi/project/spec`. |
| `.pi/project/spec/guides/semantic-change-checklist.md` | Add concrete Starward examples: timestamp units, enum meaning, setting values, game IDs/biz mapping, database column semantics, localized display text, RPC message fields. |
| `.pi/project/spec/guides/transaction-consistency-guide.md` | Preserve/adapt the "two-path trap" and "required helper must fail visibly" guidance for Dapper transactions, RPC workflows, downloads, and game install/update flows. |
| `.pi/project/spec/guides/db-schema-change-guide.md` | Remove Drizzle/Prisma migration commands if present; align entirely with `DatabaseService.DatabaseSqls`, `PRAGMA USER_VERSION`, Dapper models, type handlers, old-row migration, indexes. |
| `.pi/project/spec/backend/database.md` | Add cursor pagination guidance for large tables/lists, stable order/index requirements, `LIMIT + 1`, and "small settings lists can use simpler queries". |
| `.pi/project/spec/backend/error-handling.md` | Keep current Starward decision model and add the source-derived transaction helper anti-pattern as a named pitfall. |
| `.pi/project/spec/backend/logging.md` | Add structured logging examples with `ILogger<T>` message templates and Serilog startup distinctions; reject `Console.WriteLine` except tooling/tests. |
| `.pi/project/spec/backend/directory-structure.md` | If needed, add "thin gRPC controllers; services own business logic" translated from the source fat IPC handler warning. |
| `.pi/project/spec/frontend/components.md` | Add a short WinUI-native component semantics rule: use real controls/dialogs/dependency properties rather than web/HTML patterns. Existing file already rejects HTML/DOM rules. |
| `.pi/project/spec/frontend/state-management.md` | Add lifecycle/state ownership warnings translated from React unmounting: keep durable state outside transient pages and unregister messages/timers on unload. |
| `.pi/project/spec/frontend/ipc-electron.md` | Leave retired or replace with a new Starward RPC/interaction-boundary doc only if the project wants frontend-to-service/RPC guidance under `frontend`. Do not keep active Electron IPC instructions. |
| `.pi/project/spec/big-question/transaction-silent-failure.md` | Keep or rewrite as a current Starward pitfall using Dapper transaction examples. |
| `.pi/project/spec/big-question/timestamp-precision.md` | Keep as current only after replacing Drizzle examples with Starward fields/converters/migrations. |
| `.pi/project/spec/big-question/ipc-handler-registration.md` | Retire as Electron-specific unless rewritten as gRPC service registration/client factory pitfall. |
| `.pi/project/spec/shared/pnpm-electron-setup.md`, `.pi/project/spec/frontend/hooks.md`, `.pi/project/spec/frontend/react-pitfalls.md`, `.pi/project/spec/frontend/electron-browser-api-restrictions.md` | Keep explicitly retired or remove from active indexes. Do not import into implement context. |

### External References / Versions

- Source template: <https://github.com/mindfold-ai/marketplace/tree/8f53c947a81de299a95d2c83effb8a1f9a51996e/specs/electron-fullstack>
- Starward main app target/runtime from `src/Starward/Starward.csproj`: `net10.0-windows10.0.26100.0`, `Microsoft.WindowsAppSDK` `1.8.260209005`, `CommunityToolkit.Mvvm` `8.4.0`, Dapper `2.1.66`, `Microsoft.Data.Sqlite` `10.0.3`, Serilog sinks/extensions `7.0.0`/`10.0.0`.
- Starward RPC target/runtime from `src/Starward.RPC/Starward.RPC.csproj`: `net10.0-windows`, `Grpc.AspNetCore` `2.76.0`, `Serilog.AspNetCore` `10.0.0`, Polly `8.6.5`.

### Related Specs

Existing Starward specs already contain much of the needed adaptation:

- `.pi/project/spec/README.md` documents the actual C#/.NET/WinUI/Dapper/gRPC stack and forbids importing Electron/React/TypeScript/Vite/Tailwind/Drizzle/better-sqlite3/pnpm/npm patterns as active guidance.
- `.pi/project/spec/shared/code-quality.md` already captures search-first, nullability reality, logging, source generators, and accepted fallback/silent-catch patterns.
- `.pi/project/spec/backend/database.md` already documents Dapper, `DatabaseService.CreateConnection()`, Dapper type handlers, WAL, `PRAGMA USER_VERSION`, and schema-change checklist.
- `.pi/project/spec/backend/error-handling.md` already has a Starward-specific throw/return/log decision model and required write-helper contract.
- `.pi/project/spec/frontend/components.md` already rejects HTML/DOM patterns and documents `PageBase`, code-behind, dependency properties, and lifecycle cleanup.
- `.pi/project/spec/frontend/state-management.md` and `.pi/project/spec/frontend/type-safety.md` are likely the best homes for navigation lifetime, observable state, and XAML binding/nullability refinements.

## Caveats / Not Found

- GitHub REST tree API returned an anonymous rate-limit error, so the file list was assembled from GitHub raw/HTML access and known template file names. One raw fetch for `guides/bug-root-cause-thinking-guide.md` failed once with an SSL error; equivalent Starward guidance already exists under `.pi/project/spec/guides/bug-root-cause-thinking-guide.md`.
- This review intentionally did not edit `.pi/project/spec/` files or source code. It only identifies what should be adapted by a future spec-update task.
- Do not apply any source template rule verbatim unless it is revalidated against Starward source files. The source template is Electron/React/Node-first; Starward is C#/.NET/WinUI/SQLite/gRPC over Windows named pipes.
