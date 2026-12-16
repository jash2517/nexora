# Nexora 1.0 — Diagnostics, CLI Flags & Snapshot Contract

`Nexora.Desktop` (Windows) supports deterministic diagnostic CLI flags for isolated testing and evidence capture without touching real user data or performing outbound network traffic.

## Supported CLI Flags
- `--data-dir <path>`: Overrides the application data root (`%APPDATA%\Nexora` on Windows).
- `--instance-id <id>`: Isolates the single-instance lock / mutex / socket namespace so parallel test instances never collide.
- `--demo`: Activates deterministic in-memory demo providers for unimplemented/hardware-dependent modules; never used in normal user mode, never triggers network calls.
- `--snapshot <dir>`: Launches the shell/Settings cleanly in an isolated session, captures native UI state screenshots + accessibility/layout JSON reports into `<dir>`, and exits `0`.
- `--smoke-test <dir>`: Runs the native interactive smoke harness (expand, horizontal navigation across default pages, Quick Notes edit/save/restart check, Settings open/close, zero-page empty state check), writes `smoke-report.json` into `<dir>`, and exits `0` on pass.
- `--measure`: Outputs cold startup, idle resource footprint, and transition frame timing metrics in JSON.
- `--open-settings`: Opens or focuses the singleton Settings window immediately after launch.
