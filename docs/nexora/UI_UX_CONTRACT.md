# Nexora 1.0 — Native interaction and motion contract

This document is mandatory for Nexora on Windows. Read alongside DESIGN.md. All thresholds are proposed initial tuning values; change with measured evidence and contract updates. The user's fixed requirements (horizontal one-page navigation, fixed Settings, fluid morphing, five defaults, configurable materials) are not tunable away. Use native tests and screenshots/videos. No grid dashboard.

## U01 — state machine

Separate shell presentation state, active page identity, active gesture, provider lifecycle, and focus. Never model module enabled as equivalent to page visible.

| State | Visible surface | Transition / ownership |
|---|---|---|
| Resting | minimal pill indicator | hover/click per preference, hotkey, activity event |
| CompactActivity | selected live segment(s), bounded | expires or event ends → resting; open → expanded |
| Expanded | fixed header, one module viewport, fixed navigation | user open, next/prev/jump, close or detail |
| PageTransition | same shell, outgoing/incoming clipped central content | settle to one valid page; interruptible |
| Detail | expanded active module, internal controls | page-specific back or Escape, no new overlay for unrelated modules |
| EditingInput | notes/chat/slider focus/capture while expanded | protects editing/gestures, exit via blur/explicit action |
| FullscreenHidden / Compact / Visible | user policy + safe platform geometry | fullscreen events, user override where possible |
| SettingsOpen | separate singleton native Settings; island retains state or collapses by safe focus rules | gear/tray/menu/hotkey; close returns normally |
| EmptyExpanded | no eligible pages, enable guidance + fixed gear | enable/show a page → selected valid page |

SettingsOpen is orthogonal to shell state; do not introduce duplicate window/controller state. `selectedPageId` persists per profile; `targetPageId` transient. Valid page IDs = ordered profile IDs + enabled visible additions, filtered by effective enablement and capability, no duplicates. Unavailable but enabled module still gets page with reason. When selected disabled/hidden, nearest next then prior; if none EmptyExpanded. Restore last valid page after reopen; default Media on fresh. No auto-cycling or context selection. If all disabled, minimal capsule and Settings entry remain. Module page display isn't the same as live activity priority.

## U02 — open, close and focus

Hover, click, both configurable (proposed default both; hover dwell 120 ms, close delay 250 ms). Cursor enters valid hit region: arm dwell; leave before threshold cancels. Expand anchored, no focus activation unless explicit click/hotkey needing input. Hover transfers from pill to growing panel without crossing dead gap. Close only after leaving actual hit region + delay and no active editing/drag/menu/pin. Do not use giant transparent rectangle that blocks unrelated app clicks. Click opens/closes according to state; clicking page controls never toggles shell. Outside click may collapse unless pinned; do not consume unrelated app click. Escape first cancels native popup/picker or detail, then collapse; focused text retains standard editing shortcuts. Hotkey toggle and screen reader activation work independently of pointer. First key/press feedback immediate; animation must not delay actionable controls. Closing Settings restores previous focus where safe, never steals from new foreground app. No notification or media event forces focus.

## U03 — horizontal navigation

- Primary gestures: horizontal trackpad swipe on viewport, explicit horizontal wheel where OS reports it, left/right arrows in chrome, click module icon, accessible keyboard Next/Previous and configured shortcut. Vertical wheel normally scrolls current module; do not map ordinary vertical wheel to page change by default. On Windows use supported horizontal wheel/precision trackpad events, validate real hardware; provide mouse/keyboard fallback where OS gesture signals absent.
- Gesture arbiter records start target. Sliders, seek bars, text editors, selected text, native scroll views with their own horizontal content, file drag, editable rows and menus own their gestures. Only background/noninteractive content qualifies for page swipe. Require |dx| ≥ 1.5× |dy| and initial ~10 logical unit slop. Once direction locked, no vertical scroll in that gesture. Vertical chat/notes scroll remains normal. Avoid switching when typing arrow keys; only use Left/Right when navigator or non-editable shell focused. RTL language policy follows actual displayed order (document test), no unexpected inversion.
- Proposed settle threshold: displacement ≥25% viewport width or velocity ≥650 logical units/s in intended direction; else return to current page. At boundaries damp overscroll (max ~24 units) and snap back, no wrap by default. Trackpad momentum cannot cause duplicate page advances from one gesture; consume phase once. One gesture moves at most one adjacent page. Module icon jump may skip pages without rendering all intermediate pages.
- During drag: translate active and adjacent content in clipped viewport at current position; premeasure destination size without starting provider work solely for offscreen UI. On release settle from current offset, adjust shell geometry. Header/footer stay stationary relative to shell; selected marker updates once settled (or accessible selected status when target committed). No page overlap at rest. For reduced motion snap/fade, no lateral travel.
- Repeated click/keys/gesture while transition: retarget from presentation state; use latest valid target, bound to 1 pending target, no queue of obsolete animations. Disable/reorder during transition cancels stale view references and chooses valid page. Never dispose active provider solely because page changes. Suspend inactive page render/layout, retain note draft, chat and scroll/caret in bounded state. A page can continue ongoing user work until module disabled/cancelled.
- Many enabled modules: horizontally scroll module icon strip independently, ensure active icon visible, overflow selector reachable (simple list of enabled pages only); no full feature grid. Arrows stay accessible. User sees page name, selected mark, accessible ordinal/count. Footer interaction doesn't propagate into viewport swipe.

