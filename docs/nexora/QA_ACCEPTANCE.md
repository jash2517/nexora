# Nexora 1.0 — QA and release acceptance

Treat this as a release checklist, not a completed test report. Every gate needs actual result and evidence. There is no preexisting application baseline; establish one from the first native shell milestone. Native Windows runs are mandatory. Mark PASS, FAIL, BLOCKED, NOT RUN, or NOT APPLICABLE with specific approved reason. Unsupported OS functions are acceptable only with visible honest fallback; QR/LAN phone sharing is required, not a waived gap.

## 1. Test strategy

- Unit: pure geometry, page selector, gesture decision, priority arbitration, schema validation/migration, recurrence/timezone, dedup, cancellation generation, bounded stores, safe paths and request parsing.
- Integration: module factory/lifecycle, shared service leases, settings atomic persistence, native providers via fixtures, IPC/CLI/HTTP auth, LAN transfer, AI streaming with mock server, and credential reference handling.
- Native UI: snapshots, accessibility outlines, actual interactive smoke, pointer/keyboard/trackpad, Windows DPI, fullscreen, real animation frame traces. Create `spec/diagnostics.md` and `scripts/check-snapshots.mjs` from scratch; validate page, Settings and layout evidence. Test preview with no production side effects.
- Hardware/service checks: fixed volume HDMI, laptop and desktop stats, external display; real AI provider tests only with authorized test accounts; real phone browser LAN tests. Mocks verify logic, not service availability.
- Security: threat cases in SECURITY_RELEASE; no key/log leakage; independent identity and signing/update checks. Regression suite across implemented modules; create updater, phone-share, onboarding and consumer CLI coverage.

## 2. Environment matrix (record exact actual test systems)

| Dimension | Required test coverage |
|---|---|
| Windows | Supported target x64 OS builds, actual laptop/desktop, 100/125/150/200% scaling, floating/attached, 60 Hz reference plus higher refresh if available |
| Displays | Single, dual with different scale, negative origin, small viewport, disconnect, sleep/resume, taskbar arrangement, fullscreen policies |
| Accessibility | Narrator/Windows UIA, keyboard-only, OS reduced motion/high contrast, increased text, reduced transparency |
| Configuration | Clean default, all approved features enabled, zero pages, developer gate off/on, offline, permission denied, invalid import, restored settings |

Isolate every run: unique instance and data folder, synthetic local fixtures, no analytics/production updater, test loopback ports, do not stop unrelated processes. Record build revision, OS version, hardware, display, runtime, power state, foreground workload, network state. Run commands from TECH_STACK; create documented native launch/snapshot scripts. Keep native CI artifact logs; failure/skip is visible, aggregate `build` must fail on unexpectedly skipped required job.

## 3. Product gate matrix

| Gate | Test and expected outcome |
|---|---|
| G01 Default config | Fresh roots on both OS: exact enabled set media/volume/stats/note/assistant; order correct, solid black minimal indicator, developer off, no external AI until explicit configuration and user action |
| G02 Approved inventory | Compare registry/feature manager to F01–F20; 19 configurable, Settings always available; excluded modules never instantiated or exposed; no grid dashboard |
| G03 Navigation | UI-01–04 and UI-07; one visible page at rest, swipe/arrows/icons/key; correct bounds and direction, no accidental page switching in editors/sliders |
| G04 Settings | UI-05,06,14; gear fixed visible in every page during slide and zero pages, one click opens singleton; alternative shortcuts; instant changes, reorder/size, undo, reset and persistence |
| G05 Visual | UI-08–13; native morph/reverse, frame evidence, theme materials with fallback, no clipping/flash, contrast, physical notch, fullscreen |
| G06 Lifecycle | For each module start/stop 30× and rapid toggles, background jobs canceled, no extra subscriptions, stale events blocked, no disabled network; shared services unaffected |
| G07 Privacy/security | Explicit permissions and provider actions; no unconsented network traffic, sensitive export/logs, auth bypass, arbitrary command, traversal or update trust violations |
| G08 Persistence | Valid settings restart, corrupt file recovery, import validation, migrations, write failure, note draft preserved, safe reset distinct from data delete |
| G09 Platform parity | Compare all feature gates below, document exact allowed differences and fallback; both native builds/test artifacts; no unimplemented core page |
| G10 Distribution | Own identities and signed/verifiable artifacts, clean install/coexist/upgrades/rollback/uninstall; no unintended endpoints, correct platform channel |

