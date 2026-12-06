# Releasing

1. Update assembly version, displayed app version, compatibility evidence and `RELEASE_NOTES.md`.
2. Run `./build.ps1 -Test` and `./package.ps1 -Version 0.1.0` on Windows x64.
3. Confirm source contains no local databases, diagnostic reports, credentials or user paths. Source releases must not include `artifacts` or `dist` in git.
4. Publish the reviewed commit to `main` and wait for **Build and test** to pass.
5. Push the corresponding `v0.1.0` tag, or use the **Preview release** workflow's Run workflow button with that tag. The workflow validates tag syntax, rebuilds, retests and creates a GitHub prerelease with a ZIP and SHA-256 checksum. It does not overwrite an existing release.
6. Verify the downloadable asset and state hardware-test limits in the release notes. Do not claim universal Logitech support.

The initial prerelease is unsigned. CI build artifacts are also available from the Build and test workflow. They require GitHub sign-in to download and are temporary; release assets are the public distribution channel.
