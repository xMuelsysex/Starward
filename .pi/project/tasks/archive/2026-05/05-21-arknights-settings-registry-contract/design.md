# Design: 明日方舟 Windows 设置与注册表 contract 研究

## Scope

This task records the Arknights Windows settings boundary for Starward. It does not enable new in-game setting writes.

Supported for this task:

- Read-only local registry evidence for the current Windows sample.
- Clear write/no-write conclusion for `arknights_cn`.
- Backend spec guardrail so future work does not reuse HoYo Unity registry writers through `GameBiz.GetGameRegistryKey()`.

Not supported for this task:

- Writing Arknights resolution, fullscreen, voice, graphics, account, SDK, or launcher registry values.
- Guessing config files or registry locations for other Hypergryph channels.
- Changing Starward UI behavior beyond the existing base settings gate.

## Evidence

Local read-only registry sample on 2026-05-26:

| Area | Path | Observed shape |
| --- | --- | --- |
| Game Unity settings | `HKCU\Software\Hypergryph\Arknights` | Unity `Screenmanager ...` DWORD values, Unity session values, graphics quality DWORD, binary keyboard/hot-update/common/account-like values |
| Launcher settings | `HKCU\Software\Hypergryph\Launcher\<sample-id>` | `language`, `install_language`, `wid`, `REG_GUID`, protocol/exit flags |
| Launcher install path | `HKCU\Software\Hypergryph\Launcher\<sample-id>` | `install_path` string |
| SDK data | `HKCU\Software\Hypergryph\sdk_data\<sample-id>` | GUID and encrypted GUID-like binary/string values |

The local key proves Arknights does not use Starward's HoYo registry paths for game settings. It also proves the same key contains account/cache-like values, so broad writes are unsafe.

## Current Code Facts

- `GameFeatureConfig.arknights_cn` includes `GameSettingPage`.
- `GameSettingPage.InitializeGameSettingAsync()` enables base Starward settings for installed games.
- Resolution settings are enabled only when `CurrentGameBiz.Game` is `bh3`, `hk4e`, `hkrpg`, or `nap`.
- Voice language settings are enabled only for `hk4e` and `hkrpg`.
- Graphics/HDR settings are enabled only for `hkrpg` or `hk4e`.
- `GameSettingService` writes HoYo Unity registry values through `GameBiz.GetGameRegistryKey()`.
- `GameBiz.GetGameRegistryKey()` falls back to `HKEY_CURRENT_USER` for unhandled games, so it must not be used as an Arknights write path.

## Decision

Status for `arknights_cn` game settings is read-only research complete, write support No-Go.

Allowed now:

- Starward-owned base settings on `GameSettingPage`:
  - launch arguments through `AppConfig.SetStartArgument(CurrentGameBiz, ...)`;
  - popup window mode through `AppConfig.SetUsePopupWindow(CurrentGameBiz, ...)`.

Not allowed now:

- Resolution/fullscreen writes to `HKCU\Software\Hypergryph\Arknights`.
- Voice/graphics/HDR writes.
- Launcher language or install language writes.
- SDK/account/cache value writes.
- Any write reached through the `GameBiz.GetGameRegistryKey()` fallback path.

Future write support requires a dedicated Hypergryph settings provider with:

- explicit key path and value allowlist;
- pre-write backup of touched values;
- rollback on failure;
- capability gate, separate from `GameSettingPage` visibility;
- tests proving Arknights cannot enter HoYo writer branches.

## Compatibility

Existing HoYo games keep their current registry behavior.

Arknights keeps the settings page visible for Starward-owned launch settings only. The UI must not infer that `GameSettingPage` visibility means in-game setting writes are supported.

## Validation

- Confirm `GameFeatureConfig.arknights_cn` still includes `GameSettingPage`.
- Confirm `GameSettingPage` keeps Arknights out of resolution, voice, graphics, and HDR writer branches.
- Confirm no production code writes `HKCU\Software\Hypergryph\Arknights`.
- Confirm backend spec records the Arknights settings/registry boundary.
