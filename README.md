# Nexora

> A free, open-source native Dynamic Island for Windows 10 & 11 — consolidating media, audio, system stats, quick notes, productivity tools, and optional AI at the top of your screen.

---

## Overview

**Nexora** is a native Windows desktop Dynamic Island built in C# and WPF (`.NET 10`) to replace scattered utility windows with a single fluid top-of-screen capsule. Built for everyday Windows users, students, and developers, it combines live media controls, Core Audio volume, system telemetry, and a local scratchpad with optional productivity and developer tools. Users can swipe or click horizontally through one focused module at a time, customize materials and accent themes live, and keep all data stored locally with zero telemetry or accounts. Disabled modules construct zero background providers, and the app runs out of the box with no external dependencies.

---

## Preview

<div align="center">
  <img src="installer/assets/nexora-logo.png" alt="Nexora Logo" width="120" />
  <p>
    <a href="https://nexora-delta-ebon.vercel.app/" target="_blank"><strong>🌐 View Live Website & Interactive Demo: https://nexora-delta-ebon.vercel.app/</strong></a>
  </p>
</div>

> **Live Website:** [https://nexora-delta-ebon.vercel.app/](https://nexora-delta-ebon.vercel.app/)  
> **Windows Releases:** [GitHub Releases (`Nexora-Setup-x64.exe` & `Nexora-Portable-x64.zip`)](https://github.com/jash2517/nexora/releases)  
> **Local Website Dev:** Run `npm install && npm run dev` inside `website/` to preview at `http://localhost:4321`.

### 🎬 Product Demo Video

<!-- Paste your demo video link or embed path here once recorded -->
*Demo video coming soon — paste your recording link here.*

> *Watch how live media updates, horizontal module switching, Quick Notes, and theme customization work in real time.*

---

## Key Features

### Default Modules (Enabled Out of the Box)
- **Media (`F01`):** Event-driven Windows SMTC playback controls, album art, and live compact pill song updates without clicking.
- **Volume (`F03`):** Output volume slider and mute toggle via shared Windows Core Audio lease.
- **System Stats (`F04`):** Live CPU, memory, battery, and network throughput telemetry.
- **Quick Notes (`F10`):** Local scratchpad with `500 ms` debounced atomic saves and draft/caret preservation.
- **AI Assistant (`F16`):** Disconnected by default; supports BYOK Cloud (Groq `llama-3.3-70b-versatile` / Gemini via Windows DPAPI Vault) or offline Local Llama (`llama3.3:70b`) via Ollama.

### Optional Utilities & Productivity (Enable Anytime in Settings)
- **Color Picker (`F06`):** Explicit screen pixel sampler with hex copy and recent swatches.
- **File Tray + QR LAN Share (`F08`):** Drag-and-drop file tray with ephemeral token-protected local Wi-Fi QR sharing.
- **Clipboard Manager (`F09`):** Privacy-aware clipboard history with deduplication and pinned snippets.
- **Pomodoro Timer (`F11`):** Wall-clock focus timer with sleep/wake reconciliation.
- **Tasks & Reminders (`F13`):** Local task list with recurrence and internal reminders.
- **Habits & Water (`F14`):** Daily hydration goal and custom habit tracker.

### Opt-In Developer Mode & Shell Core
- **AI Usage Monitor (`F17`) & Mini Dev Dashboard (`F19`):** Strictly gated behind Developer Mode; read-only Git status and loopback port health checks.
- **Nexora Settings (`F20`):** Always-accessible sidebar Settings with `Solid`, `Frosted`, and `Hybrid` materials, `Obsidian`, `Emerald Mint`, `Sunset Amber`, and `Crimson Rose` themes, drag/arrow layout studio, and an optional **Hide When Browsing Tabs** toggle for Chrome/Edge/Brave/Firefox.

---

## Tech Stack

| Category | Technologies |
|---|---|
| **Framework & Runtime** | [.NET 10](https://dotnet.microsoft.com/), [WPF (`net10.0-windows10.0.19041.0`)](https://learn.microsoft.com/dotnet/desktop/wpf/), [Astro (`^5.1.0`)](https://astro.build/) (website) |
| **Language** | C# (`Nexora.Core`, `Nexora.Desktop`), TypeScript / HTML5 Canvas (website) |
| **OS & Storage** | Win32 HWND interop, Windows SMTC, Core Audio, Windows DPAPI (`CryptProtectData`), atomic JSON in `%APPDATA%\Nexora` |
| **Styling & UI** | Custom WPF XAML (`NexoraDesignSystem.xaml`, `PerMonitorV2` DPI), `Lenis` smooth scrolling (website) |
| **Other Tools** | `xUnit` (`2.9.3`), Inno Setup 6 (`nexora.iss`), GitHub Actions CI/Release |

---

## Getting Started

### Prerequisites

- **End Users:** Windows 10 or Windows 11 (`x64`). No `.NET` runtime installation required (`Nexora-Setup-x64.exe` and `Nexora-Portable-x64.zip` are self-contained).
- **Developers:** `.NET 10 SDK`, `Node.js` (for snapshot checks and `website/`), and `Inno Setup 6` (optional, for building `Nexora-Setup-x64.exe`).

> **Windows SmartScreen Note:** `v1.0.0` binaries are unsigned open-source builds. If Windows Defender SmartScreen prompts on first launch, click **More info → Run anyway**, or verify your download against `SHA256SUMS.txt`.

### Installation (End Users)

- **Installer:** Download `Nexora-Setup-x64.exe` from [Releases](https://github.com/jash2517/nexora/releases) and run it (per-user install, no administrator password required).
- **Portable:** Download `Nexora-Portable-x64.zip`, extract, and run `Nexora.exe` (pass `--data-dir .\data` to keep settings portable).

### Build & Run from Source (Developers)

1. **Clone the repository:**
   ```powershell
   git clone https://github.com/jash2517/nexora.git
   cd nexora
   ```

2. **Configure environment variables:**
   > **Note:** No `.env` file or environment variables are needed. Optional AI API keys are entered in **Nexora Settings → AI Assistant** and encrypted locally with Windows DPAPI.

3. **Build and run tests:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\windows\build.ps1 -Configuration Release
   powershell -ExecutionPolicy Bypass -File .\scripts\windows\test.ps1 -Configuration Release
   ```

4. **Launch the desktop application:**
   ```powershell
   dotnet run --project .\src\windows\Nexora.Desktop\Nexora.Desktop.csproj -c Release
   ```

5. **Package installers (optional):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\windows\package.ps1 -Version 1.0.0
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
└── README.md                   # You are here
```

---

## How It Works

```mermaid
flowchart TD
    A["Windows OS Events (SMTC / Core Audio / Win32)"] --> B["Nexora.Desktop Modules (Enabled Only)"]
    B --> C["Nexora.Core Lifecycle & Activity Arbiter"]
    C --> D{"Shell State?"}
    D -- Collapsed --> E["Idle Pill + Live Compact Updates"]
    D -- Expanded --> F["Single Clipped Module + Fixed Settings Gear"]
    F --> G["Atomic Local Persistence (%APPDATA%\\Nexora)"]
```

1. **Startup & Composition:** `App.xaml.cs` registers only the `13` approved module factories from `FeatureCatalog`; disabled modules are never constructed.
2. **Live OS Sync:** Enabled modules subscribe to Windows OS events (SMTC media, Core Audio, clipboard) and publish compact activities through `ModuleLifecycleManager`.
3. **Fluid Shell & Navigation:** `IslandWindow` animates a single clipped viewport horizontally between modules while keeping the Settings gear and navigation strip fixed.
4. **Local-First Persistence:** Settings, Quick Notes, and tasks save atomically to `%APPDATA%\Nexora`, and optional BYOK keys stay encrypted in Windows DPAPI.

---

## Future Improvements

- **OS Startup Integration:** Wire `LaunchAtLogin` in `Models.cs` to an actual Windows `CurrentVersion\Run` registry toggle inside General Settings.
- **Global Keyboard Shortcut:** Add system-wide `RegisterHotKey` support to summon or toggle the island from any window.
- **Live Update Checker:** Connect `UpdateManifestValidator` and `UpdateChoice` to fetch and verify signed GitHub Release manifests.
- **Authenticode Code Signing:** Sign release executables (`Nexora-Setup-x64.exe` and `Nexora.exe`) to eliminate Windows SmartScreen warnings.

---

## Author & License

- **Author:** [jash2517](https://github.com/jash2517)
- **Project:** [Nexora](https://github.com/jash2517/nexora)
- **License:** [MIT License](LICENSE)
