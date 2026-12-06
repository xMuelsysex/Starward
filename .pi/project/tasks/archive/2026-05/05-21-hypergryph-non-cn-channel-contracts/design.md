# Design: Hypergryph 非国服渠道与 Endfield provider contract 研究

## Scope

This task records provider/package/content capability status for:

- `arknights_global`
- `arknights_bilibili`
- `endfield_cn`
- `endfield_global`
- `endfield_bilibili`

Supported for this task:

- Repository review of `HypergryphGameRegistry`, `HypergryphGameId`, and provider gates.
- Current public/official search for channel/provider evidence.
- Capability matrix and No-Go decision for unverified channels.

Not supported for this task:

- Adding app codes by guesswork.
- Copying `arknights_cn` appcode/channel/sub_channel to other GameBiz values.
- Enabling package/content/account-bound capabilities for non-CN channels or Endfield.

## Evidence

Repository evidence:

- `HypergryphGameRegistry` has descriptors for every target GameBiz.
- Only `arknights_cn` has `LauncherIdentity`, `LocalIdentity`, and verified capabilities.
- `arknights_global`, `arknights_bilibili`, `endfield_cn`, `endfield_global`, and `endfield_bilibili` currently have empty `HypergryphGameCapability`.
- `HypergryphGameId.FromGameBiz(...)` returns null when a descriptor has no `LauncherIdentity`.
- `HypergryphGameRegistry.HasCapability(...)` returns false when `LauncherIdentity` is null.

Current public/official search evidence as of 2026-05-26:

- Arknights Global has an official global site, but public evidence points to a different publishing boundary than CN Arknights. No Hypergryph launcher appcode/channel/sub_channel/package endpoint was proven.
- Arknights Bilibili has channel existence in community/public discussion, but no verified PC launcher provider identity, package endpoint, or account boundary was proven.
- Endfield has official Gryphline public presence and PC availability, but no Starward-compatible Hypergryph launcher appcode/channel/sub_channel/get_latest contract was proven from current repository evidence.

## Capability Matrix

| GameBiz | Provider evidence | Package metadata/install | Launcher feed/content | Account-bound features | Decision |
| --- | --- | --- | --- | --- | --- |
| `arknights_global` | Official global site exists; no Hypergryph launcher identity proven | Disabled | Disabled | Disabled | No-Go |
| `arknights_bilibili` | Channel exists; no PC provider identity proven | Disabled | Disabled | Disabled | No-Go |
| `endfield_cn` | Known future/related Hypergryph game; no Starward provider identity proven | Disabled | Disabled | Disabled | No-Go |
| `endfield_global` | Official Gryphline public site/PC presence exists; no Starward package endpoint proven | Disabled | Disabled | Disabled | No-Go |
| `endfield_bilibili` | Known placeholder only; no provider identity proven | Disabled | Disabled | Disabled | No-Go |

## Decision

Keep all target GameBiz entries known but capability-disabled.

Do not:

- copy `GameBiz.arknights_cn` appcode `GzD1CpaWgmSq1wew`, channel `1`, sub-channel `1`, launcher appcode `abYeZZ16BPluCFyT`, or launcher sub-channel `1` to any other GameBiz;
- infer capabilities from the shared Hypergryph/Gryphline brand;
- infer Bilibili or global support from CN support;
- enable package install, package view, launcher feed, repair, predownload, account switching, cloud, daily note, battle record, or SelfQuery.

Future implementation requires one task per GameBiz/channel with:

- official provider identity fields;
- endpoint URL and request parameters;
- response payload samples with version, packages, sizes, and checksums;
- account/login/privacy boundary;
- capability tests proving unverified siblings stay disabled.

## Validation

- Confirm all target descriptors have no launcher identity and empty capability.
- Confirm `HypergryphGameId.FromGameBiz(...)` returns null for target entries.
- Confirm package/feed capability gates return false.
- Record tracked backend spec matrix.
