# Nexora 1.0 — QA & Security Gate Report (`v1.0.0`)

**Target Platform:** Windows 10/11 x64 (`C# / .NET 10 / WPF`)  
**Environment Tested:** Windows 11 x64 (`Build 26100`), `.NET SDK 10.0.405`, `Inno Setup 6.7.3`, `Node.js v24.21.0`.

## 1. Product & Security Gate Summary

| Gate | Windows Result | Evidence / Notes |
|---|---|---|
| `G01` Default config | **PASS** | Fresh data root starts with `["media", "volume", "stats", "note", "assistant"]`, Developer Mode off, AI disconnected |
| `G02` Approved inventory | **PASS** | `14` total capabilities (`13` configurable + `shell.settings`); all `6` trimmed IDs + rejected IDs throw in `ExcludedModuleRegistrationThrows` |
| `G03` Navigation | **PASS** | `all13PagesVerified: 13` in smoke & `IslandWindowSettingsAndAll13ModulesWorkOnStaThread` |
| `G04` Settings & Layout | **PASS** | `settingsSingletonOpened: true`, live layout presets/reordering, undo/reset, step-free BYOK + Local Llama UI verified in screenshots |
| `G05` Visual & Snapshots | **PASS** | `scripts/check-snapshots.mjs` verified `21` PNG captures (`artifacts/media-live-smoke/`, violet ribbon `N` logo across expanded chrome/settings/tray while preserving single resting dot on idle pill, zero clipped corners, Emerald Mint/Sunset Amber/Crimson Rose themes) + `smoke-report.json` with `0` secrets |
| `G06` Lifecycle & Leases | **PASS** | `30` rapid toggle cycles (`LifecycleEnforcesZeroDisabledConstructionSharedLeasesAndThirtyToggleCycles`), live `ActivitiesChanged` song-switch/pause clear (`ActivitiesChangedFiresOnSongSwitchAndClearsOnPauseOrStopAsync`) & `SharedAudioCoordinator` lease test |
| `G07` / `S02` Secrets | **PASS** | Static regex secret audit across `src/` passes in `S02S10S11SecurityUpdatesAndNoticesEnforceSafety`; DPAPI Vault test passes |
| `G08` / `S07` Persistence | **PASS** | `QuickNotesReferenceScenariosR01ThroughR12Pass` + `SettingsStoreHandlesPersistenceUndoQuarantineAndHostileImport` |
| `S06` LAN Share | **PASS** | `N14LanShareSecurityAndQrEnforceSafety` validates traversal/reserved name block, `403` wrong token, duplicate upload collision |
| `S08` AI Security | **PASS** | Default `none` sends `0` requests; Groq/Gemini allowlist & loopback rules enforced; Llama 3.3 70B (`llama-3.3-70b-versatile` / `llama3.3:70b`) tested |
| `S09` Developer Gate | **PASS** | Gate-off prevents factory construction; `GitInspector` reads current repo cleanly without shell injection |
| `S10` Updates & Archive | **PASS** | `UpdateManifestValidator` tested (HTTPS, version downgrade, OS/arch/variant, 64-hex SHA-256, `..` traversal rejection) |
| `S11` Licensing & Notices | **PASS** | [LICENSE](../../LICENSE) (MIT) + [THIRD_PARTY_NOTICES.md](../../THIRD_PARTY_NOTICES.md) verified & bundled in installers |
| `S12` Packaging & Install | **PASS** | Silent install of `Nexora-Setup-x64.exe`, launch smoke test, clean uninstall preserving user `note.txt`, plus standalone `Nexora-Portable-x64.zip` test all passed |

## 2. Measured Windows Self-Contained Footprint (`windows-perf-baseline.json`)
Measured across `5` cold launches of the published self-contained `Nexora.exe` via `scripts/windows/measure.ps1`:
- **Average Private Working Set:** `68.25 MB` (Max `68.73 MB`; within `<= 100 MB` budget)
- **Median Cold Startup Time:** `1668 ms` (Range `1657–1781 ms` — note: exceeds the aspirational `750 ms` first-pill target because `SettingsWindow` and `IslandWindow` construct upfront on cold launch; tracked for optional deferred `SettingsWindow` creation optimization)

## 3. Release Artifacts & SHA-256 Hashes (`artifacts/release/`)
- `Nexora-Setup-x64.exe` (`57,408,296` bytes) — SHA-256: `f8753011dcf327ea9a545db54df798158722afd0c7f947d2242a737633d7650f`
- `Nexora-Portable-x64.zip` (`80,441,009` bytes) — SHA-256: `520de17c24bebc02c051980d42e858bb6776f1ec6190c3c001daae356c61ee55`
- Landing website (`website/`) — Explicitly deferred per user instruction.
