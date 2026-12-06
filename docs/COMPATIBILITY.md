# Compatibility

Status refers to this project's implementation, not Logitech's general capabilities. One successful reading does not establish a full charging/disconnect/low-battery lifecycle test.

| Model/source | Connection | Evidence | Status |
| --- | --- | --- | --- |
| Logitech G502 X PLUS / HID++ `0x1004` | LIGHTSPEED receiver | Live 58% reading on 2026-12-07 after waking the mouse | Battery read hardware-tested; charging and real 10% trigger pending |
| Logitech G502 X PLUS / G HUB | Local G HUB battery cache | Parsed real model entry, including 50% and 58% reports | Cache read hardware-tested; source can be stale |
| Other `0x1004` percentage devices | Compatible HID++ 2.0 vendor collection | Protocol parser checks | Implemented, hardware testing needed |
| `0x1000` level devices | Compatible HID++ 2.0 vendor collection | Protocol parser checks, including charging zero-is-unknown behavior | Implemented, hardware testing needed |
| Other G HUB models | Local G HUB schema | Synthetic G502 / G915 multi-model cache | Generic parser only; model hardware testing needed |
| Xbox / Windows Gamepad | Windows Gaming Input | Original private tool previously read 70%; current release device was disconnected | Provider retained; current release validation pending |

## Not supported in v0.1.0

- No promise of universal LIGHTSPEED, Unifying, Bolt or Bluetooth compatibility. Only long-report vendor HID collections with supported battery features are queried. Other collections are left alone.
- HID++ 1.0, `0x1001` voltage-only battery devices and devices without a percentage-capable `0x1004` / usable `0x1000` report.
- Centurion / model-specific headset protocols, Options+ database formats and standard Bluetooth GATT Battery Service.
- Platforms other than Windows x64.

Sleeping devices may not answer until moved or a key is pressed. The app does not force receiver pairing or forcibly wake every device.

HID++ device names are read from feature `0x0005` when available. IDs use a hash of the local HID interface path plus device slot, so moving a receiver can change identity. Duplicate G HUB model readings are hidden only when a live direct reading has the same normalized model name; two direct physical units retain separate IDs. If a device uses a different marketing name, a duplicate can remain.

G HUB's undocumented cache schema may change. Reports older than the configured freshness window are visible but cannot trigger an alert. A recent cache entry is not proof that a device is connected. G HUB's cache can also lack charging state and separate identities for identical models.

Please submit a device compatibility report before promoting a model to tested. Include source, transport, charge/discharge and disconnect tests where possible; keep untested lifecycle behavior explicitly pending.
