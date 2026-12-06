# Design: 明日方舟云游戏支持 contract 研究

## Scope

This task records the cloud-game support boundary for `arknights_cn`.

Supported for this task:

- Current Starward code review of cloud-game gates and HoYo cloud implementation.
- External search for a Hypergryph/Arknights official cloud-game entry or protocol.
- No-Go contract and privacy boundary for future work.

Not supported for this task:

- Adding a cloud-game button for Arknights.
- Embedding third-party cloud gaming websites.
- Capturing Arknights account tokens, launcher private tokens, cookies, or WebView headers.
- Reusing HoYo cloud-game WebView or gacha URL extraction for Arknights.

## Evidence

Repository evidence:

- `GameFeatureConfig.arknights_cn` does not set `SupportCloudGame`.
- `GameLauncherPage.InitializeGameFeature()` shows `CloudGameButton` only when `SupportCloudGame` is true.
- `GameLauncherPage.CheckCloudGame()` returns early when `CurrentGameId` is null, so GameBiz-only Arknights cannot enter `CloudGameService.GetCloudGameProcess(GameId)`.
- `CloudGameService.GetCloudGameProcess(GameId)` recognizes only `hk4e_cn`, `hk4e_global`, and `nap_cn`.
- `CloudGameButton` uses HoYo-specific uninstall registry keys and URLs:
  - `GenshinImpactCloudGame`
  - `Genshin Impact Cloud`
  - `ZenlessZoneZeroCloud`
  - `https://ys.mihoyo.com/cloud/#/download`
  - `https://cloudgenshin.hoyoverse.com/`
  - `https://zzz.mihoyo.com/cloud-feat/`
- `CloudGameGachaWindow` loads HoYo cloud pages for Genshin/Star Rail and extracts HoYo webstatic gacha URLs.
- `GachaLogPage.OnNavigatedTo()` collapses the cloud-game gacha menu item for `arknights_cn`.

External evidence as of 2026-05-26:

- Official/current searches did not find a Hypergryph-owned Arknights CN cloud-game endpoint, download page, Windows client identity, process name, registry key, or WebView gacha URL contract.
- Search results around cloud gaming mostly pointed to unrelated third-party services or Arknights: Endfield discussion. Those are not a Starward integration contract for `arknights_cn`.

## Decision

Status for Arknights cloud game is No-Go.

Keep:

- `GameFeatureConfig.arknights_cn.SupportCloudGame = false`.
- `GachaLogPage` cloud-game menu hidden for Arknights.
- `CloudGameButton` and `CloudGameService` HoYo-only until a dedicated Hypergryph contract is proven.

Do not:

- Map Arknights to HoYo `GameId` or HoYo cloud URLs.
- Reuse HoYo cloud uninstall registry keys, process names, or install URLs.
- Embed non-official cloud gaming pages.
- Capture account tokens, cookies, WebView headers, launcher secrets, or device identifiers for cloud login.

Future support requires:

- official Hypergryph Arknights cloud-game landing/download endpoint;
- Windows client install identity, process name, and registry/install-path contract if launching a native client;
- browser/WebView login boundary that does not persist credentials;
- capability gate separate from `GameSettingPage`, `GachaLogPage`, or launcher feed support;
- privacy review before any WebView or token-bearing flow.

## Validation

- Confirm `arknights_cn` does not set `SupportCloudGame`.
- Confirm current cloud-game process/launch/install code is HoYo-only.
- Confirm `GachaLogPage` hides cloud-game gacha for `arknights_cn`.
- Record tracked backend spec No-Go contract.
