# Nexora 1.0

**Your island. Your rules.**  
Nexora is a free, open-source, native Dynamic Island for **Windows** (Windows 10/11 x64) built from scratch in **C# / .NET 10 / WPF**.

## Download & Installable Packaging
- **Windows Installer (`Nexora-Setup-x64.exe`)** — Self-contained Inno Setup installer (per-user `%LOCALAPPDATA%\Programs\Nexora`, no administrator rights required). Built via `./scripts/windows/package.ps1`.
- **Windows Portable (`Nexora-Portable-x64.zip`)** — Self-contained portable archive; extract and run `Nexora.exe` directly.
- **Verification (`SHA256SUMS.txt`)** — SHA-256 manifest emitted alongside every release build.

## Repository Structure
- `spec/` — Schema, capability inventory (`14` approved capabilities: `5` default + `8` optional + always-on Settings), control IDs, and diagnostic contracts.
- `tests/fixtures/` — Shared JSON behavioral test cases verified by `Nexora.Core.Tests`.
- `src/windows/` — `Nexora.Core` (`net10.0`), `Nexora.Desktop` (`net10.0-windows10.0.19041.0` WPF), `Nexora.Core.Tests`, `Nexora.Windows.Tests`.
- `installer/` — Inno Setup script (`windows/nexora.iss`) and original app icons (`assets/nexora.ico`, `assets/nexora-icon.png`, `assets/nexora-logo.png`).
- `scripts/` — Build, test, smoke, icon generator (`generate-icons.ps1`), snapshot validator (`check-snapshots.mjs`), performance baseline (`measure.ps1`), and Windows packager (`windows/package.ps1`).
- `docs/nexora/` — Complete specification, [PRIVACY.md](docs/nexora/PRIVACY.md), [QA_REPORT_v1.0.0.md](docs/nexora/QA_REPORT_v1.0.0.md), [RELEASE_NOTES_v1.0.0.md](docs/nexora/RELEASE_NOTES_v1.0.0.md), `DECISIONS.md`, and `PROGRESS.md`.
- `.github/workflows/` — Windows CI (`ci.yml`) and release packaging (`release.yml`).

## Build, Test & Package (Windows)
Verified locally on Windows 11 x64 with `.NET 10 SDK (10.0.405)` and `Inno Setup 6`:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\windows\build.ps1 -Configuration Release
powershell -ExecutionPolicy Bypass -File .\scripts\windows\test.ps1 -Configuration Release
powershell -ExecutionPolicy Bypass -File .\scripts\windows\smoke.ps1 -Configuration Release
node .\scripts\check-snapshots.mjs .\artifacts\media-live-smoke
powershell -ExecutionPolicy Bypass -File .\scripts\windows\package.ps1 -Version 1.0.0
```

## License
MIT License — see [LICENSE](LICENSE) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
