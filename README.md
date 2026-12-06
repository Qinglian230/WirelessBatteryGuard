# WirelessBatteryGuard

A small Windows tray app for wireless-device battery alerts. Logitech first, with an extensible provider architecture.

[繁體中文說明](README.zh-TW.md) · [Compatibility](docs/COMPATIBILITY.md) · [Contributing](CONTRIBUTING.md)

**Early preview (v0.1.1): this is not universal Logitech support.** Only the device/transport combinations listed as tested have been verified on hardware.

## What it does

- Discovers Logitech HID++ 2.0 devices through compatible vendor HID collections and receiver slots. Reads battery features `0x1004` and `0x1000` without needing G HUB.
- Falls back to G HUB's local battery cache, discovering `battery/<model>/percentage` entries instead of hardcoding one mouse model.
- Retains a Windows Gamepad / Xbox battery provider.
- Alerts at 10% by default with a small translucent overlay: opaque text, no focus stealing, mouse click-through, and automatic dismissal after 10 seconds.
- Plays one sound at the start of a low-battery episode. Five-minute follow-ups are silent. Missing/stale data does not re-arm the sound.
- Lets you configure threshold, opacity, popup duration, sound, direct HID++, Xbox support and optional startup from the tray menu.
- Stores settings/status under `%LOCALAPPDATA%\WirelessBatteryGuard`. No telemetry, network requests, drivers or administrator privileges are required by the app.

## Download and run

Download `WirelessBatteryGuard-<version>-win-x64.zip` from [Releases](https://github.com/Qinglian230/WirelessBatteryGuard/releases), extract it, and run `WirelessBatteryGuard.exe`. Keep `WirelessBatteryGuard.exe.config` next to the executable. If no release exists yet, build from source below.

Requirements: **Windows 10/11 x64, .NET Framework 4.8**. This release is unsigned. It is a classic WinForms application, not a .NET 8 application. No additional NuGet packages are used.

Look in the hidden system-tray icons for the app. Double-click its icon to see readings and source health. Startup is opt-in in Settings; keep the extracted directory in a stable location if you enable it.

For visual alerts over games, use borderless/windowed mode. Exclusive fullscreen may cover desktop overlays. Sound follows the Windows default playback device and volume.

## Test notifications without draining a battery

Right-click the tray icon and choose **模擬低電量測試…** (Simulate low battery). No device is required. You can also run `WirelessBatteryGuard.exe --test-alert` directly to open only the test window.

1. Leave the simulated battery at the current threshold and click **送出模擬電量**. A popup marked **【測試】** appears; the first notification plays one sound if sound is enabled. Uncheck the sound option for a silent test.
2. Click **跳到下次提醒** to advance only the simulation's clock. The next popup is silent; there is no need to wait five minutes.
3. Try a higher percentage, **模擬充電中** (charging) or **模擬資料過期** (stale data). The result panel explains why no popup is triggered.
4. Enable **同時測試滑鼠＋鍵盤** for a multi-device test, or click **重新開始測試** to reset the simulated first-alert history.

Simulation uses the real alert policy with a separate in-memory state. It never changes device battery reports, saved settings or live alert history. It validates notifications and policy, not a particular device's hardware compatibility. Closing the test window ends the simulation. The `--test-alert` standalone process does not run hardware monitoring; exit it and launch the app normally to monitor devices.

## Compatibility at a glance

| Source | Status |
| --- | --- |
| G502 X PLUS / LIGHTSPEED / HID++ `0x1004` | Hardware-tested: live 58% battery reading |
| G502 X PLUS / G HUB cache | Hardware-tested: local battery entry parsed |
| Other HID++ `0x1004` devices exposing percentage | Implemented; model-by-model hardware testing needed |
| HID++ `0x1000` battery level devices | Implemented; hardware testing needed; values may be coarse |
| Other G HUB models using the same cache schema | Generic parser tested with synthetic multi-device data; hardware testing needed |
| Xbox / Windows Gamepad | Adapter retained from the original tool; release-specific hardware validation pending |
| Voltage-only `0x1001`, HID++ 1.0, Centurion headsets, Options+ cache, standard Bluetooth BAS | Not implemented in v0.1.0 |

Charging status is respected when the direct provider supplies it. G HUB cache entries do **not** reliably provide connection/charging status, so these are shown as recent reports, not guaranteed live readings. Data older than 30 minutes is displayed but cannot trigger alerts. G HUB entries are model-level and cannot distinguish two physical units of the same model.

## Build and verify

In PowerShell on Windows x64:

```powershell
.\build.ps1 -Test
.\package.ps1
```

If your PowerShell policy blocks a locally reviewed script, you can run it for that process with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test`.

The build uses the C# compiler shipped with .NET Framework, OS WinRT metadata (or Windows SDK union metadata) and system `winsqlite3.dll`. It produces `artifacts\WirelessBatteryGuard.exe`. Tests use a standalone console runner and do not need hardware.

```powershell
# Collect a one-time local reading without notifications:
.\artifacts\WirelessBatteryGuard.exe --probe --output .\my-report.txt
# Preview the small overlay silently:
.\artifacts\WirelessBatteryGuard.exe --preview
```

The probe is a GUI-subsystem executable and may return control to an interactive shell before finishing; allow a few seconds for the output file. Do not commit your report or G HUB database. Inspect any report before sharing it.

## Architecture and limits

`IBatteryProvider` produces typed readings with stable source IDs, timestamps and nullable charging state. `AlertPolicy` decides reminders separately for each device; presentation is independent of device protocols. A slow/unavailable provider runs off the UI thread, has bounded HID request timeouts and does not disable the other providers.

HID++ queries use an application software ID and correlate slot, feature and command. The app only sends protocol discovery/name/battery queries; it does not pair devices, alter DPI/lighting, update firmware or write G HUB settings. Physical IDs are local hashed HID paths plus receiver slot; moving receivers/USB ports can change identity. Xbox IDs are enumeration slots, not serial numbers.

This project uses protocol descriptions from [Logitech's HID++ documentation](https://github.com/Logitech/cpg-docs/tree/master/hidpp20), and battery-field behavior documented by the [Linux HID++ driver](https://github.com/torvalds/linux/blob/master/drivers/hid/hid-logitech-hidpp.c). The implementation is original; no third-party driver source is bundled. See [architecture](docs/ARCHITECTURE.md).

## Development and releases

GitHub Actions builds and runs the checks on Windows. [CHANGELOG](CHANGELOG.md) keeps the cumulative history, and `releases/<version>.md` keeps each version's notes. `VERSION` controls executable and package versions. The **Publish version** workflow creates a separate GitHub Release with its ZIP, checksum and source tag, and refuses to overwrite an existing version. See [release instructions](docs/RELEASING.md).

Help expand the verified device list by reporting your exact model, connection and source. See the device compatibility issue template; do not attach raw databases, serial numbers, full device paths or account information.

## License

[MIT](LICENSE). Independent community project, not affiliated with or endorsed by Logitech or Microsoft.
