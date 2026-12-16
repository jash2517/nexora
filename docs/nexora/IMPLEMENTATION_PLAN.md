# Nexora 1.0 — Implementation plan and engineering tickets

Nexora 1.0 targets Windows (`C# / .NET 10 / WPF`). This is a dependency-ordered plan, not an estimate of delivery dates. Use native Windows runners and actual hardware early. No new features outside approved capabilities. Each ticket has a concrete output and exit gate; see AGENTS for reporting. User approval of scope is not permission to publish or use paid services.

## Milestone 0 — Greenfield foundation

| Ticket | Work | Depends | Exit criteria |
|---|---|---|---|
| N00 Workspace and contracts | Inventory workspace and preserve user files; create repository layout, shared schema/ID/default fixtures, decision/evidence ledger; confirm native SDK access. | — | No external source dependency; exact approved scope; reproducible toolchain record |
| N01 Native scaffold | Create Windows core/WPF/test projects, minimal window and Settings placeholder; implement build/test/smoke scripts and CI. | N00 | Minimal native Windows build, tests and interactive launches; missing toolchain marked BLOCKED |
| N02 Independent identity | Own executable, storage, mutex/IPC, icons and license; isolated test roots; updates/providers/hooks off. | N00,N01 | Independent identity, no unconsented network, no secrets; native smoke |
| N03 Registry and data foundation | Define exact approved descriptors, factory gates, schema v1, atomic stores, shared test cases, no excluded modules; initially synthetic providers in explicit demo mode only. | N01,N02 | Exact registry/defaults contract, zero excluded factories, persistence tests green |

## Milestone 1 — Shell, lifecycle and design (highest priority)

| Ticket | Work | Depends | Exit criteria |
|---|---|---|---|
| N04 Shared navigation contract | Write shared state, gesture, safe bounds, activity priority, page descriptors, control IDs and fixtures; design shell to consume registry not concrete module. | N03 | Pure tests for empty/selected/order/disable/priority; fixtures pass |
| N05 Live module lifecycle | Build live start/stop lifecycle. Owner scopes, cancel generation, leases, visibility, on/off/error state and rollback. | N04 | No disabled construction; repeated toggles no leaks; shared consumers continue; new lifecycle tests passing |
| N06 Native island shell | Stable anchored shell, fixed header/title/gear, fixed footer, one clipped page, collapsed indicator, safe bounds (floating/attached). No Home grid. | N04,N05 | Default pages navigable, zero-page empty gear; native screenshots and hit tests |
| N07 Motion and gesture engine | Interruptible continuous morph, horizontal slide/snap and gesture arbitration, keyboard/mouse/trackpad fallbacks, focus, reduced motion. | N06 | UI-01–04, UI-11–13 preliminary evidence; real trackpad and mouse, no flicker; tune before more modules |
| N08 Theme and display | Solid default, glass/hybrid/custom, native fallback, light/dark, contrast, radius/geometry/size, fullscreen modes, display recovery. | N06,N07 | Preset captures, mixed DPI/external safe area, no offscreen UI |
| N09 Settings and Studio | Native singleton sidebar/search, fixed Settings button accessible from all pages, tray/menu/hotkey, Island Studio preview, instant apply+undo/reset, safe geometry recovery. | N05,N06,N08 | Gear one-click across every available page; preview no side effects; persists; early real Notes slice with R01–R12 evidence where applicable; no restart except explicit OS constraint |
| N10 Module Layout Studio + profiles | Dedicated edit list drag reorder/resize, keyboard alternative, page visibility, profile CRUD/import/export/manual switching; no grid. | N04,N09 | Order/size persists; undo/reset; disabled filtering; profile cannot opt in to integrations |
| N11 Onboarding + activities | Minimal tour with gear highlight, five defaults, AI disconnected; activity ranking/single/multi, fullscreen and quiet policy, internal reminders vs optional notification history. | N06,N09,N10 | Fresh config exact; no unwanted prompts/network; deterministic simultaneous activities |

### Design gate before implementing additional modules

Review actual Windows screen captures and motion traces. Use explicit demo fixtures for provider views during early UI bring-up; demonstrate real Quick Notes persistence and lifecycle by this gate. Demo fixtures never ship as live data. Demonstrate open/reverse, rapid horizontal page changes, volume/seek conflict, settings during slide, reordering and theme changes, zero modules, and floating/attached mode. Run reference performance pass. If motion/focus/layout is not acceptable, fix now. Do not paper over by adding features or web UI.

## Milestone 2 — Native feature implementation