## U04 — animation mechanics

Animate one geometry tuple `{anchorX, topY, width, height, cornerRadii, contentOffset, contentAlpha}` from current presented state to target. Floating top offset stays stable except intentional placement changes. Resolve safe target first, clip to current shell path, animate size and content synchronously. Radius clamp ≤ half of min dimension. Native window frame updates alongside surface as required; never spawn independent windows per page. Keep header/gear and navigation outside horizontal translate transform. Header/footer may follow global geometry morph, but no lateral scrolling with content.

| Transition | Initial duration | Easing / requirement |
|---|---:|---|
| Resting ↔ activity | 220–300 ms | critically damped / eased morph, stable top |
| Hover open | 250–350 ms | soft eased expansion, no overshoot into unsafe zone |
| Explicit full open | 350–450 ms | smooth shape/content blend |
| Collapse | 250–350 ms | reverse from current progress |
| Page slide | 220–300 ms | direction-aware translate, snap from gesture offset |
| Detail / data change | 120–180 ms | subtle fade/size, stable content anchors |
| Button feedback | 80–120 ms | instantaneous start, opacity/scale restraint |
| Reduced motion | 0–120 ms | snap geometry, optional short fade, no slide/bounce |

Use monotonic clock for motion, not wall-clock. If interrupted (hover leaves mid-expand, page changes mid-slide, layout/theme changes, monitor removal), sample current presentation then retarget. Prefer finite native animation with velocity continuity; cancel timers/animations after completion. No white flash, one-frame wrong radius, blank window, resize jump, clipped Settings or duplicated input. Deferred artwork/data should update reserved slots without whole shell reflow; only intentional size change triggers morph. Respect OS reduce motion/transparency/high contrast and user speed. Do not introduce constant idle display link or rendering loop. Measure frame pacing on real devices, not simulation alone.

## U05 — Settings discoverability and fixed chrome

Control IDs (shared semantic identifiers): `shell.settings.open`, `shell.page.previous`, `shell.page.next`, `shell.page.<id>`, `shell.page.title`, `shell.page.viewport`, `shell.activity.<id>`, `settings.search`, `settings.feature.<id>`, `settings.layout.moveLeft.<id>`, `settings.layout.moveRight.<id>`, `settings.layout.size.<id>`, `settings.undo`, `settings.reset.<section>`. Windows AutomationId/UIA use stable identifiers; don't rely on localized text selectors alone. Settings icon has accessible name “Nexora Settings”, visible gear and “Settings” label where space permits, min 32×32 hit area, sufficient contrast across every theme. Always top-right of usable header, not inside page's scroller or animation. Cannot hide by layout/profile/feature settings. One click opens singleton full window, repeated clicks focus it. From collapsed state expand/hover exposes it immediately per mode; tray + hotkey always accessible if shell hidden. First-run tour points to gear with one clear instruction. On narrow display keep icon, collapse label first. Gear remains hit-testable while page slide is active; opening Settings mid-transition safely settles/cancels transient navigation, no duplicate instances.

Settings navigation: sidebar categories, search scoped only to settings controls; focus result, Esc clears search. Tab order logical (sidebar → content), selected section announced, visible focus ring. Instant apply validated preferences, coalesced undo, error rollback, section reset, explicit full reset. A feature toggle shows Starting/Stopping/On/Off/Error status; disable completed only after teardown; never claim stopped while callbacks still active. Settings remains usable during provider outage. Layout Studio preview uses mock data and same geometry/renderer; no side effects. Drag reorder/size has keyboard Move left/right and accessible size controls. Edit mode is dedicated; no drag in normal module content. Export/import diff confirmation, safe bounds and default recovery.

