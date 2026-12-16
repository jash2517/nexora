# Nexora 1.0 — Greenfield stack and bootstrap

## Decisions and support targets

Native code only for the Windows desktop shell: .NET 10 SDK, C# WPF/XAML targeting `net10.0-windows10.0.19041.0`, x64, Windows 10/11 supported target. Core targets `net10.0` without native UI dependencies. No Electron, React Native, WebView shell, mandatory backend or shared cross-language UI runtime. Git; GitHub Actions Windows runner. Website late in project: Astro with supported Node LTS pinned at implementation.

| Layer | Windows |
|---|---|
| UI | WPF Window, XAML templates, native controls, animation transforms and clip geometry |
| State | INotifyPropertyChanged, immutable snapshots, Dispatcher |
| Placement | Win32 HWND, monitor/DPI/work-area APIs, hit test and fullscreen heuristics |
| Storage | System.Text.Json, atomic replace, secure ACL |
| Credentials | Windows Credential Manager/DPAPI |
| Media | GlobalSystemMediaTransportControlsSessionManager where supported, capability flags |
| Audio | Core Audio endpoint APIs (IMMDevice, IAudioEndpointVolume) |
| Stats | GetSystemTimes/PDH, memory APIs, power status and supported GPU counters |
| Clipboard | WM_CLIPBOARDUPDATE, bounded clipboard reads |
| Color picker | Explicit screen-pixel sampling, no recurring capture |
| AI | HttpClient streaming |
| LAN | Reviewed bounded local HTTP server |
| Local IPC | Named pipes current-user ACL |
| Developer | ProcessStartInfo.ArgumentList, loopback TCP/HTTP |
| Testing | xUnit + native integration/smoke runner |

Verify public APIs and API versions against official documentation when implementing; no reliance on undocumented private system frameworks. Use narrowly scoped adapter interfaces to replace unsupported calls. Groq/Gemini BYOK and Ollama local are initial targets; provider contracts in SYSTEM_ARCHITECTURE. Calendar external OAuth read-only with own registered client, no embedded client secrets. No provider traffic before consent. No automatic local model installation. Dependencies reviewed for license, maintenance, supply-chain and performance. Prefer native libraries; pin packages and commit lockfiles.

## Bootstrap from an empty workspace

The commands below are proposed first-session steps, not a script that has already run. Create files and directories before referencing them. Do not overwrite any existing user files. Put AGENTS.md at repo root and all pack docs in `docs/nexora/` (root copy may be identical). `git init` only if needed. Record tool output and commit a local known-good checkpoint after each successful gate.

### Windows (PowerShell on actual Windows)

Install .NET 10 SDK and Visual Studio with .NET desktop development if needed. Confirm `dotnet --info` and Windows SDK. From root:

```powershell
New-Item -ItemType Directory -Force src/windows | Out-Null
Set-Location src/windows
dotnet new sln -n Nexora
dotnet new classlib -n Nexora.Core -f net10.0
dotnet new wpf -n Nexora.Desktop -f net10.0
dotnet new xunit -n Nexora.Core.Tests -f net10.0
dotnet new xunit -n Nexora.Windows.Tests -f net10.0
# Set Windows test TargetFramework to the same Windows TFM as desktop.
# Verify WPF template has UseWPF=true and the required Windows TFM.
$solution = (Get-ChildItem Nexora.sln* | Select-Object -First 1).FullName
dotnet sln $solution add Nexora.Core/Nexora.Core.csproj Nexora.Desktop/Nexora.Desktop.csproj Nexora.Core.Tests/Nexora.Core.Tests.csproj Nexora.Windows.Tests/Nexora.Windows.Tests.csproj
dotnet add Nexora.Desktop/Nexora.Desktop.csproj reference Nexora.Core/Nexora.Core.csproj
dotnet add Nexora.Core.Tests/Nexora.Core.Tests.csproj reference Nexora.Core/Nexora.Core.csproj
dotnet add Nexora.Windows.Tests/Nexora.Windows.Tests.csproj reference Nexora.Desktop/Nexora.Desktop.csproj
dotnet restore $solution
dotnet build $solution -c Debug
dotnet test $solution -c Debug --no-build
dotnet run --project Nexora.Desktop
```

If template flags differ, use `dotnet new wpf --help`, record the exact validated command and adjust without changing architecture. Use an STA/Dispatcher harness for native UI tests; ordinary pure unit tests must not instantiate real OS windows. Set Windows manifest for per-monitor v2 DPI. Create scripts `scripts/windows/build.ps1`, `test.ps1`, `smoke.ps1`, `package.ps1`; use resolved solution name, fail on nonzero exit, isolate data directory. Use `dotnet publish ... -c Release -r win-x64` only after build target/runtime verified; choose installer packaging and signing in N21. Interactive launch must happen in user desktop session, not a headless service.

## Shared verification tooling

Implement `--data-dir`, `--instance-id`, `--demo`, `--snapshot <dir>`, `--smoke-test <dir>`, `--measure` deliberately. Demo mode uses synthetic providers, never real services; default application uses real providers or typed unavailable. Unique test data roots and IPC paths, no provider credentials or updates. Create JSON fixtures under `tests/fixtures/` and verify with `Nexora.Core.Tests`. CI: Windows restore/build/test independently; aggregate build gate fails if required job fails or is unexpectedly skipped. Linux may lint JSON/docs only. Manual native evidence remains mandatory. Document exact commands in repo README after successful execution. Website `npm ci` and `npm run build` only once package manifest and lockfile exist.

## Release and constraints

Measure real CPU/memory/animation metrics on Windows. Record supported hardware, architecture, OS versions, refresh rates, scaling and permissions. No synthetic success data or unsupported device claims. Code signing and external services may cost money; ask before purchase or publication. Keep credentials out of commits and config exports. Release artifacts require real verification before release.
