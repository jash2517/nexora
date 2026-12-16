# Nexora v1.0.0 — Release Notes

**Your island. Your rules.**  
Nexora is a free, open-source (MIT) native Dynamic Island for Windows (Windows 10/11 x64) built from scratch in **C# / .NET 10 / WPF**.

## Downloads
- **Windows Installer:** `Nexora-Setup-x64.exe` — Per-user native installer (`%LOCALAPPDATA%\Programs\Nexora`), Start Menu shortcut, clean uninstaller (self-contained .NET runtime bundled).
- **Windows Portable:** `Nexora-Portable-x64.zip` — Extract and run `Nexora.exe` directly with zero installation.
- **Checksums:** Verify archive integrity with `SHA256SUMS.txt`.

## Included Capabilities (14 Core Capabilities: 5 Default + 8 Optional + Settings)
- **Default Active Modules (5):**
  1. **Media (`F01`)** — Native Windows SMTC playback controls, live compact song updates & artwork
  2. **Volume (`F03`)** — Output volume & mute via shared Windows Core Audio lease
  3. **System Stats (`F04`)** — CPU, memory, battery, & network throughput
  4. **Quick Notes (`F10`)** — 500 ms debounced atomic local scratchpad
  5. **AI Assistant (`F16`)** — Disconnected by default; choose **BYOK Cloud (Groq / Gemini)** or **Local Llama (Ollama)** with Llama 3.3 70B defaults (`llama-3.3-70b-versatile` / `llama3.3:70b`) and one-tap model presets
- **Optional Utilities & Productivity (6):**
  - **Color Picker (`F06`)**, **File Tray + QR LAN Share (`F08`)**, **Clipboard Manager (`F09`)**, **Pomodoro Timer (`F11`)**, **Tasks & Reminders (`F13`)**, **Habits & Water (`F14`)**
- **Opt-In Developer Mode (2):**
  - **AI Usage Monitor (`F17`)**, **Mini Developer Dashboard (`F19`)**
- **Always-Available Shell Core (`F20`):**
  - **Nexora Settings** (fixed Settings gear on every module page and zero-module state, Appearance & Island Studio with Obsidian, Emerald Mint, Sunset Amber, and Crimson Rose themes, Module Layout Studio, Workspaces, Backup/Restore, optional Hide When Browsing Tabs toggle)

## Installation & Uninstall Notes
- **Windows Setup:** Double-click `Nexora-Setup-x64.exe` -> Follow prompt (no Administrator password required) -> Launch Nexora. Uninstall anytime via Windows Installed Apps or Start Menu.
- **Windows Portable:** Unzip `Nexora-Portable-x64.zip` -> Double-click `Nexora.exe`. Pass `--data-dir .\data` if you want settings stored next to the executable.

## Privacy & License
- Read [PRIVACY.md](PRIVACY.md), [LICENSE](../../LICENSE), and [THIRD_PARTY_NOTICES.md](../../THIRD_PARTY_NOTICES.md).