## 4. Feature test cases (run on both platforms)

| Feature | Required acceptance scenarios |
|---|---|
| F01 Media | play/pause/seek/next/previous on supported source; none/unsupported control/late art; page switching keeps playback, disabled provider removed |
| F02 Headphones | connect/disconnect, real supported battery vs unknown, low threshold once, permission denial, disable cancels scan |
| F03 Volume | external volume/device change, mute roundtrip, fixed output unavailable, slider vs swipe, controls share service correctly |
| F04 Stats | known CPU/RAM/net samples, missing battery/temp, counter reset/wake, visible vs hidden sampling, disable stops |
| F05 Controls | supported brightness/output/power/connectivity action readback; denied/unsupported fallback; explicit lock/sleep; no extra privilege |
| F06 Color | pick sRGB pixel across DPI, copy hex/history, cancel Escape and disable cleanup, no background capture |
| F07 Notifications | authenticated send, invalid token/origin/payload reject, actions once, mute/quiet/retention, disable endpoint closes; no OS aggregation |
| F08 Files | drop/ref/open/reveal/export/remove without deleting source, broken path, preview bounds; actual QR LAN send/receive Android/iPhone browser on Windows; expired token/traversal/disk full/cancel |
| F09 Clipboard | text/code/link/image/pin/dedup/snippet, exclude concealed formats, persistence opt-in, history caps, disable no read, AI preview consent |
| F10 Notes | autosave and restart, page switch caret/draft, write error/retry, 100k bound, disable flush and undo clear |
| F11 Pomodoro | start/pause/resume/reset, break, timer completion once through sleep/DST, disable cancels, task integration optional |
| F12 Calendar | Removed in Path 1 trim (must remain absent from registry) |
| F13 Tasks | create/edit/complete/reopen/delete, priority/due/recurrence, snooze/dedup, DST/wake, notifications off still internal reminder, disable stops |
| F14 Habits | custom goals, log/undo and units, local day rollover, recurring reminder, disable, no health inference |
| F15 Profiles | create/duplicate/rename/delete/manual switch, order/size/appearance; no auto-enable or auto-switch, invalid import rollback, default recovery |
| F16 AI | initial disconnected zero traffic, cloud and local configured request, streaming cancel, invalid key/429/timeout/malformed, history opt-in/clear, no secrets, page switch retains chat, disable cancel |
| F17 Usage | supported CLI/API real quota or unavailable, manual refresh, stale timestamp, optional shortcuts, gate-off no polling |
| F18 Agents | supported hook events working/waiting/done, duplicate/out-of-order, stale session, open original session, consented install/uninstall, off rejects |
| F19 Dev | local repo branch/dirty/commit/detached/missing Git, safe configured ports, missing server, links, real event status vs unknown; no remote Git, graph, or shell command |
| F20 Settings | all sections, native singleton, search only settings, instant apply/undo/reset/preview, 19 toggles, layout editing, theme contrast, restore safe placement, always accessible |

For every F gate include at least one negative/unavailable case and disable cleanup. Cross-reference the detailed MVP_FEATURES contract. All 19 pages tested in native expanded shell and with settings gear. Actual device support varies; record exact model/OS and limitation. Never mark fixture or demo data as production result.

## 5. Lifecycle instrumentation and resource assertions

