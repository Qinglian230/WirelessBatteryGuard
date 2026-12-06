# v0.1.0 preview

First public preview of WirelessBatteryGuard for Windows 10/11 x64 (.NET Framework 4.8).

- Generic Logitech HID++ 2.0 battery feature discovery (`0x1004`, `0x1000`), plus G HUB multi-model cache fallback.
- G502 X PLUS / LIGHTSPEED direct battery read hardware-tested (58%). Other models require testing; charging and a real 10% discharge trigger remain pending.
- Windows Gamepad / Xbox provider retained, with release-specific hardware validation pending.
- Small translucent click-through overlay, automatic dismissal and one sound per low-battery episode.
- Threshold, opacity, sound, reminder duration and opt-in login startup settings.
- Parser, stale-data, charging, protocol correlation, deduplication and independent-device policy checks.

This is not universal Logitech support. HID++ 1.0, voltage-only `0x1001`, short-only HID collections, Centurion headsets, Options+ and standard Bluetooth Battery Service are not implemented. Cache readings may be stale and do not reliably expose charging/connection state. Exclusive fullscreen may cover overlays.

The app is unsigned. See README for build instructions and compatibility limits. MIT licensed; not affiliated with Logitech or Microsoft.
