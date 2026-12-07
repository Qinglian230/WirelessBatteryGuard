# Releasing

## Three separate records

- `CHANGELOG.md`: cumulative history with an Unreleased section for ongoing work.
- `releases/<version>.md`: archived notes for that exact version. Do not reuse or overwrite an earlier version file.
- GitHub Releases and `v<version>` tags: published ZIP, checksum and corresponding source commit. A changelog entry alone does not mean a downloadable GitHub Release has been created.

`VERSION` is the single source of truth. The build generates assembly/file metadata and the app displays that version; packaging verifies the executable matches it. Version numbers use `major.minor.patch`, for example 0.1.0, 0.1.1, 0.2.0, 1.0.0. Preview status is selected in the publishing workflow, not encoded by changing the executable's version label.

## Prepare a new version

Write the actual changes and remaining limitations into a local notes file, then run:

```powershell
.\prepare-release.ps1 -Version 0.1.1 -NotesFile .\next-version-notes.md
.\validate-release.ps1 -Tag v0.1.1
.\build.ps1 -Test
.\package.ps1
```

`prepare-release.ps1` updates VERSION and adds a dated changelog entry plus `releases/0.1.1.md`. It does not tag, commit or publish. It refuses version downgrades, duplicate notes and malformed version numbers. Review the changes and ensure the notes reflect all intended changes before committing. Delete or exclude your scratch notes file from the commit unless it is intended project documentation.

## Publish and retain history

1. Publish the reviewed source commit to `main` and wait for **Build and test** to pass. Keep private data, raw databases and local reports out of git.
2. Run `./request-release.ps1` (preview by default), then review, commit and push `releases/publish-request.json` to `main`. Changing this explicit request file starts **Publish version**; normal source-only pushes do not publish. Use `-Prerelease:$false` for a stable release. Alternatively open **Actions → Publish version → Run workflow** on `main`, or push a matching `v*` tag.
3. The workflow validates VERSION, the dated changelog entry and archived release notes. An existing tag must point at the selected source commit. It rebuilds, tests and packages the app.
4. A new GitHub Release gets the version-specific ZIP, SHA-256 checksum and notes. An already-published version is rejected. Never delete/reuse a released tag or replace its binary; issue a higher version for fixes.
5. Verify the assets and state hardware-test limits. Older Releases retain their own downloads, notes and source tags; users can download an older version separately. Settings are shared by default, so back up settings before testing a downgrade across incompatible future formats.

The initial v0.1.0 history entry records a public **source preview**, not a GitHub Release. Successful publishing creates a separate Release and tag for the requested version. Check the Releases page and the workflow result before announcing a download.

The app is unsigned. CI build artifacts are temporary and require GitHub sign-in; do not use those as permanent version history. GitHub Releases are the public download archive. Local `artifacts` and `dist` are rebuildable outputs and are not the authoritative published history.
