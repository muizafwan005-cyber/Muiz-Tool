# RFPrivate integration checklist

## Automated build
1. Push the project to the Muiz Tool repository.
2. Run GitHub Actions workflow `Build Muiz` (or push to `main`).
3. Require `dotnet build MuizTool.csproj -c Release --no-incremental` to pass before installing the artifact.

## Runtime validation
1. Start Muiz Tool and select the RF Online process in the existing main process selector.
2. Attach using the existing Muiz Tool ATTACH button.
3. Switch to RF PRIVATE. The Attack Process field must show the same process name and PID.
4. Confirm Base Pointer defaults to `01F3B5F8`; test Apply with the known-good agreed offset first.
5. Confirm the Kentuyuk V2 interface appears inside RF PRIVATE and that the feature controls are enabled.
6. Test features individually on a disposable client, beginning with read/scan-only behavior before enabling memory writes or code patches.
7. Switch to RF ORIGIN and verify the existing tabs 1–7 remain available. Re-enter RF PRIVATE and confirm it reuses the main Muiz Tool attach rather than showing a second process picker.
8. Detach from the main Muiz Tool control and confirm RFPrivate reports not attached.

## Important
- The local environment used to prepare this package has no .NET SDK, so a Windows build has not been run here.
- The Kentuyuk source is decompiled. Address assumptions and memory patch behavior need live validation against the intended RF Online client version.
- Original Kentuyuk encrypted profiles may not load because the original auth/crypto helper was replaced with a local-only profile codec.
