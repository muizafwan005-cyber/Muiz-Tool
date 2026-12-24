# RFPrivate – Kentuyuk V2 integration

## Architecture
- UI Kentuyuk (`Engine/App.cs`) is hosted inside the RFPrivate workspace.
- Process selection and attach are owned by Muiz Tool (`MainForm.AttachSelectedProcess`).
- Kentuyuk memory helpers receive only the borrowed handle from `MemoryAccess.NativeHandle`; they do not open their own process handle.
- The RFPrivate character base offset defaults to `RF_Online.bin+01F3B5F8`, can be changed in the RFPrivate header, and is persisted in `%LocalAppData%\MuizTool\rf-private-base-pointer.txt`.
- RF Origin tabs remain in the original MainForm tab construction.

## Isolation
All imported Kentuyuk sources are under this folder. `MainForm.ModeSelector.cs` duplicate implementation was removed; its RFPrivate-owned replacement is under `UI/`. The legacy auth/network helper was not imported: `Engine/GClass0.cs` now provides local-only profile encoding/decoding. The shortened external link action was disabled.

## Important verification
This integration has not yet been compiled on Windows in this environment (no .NET SDK is installed here). Build through the repository GitHub Actions workflow before runtime testing. The imported engine contains game-memory writes and code patches; test on a disposable game client and keep a backup.

## Imported UI/feature coverage
The original Kentuyuk `App` UI and `GClass6` engine are included rather than rebuilding a reduced mock UI. The source includes the Monster Scanner/Auto Tab, target/race filters, Normal Attack Hit, Auto Attack Animus, Auto Buff, Auto Loot/Advance Loot, Auto Purse, revive/skill options, and the associated timers, profile controls, and event handlers present in the supplied source. The Kentuyuk-owned process discovery/attach path is disabled.

## Profile compatibility
The original auth/crypto helper was deliberately not imported because it contained hard-coded remote account endpoints and embedded key material. A local Base64 profile codec is used instead; profiles written by the original encrypted Kentuyuk build may not be readable, but profiles saved by this integrated build use the local format.

## Runtime caveat
Memory patch behavior and each game-version address still require in-game validation. The source archive is decompiled, and this workspace has no .NET SDK/Windows runtime, so no Windows build or live process test has been claimed.
