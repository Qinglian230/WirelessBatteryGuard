# Architecture

## Data flow

1. `MonitorContext` schedules scans without overlapping scans. Providers run on a worker task, away from the WinForms message loop.
2. `LogitechHidProvider` enumerates Logitech (`046D`) vendor HID collections. It only opens long-report collections, pings slots 1–6 and FF, discovers battery feature indices dynamically, then queries supported batteries and names. Every scan still probes the complete slot list: no slot or feature-index cache is implemented. A cache would require a provider lifetime spanning polls, periodic full scans and explicit invalidation on reconnect; new-pair and wake-up behavior must be tested before adopting it. Each endpoint isolates unexpected failures and emits exception types, not private messages. Each write/read request has a 350 ms deadline. A timeout closes the overlapped handle and observes eventual task failure.
3. `GHubProvider` opens `settings.db` with `SQLITE_OPEN_READONLY`, reads the latest data JSON and selects only well-formed battery percentage entries. It retains source timestamps. The database and unrelated settings are never exported.
4. `XboxProvider` reads the Windows Gamepad battery report. Those values can be coarse. Idle means zero charge rate, but the existing non-Discharging-to-Charging mapping is deliberately preserved for conservative alert suppression and episode re-arming; it is not proof of physical charging. Enumeration slots are used as IDs, so identity is not persistent across rearranged gamepads.
5. `ReadingMerger` suppresses a model-level G HUB entry if a direct reading has the same normalized name. It does not merge distinct physical HID++ devices of the same model.
6. `AlertPolicy` tracks each source ID. Fresh valid readings <= threshold may notify; charging and confirmed recovery (> threshold + 2) re-arm the next episode. Missing/invalid/stale data does not re-arm sound. Silent reminders are due after the configured interval. Episode state is in memory, so restarting the app may play the first sound again.
7. `NotificationPopup` uses a layered native window with per-pixel alpha. Background is translucent, text opaque. `WS_EX_NOACTIVATE` and `WS_EX_TRANSPARENT` preserve focus and allow click-through. The Windows 10 compatibility manifest and .NET Framework PerMonitorV2 configuration enable DPI awareness. The layered popup scales its 96-DPI geometry and bitmap resolution explicitly, leaving point-sized fonts to scale once with that resolution. DPI changes redraw without restarting the dismissal timer or sound. Mixed-monitor appearance still requires hardware validation. A single combined popup summarizes up to two newly due devices, with a count for additional devices; the tray status lists all readings.

## Extensibility

Providers implement `IBatteryProvider`. Results contain readings and health notes. Percentage is nullable; unknown is not interpreted as zero. Charging is nullable; absent charging status is not treated as proof of discharge. The G HUB fallback may alert on a recent percentage even when charging state is unavailable; the UI identifies its source.

For HID++ `0x1004`, percentage is used only if the capability report advertises state-of-charge. Coarse-only `0x1004` is not converted into a fabricated zero. For `0x1000`, non-discharging unknown percentage is kept null, except complete charge maps to 100. Battery errors do not generate a low reading.

## Settings and local data

`%LOCALAPPDATA%\WirelessBatteryGuard\settings.json` contains validated settings. Defaults: threshold 10%, scan 30 s, reminder 5 min, freshness 30 min, popup 10 s, background alpha 150/255. The app also writes a readable `status.txt` there. Saves serialize and flush a unique temporary file in the same directory, then use File.Replace (existing target) or File.Move (first save). Failed saves do not apply the candidate to the active settings object. Invalid configuration requires explicit consent to move the original to settings.json.bad-<timestamp>-<unique suffix> before using unsaved defaults; declining or backup failure never overwrites it. Atomic replacement tests exercise locked-file failures, not physical power loss.

Startup is opt-in and uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WirelessBatteryGuard`; no elevated rights or scheduled task is needed. Closing the tray app ends monitoring for that session.

The application has no networking or telemetry. Probe/status reports include device model names, local hashed IDs only internally, percentages, report times and non-identifying feature/PID diagnostics. Review before sharing. HID paths and serial numbers are not emitted by the probe.

## Protocol references

- [Logitech HID++ 2.0 overview](https://github.com/Logitech/cpg-docs/blob/master/hidpp20/README.rst)
- [Logitech IRoot discovery/ping specification](https://github.com/Logitech/cpg-docs/blob/master/hidpp20/features/0x0000-IRoot.rst)
- [Linux HID++ battery field behavior](https://github.com/torvalds/linux/blob/master/drivers/hid/hid-logitech-hidpp.c)
- [Microsoft Gamepad battery reporting](https://learn.microsoft.com/en-us/uwp/api/windows.gaming.input.igamecontrollerbatteryinfo.trygetbatteryreport)

These inform the protocol interpretation; their source code is not bundled or copied into this MIT implementation.