## U06 — live activity arbitration

Sources are registered by enabled modules only; internal reminders may use minimal shell delivery regardless of optional notification history. Each activity includes owner, stable ID, kind, label, optional compact control, priority class from user ordering, started/updated time, expiry, state. Deterministic selection: user rank first, then start/updated policy (most recently started wins within rank), then stable ID. Coalesce same activity; expire at deadline; stale events ignored using module generation. Single mode chooses highest ranked eligible; multiple mode fits whole segments (initial max 2, adjustable within space). Never squeeze into unreadable labels; omit lower-ranked segments or show accessible +N count. User can mute activity type, set quiet hours and durations. Critical battery attention still respects user's chosen policy and OS safety; no unauthorized foreground focus. Expanded selected page unchanged by background activities; user explicitly clicks alert to navigate. Disable source removes activities immediately. Fullscreen hide/compact/visible is applied before display.

## U07 — display and OS edge cases

Windows: choose floating or attached; per-monitor DPI and work area, title-bar avoidance, top anchor and selected display, mixed 100/125/150/200% scaling, negative coordinates, monitor removal, RDP/lock/unlock, maximized apps and games. Respect fullscreen mode; compact mode minimal hit region (click-through when appropriate), visible only where OS permits; do not bypass exclusive fullscreen/anti-cheat. Native backdrop unsupported → safe opaque. Display lost: choose safe primary, notify gently, retain previous preference for future; Settings/tray reset position. Multi-display policy consistent: selected screen by default, no automatic migration based on foreground beyond approved safe placement. Do not add automatic profile switching.

## U08 — accessibility and input

Keyboard can open island, navigate, operate all controls, edit layout and open Settings without hover. Logical focus order header → active page → navigation; inactive pages not in accessibility tree or tab order. Announce selected page and status using native accessibility, avoid repeatedly announcing live CPU or timer every tick. Respect native text shortcuts and screen-reader gestures. Label icon buttons, sliders report value/min/max, toggle state and unavailable reason. Use 4.5:1 text/3:1 large text and controls target, focus visible in all presets. Text scale 130% and OS accessibility scale without clipping; internal vertical scroll. Reduced motion and high contrast testing mandatory. Don't rely on color alone or purely gesture navigation.

## U09 — measurable acceptance and evidence

| Test | Procedure | Pass |
|---|---|---|
| UI-01 | Clean install on Windows; expand; navigate default order | 5 correct pages; only one visible; gear fixed, AI disconnected |
| UI-02 | Swipe 20 times each direction; mouse/keys/icons | Correct target, boundary behavior, no accidental wrap |
| UI-03 | Drag seek/volume, select text, scroll chat/notes vertically | No page change; controls responsive |
| UI-04 | Interrupt open/collapse at 25/50/75%; rapid next/previous | Smooth reversal/retarget, no flash, final valid page |
| UI-05 | Open Settings from all 19 pages, during slide, empty state | one singleton opens/focuses, gear never disappears |
| UI-06 | Toggle themes, resize, reorder, undo/reset, restart | Same state persisted, safe bounds, correct order, no grid |
| UI-07 | Enable 19, hide some, disable current page, turn all off | No stale controls, accessible overflow, empty gear reachable |
| UI-08 | Simultaneous music/timer/reminder; reorder rank | deterministic single/multi, no page/focus theft |
| UI-09 | Windows mixed DPI and Mac notched/virtual/external; disconnect | no offscreen/camera/menu overlap, rescue works |
| UI-10 | Fullscreen each policy, sleep/wake, reduced motion, high contrast | no inappropriate overlay; no idle animation; accessible |
| UI-11 | Native frame trace 30 open/close + 50 page slides | target 60 Hz p95 frame interval ≤20 ms; ≤1% intervals >33.3 ms; no visible blank frames |
| UI-12 | Input timestamp → first visible feedback, 50 samples | p95 ≤100 ms; no blocking on I/O |
| UI-13 | Keyboard/Narrator/UIA and text scale | all active controls accessible, no inactive page focus trap |
| UI-14 | Settings layout drag/resize with real pointer + keyboard | same persisted result; cancellation restores prior layout |

Record OS/build, hardware, refresh rate, scaling, configuration, raw trace and screenshots/video; use native tools listed in QA. Targets on reference 60 Hz hardware, higher refresh support where practical. If a hardware capability is absent, record specific gap and fallback; do not mark a test pass solely from screenshots. Both platforms must pass applicable UI gates before release; actual motion evidence required. Prototype screenshots are illustrative, never release proof.
