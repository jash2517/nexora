# Nexora 1.0 — Native visual design system

**Binding direction:** one horizontal feature page at a time. Do not implement a grid dashboard. A module may internally lay out its own related values (e.g. CPU/RAM) in columns; unrelated feature pages must not be shown as a matrix. The fixed header contains the current module title and Settings, the fixed footer contains navigation, and only the center content slides. This document specifies original Nexora Windows styling and interaction. UI_UX_CONTRACT.md defines interaction mechanics and measurable gates.

## 1. Brand and hierarchy

Nexora / Your island. Your rules. Design for a glance, a short action, then return to work. Solid black is the default appearance, with functional contrast and deliberate typography rather than decorative gradients. The shell should appear as one continuous surface with gently sculpted corners, not a web dashboard floating over the desktop. Brand mark: an original violet ribbon `N` logo, monochrome wordmark, and app/tray icon at 16–512px, recognizable in light/dark. Agent produces original vector assets and test raster exports. Do not use copyrighted wallpapers, unlicensed icons or third-party product branding as Nexora's own.

### Visual tokens (proposed logical units, tune on native devices)

| Token | Solid dark | Light custom / glass fallback | Rule |
|---|---|---|---|
| Shell | #09090B | #F4F4F6 | Solid default opaque |
| Surface | #1B1B20 | #FFFFFF | Internal groups only when helpful |
| Text primary | #F5F5F7 | #17171A | ≥4.5:1 ordinary text; high-contrast OS override |
| Text secondary | #A6A6AE | #5A5A63 | readable metadata, no low-opacity labels |
| Divider | #303036 | #D8D8DF | thin, restrained |
| Focus / accent | #A9BFE8 | #285B9B | user selectable; contrast validation |
| Success / warning / error | #92CBA4 / #E2BB82 / #ED9691 | dark accessible equivalents | icon + label, never color alone |
| Spacing | 4, 8, 12, 16, 24, 32 | same | align on logical units |
| Typography | Segoe UI | same | no bundled proprietary fonts; 11–13 metadata, 14–16 body, 18–24 heading, 24–32 key numeric value |
| Hit targets | ≥32×32 logical units desktop, ≥40×40 primary actions where space allows | same | visible icon can be 16–20; padding counts |
| Shape | capsule radius h/2; expanded radius 18–26 | same | smooth path, no discontinuous corner jumps |

Use native icons (licensed Windows glyphs or original vector icons), semantic names, consistent stroke/weight. One accent per surface; status color reserved for meaning. Numeric counters use tabular numerals. User-selected custom colors must pass text and control contrast or offer a safe contrast override. Follow OS increase-contrast/reduce-transparency settings. Never rely on blur to make text readable.

## 2. Material presets and themes

Material and color theme are distinct preferences. Default Solid black + dark; user can choose:

- **Solid black minimalism:** opaque black capsule and surface, subtle separators, crisp type. For light/custom theme, preserve selectable solid black preset and offer solid color variant; physical camera cutout stays black. No transparency required.
- **Frosted glass:** supported native Windows backdrop composition on compatible HWND, verify alpha/clipping and non-client behavior. If OS/hardware cannot provide true blur, fall back to a tinted opaque surface with explicit setting status. Never fake blur with captured desktop images.
- **Hybrid:** opaque black camera/compact capsule blends into glass expanded body. Mask same animated geometry to avoid seams.
- **Custom:** save named presets containing material, background/text/accent/border, opacity, shadow, font scale/density, safe geometry, transition speed. Light/dark/system or custom theme. Theme editor shows live sample and real-island preview; restore defaults per section. Import/export versioned data only, no code or secrets. Reject unreadable/invalid values; clamp safe ranges.

Suggested controls: opacity 60–100% where material supports it; radius 8–32; size scale 85–125%; font scale 90–130%; border 0–2; shadow off/subtle/medium; speed 0.75–1.5×; hover dwell 0–500 ms; close delay 100–1200 ms. Clamp to available display and minimum touch targets. Reduced motion/contrast overrides take precedence. Material change must not rebuild every module or move focus.

