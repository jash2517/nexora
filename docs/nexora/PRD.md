# Nexora 1.0 — Product requirements

## Problem and positioning

Desktop work is fragmented: music controls, system information, notes, focus tools, reminders and AI live in different apps. Users want quick access without a bulky always-open window. Nexora is a persistent top-of-screen interaction layer, native to Windows, that unfolds into one focused module at a time. It is not a system shell replacement, a universal search/launcher, an IDE, or an autonomous AI agent. Free and open source; no feature paywall, required account or Nexora cloud server. Third-party services and local model hardware may cost money.

## Goals and users

| Persona | Need | Successful outcome |
|---|---|---|
| Everyday user | Adjust audio, see battery, control music | Open media/volume/system in a single interaction plus horizontal navigation, return to work without focus theft |
| Student | Capture notes and stay on track | Save a note offline; opt into Pomodoro, tasks, calendar, hydration, custom profiles |
| Developer | Monitor local projects and coding assistants | Enable Developer Mode explicitly, see Git/ports/agent alerts without opening an IDE dashboard |
| Personalization enthusiast | Make the island feel native and unique | Discover gear immediately, choose material, rearrange pages, preview morphing, undo/reset |
| Privacy-sensitive user | Know and control data | Start offline; opt into providers/clipboard/LAN sharing; disable and observe background work stop |

Success targets (proposed, verify): 5/5 defaults correctly visible on clean installation; 100% of expanded modules expose a consistent single-click Settings entry; 100% of enabled pages reachable via keyboard and pointer; no unapproved pages; 60 Hz smooth transitions on reference hardware; idle memory ≤100 MB and CPU <1% under documented baseline; no unintended outbound traffic in disconnected default setup (explicit update checks handled separately). See QA for measurement. For usability, test five representative participants if available: find Settings, reorder pages, set appearance, switch pages and turn off a feature without assistance; target at least 4/5 complete each task. Do not invent research results.

## Scope and requirements

20 product capabilities; Settings always present, 19 feature groups, five enabled by default: Media, Volume, System Stats, Quick Notes, AI Assistant. The other fourteen are optional. MVP_FEATURES.md is the normative capability list, including IDs, platform contracts and per-feature acceptance. Developer Mode is a global opt-in plus independent switches; off stops all three developer modules. AI Assistant default-visible does not mean cloud or local connection allowed by default. It shows a configure-provider empty state. No API credentials included.

### Functional requirements

| ID | Requirement | Acceptance summary |
|---|---|---|
| P01 | Minimal idle indicator; active activity previews as allowed by settings | No clutter; collapsed state doesn't show five page cards |
| P02 | Horizontal page navigation: gestures, arrows, module strip and keyboard | One page visible at rest; direction-aware slide; no grid |
| P03 | Fixed Settings gear/label in expanded header | One click opens/focuses full-sized native window from any page or empty state |
| P04 | Full Settings/Island Studio with instant apply, undo and reset | Same state as island, no restart for ordinary adjustments, safe rollback |
| P05 | Three material presets + custom appearance; system/light/dark/custom colors | Solid black fresh default; preview works natively on Windows; fallback is explicit |
| P06 | Dedicated Module Layout Studio | Drag reorder pages, resize individual pages within bounds, accessible reorder, profiles persist |
| P07 | User-defined single/multiple live activity priority | Deterministic ordering; no AI or foreground-based switching; never auto-enable a feature |
| P08 | Independent enablement and lifecycle | Disabled module has no subscriptions, providers, requests or visible contributions after stop |
| P09 | Native platform geometry and focus | Windows floating/attached, per-monitor DPI scaling, fullscreen modes |
| P10 | Cloud and local conversational AI | Explicit provider setup and sends, cancellable streaming, credential isolation |
| P11 | Approved functional features | Approved capability gates pass on Windows |
| P12 | Free local-first operation and independent release | No default telemetry or borrowed release identity; licensing, installers and privacy docs |

### Primary journeys

**First launch:** start native shell with safe positioning, solid black, minimal indicator. Short onboarding shows hover/click, horizontal navigation and the gear; user may skip. No automatic permission prompts from optional modules, no cloud AI requests. Five pages ordered Media → Volume → System → Notes → AI. If media absent, show honest empty state, not a fake track. Gear works immediately. Allow language, placement and appearance choice without requiring account or features.

**Typical use:** hover/click expands per setting. The last valid selected page opens (fresh first page Media); left/right gestures or icons choose another. Central content slides while header/footer remain stable; width/height morph with page. Clicking buttons or editing a note doesn't navigate. Escape closes detail/interaction appropriately, then collapses. Playback, note drafts, AI requests and timers follow module lifecycle, not arbitrary page changes. Noninteractive live alerts never steal keyboard focus. See UI contract for gesture and focus rules.

**Customization:** click fixed Settings; native resizable window opens or focuses singleton. Pick solid/glass/hybrid, light/dark/custom, adjust geometry and preview. Instant safe changes reflect in island. Edit page order/size, undo a change, reset category. Export safe settings (no secrets/history), import with validation and preview. Onboarding never hides Settings. If all optional feature switches off, shell expands to empty state with gear and enable guidance.

**Opt-in productivity:** enable Planner modules independently; optionally grant calendar read access; create local task, set due/reminder and start Pomodoro if enabled. Record water using customizable amount. User-driven workspace switch changes page order/appearance only, never silently enables integrations. Task/habit reminders don't require Notifications module enabled; shared minimal activity/alert service supplies in-app signals, history and external listener only if Notifications enabled.

**AI:** default page shows Connect provider, opens Settings AI section; user selects cloud or local, enters credential or local endpoint, tests manually, then sends. Show streaming, cancel, retry, offline/quota errors, optional history deletion. Smart Clipboard AI action only on explicit selected content and if assistant configured/enabled. No AI background reading, screenshot, tool execution or agent automation.

**Developer:** turn Developer Mode on, choose individual usage, agent and project modules. User selects local repositories/ports; read-only Git status and health probes; quick open approved paths. Agent alerts supported by explicitly implemented supported integration, not arbitrary approval execution. Disable gate to stop all developer watchers while retaining settings. No GitHub graph or required GitHub token.

## Edge cases and non-functional requirements

No network available: default utility pages still work; AI/calendar show disconnected or cached/stale state. Permission denied: no repeated prompts; link OS settings. Screen removed: choose safe fallback and persist prior monitor preference. Zero pages: shell and gear still work. Large notes/chat scroll internally, not offscreen. Concurrent activities respect manual priority and fullscreen policy. Suspend/resume reconciles deadlines without duplicate notifications. Module errors isolated, restart individual provider only with bounded retry. A failed setting write surfaces failure and restores previous state. Native UI must work at high contrast, reduced motion, keyboard only, screen reader and high DPI. Document actual support limitations (no fabricated readings or unsupported controls).

## Boundaries and release

Nexora 1.0 targets Windows 10/11 x64 (`C# / .NET 10 / WPF`); validate actual compatibility before publishing. No new mandatory backend, account or marketplace. The optional-to-build-until-release Astro product website is an honest documentation/download surface, not a new web product. Scope exclusions in PROJECT_CONTEXT.md are release blockers if exposed. Product acceptance requires all tickets, native UI motion evidence, security review and verified installers; do not mark a release complete while untested.
