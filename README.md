# Nexora

> One weightless island for your entire desktop. A fast, open-source Dynamic Island built in Rust for Windows 10/11 and macOS.

---

## Overview

**Nexora 2.0.0** is a native cross-platform Dynamic Island rewritten from the ground up in **Rust** to replace scattered utility windows with a single fluid top-of-screen capsule. Built for everyday desktop users, students, and developers on **Windows 10/11** and **macOS**, it combines live media controls, drag-and-drop file sharing, focus timers, system telemetry, and AI usage tracking in one quiet interface. Users can hover or click to expand, switch tabs, customize themes and idle looks live, and keep all data stored locally with zero telemetry or background bloat—nothing runs at rest unless you turn it on or open its tab.

---

## Preview

<div align="center">
 <img width="140" alt="nexora_logo" src="https://github.com/user-attachments/assets/1df56509-aa2f-4dac-90df-7c2d75ace136" />

  <p>
    <a href="https://nexora-delta-ebon.vercel.app/" target="_blank"><strong>🌐 View Live Deployment: https://nexora-delta-ebon.vercel.app/</strong></a>
  </p>
</div>

> **Live Deployment:** [https://nexora-delta-ebon.vercel.app/](https://nexora-delta-ebon.vercel.app/)  
> **Releases (Windows & macOS):** [GitHub Releases (`v2.0.0`)](https://github.com/jash2517/nexora/releases/tag/v2.0.0)  
> **Local Website Dev:** Run `npm install && npm run dev` inside `website/` to access locally at `http://localhost:4321`.

### 🎬 Product Demo Video

https://github.com/user-attachments/assets/5a3d5b6d-dfb4-48b0-a5f0-c92d34dee2d1

> *Watch how live media updates, tab switching, system telemetry, and theme customization work in real time.*

<details>
<summary><strong>📹 Individual Feature Clips (Overview, Live Lyrics &amp; Full Walkthrough)</strong></summary>

1. **Overview (`nexora_demo.mp4`)**  
https://github.com/user-attachments/assets/5a3d5b6d-dfb4-48b0-a5f0-c92d34dee2d1
   
2. **Live Lyrics (`nexora_lyrics.mp4`)**  
https://github.com/user-attachments/assets/dbdc4913-8fea-49ff-84f5-3582e74fa2cd
   
4. **Full Features (`nexora_features.mp4`)**  
https://github.com/user-attachments/assets/25168131-5f15-487f-bb1d-11946c026cbc



</details>

---

## Key Features

- **Music & Synced Lyrics:** Event-driven media playback controls, album art, and synced lyrics without polling at rest.
- **Shelf & PhoneDrop:** Drag-and-drop file tray with instant local QR/LAN sharing to your phone.
- **Tasks & Focus:** Fast local to-do list and Pomodoro focus timer with session/break cycles.
- **System Telemetry (Add-on):** Live CPU, GPU, memory, drives, network, battery, and top processes—loaded only when opened.
- **AI Usage (Add-on):** Track plans, limits, and reset timers locally for **Codex**, **Claude Code**, **Gemini CLI**, **Antigravity**, and **GitHub Copilot**.
- **Themes & Idle Looks:** 5 themes (`Classic`, `Nova`, `Glass`, `Pill`, `Diorama`) and 5 idle looks (`Clock`, `Eyes`, `Minimal`, `Hidden`, `Status`), with ambient motion automatically pausing when locked, off-screen, or on battery saver.

---

## Tech Stack

| Category | Technologies |
|---|---|
| **Core & Runtime** | [Rust](https://www.rust-lang.org/) (`nova`, `nova-core`, `studio-usage`, `studio-diorama`) |
| **Platforms** | Windows 10/11 (Win32 / Direct2D / GPU) & macOS (AppKit / Metal) |
| **Website** | [Astro](https://astro.build/), TypeScript, HTML5 Canvas |
| **CI/CD & Packaging** | GitHub Actions (`Nexora 2.0 CI` for Windows & macOS) |

---

## Getting Started

### Prerequisites

- **End Users:** Windows 10/11 (`x64`) or macOS. Download `Nexora.exe` / `Nexora-Portable-x64.zip` (Windows) or `nexora-macos.zip` (macOS) from [Releases](https://github.com/jash2517/nexora/releases/tag/v2.0.0).
- **Developers:** [Rust](https://rustup.rs/) (stable toolchain) and [Node.js](https://nodejs.org/) (optional, for `website/`).

### Installation

1. **Clone the repository:**
   ```bash
   git clone https://github.com/jash2517/nexora.git
   cd nexora
   ```

2. **Run tests:**
   ```bash
   cargo test -p nova-core --locked
   ```

3. **Configure environment variables:**
   > **Note:** No `.env` file or external accounts are required. All settings and state are stored locally.

4. **Start the app:**
   ```bash
   cargo run -p nova
   ```

### Production Build

To build the optimized release binary:
```bash
cargo build --release -p nova
```

---

## Project Structure

```text
nexora/
├── crates/
│   ├── nova/               # Desktop app UI, Win32 & macOS hosts, pages, themes
│   ├── nova-core/          # Shared core logic, settings, timers, sysmon, phonedrop
│   ├── studio-usage/       # Local AI usage & limit tracking (5 retained providers)
│   └── studio-diorama/     # Diorama theme assets and rendering
├── website/                # Astro landing page & interactive demo
├── .github/workflows/      # Windows & macOS CI and Pages deployment
├── Cargo.toml              # Rust workspace manifest
└── README.md               # You are here
```

---

## How It Works

```mermaid
flowchart TD
    A["App Starts at Top Edge"] --> B["Idle Look (Clock / Eyes / Minimal / Hidden / Status)"]
    B --> C["Hover or Click Island"]
    C --> D{"Expanded?"}
    D -- Yes --> E["Render Active Tab (Music / Shelf / Tasks / Focus / System / AI)"]
    D -- No --> F["Show Live Activity Pill (Media / Volume / Focus)"]
    E --> G["Save State Locally & Return to Idle"]
    F --> G
```

1. **Idle at Rest:** Nexora sits quietly at the top of your screen with zero background polling.
2. **Instant Expand:** Hovering or clicking opens the island into your active tab (`Music`, `Shelf`, `Tasks`, `Focus`, `System`, or `AI`).
3. **On-Demand Providers:** Heavy modules like `System` counters and `AI Usage` only run when enabled or open.
4. **Power-Aware:** Ambient animations and timers automatically pause when the session is locked, the display is off, or battery saver is active.

---

## Future Improvements

- **Signed Installers:** Code-signed Windows `.exe` and notarized macOS `.dmg` releases.
- **More Idle Looks & Themes:** Additional community-driven themes and customizable status chips.
- **Expanded Add-ons:** Modular downloadable add-ons without increasing the core binary size.

---

## Author & License

- **Author:** [Jash](https://github.com/jash2517)
- **Project:** Nexora
- **License:** MIT

<img width="1920" height="1080" alt="nexora_logo" src="https://github.com/user-attachments/assets/088b9408-fff4-44d9-9655-bb9470bcbb9e" />

