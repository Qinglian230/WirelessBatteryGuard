# Changelog

All project versions are recorded here. Version-specific notes live in `releases/`.
Source preparation dates are not proof that a GitHub Release or tag exists; the Releases page is the publication record.

## [Unreleased]

### Changed
- Centralized version numbers in VERSION; executable metadata, displayed version and packages now share the same source.
- Added version preparation/validation scripts and permanent per-version notes.
- Release workflow validates version/tag/notes, preserves existing tags and refuses to replace published releases.

## [0.1.0] - 2026-12-07

### Added
- First public source preview with Logitech HID++ 0x1004/0x1000 and multi-model G HUB cache providers.
- Retained Windows Gamepad battery adapter.
- Translucent click-through alerts, one sound per low-battery episode and configurable notification settings.
- 29 battery/protocol policy checks and Windows CI build/package validation.

### Hardware validation
- G502 X PLUS over LIGHTSPEED: live HID++ 1004 reading of 58%; G HUB cache parsing verified.
- Other device models, charging lifecycle and a real 10% discharge trigger remain unverified.

### Publication status
- Public source preview published on 2026-12-07. A downloadable GitHub Release is separate from this source-history entry.
