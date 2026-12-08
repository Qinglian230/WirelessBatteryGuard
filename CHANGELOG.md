# Changelog

All project versions are recorded here. Version-specific notes live in `releases/`.
Source preparation dates are not proof that a GitHub Release or tag exists; the Releases page is the publication record.

## [Unreleased]

## [0.1.2] - 2026-12-09

### Added
- PerMonitorV2 DPI awareness through app.config and an embedded Windows compatibility manifest, using the existing built-in csc.exe build. Layered popup geometry and text rendering now scale with the monitor DPI.
- Regression tests for atomic settings writes, damaged-settings detection and consent-based recovery, failed-save isolation, HID endpoint failures, probe paths, font disposal and DPI scaling.
- AGENTS.md with build/test commands, C# formatting rules, dependency/privacy constraints and required tests for alert-logic changes.

### Changed
- Standardized src/ and tests/ formatting; split monitoring, settings validation and settings-form save logic into readable helpers; named HID protocol IDs, deadlines and slot constants.
- Documented the required WinRT GamepadAdded subscription and preserved the existing Xbox non-Discharging/Idle alert-suppression mapping.
- Updated architecture documentation for settings transactions, recovery, endpoint isolation and DPI rendering. HID++ still scans every slot on every poll; no slot cache is implemented.
- Added an explicit publish-request file trigger so reviewed releases can be published through source control without a manual browser workflow dispatch.

### Fixed
- Settings saves flush a same-directory temporary file before File.Replace, or File.Move for a new target.
- Damaged settings now offer explicit consent to back up the original as settings.json.bad-<timestamp>-<unique suffix> and start with defaults. Refusal or backup failure preserves the original file.
- Settings-form saves validate and persist a copy before applying it to active settings, preventing partial in-memory changes on save failure.
- Unexpected HID endpoint exceptions are isolated so other endpoints can still be read; diagnostics omit HID paths and private exception messages.
- Probe failure reports resolve output paths with Path.GetFullPath, matching successful reports.
- Status-form fonts are disposed with their owning form.

### Validation and limitations
- Local automated validation passed: 66 application checks and 6 version-history checks. Alert thresholds, +2% hysteresis, first-sound/silent-follow-up behavior, stale/charging suppression and disconnect sound state are preserved.
- DPI geometry and bitmap-font scaling passed automated checks only. High-DPI appearance, mixed-DPI monitor transitions, focus/click-through behavior and fullscreen-game overlays still need physical display testing for v0.1.2.
- Atomic-save tests cover replacement and locked-file failures; no actual power-loss test was performed. Recovery consent and failed-save transactions use isolated test fixtures rather than the user's settings.
- No HID slot cache was implemented. Full scanning is unchanged; any future cache needs bounded full rescans and pairing/reconnect/wake-up hardware validation.
- Published v0.1.1 Xbox Wireless Controller / Xbox Wireless Adapter for Windows: battery read and power-off/reconnect spot checks verified. These are v0.1.1 results, not v0.1.2 hardware validation. Charging transitions, continuous-process hot-plug behavior and a real 10% discharge trigger remain pending.
- Earlier G502 X PLUS LIGHTSPEED direct HID++/G HUB checks are historical results; v0.1.2 has not been revalidated on hardware. Other models and protocols remain unverified. Preview build; no digital signature.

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
