# Releasing

1. Bump `<Version>` in `Directory.Build.props` and update `docs/RELEASE_NOTES.md`.
2. On GitHub, **Releases > Draft a new release**, tag it like `v0.4.0` and publish.
3. The release workflow tests, builds the x64 and ARM64 `.exe` files and attaches them. Empty release notes are filled from `docs/RELEASE_NOTES.md`.

Optional, off until their secrets exist:

- **Signing** (SignPath): secret `SIGNPATH_API_TOKEN` and variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_POLICY_SLUG`.
- **winget**: secret `WINGET_TOKEN` (classic token, `public_repo` scope). Each published release then opens a PR on microsoft/winget-pkgs.
