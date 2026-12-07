# Backend Development Guidelines Index

> **Actual stack**: C#/.NET services, Dapper + Microsoft.Data.Sqlite, Serilog, ASP.NET Core gRPC sidecar over Windows named pipes.

Backend in Starward means non-XAML application services, persistence, configuration, logging, RPC sidecar code, and Windows integration. It is not an Electron main process, Node service layer, or JavaScript API host.

## Active Documentation Files

| File | Description | When to Read |
| --- | --- | --- |
| [directory-structure.md](./directory-structure.md) | Multi-project and feature/service layout | Starting or moving backend/service code |
| [database.md](./database.md) | SQLite, Dapper, migrations, type handlers | Database operations |
| [error-handling.md](./error-handling.md) | Real exception, fallback, and logging patterns | Handling failures |
| [logging.md](./logging.md) | Serilog and `ILogger<T>` conventions | Adding diagnostics |
| [environment.md](./environment.md) | Portable/removable/local config, registry, WebView2 | Startup/config changes |
| [type-safety.md](./type-safety.md) | C# nullability and source-generator realities | Type-related decisions |
| [external-package-providers.md](./external-package-providers.md) | Official non-HoYoPlay package/update provider contracts | Adding install/update/repair/predownload/package-view support for external game providers |
| [hypergryph-launcher-content.md](./hypergryph-launcher-content.md) | Hypergryph public launcher banner/announcement feed contract and independent announcement-window gate | Adding or changing Arknights launcher feed/banner/news content or re-evaluating an Arknights announcement-window entry |
| [arknights-gacha-account-center.md](./arknights-gacha-account-center.md) | Hypergryph Account Center gacha credential, pagination, storage, and display contracts | Changing Arknights gacha sync/capture/import/export/statistics |
| [skland-arknights-profile.md](./skland-arknights-profile.md) | Skland scan/OAuth credential, signed request, Arknights profile, Endfield card detail, and token-safety contracts | Changing Skland page, scan login, signed Skland APIs, Arknights profile/training display, or Endfield Skland profile display |
| [hoyoshade-integration.md](./hoyoshade-integration.md) | Native dual-framework installation/update, components/presets, launch/plugins, diagnostics/networking and recovery | Changing HoYoShade storage, downloads, READY/process lifecycle, tools or backup boundaries |
| [mod-integration.md](./mod-integration.md) | Five-game Mod workspace, market sources, directory-scoped imports and launch handoff | Changing Mod listings, downloads, imports, local management or launch integration |
| [quality.md](./quality.md) | Build and review checks | Before finishing work |

## Quick Navigation

| Task | Read |
| --- | --- |
| Add a database table or migration | [database.md](./database.md) |
| Use app services | [directory-structure.md](./directory-structure.md), [logging.md](./logging.md) |
| Change config paths/startup behavior | [environment.md](./environment.md) |
| Touch RPC sidecar behavior | [directory-structure.md](./directory-structure.md), [logging.md](./logging.md) |
| Decide whether to throw, log, or fallback | [error-handling.md](./error-handling.md) |
| Add a non-HoYoPlay package provider | [external-package-providers.md](./external-package-providers.md), [type-safety.md](./type-safety.md), [logging.md](./logging.md) |
| Change Arknights launcher banner/news feed | [hypergryph-launcher-content.md](./hypergryph-launcher-content.md), [type-safety.md](./type-safety.md), [logging.md](./logging.md) |
| Change Arknights gacha sync or credential capture | [arknights-gacha-account-center.md](./arknights-gacha-account-center.md), [database.md](./database.md), [logging.md](./logging.md) |
| Change Skland Arknights or Endfield profile or signed API flow | [skland-arknights-profile.md](./skland-arknights-profile.md), [logging.md](./logging.md), [type-safety.md](./type-safety.md) |
| Change native HoYoShade resources or launch integration | [hoyoshade-integration.md](./hoyoshade-integration.md), [environment.md](./environment.md), [error-handling.md](./error-handling.md) |

## Core Rules Summary

| Rule | Reference |
| --- | --- |
| Use existing `AppConfig` service registration and retrieval patterns | [directory-structure.md](./directory-structure.md) |
| Use Dapper through `DatabaseService.CreateConnection()` for app DB access | [database.md](./database.md) |
| Keep migrations in the existing `PRAGMA USER_VERSION` sequence | [database.md](./database.md) |
| Use Serilog at process setup and `ILogger<T>` in services/classes | [logging.md](./logging.md) |
| Preserve intentional fallback/default behavior where existing code uses it | [error-handling.md](./error-handling.md) |
| Do not replace named-pipe gRPC sidecar with HTTP or obsolete desktop-template IPC patterns | [directory-structure.md](./directory-structure.md) |
| External package execution must refetch official metadata and verify package checksums | [external-package-providers.md](./external-package-providers.md) |
| Arknights gacha tokens/cookies are transient; persist UID and records only | [arknights-gacha-account-center.md](./arknights-gacha-account-center.md) |

## Real Reference Files

| Concern | Example Files |
| --- | --- |
| Service registration/logging | `src/Starward/AppConfig.ServiceProvider.cs` |
| Environment/config paths | `src/Starward/AppConfig.Configuration.cs` |
| Database setup/migration | `src/Starward/Features/Database/DatabaseService.cs` |
| RPC sidecar | `src/Starward.RPC/Program.cs` |
| App activation/lifecycle | `src/Starward/App.xaml.cs` |
