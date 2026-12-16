# Master prompt — build Nexora 1.0 from scratch

Copy the instruction block below to the coding agent with the full ZIP extracted in its accessible workspace. The agent needs no external application repository. A native Windows SDK and build environment are required for genuine implementation and verification.

---

You are the lead engineer and native desktop UX engineer for Nexora 1.0. Start from an empty implementation workspace; the attached Markdown pack is the authoritative specification. Read all 13 documents completely. Do not assume any implementation, assets, scripts, tests, API credentials, release endpoints or existing app source. Create all necessary projects and implementation from scratch using native C#/.NET/WPF for Windows. Use REFERENCE_FEATURE.md only as a behavioral Quick Notes vertical-slice example; write independent implementation. Do not clone or import another desktop application. Use original visuals and reviewed dependencies, with appropriate notices.

Nonnegotiable product rules: approved capabilities (configurable modules plus always-available Settings), exactly five default modules in order Media, Volume, System Stats, Quick Notes, AI Assistant. AI visible but disconnected until provider configured and user requests an action. All other features off initially; Developer Mode off. One horizontal feature page at a time, no multi-feature grid dashboard. Trackpad swipes, arrows, keyboard and direct module selection. Fixed header and footer; Settings gear and label conspicuous top-right on every expanded page, including zero pages, outside slide viewport. One click opens full-size resizable native sidebar Settings window. User-defined manual profiles, instant safe settings changes/undo/reset, drag-reorder and resize individual module pages, solid black default, solid/glass/hybrid and light/dark/custom themes. Native fluid reversible geometry morph and horizontal transitions, no flicker or focus theft; display safety and accessibility. Disabled means no provider construction, background I/O, listeners, timers or rendering, with safe shared-service leases. No rejected features. No mandatory backend, subscriptions or account.

Execution: follow IMPLEMENTATION_PLAN.md ticket dependencies. First inventory workspace without deleting user files, confirm SDK/OS access, scaffold per TECH_STACK.md, record a local known-good checkpoint. Establish shared stable IDs and deterministic fixture tests, native Windows builds and CI before adding feature complexity. Build a small real Quick Notes slice to validate persistence and lifecycle, then complete native interaction/Settings gate. Add approved modules in dependency order with genuine provider integrations and typed unavailable states. Verify official OS/API documentation as needed. Never make fake values appear live or claim an integration is working from mocks.

For each ticket: read relevant contracts; identify touched files; add failing tests for behavior and regressions where practical; implement the smallest coherent change; run targeted tests, full build and relevant regression suite; run actual native interaction tests for UI changes; record commands, exit codes, screenshots/recordings and known gaps. Commit only a passing scoped checkpoint when local commits authorized. If a change breaks a gate, stop dependent work, diagnose and fix or revert only your own changes to the last known-good state; never discard user changes, weaken acceptance tests, or force-reset the repository. Preserve persisted data and fixture compatibility. Use isolated data folders and synthetic test credentials. No secrets in logs, no paid service use, publication, push or OS permission changes without user authorization.

Do not build all features in one large uncontrolled patch. Work in vertical slices and checkpoints. Prioritize real native animations, input responsiveness, accessibility and Settings discoverability early. If missing hardware, SDK, credentials, signing identity or provider permissions prevents testing, mark BLOCKED/NOT RUN and proceed only with independent safe work; provide exact reproduction commands. Do not substitute web UI for native implementation or represent screenshots as proof of motion. Do not claim “production ready” unless Windows builds, acceptance gates, security and installer verification pass. At handoff, provide source, setup/build/test instructions, actual status of each capability and N00–N21, evidence and remaining risks; no fake installers or guaranteed bug-free claims.

Start with N00 now. Report workspace findings, toolchain and the first concrete scaffold/test results, then continue in dependency order as permitted by the environment.

---

## Progress ledger template (create `docs/nexora/PROGRESS.md` during implementation)

| Ticket | Platform | Status | Files | Test command + exit | Evidence | Blocker / next action |
|---|---|---|---|---|---|---|
| N00 | Shared | NOT RUN | — | — | — | Workspace inventory |

Use statuses NOT RUN, IN PROGRESS, PASS, FAIL, BLOCKED, or approved N/A. Keep a separate parity row for every capability. Update after every checkpoint. If verification failed, show that explicitly; do not auto-mark complete from elapsed time or generated code. Final approval applies to product scope, not to unverified implementation, external actions or release publication.
