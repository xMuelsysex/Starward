# Hide Arknights Global and enable Skland for Bilibili

## Goal

Adjust Arknights-related availability so that Arknights Global is no longer shown, while Skland is available for the Bilibili channel.

## Requirements

- Hide the Arknights Global server/channel entry from user-facing game selection or related availability lists.
- Enable Skland for the Bilibili channel using the project's existing channel/game identifiers.
- Keep the change minimal and localized to the existing availability/configuration mechanism.
- Do not add a second source of truth or hard-code behavior in UI code if an existing registry/config controls this behavior.

## Acceptance Criteria

- [x] Arknights Global is no longer included in the relevant user-facing availability list.
- [x] Skland is available for the Bilibili channel.
- [x] Existing non-target Arknights channels remain unchanged.
- [x] The project builds or the narrowest relevant validation passes.

## Notes

- Treat this as a lightweight PRD-only task unless code inspection reveals cross-layer/schema complexity.