| Ticket | Work | Depends | Exit criteria |
|---|---|---|---|
| N12 Default utility pages | Finish and regression-test Quick Notes vertical slice begun during N05–N09, then implement Media, Volume and Stats native providers. Configure-only AI empty state until N17. | N11 | F01/F03/F04/F10 tests, no fake live data, stable default order; real Notes save/disable/restart evidence |
| N13 Optional native tools | Color Picker and Pomodoro; permission lifecycle and fixtures; optional compact segments and timer deadline. | N11,N12 | F06/F11; explicit sampling; stop cancels timers/hooks |
| N14 Files & LAN sharing | Implement file tray, native previews and LAN QR share. | N05,N11 | F08; Windows + phone browser transfer tests, auth/expiry/cancel, no listener while off |
| N15 Clipboard | Implement clipboard, dedup/snippets/privacy, explicit selected-item AI action integration stub until N17; local type filters. | N05,N11 | F09; bounds/secret exclusions/disable, no network on copy |

## Milestone 3 — Approved new modules

| Ticket | Work | Depends | Exit criteria |
|---|---|---|---|
| N16 Productivity planning | Local tasks/deadline scheduler and habits/hydration tracker. | N12,N13,N11 | F13,F14; recurrence/DST, offline, atomic local persistence |
| N17 AI assistant | Provider-independent streaming, cloud BYOK Groq/Gemini targets and Ollama local, configuration, masked secure keys, cancellation, optional bounded history; connect clipboard action. | N09,N12,N15 | F16, no default traffic, live configured provider tests separately, errors/cancel/secrets, state retained across slides |
| N18 Developer Mode | Independently enabled usage adapter; read-only Mini Developer Dashboard with selected repo, ports and links. | N05,N09,N14 | F17/F19; gate-off stops all; safe Git args, status/port timeouts, no graph/auth requirement/terminal |

## Milestone 4 — Quality, packaging and distribution

| Ticket | Work | Depends | Exit criteria |
|---|---|---|---|
| N19 Validation & tests | Complete shared specs, fixtures, snapshot checks, localization, native tests and CI required build. Test all pages and lifecycle, malformed input, permission denial, accessibility. | N12–N18 | QA matrix passed |
| N20 Performance and security | Baseline comparison, default/all enabled memory/CPU, animation/input traces, repeated enable/disable, adversarial LAN/import/AI tests, dependency licenses. | N19 | QA/SECURITY gates with raw logs; fixes for regressions; no untested security claims |
| N21 Independent release | Build own Windows installer & portable archive; configure signed updates where authorized, docs, release checksums. | N20,N02 | Clean install/upgrade/rollback/uninstall tests on Windows; no cross-app writes; user authorizes publication |

## Execution detail and handoffs

- Maintain spec revision, stable IDs and acceptance fixtures aligned with `Nexora.Core` and `Nexora.Desktop`. CI on Linux may lint shared docs/JSON but does not replace native Windows UI tests.
- Stage gates: N00–03 foundation, N04–11 visual/lifecycle, N12–15 native feature safety, N16–18 remaining capabilities, N19–21 release. Regressions found later reopen earlier ticket. Preserve user data and use migration tests, no destructive bulk rewrite.
- Small commits: first pure rules/tests, then adapters, then native controls, then integration/evidence. Use synthetic provider events. Never set real keys in repo. Update spec and tests in same commit. Rejected feature references allowed only in negative tests and exclusion records.
- Work around missing hardware by writing testable pure logic and marking blocked runtime checks; do not claim completed native UI. If calendar OAuth or signing registration needs owner input, implement mock/adapter and explicitly block release or obtain approved limitation. Do not ship a dead provider or fake working control.
- Stop adding product ideas after approved scope. Any change request needs a new decision record and coordinated updates to all affected docs/spec/QA. Release approval depends on actual signed artifacts and recorded evidence, not an agent saying implementation complete.

## Non-breaking delivery protocol

At N01, establish actual build/test commands before writing integrations. At N03, descriptor metadata may enumerate all approved features for contract tests, but only working factories are registered for normal mode; unimplemented features show an explicit not-yet-implemented state in developer builds only. At the native design gate, demo mode may render labeled fixture pages; normal mode must never present fixture data as live. The release registry requires real factories and verified providers or approved platform-specific unavailable states for every capability.

Each ticket starts from the last passing commit/checkpoint. Preserve data and public stable IDs. Keep pull requests narrowly scoped; no unrelated rewrites. Run fast core tests after each change, native smoke and full regression before merging a milestone. Failed tests block dependent changes. If a patch fails, isolate the cause and fix or revert only the patch; no destructive reset or dropping tests. Add backward-compatible data migrations with failure recovery. Feature flags may isolate unfinished implementation in development; remove unfinished flags or record approved platform exceptions before release. Keep a status ledger with real exit codes and evidence.