Add test-only counters per owner: factory invocations, running workers, timers, native subscriptions, IPC registrations, page views, pending network requests, shared lease counts and memory estimate. Snapshot before enable, after start, after hide, after disable and after repeated toggle. Factory invocation = 0 for initially off. After successful disable, active owner resources = 0, requests canceled, registrations gone, no callback accepted. Observe 60 s after stop to catch delayed retries and polls. Shared resource only remains when another active lease exists, record owner; no module resurrected by CLI/status query or preview. Stopping while saving notes or transfer must handle explicit confirmation/error rather than lose data. If teardown times out state is Error/Stopping, not Off. Test 30 cycles and rapid alternating actions, disable during transition and app quit. Check process handles/threads/counters for leaks. Hidden pages must stop unnecessary rendering, not interrupt active timer/chat/transfer solely due to navigation.

## 6. Performance budgets and measurement protocol

Targets proposed by approved planning; measure and refine with evidence, never present as measured claims. Use first working native shell as an early comparison checkpoint; establish a separate full default-feature baseline once N12/N17 are complete. Compare like-for-like configurations and hardware. Reference 60 Hz laptop/desktop. No debugger for production timing. Warm up 60 s, measure 5 min idle, repeat three runs, report median and worst, capture process memory CPU at 1 s, separate peak vs steady. CPU normalized as process CPU time/wall time ×100 (one logical core = 100%), also report whole machine percentage. Memory uses Windows private working set and working set; report both and use private WS for gate. MB decimal consistently or state MiB conversion. Exclude separately launched local model process from Nexora memory, report separately if tested. Include default AI disconnected, no real network. Compare default all modules disabled except five, collapsed idle, then all enabled with actual required services; record configurations. Test with no active media and with media active separately.

| Metric | Release target (reference hardware) |
|---|---|
| Idle default CPU | <1% of one logical core, median over 5 min; no persistent render loop |
| Idle default memory | ≤100 MB private WS steady; report total working set |
| Startup | proposed p95 ≤750 ms to first visible pill over 10 cold launches; record baseline and regressions |
| Animation | 60 Hz target, p95 frame interval ≤20 ms, ≤1% >33.3 ms over 30 open/close + 50 slides; no visible flash/jump |
| Input response | p95 ≤100 ms from input timestamp to first visible feedback (50 events) |
| Settings | immediate local feedback; p95 ≤150 ms safe UI preference apply, background persistence separately |
| Module disable | ordinary teardown ≤5 s target or explicit stopping/error; no new work after cancellation |
| Repeated navigation | 100 page switches, 30 toggles; no monotonic unbounded growth, after settle target memory within baseline +10 MB (investigate caches) |
| Idle network | no AI/calendar/clipboard/developer/LAN traffic when unconfigured/off; explicit updater choice only |

Windows: new `--measure`/diagnostic reports, WPR/WPA or ETW/DWM/native UI profiler and process counters; record actual rendering intervals not animation timer tick alone. Capture screen video at appropriate frame rate to corroborate trace; avoid recording overhead in separate performance run. Use same workloads across runs; note external background activity. Test high refresh where possible and reduced motion (no animation loop). If target missed, profile and fix; explicit user approval needed to change release target, not silently relax it.

## 7. Native evidence checklist and release report

Produce screenshots/outlines for resting, activity single/multi, all five defaults, each enabled optional page, empty state, materials/themes, all Settings sections, layout edit, onboarding, fullscreen, 150% Windows DPI and floating/attached mode. Motion recordings and traces for U01–U09; real pointer and keyboard evidence. Validate no personal information in artifacts. Record exact commands, exit codes, path to raw logs, commit, platform version and outcome. Use template:

```
Gate: G04 / UI-05
Platform/build/hardware:
Config and fixture:
Steps and expected:
Observed:
Result: PASS | FAIL | BLOCKED | NOT RUN | N/A (reason)
Evidence paths:
Known gaps / follow-up ticket:
```

Release checklist: all approved F gates, G01–10, UI-01–14 and SECURITY gates; required CI build green; actual installable Windows Setup and Portable builds; own verified update channels; no default telemetry; credits/license; privacy docs and unsupported feature notes; user authorization to publish. A test cannot pass by omission. Do not declare 1.0 shipped if a mandatory build or feature gate is unverified. Report blockers plainly.
