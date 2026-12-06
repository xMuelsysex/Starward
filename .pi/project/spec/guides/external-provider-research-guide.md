# External Provider Research Guide

> Use this guide before writing code for a non-HoYoPlay game provider such as Hypergryph. The goal is to prove the provider contract before enabling user-visible package-management capabilities.

Read this with [backend/external-package-providers.md](../backend/external-package-providers.md).

## Evidence Priority

Use the strongest available source first:

1. Official public pages, APIs, and launcher endpoints.
2. Local official launcher config, resources, and logs.
3. Static reading or normal traffic observation, only when explicitly approved for the task.

Do not rely on guessed CDN paths, copied URLs from third-party posts, private tokens, auth bypass, modified launcher binaries, or anti-cheat interference.

## Capability Proof Checklist

For each `GameBiz` and channel, document:

- [ ] Provider identity: app code, channel, sub-channel, launcher app code, and source evidence.
- [ ] Package metadata endpoint: request shape, required parameters, response fields, and error behavior.
- [ ] Install/update contract: version field, package list, split package ordering, size, MD5, and extraction behavior.
- [ ] Package view contract: which fields can be shown from official metadata without implying install/update support.
- [ ] Repair contract: file manifest URL or payload, file-level hashes, and changed-file selection rule.
- [ ] Predownload contract: explicit future/staged package signal and how it differs from current packages.
- [ ] Local install detection: executable path, config file, version source, and takeover confirmation behavior.
- [ ] Unsupported cases: missing checksum, missing manifest, auth requirement, token/device secret, or unverified channel.

Current verified Starward example:

- `GameBiz.arknights_cn` Hypergryph package metadata uses [backend/external-package-providers.md](../backend/external-package-providers.md), scenario "Hypergryph Arknights Latest Package Metadata".
- Verified request parameters include app code `GzD1CpaWgmSq1wew`, channel/sub-channel `1`/`1`, launcher app code `abYeZZ16BPluCFyT`, launcher sub-channel `1`, and an empty `device_id`.
- Treat this as a provider-specific contract, not a reason to enable other Hypergryph channels or repair/predownload.

## Execution Readiness Questions

Before marking a capability supported:

- [ ] Can execution refetch official metadata immediately before task planning?
- [ ] Can every downloaded package be verified before extraction?
- [ ] Can a failed download/checksum/extract path stop without corrupting the install directory?
- [ ] Can logs describe the failure without leaking tokens, cookies, signed URLs, or device secrets?
- [ ] Can UI, service, and RPC gates all agree on the same capability state?
- [ ] Can a test prove unsupported channels stay disabled?

## PRD Notes

Record these in the PRD before implementation:

- Current supported `GameBiz` matrix and why each entry is supported or gated.
- Exact official evidence for each enabled package-management capability.
- What remains launch-only or disabled.
- Manual validation plan for full-size downloads when automated CI is impractical.

## Stop Conditions

Pause implementation and update the PRD if:

- an endpoint requires account credentials, bearer tokens, device secrets, or launcher-private auth;
- metadata omits package MD5 or authoritative size;
- split archive extraction cannot be reproduced with a real official package;
- repair has no verified file-level manifest;
- predownload cannot be distinguished from current-version metadata.
