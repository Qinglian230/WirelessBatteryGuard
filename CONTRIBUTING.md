# Contributing

Device reports are especially useful. Use the compatibility issue template and include your exact model, connection and observed provider. Simulated tests alone do not qualify a model as hardware-tested.

Build and test on Windows x64 with `./build.ps1 -Test`. Do not commit `artifacts`, `dist`, raw G HUB databases, user settings or local diagnostics.

To add a provider:

1. Implement `IBatteryProvider` in `src`. Return a `ProviderResult`, with explicit source names and source timestamps. Return `null` for unknown battery percentage, never zero as a fallback.
2. Use a stable local ID, and explain its limits. A model name is not a physical device identifier.
3. Bound all I/O. Never run hardware queries on the UI thread. A timeout must release pending I/O and device handles.
4. Do not change device settings or firmware. New data sources should be read-only in effect; battery request packets are permitted.
5. Test malformed/truncated responses, charging, stale readings and unrelated protocol responses. Reuse `AlertPolicy`; do not introduce device-specific notification loops.
6. Update the compatibility matrix with connection-specific evidence. Keep unsupported/model-specific assumptions visible.

Please use original implementations based on specifications. Do not copy code under incompatible licenses into this MIT project. Identify protocol references and any third-party dependencies in your change.

Current gaps: voltage-only HID++ `0x1001`, HID++ 1.0, short-report-only collections, Centurion headsets, standard Bluetooth Battery Service and Options+ sources. New brands should get independent providers.
