# Nexora 1.0 — Project context and decision record

**Status:** user-approved product scope, 13 December 2026. This pack supersedes the draft Nexora documentation. It is a build specification, not a report of completed implementation.

## Product identity

Nexora — Your island. Your rules. A free, open-source native desktop island for Windows. Beautiful by default, personal by design. It lives at the top of the screen and gives quick access to media, utilities, productivity, optional AI and developer tools. Full-sized native Settings is the personalization center. Name approved by the user; trademark, package-name and domain availability are not verified.

## Greenfield implementation mandate

This edition is the complete standalone source of product requirements. Start with an empty implementation repository. There is no application source, prior commit, framework scaffold, existing test suite, asset library, external reference repository or hidden dependency required to follow this pack. All approved capabilities need fresh implementation; only the behavioral Quick Notes example in REFERENCE_FEATURE.md is supplied as a teaching/reference pattern, not a dependency or copied implementation. Preserve native Windows architecture (C#/.NET/WPF) and define all classes, projects, registrations, integrations and build scripts in this repository. Use independent assets and properly licensed dependencies; record provenance. Do not import code from other products to accelerate this build. Do not claim the application is already implemented.

Start with contracts and test fixtures, then the native Windows shell and a real Quick Notes vertical slice. Treat integrations as adapter work, not assumptions. Verify public OS APIs, current official service documentation, SDK compatibility and license terms as implementation proceeds. Windows 10/11 x64 is the target support platform (updated per user decision on 16 December 2026 to focus exclusively on Windows).

## Approved decision ledger

| Round | Binding decision |
|---|---|
| 1 | Keep Stats, Media, Clipboard, AI Usage Monitor, Notes, File Tray, Notifications, Volume, Headphones, Pomodoro, Color Picker; improve Coding Agents; replace GitHub graph with Mini Developer Dashboard; remove Taildrop, Capture Status, Scheduled Tasks, Weather, Universal Search, Terminal. Calculator left open, then rejected in Round 2. |
| 2 | Add Quick Control Centre, Calendar & Agenda, Tasks & Reminders, Nexora AI, Smart Clipboard, manual Workspace Profiles, Habit & Water Tracker. Reject all other proposals, including automatic context switching. Every nonessential feature independently configurable. Disabled means disabled. |
| 3 | Solid, frosted glass, hybrid and custom appearance choices; light/dark/custom themes; hover/click configurable; Windows floating or attached; fluid morphing; sidebar-style full native Settings window; minimal onboarding; drag reorder/resize; user-defined activity priority. |
| 4 | Solid black default; minimal idle indicator, active activities when available; instant apply with undo/reset; dedicated edit mode; fullscreen hide/compact/visible; single/multiple activity option; cloud plus local AI. |
| Amendment 1 | Five defaults: Media, Volume, System Stats, Quick Notes, Nexora AI. AI is visible but disconnected until user configures it. |
| Amendment 2 | **One feature page visible at a time, in a horizontal swipeable module sequence.** This supersedes earlier large dashboard/grid, Home card composition and widget grid editing. Keep dedicated edit mode as Module Layout Studio: drag reorder and resize the individual page within safe bounds, not a grid. |
| Amendment 3 | Fixed, conspicuous top-right Settings gear/label in every expanded page, outside slide region. One click opens full-sized native Settings. Minimal collapsed state remains; hover/open reveals gear. Alternative tray/menu-bar/hotkey access. |

## Scope at a glance

**Scope Update (16 December 2026):** Per user-approved trim, `F02`, `F05`, `F07`, `F12`, `F15`, and `F18` were removed, leaving **14 core capabilities** (`5` defaults + `8` optional/dev + always-on Settings), and Nexora 1.0 targets **Windows exclusively** (`C# / .NET 10 / WPF`).

MVP_FEATURES.md is the canonical inventory and IDs. DESIGN.md and UI_UX_CONTRACT.md are binding presentation/behavior requirements. PRD.md defines user outcomes; SYSTEM_ARCHITECTURE.md and TECH_STACK.md define implementation; IMPLEMENTATION_PLAN.md orders work; QA_ACCEPTANCE.md and SECURITY_RELEASE.md gate release; AGENTS.md governs changes.

## Scope exclusions (negative requirements, not backlog)

No calculator, synchronized lyrics, GitHub contribution graph, Taildrop, standalone capture status, OS scheduled-task manager, weather, universal search, embedded terminal, download tracking, screenshot/OCR, Nexora Sense, automatic profiles, native OS notification aggregation, smart file conversion, focus analytics, world clock, universal launcher, workflow automation, or widget marketplace/runtime extension host. Settings-only search, local Git status, application-specific file/clipboard filters, task reminders, screen color sampling, explicit AI input and user-created profiles are allowed because they are approved capabilities. Do not resurrect a removed module under another name. Fullscreen safety and shared OS helpers are infrastructure, not extra features.

## Implementation decisions and limitations

Stable feature IDs, data schemas, gesture thresholds, performance budgets, default ordering and provider choices are engineering proposals. Native media access, device battery/temperature, and OS controls vary by Windows version. Use supported public APIs, honest unavailable states and shared contract fixtures. The feature scope can change only with explicit user approval. Read BUILD_PROMPT.md and AGENTS.md before scaffolding.
