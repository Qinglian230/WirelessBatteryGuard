# Contributor instructions

## Build and test

Run PowerShell from the repository root:

- Build and required regression checks: `.\build.ps1 -Test`.
- Package the tested executable: `.\package.ps1`.
- Release preparation must follow docs/RELEASING.md. Do not replace existing tags or published assets.

## Code style

Use standard C# formatting: four spaces, Allman braces and one statement or declaration per line. Split long conditions into readable expressions or named helpers. Name protocol constants and explain non-obvious interoperability requirements. Keep C# compatible with the built-in Windows .NET Framework csc.exe and .NET Framework 4.8.

## Hard constraints

- No NuGet packages or external dependencies. build.ps1 must continue using Windows' built-in csc.exe.
- Preserve user-visible behavior unless a requested change explicitly authorizes it.
- Preserve the alert threshold, +2% recovery hysteresis, first sound and silent follow-ups, stale/charging suppression, and no sound re-arming on disconnection. Any alert-logic change requires regression tests.
- Do not add application networking, telemetry or features requiring administrator privileges.
- Never output HID paths, serial numbers or raw G HUB data. Diagnostics must not expose private exception messages from HID endpoints.
- Run .\build.ps1 -Test after every requested stage; all checks must pass before the next stage. Commit each stage separately with a descriptive message.
- If a requested change cannot preserve the required behavior, stop and explain before making it. Explain concerns before optional improvements.
- Settings recovery requires explicit user consent before moving the original file. Failed saves must not mutate active settings.
- Hardware verification claims must identify the tested version and transport. Automated tests do not prove device compatibility or DPI appearance.
