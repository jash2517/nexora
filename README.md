<p align="left">
  <img src="installer/assets/nexora-logo.png" alt="Nexora logo" width="44" />
</p>

# Nexora

**A free, open-source native Dynamic Island for Windows 10 & 11 — Your island. Your rules.**

---

## Overview

Nexora is a lightweight desktop Dynamic Island built natively for Windows in C# and WPF (`.NET 10`). Desktop workflows often scatter music controls, volume, system metrics, scratchpads, and AI tools across separate windows; Nexora consolidates them into a single top-of-screen capsule that morphs smoothly and expands one focused module at a time. It is built for Windows everyday users, students, and developers who want fast desktop utilities without Electron bloat, accounts, or telemetry. Disabled modules construct zero background providers or timers, and all notes, tasks, and preferences stay local on your machine.

---

## Preview

- **Live Website & Interactive Browser Demo:** [https://nexora-jash2517.vercel.app/](https://nexora-jash2517.vercel.app/)
- **Compiled Windows Releases:** [GitHub Releases (`Nexora-Setup-x64.exe` & `Nexora-Portable-x64.zip`)](https://github.com/jash2517/nexora/releases)

> **Windows SmartScreen Note:** `v1.0.0` binaries are unsigned open-source builds. If Windows Defender SmartScreen prompts on first launch, choose **More info → Run anyway**, or verify hashes against `SHA256SUMS.txt`.

---

## Key Features

- **Live Media Capsule (`F01`):** Event-driven Windows SMTC playback controls, album art, and real-time compact pill track updates without clicking to refresh.
- **Volume & System Stats (`F03`, `F04`):** Shared Core Audio output volume/mute slider plus live CPU, memory, battery, and network telemetry.
- **Quick Notes (`F10`):** Local scratchpad with `500 ms` debounced atomic saves and caret/draft preservation across page switches.
- **On-Demand Utilities & Productivity (`F06`, `F08`, `F09`, `F11`, `F13`, `F14`):** Explicit pixel Color Picker, File Tray with local QR code LAN share, privacy-aware Clipboard history, wall-clock Pomodoro timer, Tasks & Reminders, and Habits & Water tracker.
- **BYOK & Local AI Assistant (`F16`):** Disconnected by default; supports Groq (`llama-3.3-70b-versatile`) and Gemini via encrypted Windows DPAPI Vault, or offline Local Llama (`llama3.3:70b`) via Ollama.
- **Opt-In Developer Mode (`F17`, `F19`):** Strict opt-in gate unlocking AI Usage Monitor and read-only Mini Developer Dashboard (Git branch/status and loopback port health checks).
- **Theming, Layout & Browser Safety (`F20`):** Instant-apply `Solid`, `Frosted`, and `Hybrid` materials, built-in `Obsidian`, `Emerald Mint`, `Sunset Amber`, and `Crimson Rose` themes, drag/arrow page layout editor, and optional automatic hiding when browsing Chrome, Edge, Brave, or Firefox tabs.

---

## Tech Stack

- **Desktop Frontend:** WPF (`XAML`, `PerMonitorV2` DPI, `UseWindowsForms` NotifyIcon tray integration) targeting `net10.0-windows10.0.19041.0`
- **Core Logic & Persistence:** C# / `.NET 10` (`Nexora.Core` with pure reducers, lifecycle manager, and atomic JSON storage)
- **Windows Integrations:** Windows SMTC (`GlobalSystemMediaTransportControlsSessionManager`), Core Audio (`IMMDevice` / `IAudioEndpointVolume`), Win32 HWND interop, `WM_CLIPBOARDUPDATE`, and Windows DPAPI (`CryptProtectData`)
- **AI / APIs:** `HttpClient` SSE/NDJSON streaming for Groq, Gemini, and Ollama loopback (`http://127.0.0.1:11434`)
- **Website:** Astro (`^5.1.0`), `Lenis` smooth scrolling, HTML5 `<canvas>`, deployed for static hosting
- **Testing & Packaging:** `xUnit` (`2.9.3`), `Microsoft.NET.Test.Sdk` (`17.14.1`), Node snapshot verifier (`check-snapshots.mjs`), and Inno Setup 6 (`nexora.iss`)

---

## Getting Started

### Prerequisites

- **End users:** Windows 10 or Windows 11 (`x64`). Download `Nexora-Setup-x64.exe` (per-user install, no admin rights needed) or `Nexora-Portable-x64.zip` from [Releases](https://github.com/jash2517/nexora/releases).
- **Developers building from source:**
  - `.NET 10 SDK`
  - `Node.js` (for snapshot verification and `website/`)
  - `Inno Setup 6` (optional, required only for compiling `Nexora-Setup-x64.exe`)

### Build & Run Locally

1. **Clone the repository**
   ```powershell
   git clone https://github.com/jash2517/nexora.git
   cd nexora
   ```

2. **Environment variables**
   - No `.env` file or environment variables are required. Optional AI API keys are entered directly in **Nexora Settings → AI Assistant** and stored locally in Windows DPAPI encrypted storage.

3. **Build and run tests**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\windows\build.ps1 -Configuration Release
   powershell -ExecutionPolicy Bypass -File .\scripts\windows\test.ps1 -Configuration Release
   ```

4. **Launch the desktop application**
   ```powershell
   dotnet run --project .\src\windows\Nexora.Desktop\Nexora.Desktop.csproj -c Release
   ```

5. **Run the interactive smoke test or package installers (optional)**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\windows\smoke.ps1 -Configuration Release
   powershell -ExecutionPolicy Bypass -File .\scripts\windows\package.ps1 -Version 1.0.0
   ```

6. **Run the landing website locally (optional)**
   ```powershell
   cd website
   npm install
   npm run dev
   ```

---

## Project Structure

```text
nexora/
├── src/windows/
│   ├── Nexora.Core/            # Pure .NET 10 models, reducers, lifecycle, storage, AI/LAN core
│   ├── Nexora.Desktop/         # WPF Dynamic Island shell, Settings window, modules, Win32 providers
│   ├── Nexora.Core.Tests/      # xUnit contract, lifecycle, security, and streaming tests
│   └── Nexora.Windows.Tests/   # STA shell, Settings, and DPAPI vault integration tests
├── spec/                       # Canonical feature registry, control IDs, schemas, CLI flags
├── tests/fixtures/             # Shared JSON contract fixtures for reducers and persistence
├── scripts/                    # PowerShell build/test/smoke/benchmark/package scripts & icon generator
├── installer/                  # App icon assets and Inno Setup script (windows/nexora.iss)
├── website/                    # Astro landing page and interactive browser island demo
├── .github/workflows/          # Windows CI verification and v* tag Release automation
├── docs/nexora/                # Architecture specs, privacy commitments, QA report, and release notes
├── LICENSE                     # MIT License
└── THIRD_PARTY_NOTICES.md      # Runtime and dependency attributions
```

---

## How It Works

```text
[Windows OS Events: SMTC / Core Audio / Win32 / Clipboard]
                         │
                         ▼
       [Nexora.Desktop Modules & Shared Leases]
        (started only when enabled; disposed cleanly on Off)
                         │
                         ▼
   [Nexora.Core Lifecycle, Arbiters & Geometry Reducers]
                         │
        ┌────────────────┴────────────────┐
        ▼                                 ▼
[IslandWindow (WPF)]             [SettingsWindow + Atomic Store]
Single visible page +            Instant apply, undo/redo, &
live compact pill updates        DPAPI Vault (%APPDATA%\Nexora)
```

- **Strict Composition:** `App.xaml.cs` registers only the `13` approved module factories defined in `FeatureCatalog`. Disabled modules are never constructed, and turning a module off cancels active workers/listeners immediately.
- **Deterministic Navigation & Geometry:** `IslandWindow` animates a single clipped central viewport between pages while keeping the Settings gear and navigation strip fixed in place.

---

## Future Improvements

- **OS Startup Integration:** Wire `LaunchAtLogin` in `Models.cs` to an actual Windows `CurrentVersion\Run` registry toggle inside General Settings.
- **Global Keyboard Shortcut:** Add system-wide `RegisterHotKey` support so users can summon or toggle the island regardless of window focus.
- **Live Update Checker:** Connect the existing `UpdateManifestValidator` and `UpdateChoice` setting to fetch and verify signed GitHub Release manifests.
- **Authenticode Code Signing:** Sign release executables (`Nexora-Setup-x64.exe` and `Nexora.exe`) to eliminate Windows SmartScreen warnings.

---

## Author & License

- **Author:** [jash2517](https://github.com/jash2517)
- **Repository:** [https://github.com/jash2517/nexora](https://github.com/jash2517/nexora)
- **License:** [MIT License](LICENSE) — see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for runtime attributions.