## 3. Geometry and structural wireframes

All numbers are starting design targets in Windows DIPs. Geometry is resolved using actual display safe rectangle, content measurements and OS reservations. Initial Windows collapsed width ~104–128, height 24–32; top gap ~8 for floating mode. Attached mode top edge and lower corners only. Active compact width ~195–310 based on contents. Expanded page preferred width 380–520, height ~220–400, AI/notes can request up to ~560×520 within safe area. Max width min(720, available width minus safe margins), max height min(600, 65% available height) as starting defaults; if screen is too small, use internal scroll and compact chrome, never hide Settings. At least 12 logical units clear of unsafe edges where feasible. Keep top anchor stable, align to user-selected position; when width expands near edge, clamp smoothly rather than drift outside display.

```
WINDOWS / virtual island
           [ • ]                    resting capsule
         [ artwork  playing ~ ]      activity
       ╭──────────────────────────╮
       │ Media          ⚙ Settings│  FIXED HEADER (click target)
       │ ┌──────────────────────┐ │
       │ │  artwork  track      │ │  CLIPPED PAGE VIEWPORT
       │ │  ◀      II      ▶   │ │  one module only
       │ │ ───────────────      │ │
       │ └──────────────────────┘ │
       │ ‹  ♪  ◉  ▥  ▤  ✧     › │  FIXED NAVIGATION
       ╰──────────────────────────╯
```

Never put a control under camera or menu-bar reserved area. Keep gear at top right of usable expanded header; short width may hide text label, not icon or accessible name. Header/footer do not participate in lateral slide; they can change position as whole island morphs. At rest exactly one feature's content is visible. During transition outgoing/incoming content may be partly visible through clip. No visible adjacent page peeks at rest. Navigation strip shows icons with tooltips and accessible names, selected mark plus page count when helpful; overflow scroll/selection picker for up to 19 enabled pages, not a separate feature page or grid. Arrows flank strip and never hide gear. First/last arrow disabled; no wrap by default. When no pages, render a shell-owned empty panel with “Enable a feature in Settings” and gear.

## 4. Page design recipes

Each page shares fixed chrome; use internal layout appropriate to one module. Small/standard/large page sizes are preferences within module min/max. Content scrolls vertically when needed. Use real controls and native accessibility, not painted fake buttons.

| Page | Key arrangement | Important empty / error state |
|---|---|---|
| Media | artwork left, track+artist, three transport buttons, seek below | No media playing; source doesn't support seek |
| Volume | output name, large %, horizontal slider and mute, device selector | Fixed-volume output / no device |
| System | compact labeled metric bars, battery/network detail | unsupported readings shown as unavailable, no 0 substitute |
| Notes | editable text with save indicator, clear with undo | blank scratchpad; not saved with retry |
| AI | provider/model header in page, transcript, composer and send/cancel | Configure AI opens relevant Settings section; no fake answer |
| Headphones | device name, battery left/right/case with label, connection state | no supported device / permission denied |
| Controls | grouped supported brightness/output/connectivity/power controls | unavailable reason + OS Settings link |
| Color picker | primary pick button, recent swatches with hex and copy | no colors; canceled selection |
| Notifications | chronological list with unread and source, action/dismiss | caught up; integration off |
| Files | list/thumbnail tray, add/drop/reveal, share session state + QR | empty drop hint; missing reference; LAN unavailable |
| Clipboard | type filters, pinned/recents, preview/copy/delete, explicit AI action | empty; privacy exclusions; no permission |
| Pomodoro | large tabular countdown, presets, start/pause/reset, focus/break label | ready/paused, deadline reconciled |
| Calendar | next event, time zone-aware agenda list, date controls, join | connect/import; no events; stale cache |
| Tasks | quick entry, priority/due, Today/Upcoming/Completed, checkboxes | all done; error saving |
| Habits | hydration progress, + amount, undo, custom habit list | set your own goal; no logs |
| Profiles | active name, compact list, switch/create via Settings | default only; no silent auto-switch |
| AI usage | provider cards with quota/reset and freshness, manual refresh | unavailable/unsupported, no invented percent |
| Agents | session rows with provider, status, age and open session | no active sessions; adapter disconnected |
| Developer | selected project, branch/dirty count, local ports and quick links | select repo; Git absent; build status unknown |

