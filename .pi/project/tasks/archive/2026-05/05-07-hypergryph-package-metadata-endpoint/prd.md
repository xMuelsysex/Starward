# Resolve Hypergryph Arknights package metadata endpoint

## Goal

Find and document the durable official source for Arknights PC latest version/package metadata so download support can be implemented without hard-coding stale package URLs from local logs.

## Requirements

* Identify the official endpoint, config mechanism, or reproducible request sequence used by Hypergryph Launcher to obtain latest Arknights PC package metadata.
* Capture required identifiers and request parameters, including app code, channel, sub-channel, region, platform, language, and any signing/auth fields if present.
* Document the response schema for latest version, package manifest URL, package packs, checksums, total size, and disable/maintenance states.
* Confirm whether the source can be called directly from Starward without device-specific secrets.
* Record limitations if the endpoint depends on encrypted local config or native SDK behavior.

## Acceptance Criteria

* [x] Research artifact records the durable metadata source or explains why it cannot be safely used.
* [x] Artifact includes an example request/response shape with sensitive values redacted if needed.
* [x] Artifact maps the schema to the fields needed by Starward's install task planner.
* [x] Download implementation PRD is updated with the confirmed source or marked blocked.

## Definition of Done

* Findings are persisted under the parent task's `research/` directory.
* No source code changes are required for this subtask.
* Any API calls avoid sending sensitive user data beyond normal launcher metadata.

## Technical Approach

Use local official launcher logs and binaries as hints, then verify the smallest direct request that returns latest package metadata. Prefer public/official endpoints over reverse-engineering encrypted blobs. If no durable endpoint is available, record that clearly and keep implementation blocked rather than introducing brittle hard-coded CDN URLs.

## Out of Scope

* Implementing the downloader.
* Reverse-engineering proprietary encryption or bypassing launcher protections.
* Sending account credentials or device secrets.

## Technical Notes

* Research found:
  * App code: `GzD1CpaWgmSq1wew`.
  * Game UUID: `b77c220c33d1428bb253d87d88440297`.
  * Channel/sub-channel: `"1"` / `"1"`.
  * Verified package endpoint: `https://launcher.hypergryph.com/api/game/get_latest`.
  * Current observed version on 2026-05-12: `73.0.0`.
  * Current file manifest URL and pack URLs under `https://ak.hycdn.cn/...`.
* Research also found the public wallpaper/content API.
* Parent research artifacts:
  * `../05-07-hypergryph-arknights-download/research/hypergryph-launcher-assets-api.md`.
  * `../05-07-hypergryph-arknights-download/research/hypergryph-package-endpoint-reverification.md`.
