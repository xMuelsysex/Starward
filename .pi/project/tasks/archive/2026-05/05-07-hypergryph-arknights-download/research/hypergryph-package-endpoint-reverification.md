# Research: Hypergryph Arknights package endpoint re-verification

- Query: Re-verify the official Hypergryph Arknights PC latest-package/download endpoint from the local launcher evidence and a direct current request.
- Scope: external + local launcher
- Date: 2026-05-12

## Summary

The durable official latest-package endpoint for Arknights PC is currently callable without account credentials or device-specific secrets:

```text
GET https://launcher.hypergryph.com/api/game/get_latest?version=&appcode=GzD1CpaWgmSq1wew&channel=1&sub_channel=1&device_id=&hg_appcode=abYeZZ16BPluCFyT&hg_sub_channel=1&is_sdd=true
```

This endpoint matches the official launcher request/response evidence in local `games.log` and returns direct JSON package metadata suitable for Starward's package planning layer.

## Local Launcher Evidence

- Official launcher path inspected: `D:/Hypergryph Launcher`.
- Embedded web metadata: `D:/Hypergryph Launcher/1.3.1/res/web/version.json` reports web version `0.2.11`, `env` `prod`, and `region` `cn`.
- Local log evidence: `C:/Users/Muelsyse/AppData/LocalLow/Hypergryph/33a0a6296a20400d503c59ac0fd6341e/logs/games.log`.
- The log maps Arknights to:
  - game name: `arknights`
  - app code: `GzD1CpaWgmSq1wew`
  - channel: `1`
  - sub-channel: `1`
  - region: `cn`
  - game dir name: `Arknights`
  - game UUID: `b77c220c33d1428bb253d87d88440297`
- The log shows the native launcher querying protocol/launcher/game version data using launcher app code `abYeZZ16BPluCFyT`, launcher channel `1`, game app code `GzD1CpaWgmSq1wew`, game channel/sub-channel `1`/`1`, language `zh-cn`, and target app `Arknights`.
- The log's `m_lastestGameInfo` JSON contains the same response shape and current package values returned by the direct endpoint.

## Direct Request Verification

PowerShell request used:

```powershell
$url = "https://launcher.hypergryph.com/api/game/get_latest?version=&appcode=GzD1CpaWgmSq1wew&channel=1&sub_channel=1&device_id=&hg_appcode=abYeZZ16BPluCFyT&hg_sub_channel=1&is_sdd=true"
$r = Invoke-RestMethod -Uri $url -Method Get
```

Observed response on 2026-05-12:

- `version`: `73.0.0`
- `action`: `1`
- `launcher_action`: `0`
- `state`: `0`
- `patch`: `null`
- `pkg.total_size`: `42924890575`
- `pkg.packs`: 19 split package entries
- first pack:
  - host/path pattern: `https://ak.hycdn.cn/GzD1CpaWgmSq1wew/73.0/update/1/1/Windows/.../packs/production_073-73.0.0-...-HG.zip.001`
  - `package_size`: `1073741824`
  - `md5`: `a365add7232122f341da5b8af1a2f93d`
- `pkg.file_path`: `https://ak.hycdn.cn/GzD1CpaWgmSq1wew/73.0/update/1/1/Windows/73.0.0_nY2KT0DHiqw8AtEt/files`
- `pkg.game_files_md5`: `cfe27e067ccd6406973872e17868a138`

## Request Parameters

| Parameter | Value | Notes |
| --- | --- | --- |
| `version` | empty for latest | Installed version may be supplied for update checks later. |
| `appcode` | `GzD1CpaWgmSq1wew` | Arknights app code from official launcher log. |
| `channel` | `1` | Official launcher channel. |
| `sub_channel` | `1` | Official launcher sub-channel. |
| `device_id` | empty | Direct latest request succeeds without a device id. |
| `hg_appcode` | `abYeZZ16BPluCFyT` | Hypergryph launcher app code from official launcher log. |
| `hg_sub_channel` | `1` | Hypergryph launcher sub-channel. |
| `is_sdd` | `true` | The local launcher log labels this as SSD install-path capability. The endpoint accepts it without local disk disclosure. |

No account token, role token, login cookie, or machine-specific UUID is required for the verified direct request. The local launcher log contains a device id near native request lines, but Starward should not copy or send that value because the direct endpoint works with `device_id=` empty.

## Response Schema Needed By Starward

Current `Starward.Core.Hypergryph` models need these fields:

- `version` -> latest game version.
- `action`, `launcher_action`, `state` -> future maintenance/update-state decisions.
- `patch` -> currently `null`; do not assume patch support in the first install MVP.
- `pkg.packs[].url` -> split package download URL.
- `pkg.packs[].md5` -> split package checksum.
- `pkg.packs[].package_size` -> compressed package size, returned as a string.
- `pkg.total_size` -> installed/decompressed footprint, returned as a string.
- `pkg.file_path` -> remote game file manifest URL.
- `pkg.game_files_md5` -> remote manifest checksum.

The existing converter can map `pkg.packs[]` into `GamePackageFile` entries and carry `pkg.file_path` as `ResListUrl`. Keep `pkg.total_size` on the first package's `DecompressedSize` only if the existing install-size UI expects a single aggregate decompressed size.

## Implementation Implications

- The endpoint dependency for `05-07-hypergryph-package-metadata-endpoint` is resolved for the current CN PC Arknights launcher path.
- Code should keep this Hypergryph client separate from HoYoPlay client logic; Arknights must not be forced into HoYoPlay launcher ids.
- Install MVP can use full split-package metadata. Repair/predownload remain out of scope until patch/file verification semantics are deliberately designed.
- Error handling should treat HTTP failures, empty `pkg.packs`, missing `version`, or parse failures as metadata failures and surface the same install-task failure model used elsewhere.
- `grill-me` was not needed for this step because the requested download path/endpoint was discoverable from local launcher files, logs, existing code, and a direct official endpoint request.

## Caveats

- The observed version and package URLs are time-sensitive; Starward must call the endpoint at runtime instead of hard-coding current CDN URLs.
- The endpoint is verified for CN Arknights PC via Hypergryph Launcher 1.3.1 / embedded web 0.2.11. Non-CN distributions are out of scope.
- `patch` is currently `null`; update-from-installed-version behavior should be validated separately before enabling patch-specific flows.