Optional module badges/icons in footer appear only when enabled and visible in active profile. Preserve order/size even if hidden, restore on explicit show. If active page hidden/disabled, choose nearest valid page or empty state. User can re-add enabled hidden pages in Settings; no hidden global search or launcher. Page internal controls retain accessible tab order.

## 5. Full-sized Settings application — first-class experience

Native resizable window, initial proposed 1000×720 logical units on suitable displays, minimum ~700×500 or fit screen with internal scrolling; sidebar 210–244 with search, category icons and clear selected row. Use native Windows system chrome, grouped controls and section headings. Avoid excessive cards and clutter. Content panel max readable width ~760 with scroll. Left column remains stable; keyboard navigation, focus, search results highlight matching control. Singleton window, open/focus from gear, tray icon, hotkey, onboarding and provider-specific links. Gear accessible name “Nexora Settings”; tooltip “Personalize Nexora”; 1 click from expanded island; always fixed right and never removed by user, profile, theme or feature state.

```
┌──────────────────────── Nexora Settings ────────────────────────┐
│ nexora.                 │ Appearance                            │
│ [Search settings]       │ Choose how your island looks.          │
│ General                 │ [Solid]  [Glass]  [Hybrid]  [Custom]   │
│ Appearance   (selected) │ ┌──── safe live preview ─────────────┐ │
│ Island                  │ │        [ • ]                     │ │
│ Module Layout Studio    │ │    [expanded example]            │ │
│ Features                │ └───────────────────────────────────┘ │
│ Workspaces              │ Theme           System / Light / Dark │
│ Animations              │ Opacity                             ━ │
│ Live Activities         │ Accent                         color  │
│ Displays                │ Corner radius                       ━ │
│ Media & Audio           │ [Undo]    [Reset Appearance]          │
│ Productivity            │                                       │
│ AI / Developer          │                                       │
│ Shortcuts / Privacy ... │                                       │
└─────────────────────────────────────────────────────────────────┘
```

| Section | Actual controls and outcomes |
|---|---|
| General | startup opt-in, language, default workspace, onboarding replay, show tray/menu-bar icon; app remains reachable even if hidden |
| Appearance | material/theme selection, named custom styles, palette, text contrast, border, shadow, opacity, density, live preview |
| Island | dimensions, position/offset, Windows floating/attached, hover/click/both, dwell/close, pin option, compact indicator selection |
| Module Layout Studio | dedicated edit mode, ordered page list, drag handles, keyboard move, per-page size, visibility, undo/reset, preview slide and morph |
| Features | 19 feature toggles grouped by purpose, explicit permissions, effective on/off/status, per-feature links, opt-in developer gate |
| Workspaces | manual profiles, create/duplicate/rename/delete/select, import/export safe configuration, no automatic context switch |
| Animations | preview resting/activity/expanded and page slide, speed, reduce motion, honor OS accessibility |
| Live Activities | enabled-source priority ordering, single/multiple, compact capacity, duration, mute/quiet hours |
| Displays | display selection, placement/scale per monitor, fullscreen hide/compact/visible, safe rescue/reset |
| Media & Audio | media source/compact display, output preferences, headphone threshold, volume options |
| Productivity | note retention, timer durations, calendar sources/account, task/reminder and habit goals |
| AI Assistant | provider/model, masked key input/save/remove, local endpoint, manual connection test, history off/clear, explanation of costs and data |
| Developer | gate, individual switches, supported hooks/usage adapter status, selected projects and local ports, uninstall hook |
| Shortcuts | keyboard capture, conflicts, open/close, settings, next/previous, explicit profile choice; no search launcher |
| Privacy | clipboard retention/filters, permissions, network services, data clear/export, no telemetry default |
| Backup & Restore | preview import diff, safe export, undo history, granular reset, restore defaults without deleting content; explicit separate data deletion |
| About & Updates | version, independent release channel, check updates, licenses and credits, support/privacy links |

