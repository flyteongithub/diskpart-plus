# Releasing

1. Bump `<Version>` in `Directory.Build.props` and update `docs/RELEASE_NOTES.md`.
2. On GitHub, go to **Releases > Draft a new release**, make a tag like `v0.3.0` and publish it.
3. The release workflow tests everything, builds the x64 and ARM64 `.exe` files and attaches them. If the release has no notes, it copies them from `docs/RELEASE_NOTES.md`.

Signing and winget are both optional. Each one switches itself on once its settings are in place.

## Code signing

Signing is done through [SignPath Foundation](https://signpath.org), which gives open-source projects a free certificate. It's what makes the "Windows protected your PC" warning go away.

1. Apply at [signpath.org](https://signpath.org). The project needs to be OSI licensed (MIT is fine) and you need MFA on GitHub and SignPath.
2. Once accepted, in SignPath:
   - add the predefined **GitHub.com** trusted build system and link it to the project
   - install the SignPath GitHub App on this repo
   - set the project's artifact configuration to sign the `.exe` files inside the zip GitHub makes:
     ```xml
     <artifact-configuration xmlns="http://signpath.io/artifact-configuration/v1">
       <zip-file>
         <pe-file path="DiskpartPlus-*.exe" max-matches="unbounded">
           <authenticode-sign />
         </pe-file>
       </zip-file>
     </artifact-configuration>
     ```
3. In the GitHub repo settings, under **Secrets and variables > Actions**:
   - secret `SIGNPATH_API_TOKEN`: an API token for a SignPath user with submitter rights
   - variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG` and `SIGNPATH_POLICY_SLUG`
4. SignPath Foundation asks projects to say "Free code signing provided by SignPath.io, certificate by SignPath Foundation" on the download page. Add that line to the README once the first signed release is out.

The workflow checks the signature on both files before attaching them, so a failed signing never ships unsigned files by mistake.

## winget

Every release builds winget manifests and keeps them as a workflow artifact called `winget-manifests`. CI also builds them on every push, so the script stays working.

To have releases submitted to winget automatically:

1. Make a classic GitHub token with the `public_repo` scope on the account that should own the winget pull requests.
2. Add it as the `WINGET_TOKEN` secret.

From then on each published release (not pre-releases) opens a pull request on [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). The first one gets a manual review from the winget moderators. After it's merged:

```
winget install flyteongithub.DiskpartPlus
```

Unsigned builds are allowed on winget, but SmartScreen and some antivirus checks in their pipeline are much happier with signed ones, so set up signing first if you can.
