# 鹰角修复、预下载与硬链接研究报告

## Date

2026-05-28

## Scope

覆盖当前已验证包体渠道：

- `arknights_cn` (`appcode=GzD1CpaWgmSq1wew`, `channel=1`, `sub_channel=1`, `hg_appcode=abYeZZ16BPluCFyT`, `hg_sub_channel=1`)
- `arknights_bilibili` (`appcode=GzD1CpaWgmSq1wew`, `channel=2`, `sub_channel=2`, `hg_appcode=abYeZZ16BPluCFyT`, `hg_sub_channel=1`)

本研究没有发送账号 token、Cookie、真实 device id、device secret 或私有签名；`device_id` 仍为空字符串，沿用当前公开 package metadata contract。

## Requests

公共 package metadata endpoint:

```text
GET https://launcher.hypergryph.com/api/game/get_latest
    ?version={version}
    &appcode=GzD1CpaWgmSq1wew
    &channel={1|2}
    &sub_channel={1|2}
    &device_id=
    &hg_appcode=abYeZZ16BPluCFyT
    &hg_sub_channel=1
    &is_sdd=true
```

采样版本：

- `version=`（空，模拟无本地版本）
- `version=73.0.0`（当前 live version）
- `version=72.0.0`（旧版本，触发 live update patch metadata）
- `version=999.0.0`（高于 live 的异常/未来版本探针）

## Response Matrix

| GameBiz | Request version | Response version | action | state | launcher_action | pkg.packs | patch | pre_patch | file_path | game_files_md5 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `arknights_cn` | empty | `73.0.0` | 1 | 0 | 0 | 19 | null | null | present | `cfe27e067ccd6406973872e17868a138` |
| `arknights_cn` | `73.0.0` | `73.0.0` | 0 | 0 | 0 | 0 | null | null | present | `cfe27e067ccd6406973872e17868a138` |
| `arknights_cn` | `72.0.0` | `73.0.0` | 1 | 0 | 0 | 19 | object | null | present | `cfe27e067ccd6406973872e17868a138` |
| `arknights_cn` | `999.0.0` | `73.0.0` | 0 | 1 | 0 | 0 | null | null | present | `cfe27e067ccd6406973872e17868a138` |
| `arknights_bilibili` | empty | `73.0.0` | 1 | 0 | 0 | 19 | null | null | present | `3648b2453a17e9e69fdf74b816591baf` |
| `arknights_bilibili` | `73.0.0` | `73.0.0` | 0 | 0 | 0 | 0 | null | null | present | `3648b2453a17e9e69fdf74b816591baf` |
| `arknights_bilibili` | `72.0.0` | `73.0.0` | 1 | 0 | 0 | 19 | object | null | present | `3648b2453a17e9e69fdf74b816591baf` |
| `arknights_bilibili` | `999.0.0` | `73.0.0` | 0 | 1 | 0 | 0 | null | null | present | `3648b2453a17e9e69fdf74b816591baf` |

Observed `file_path` values:

```text
CN:       https://ak.hycdn.cn/GzD1CpaWgmSq1wew/73.0/update/1/1/Windows/73.0.0_nY2KT0DHiqw8AtEt/files
Bilibili: https://ak.hycdn.cn/GzD1CpaWgmSq1wew/73.0/update/2/2/Windows/73.0.0_nY2KT0DHiqw8AtEt/files
```

Direct public `HEAD` and `GET` probes for both `file_path` URLs returned `404 Not Found`.

## Patch Findings

For `version=72.0.0`, both channels return a `patch` object. This is live update metadata from old installed version to current live `73.0.0`, not predownload metadata.

Observed patch keys:

```text
url, md5, package_size, total_size, file_id, patches, v2_patch_info_url, v2_patch_info_size, v2_patch_info_md5, cd_key
```

- `patch.patches[]` contains split patch archive URLs, sizes, and MD5 values.
- `v2_patch_info_url` is empty, `v2_patch_info_size=0`, and `v2_patch_info_md5` is empty for sampled CN/Bilibili responses.
- There is no observed future/staged version field distinct from current live version.
- `pre_patch` remained null in all sampled states.
- `launcher_action` remained `0` in all sampled states.

## Repair Conclusion

Decision: **No-Go**.

Reasoning:

- `pkg.file_path` and `game_files_md5` continue to look like manifest clues, but the exact `file_path` URL returns `404` for both CN and Bilibili.
- No retrievable file manifest schema was proven: no relative paths, file sizes, file hashes, delete/tombstone rules, encoding/compression, version applicability, or manifest integrity target.
- `pkg.packs[]` and old-version `patch.patches[]` prove archive integrity only. They do not prove file-level repair selection.
- A full split-package re-download would be reinstall/update, not repair.

Required future proof before Go:

- A readable official manifest payload.
- Verified binding between `game_files_md5` and exact manifest bytes/hash algorithm.
- File-level path/size/hash schema and file download/patch mapping.
- Planner semantics for missing/damaged/extra/deprecated files.

## Predownload Conclusion

Decision: **No-Go**.

Reasoning:

- Empty `version` returns current live full package metadata.
- Current live `version=73.0.0` returns `action=0` and no packs.
- Old `version=72.0.0` returns a patch to current live `73.0.0`; this is update metadata, not predownload.
- Newer/abnormal `version=999.0.0` returns no future package metadata (`action=0`, `state=1`, no packs).
- `pre_patch` is null and `launcher_action` is 0 in all sampled states.
- No future/staged version marker, staged package URLs, apply/merge rule, or deterministic distinction from current live metadata was observed.

Required future proof before Go:

- Future/staged version field distinct from current live version.
- URLs/sizes/MD5 for staged package or patch bytes.
- A rule for applying staged bytes once the future version becomes live.

## Hardlink Conclusion

Decision: **No-Go**.

Reasoning:

- Current metadata does not provide a readable installed-tree manifest.
- Split package archives and old-version patch archives do not prove final installed relative paths and mutable-file exclusions.
- No stable file-level size/hash source is available for verifying hardlink candidates.
- Reusing HoYo hardlink behavior would assume a file/task contract that Hypergryph has not proven.

Required future proof before Go:

- Final installed relative paths, sizes, hashes, and channel/version applicability.
- Mutable-file exclusion list (logs, screenshots, SDK/account data, hot-update cache, launcher state, etc.).
- Rollback behavior for link/verify/extract/update failures.

## Security Boundary

- Research used only public HTTP(S) metadata requests.
- No account token, Cookie, real device id, device secret, launcher private signature, or local official launcher private value was sent.
- Current direct package endpoint still works with `device_id=` empty.

## Follow-up

No implementation task is created because all three gates remain No-Go. The existing specs should remain explicit that repair, predownload, and hardlink are disabled for all Hypergryph channels until future official contracts are proven.