### Island Studio and Module Layout Studio

Use actual native renderer in isolated preview mode with deterministic demo data and no side effects. Preview all material/geometry/compact/expanded states, page transitions, safe areas and scale. No OS commands, provider requests, clipboard capture or external hooks in preview. Changes instant apply to real island where safe; geometry rescue path if moved offscreen; apply risky placement with timed rollback/confirm (proposed 10 s). Keep preview rendering inactive offscreen.

Layout Studio replaces prior dashboard/grid editor. List pages in left-to-right order; drag handle or Move left/right controls, selectable size presets, numeric dimensions within min/max, visibility toggle, selected-page preview. Dedicated editing mode, ordinary controls never drag pages accidentally. Undo single reorder/resize transaction, reset order to defaults and preserve optional feature enablement unless explicit full reset. Profiles store ordered IDs even for hidden pages; export only safe portable fields. Do not build a grid layout as alternate mode. A list of module cards inside the Settings feature manager is allowed; it is not island navigation.

### Instant apply semantics

Every control edits a shared validated settings store. Commit on toggle or discrete selection; coalesce continuous slider/drag into one undo action, preview live, persist once at gesture end/debounce. Failed writes show inline status and rollback to prior known-good config. Undo/redo within session (bounded 30 proposed) for safe settings; OS permission, account connect/disconnect, data delete and hook install are explicit operations not undoable preference edits. Reset category confirmation if destructive; data deletion separately confirmed. No mandatory restart for layout/theme/enablement. OS-required exceptions stated. Do not repeatedly activate a provider while editing appearance.

## 6. Windows native design implementation

Implement IslandWindow, ShellController, DisplayPlacement, title-bar avoidance, native hit testing and fullscreen detection from scratch. WPF shell with one clipped central viewport; animate transform/clip/geometry with compositor-friendly finite animations, avoid layout invalidation per control per frame. Native HWND placement and z-order updated on UI thread only as required. Avoid transparency/blur paths that render software or leak mouse events; fallback to solid if unsupported. Respect per-monitor DPI (96–192+), taskbar position, work area, title bars, maximized browsers, multi-monitor negative coordinates and display reconnect. Floating/attached user selectable; no auto profile switching, foreground watcher only for safety/placement where allowed. Hover expansion no keyboard focus theft; explicit click/input activation. Native Settings via accessible WPF window, standard minimize/maximize/close.

## 7. Onboarding and recovery

Minimal walkthrough: welcome, appearance & positioning (solid black preselected), learn hover/click and horizontal swipe/arrows, show fixed Settings gear and tray backup, finish. Skip any step; no mandatory login, AI connection or clipboard permission. Five features visible; optional features discoverable in Settings. AI shows Configure provider. If user disables all modules, keep shell and gear; if offscreen, tray and hotkey reset position. Display removal chooses safe primary screen. High contrast/reduced motion always usable. Onboarding can replay without resetting data.

## 8. Required visual evidence

Capture real native app, not web mockups: default collapsed, active media, single and multiple activity, every default page, all approved module pages enabled in isolated test, zero pages, settings sections, layout editor, appearance presets, focus ring, small screen, 150% Windows scaling, floating/attached, and fullscreen policies. Motion recordings: expand/collapse/reverse, fast repeated left/right, drag settle, live resize, setting button stays stable, no input lost. Review against UI_UX_CONTRACT and QA. Capture with demo fixtures only; no personal content. Ship no untested visual claims.
