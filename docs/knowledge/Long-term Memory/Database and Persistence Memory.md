# Database and Persistence Memory

## Source-of-truth files

- `src/Starward/Features/Database/DatabaseService.cs`
- `src/Starward/AppConfig.*.cs`
- `src/Starward.Core/Gacha/**Record*.cs`
- `.pi/project/spec/backend/database.md`
- `.pi/project/spec/guides/db-schema-change-guide.md`
- `.pi/project/spec/guides/semantic-change-checklist.md`

## Durable rules

- SQLite/Dapper persistence changes require ordered migration and `PRAGMA USER_VERSION` discipline.
- Changing meaning of persisted fields requires semantic review of readers, writers, import/export, UI, and logs.
- Durable data should be records, settings, file paths, user preferences, and stable identifiers.
- Credentials, cookies, OAuth tokens, Skland `cred/token`, signatures, raw scan URLs, and device secrets must not be persisted.

## AppConfig rules

- `AppConfig` is central for settings/config paths and service registration patterns.
- Respect installed/portable/removable storage behavior.
- Do not introduce alternate config paths without checking environment startup ordering.

## Database lessons from Hypergryph work

- Gacha records need provider/game identity preserved (`GameBiz`) once multiple providers/games share infrastructure.
- Endfield/Arknights record sharing requires explicit model fields, not implicit family assumptions.
- Import/export compatibility matters when schema evolves.
- Background/cache IDs and install paths are durable enough to persist; signed package URLs are not.

## Migration checklist

Before changing persistence:

1. Search all reads/writes.
2. Identify existing user data compatibility.
3. Add migration in current sequence.
4. Update models and Dapper mappings together.
5. Update import/export if exposed.
6. Add contract or targeted tests.
7. Run build/contract checks.

## Future work rule

If a new API produces both durable domain data and transient auth material, split them immediately at the service boundary. Only durable domain data can cross into persistence.
