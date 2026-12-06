# 鹰角修复与预下载能力研究

## Goal

围绕 HoYoPlay 已有的修复、预下载、硬链接体验，研究鹰角官方 package metadata、manifest、patch/pre_patch、future/staged package 信号和文件级 hash contract，判断是否能安全规划 Hypergryph repair/predownload/hardlink 对齐任务。

## HoYo Baseline

- HoYoPlay 游戏在 Starward 中可通过 HoYoPlay/Sophon provider 支持修复、预下载和部分游戏硬链接。
- 修复依赖文件级 manifest/hash 和 provider-specific task planning。
- 预下载依赖 provider 明确的未来/预下载包信号。
- 硬链接依赖可验证的目标文件路径、大小、MD5、同盘 NTFS 条件和可回滚 task files。

## Hypergryph Current Status

- `external-package-providers.md` 已记录：
  - `pkg.file_path` 和 `game_files_md5` 只是 repair 线索，当前 manifest payload/schema 未证明。
  - `patch` 当前未证明可用于 repair/predownload；`pre_patch` 未证明。
  - 当前 full `pkg.packs[]` 是 live full package/update metadata，不能重命名为 repair 或 predownload。
  - Hypergryph hardlink No-Go，因为缺少 installed-tree file-level contract。
- `HypergryphGameRegistry` 中 `Repair=false`、`Predownload=false`，且 feature config 未为 Arknights 开 hardlink。

## Research Requirements

- 研究 `get_latest` 在不同 installed version、current live version、older version、未来/异常 version 下的 response matrix。
- 验证 `pkg.file_path` 是否能公开获取 manifest；如可获取，记录 exact URL、headers、schema、编码/压缩、hash 算法与 `game_files_md5` 对应关系。
- 验证 `patch` / `pre_patch` / `launcher_action` / `action` / `state` 是否存在 future/staged/preload semantics。
- 验证文件级 repair 是否有官方单文件下载或 patch 包映射；不能只用 full package reinstall 代替 repair。
- 验证 hardlink 是否有稳定 installed relative path + size + hash + mutable-file exclusion 来源。
- 记录 CN 与 Bilibili channel 是否各自成立；不得让一个 channel 继承另一个 channel 的 contract。
- 记录安全边界：是否需要 token、Cookie、device id、device secret、launcher private signature；需要则默认 No-Go，除非另开 auth/security design。

## Acceptance Criteria

- [ ] 研究报告记录 exact request URLs/parameters、sample response fields、status code、headers 中与能力判断相关的信息。
- [ ] 对 repair 给出 Go / No-Go / 继续研究结论，并说明是否存在可验证 file manifest、file hash、download mapping。
- [ ] 对 predownload 给出 Go / No-Go / 继续研究结论，并说明是否存在 future/staged package signal。
- [ ] 对 hardlink 给出 Go / No-Go / 继续研究结论，并说明是否存在 file-level reuse contract 和 mutable-file exclusions。
- [ ] 结论按 GameBiz/channel 区分，至少覆盖 `arknights_cn` 与 `arknights_bilibili`。
- [ ] 若结论为 Go，创建后续 implementation Trellis task，并把 provider contract 写入 `.pi/project/spec`。
- [ ] 若结论为 No-Go，更新相关 spec gate，明确禁止 UI/执行路径启用。
- [ ] 研究过程不发送账号 token、Cookie、真实 device id、device secret 或私有签名。

## No-Go / Out of Scope

- 本任务不实现 repair/predownload/hardlink。
- 不把 full reinstall 当成 repair。
- 不把 current live package 当成 predownload。
- 不用 HoYoPlay/Sophon manifest/task logic 直接套用到 Hypergryph。
- 不依赖本地官方 launcher 私有缓存或日志里的敏感值。

## Notes

- 相关规格：`.pi/project/spec/backend/external-package-providers.md` 中 Repair Gate、Predownload Gate、Hardlink Support。

## Completion Summary

- Created `research.md` with exact public request shapes, sampled CN/Bilibili response matrix, `file_path` probe results, patch observations, and channel-separated conclusions.
- Repair conclusion: No-Go because `file_path` still returns `404` and no file-level manifest/hash/download mapping is proven.
- Predownload conclusion: No-Go because no future/staged version or package signal is present; old-version `patch` targets current live update only.
- Hardlink conclusion: No-Go because no installed-tree file-level path/size/hash/mutable-file exclusion contract is proven.
- Updated `.pi/project/spec/backend/external-package-providers.md` with the 2026-05-28 research update.
- No implementation task was created because all gates remain No-Go.
