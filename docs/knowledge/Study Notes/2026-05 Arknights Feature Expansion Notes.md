# 2026-05 Arknights Feature Expansion Notes

## Scope

Covers visible May 2026 commits plus `.pi/project/tasks/archive/2026-05/`.

## Feature waves

### Selector/assets/MVP parity

Tasks:

- `04-30-arknights-selector-entry-visible`
- `05-02-add-arknights-images-icons`
- `05-03-adapt-arknights-game-frameworks`
- `05-04-arknights-module-parity`

Lessons:

- Making a new game visible requires icon/assets, selector logic, navigation/state, and capability expectations.
- Module parity should be tested against actual supported behavior, not visual similarity to HoYo games.

### Package/download/provider research

Tasks:

- `05-07-arknights-hypergryph-download`
- `05-07-hypergryph-arknights-download`
- `05-07-hypergryph-package-metadata-endpoint`
- `05-13-hypergryph-platformization-prd`

Lessons:

- Official package endpoint proof is mandatory before enabling install/update.
- Provider platformization emerged because one-off Arknights logic would not scale to Endfield/Bilibili/global.

### Gacha expansion

Commits/tasks:

- `cb7cb55 feat: add Arknights gacha support`
- `01bd8fc feat: add Arknights gacha operator avatars`
- `4f819b3 feat: refactor Arknights gacha account center records`
- `6534b54 feat: support Xiaoheihe Arknights gacha import`
- `63f6ec2 feat: update Arknights gacha pity rules`
- `21c41ef fix: correct Arknights gacha pity scope`
- Tasks: `05-14`, `05-16`, `05-17`, `05-18`, `05-19`, `05-20 PRTS`.

Lessons:

- Gacha support is not just an API call; it includes credentials, records, imports, avatars, pity rules, schema meaning, and export compatibility.
- Third-party import formats need normalization without losing source semantics.
- Rule research must be documented because pity scope/classification mistakes are subtle.

### Capability contract research

Tasks around 2026-05-21/26 documented:

- Account Center UID discovery.
- Login/account-switching boundaries.
- Announcement red dot.
- Battle record.
- Cloud game.
- Daily note.
- Hardlink.
- In-game announcement window.
- Predownload/repair.
- Screenshot management.
- SelfQuery.
- Settings registry.
- Visual assets.
- Non-CN channel/Endfield provider contracts.

Lessons:

- Many HoYo features have Hypergryph analogs, but analog does not mean supported.
- Contract research can be valuable even when it says “do not enable yet.”
- Specs should encode negative capability boundaries to prevent accidental future activation.

### Platform framework and local UX

Commits/tasks:

- `60f973d feat: add Hypergryph launcher feed`
- `d12b481 feat: add Hypergryph game registry`
- `95cc2d9 feat: support Hypergryph gacha records by game`
- `05-22-hypergryph-game-platform-framework`
- `05-26-arknights-announcement-entry-button`
- `05-26-fix-screenshot-capture-88990003`
- `05-28-*` parity/research tasks.

Lessons:

- `HypergryphGameRegistry` became the central gate for provider capabilities.
- Announcement, launcher feed, visual assets, and package management are separate capabilities.
- Screenshot capture can fail on unsupported D2D surfaces; fallback behavior must be explicit and tested.

## Study takeaway

May 2026 transformed Arknights from “new game entry” into a provider platform. The key learning is to preserve distinctions:

- game identity vs provider identity;
- presentation vs package operations;
- verified capability vs future candidate;
- durable records vs transient credentials;
- UI parity vs backend contract parity.
