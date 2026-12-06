# Implementation Notes

## Proposed Work Order

1. Complete research artifacts for official Hypergryph asset/API and Starward download architecture.
2. Implement `05-07-arknights-official-wallpaper` first because it is low-risk and independent.
3. Implement `05-07-arknights-hypergryph-download` second because it spans UI, services, RPC, package metadata, and download state.

## Context Split

* Parent task carries overall product intent and cross-layer coordination.
* Wallpaper subtask should only touch static assets unless research reveals a required resource reference change.
* Download subtask should own provider design and code changes.

## Open Product Decision

Repair and predownload are intentionally excluded from the default MVP until confirmed. Install/update with pause/resume/stop is the recommended first slice.
