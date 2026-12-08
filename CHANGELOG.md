# Changelog

All project versions are recorded here. Version-specific notes live in `releases/`.
Source preparation dates are not proof that a GitHub Release or tag exists; the Releases page is the publication record.

## [Unreleased]

### Hardware validation
- Published v0.1.1 Xbox Wireless Controller / Xbox Wireless Adapter for Windows: battery read and power-off/reconnect spot checks verified. Charging transitions, continuous-process hot-plug behavior and a real 10% discharge trigger remain pending.

### Added
- PerMonitorV2 DPI awareness and DPI-scaled layered popup rendering through the existing csc.exe build.
- Regression coverage for atomic saves, consent-based recovery, settings transactions, endpoint isolation, resource ownership and DPI scaling.
- Contributor instructions in AGENTS.md.

### Fixed
- Atomic settings persistence and opt-in backup/default recovery for damaged settings.
- Failed saves no longer modify active settings; unexpected HID endpoint failures no longer abort other endpoints.
- Probe error reports resolve absolute output paths consistently; status forms dispose their fonts.

### Changed
- Standardized source/test formatting, extracted monitoring/settings helpers and named protocol constants.
- Documented WinRT gamepad discovery initialization and preserved Xbox Idle alert suppression.
- Documented recovery and DPI architecture; retained full HID++ slot scans without caching.
- Added an explicit publish-request file trigger so reviewed releases can be published through source control without requiring a manual browser workflow dispatch.

## [0.1.1] - 2026-12-07

### Added
- Interactive tray-menu simulation for configurable low battery, charging, stale reports and multiple devices, without hardware or battery discharge.
- A test-only fast-forward button to check silent follow-up reminders instantly.
- Explicit test labels, a test sound switch and standalone --test-alert entry point.
- Ten simulation checks verifying cooldowns, isolation from live monitoring and settings snapshots.

### Version history
- Single-source VERSION for executable metadata, displayed version and ZIP packages.
- Permanent per-version notes, cumulative changelog and safe release validation with six version-history checks.
- Publishing reads VERSION automatically when the tag field is blank and refuses to replace published versions.

### Validation and limitations
- Local policy/protocol/simulation and versioning checks passed. Test notifications do not prove device compatibility.
- G502 X PLUS direct battery read remains hardware-tested; other models and real low-battery discharge remain pending.
- Preview build; no digital signature. See compatibility documentation for unsupported protocols.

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
