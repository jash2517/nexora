# Nexora 1.0 — Complete approved feature contract

All IDs here are proposed stable Nexora product IDs (not necessarily names of classes). These IDs are normative across both native implementations. Settings is shell-owned and always available. Default order is explicit and independent of factory order. Each feature has states Disabled (not instantiated), Ready, Loading (when needed), Empty, Unavailable/Permission denied, Error and Active as applicable. No synthetic live values. Every feature has one dedicated horizontal page, except profiles may use a focused page for manual switching and Settings is a separate window. Optional visibility and module enablement are separate; hidden page is not disabled. Disabled data remains until user requests deletion.

| ID | Product group | Proposed ID | Default | Fresh implementation responsibility |
|---|---|---|---|---|
| F01 | Media Player | media | ON | Native media adapters |
| F02 | Headphones | headphones | OFF | Native Bluetooth/device adapter |
| F03 | Volume | volume | ON | Shared audio service + page |
| F04 | System Stats | stats | ON | Native metrics sampling |
| F05 | Quick Control Centre | controls | OFF | Shared audio/OS controls |
| F06 | Color Picker | colorpicker | OFF | Explicit native color sample |
| F07 | Notifications | notifications | OFF | Local alerts and opted-in IPC |
| F08 | File Tray & Phone Sharing | filetray | OFF | File references and LAN sessions |
| F09 | Smart Clipboard | clipboard | OFF | Local clipboard + snippets |
| F10 | Quick Notes | note | ON | Local autosave vertical slice |
| F11 | Pomodoro | timer | OFF | Monotonic deadline timer |
| F12 | Calendar & Agenda | calendar | OFF | ICS/native/provider adapters |
| F13 | Tasks & Reminders | tasks | OFF | Local task store + reminders |
| F14 | Habit & Water Tracker | habits | OFF | Local habits and hydration store |
| F15 | Custom Workspace Profiles | profiles | OFF | Shell profile manager + page |
| F16 | Nexora AI Assistant | assistant | ON | Cloud/local streaming adapters |
| F17 | AI Usage Monitor | ai | OFF + developer gate | Consented usage adapters |
| F18 | Coding Agents | agents | OFF + developer gate | Consented session event adapters |
| F19 | Mini Developer Dashboard | devdashboard | OFF + developer gate | Read-only Git and loopback probes |
| F20 | Nexora Settings | shell.settings | ALWAYS | Native Settings window and shared store |

Default order `[media, volume, stats, note, assistant]`; optional pages append in inventory order unless saved layout specifies otherwise. Restore defaults resets config without deleting data or exposing rejected modules. The inventory is 20 product groups, not a mandate to instantiate 20 providers. Shared primitives are not features. Feature manager may expose Profiles as optional page; safe default layout persistence remains shell infrastructure even when profiles off.

## F01 Media Player — implement
- Page: artwork, track/artist, play/pause, previous/next, seek with elapsed/duration; controls disabled when source disallows them. Compact: artwork/title or activity indicator; no lyrics. Implement native Windows SMTC session switching.
- Implement event-driven updates, cancel artwork requests on change, bounded image decode/cache, do not steal focus on song change. Hide irrelevant transport buttons or explain unavailable. When playback ends show empty/stopped state; switch pages without stopping music. Settings: compact visibility, activity priority, preferred media controls. Tests: no media, paused, playing, seek unsupported, session switch, artwork late response, app close, sleep, feature disable.

## F02 Headphones — implement
- Show connected supported Bluetooth devices, left/right/case charge, charging and low-battery peeks where data exists. Distinguish absent reading from 0%; no model-specific promises without hardware evidence. No Bluetooth scan before explicit enablement/permission. Create synthetic fixture decoding tests and public OS integrations; do not rely on private APIs, provide supported narrower fallback.
- Settings: which indicators, thresholds, alert sounds, access status. Stop scan/listeners on disable. Tests: connect/disconnect, partial values, low battery threshold crossing once, permission revoked, multiple devices and unsupported case. Validate real hardware on both OS; fixture tests do not prove device support.

## F03 Volume — implement including output choice
- Slider 0–100, mute toggle, display default output, supported output selection. Native external changes sync; hardware/HDMI fixed-volume devices show unavailable rather than pretend. Implement Windows Core Audio integration. Share audio service using leases, not duplicate polling. Preserve previous mute level as OS allows.
- Dragging slider consumes gesture, never changes page. Keyboard focus supports adjustment and accessibility value. Tests: external change, output unplug, fixed volume, mute round trip, rapid sliders, controls module disabled independently.

## F04 System Stats — implement
- CPU/RAM/GPU/network/battery/clock, supported temperature. Page with readable metric hierarchy; optional compact low battery/charging and selected metrics. Stats sampling while visible, minimal collapsed updates only if selected. Implement native Windows metrics, valid sample delta and units, unavailable state for missing GPU/temp, desktop without battery.
- Settings: selected metrics, refresh policy within safe bounds, battery alerts. Tests: CPU counter reset, sleep, network adapter change, battery absent, temperature unsupported, stop timers when disabled. Do not add world clock or analytics.

## F05 Quick Control Centre — implement
- Page: brightness where supported, audio output/mute via shared service, supported Wi-Fi/Bluetooth controls, power mode and explicit lock/sleep actions. Capability adapter returns supported/read-only/unavailable with reason and optional OS Settings link. Do not require admin, shell hacks or private APIs. A lock/sleep action must be deliberate (confirm if accidental activation likely), never triggered by activity or AI. No camera/mic monitoring feature.
- Update from native readbacks, rollback failed toggles, prevent rapid duplicate requests. Test external changes, unsupported monitor, denied operations, offline Wi-Fi, power actions in safe test environment. On Mac unsupported controls fall back to OS UI; Windows brightness depends on hardware. No overclaim.

## F06 Color Picker — implement
- User starts picker, selects pixel, copies sRGB #RRGGBB, recent swatches. Escape cancels without change. Implement explicit Windows pixel picker. No screenshot library, OCR or continuous capture. Use picker ownership and focus restore; remove hook/overlay on cancel/disable/quit. Test DPI/mixed monitors, keyboard cancel, copying, unavailable permission, screen share privacy.

## F07 Notifications — implement
- Page: app-generated and explicitly integrated script/app alerts, timestamps, unread, dismiss/clear, source mute, safe action buttons. No interception/aggregation of arbitrary OS notifications. Implement `notify` CLI, current-user pipe/socket and optional authenticated loopback HTTP using the new protocol in SYSTEM_ARCHITECTURE.md. Default listeners off with feature, explicit opt-in for integration transports. Bound history (500 entries / 1–30 days); redact sensitive content in logs. Internal reminder/peek delivery may use a shell event independently of this history module.
- Settings: duration, sound, quiet hours, source mutes, activity priority, retention. Respect fullscreen and user priority; no focus theft. Safe actions are explicit, validated, no arbitrary shell commands. Test invalid payload/auth, duplicate IDs, timeout, action once, disable listener, unread state, expiry, quiet time.

## F08 File Tray and Phone Sharing — implement
- Page: file references, previews, open/reveal, export copy, drag in/out, remove reference without deleting source. Bounded items/preview memory; broken path clear. Implement Windows native file drop and LAN QR share with common protocol fixtures.
- No listener until user starts session. Random high-entropy token, short expiry (15 min initial), explicit files, cancellation, size/rate/path limits, safe destination, no arbitrary directory listing; evaluate plain HTTP confidentiality limitations, show trusted-network warning and no Internet exposure. No automatic firewall changes. Stop on expiry/disable/sleep/quit. Test Android/iPhone browser in LAN, cancellation, denied permission, expired/wrong token, traversal, oversized upload, disk full, lost network, same-name collision. Use synthetic files.

## F09 Smart Clipboard — implement
- Page: bounded history text/code/link/image filters, pin/unpin, copy/delete/clear, dedup by normalized type + exact content hash (no destructive whitespace normalization for code), reusable snippet titles/tags and privacy exclusions. Start only by opt-in, honor OS concealed/transient/excluded formats, ignore own writes, optional persistence off by default. Initial proposed caps 40 entries, 8 MB image total, 200k text chars; pinned/snippet limits explicit (e.g. 100 snippets, 1 MB aggregate text), never silently discard pinned data; prompt before limits. Local filtering within page is not Universal Search.
- Windows WM_CLIPBOARDUPDATE. Sensitive filters best-effort, never promise perfect secret detection. Optional selected-item AI action previews content before sending, only when assistant enabled/configured. Test duplicate, Unicode, large image, password-manager markers, retention, disable stops listener, no cloud on copy, secret exclusion/export.

## F10 Quick Notes — implement
- Default page with single scratchpad using fresh local note storage (REFERENCE_FEATURE.md), editable multi-line text and save state (Saved/Editing/Not saved), safe clear/undo; no note sync or external search. Enforce 100k Unicode-scalar bound and debounced atomic local save (500 ms proposed debounce), flush on page exit, disable and quit; report error rather than lose text. Preserve caret/selection across page switches. Settings: optional compact note shortcut and data clear. Test edit, restart, disk failure, rapid disable, Unicode, keyboard arrows in text, no accidental navigation. Multiple note documents are not required for MVP.

## F11 Pomodoro — implement
- Configurable focus/break lengths, start/pause/resume/reset, remaining time and completion alert; optionally link to a selected task if Tasks enabled. Wall-clock deadlines with sleep/clock-change reconciliation, no repeating tick if stopped, hidden timer only deadline/required compact refresh. No focus analytics. Test pause/resume, sleep past deadline, clock change, completion once, disable cancels session after confirmation and preserves preferences, task disabled safely detaches.

## F12 Calendar & Agenda — removed in Path 1 trim
- Removed from active scope per user approval (16 December 2026). Must remain absent from registry and navigation.

## F13 Tasks & Reminders — implement
- CRUD local tasks: title, optional description, priority, due date/time, completed, recurrence and reminder time. Quick add, Today/Upcoming/Completed filters, complete/reopen, snooze and delete. Local durable store, one-shot next deadline scheduler, dedup occurrence IDs, reconcile after wake/clock change; recurrence daily/weekly and optional weekdays initially. Link task to Pomodoro only if enabled; no OS task scheduler UI. Tests: due now, DST/overdue, repeated reminder once, snooze, task deletion cancels schedule, optional notification module off, disable stops scheduled work.

## F14 Habit & Water Tracker — implement
- User-defined hydration target and unit (mL/L; optional fl oz display), add quick quantity, undo last log, daily progress, custom habits with daily completion/count, optional reminders and reset by local date. Goals are user choices, not medical recommendations. No background health surveillance or analytics. Bound history, allow clear/export of local data via privacy tools. Test zero/invalid amount, unit conversion, midnight/DST, correction, reminder disabled, persisted log, disable stops reminders.

## F15 Custom Workspace Profiles — implement
- Manually create, duplicate, rename, reorder, select, export/import and delete custom layouts. Profile holds page sequence, visibility, individual page size preferences, appearance override, activity priority override if chosen. Global feature gates, credentials, permissions and monitor identity are not imported through profiles. Active default profile always exists internally; optional profiles page adds switcher, Settings manages profiles. No automatic switching based on foreground app, AI, time or events. Test disabled pages filtered without losing slots, profile with zero visible pages, deleting active selects default, invalid import rollback, multiple monitors fallback.

## F16 Nexora AI Assistant — new/default visible
- Page: configure-provider empty state, provider/model badge, chat transcript, prompt input, submit/cancel, copy response, retry and clear conversation. Explicit cloud BYOK adapters (initial Groq/Gemini targets) and Ollama-compatible local endpoint, no model download/daemon start automatically. Stream asynchronously and cap output/input/history. Local provider can work offline only if configured/model available; cloud may have quotas/charges. Settings manages keys via OS vault, model, local URL, optional history off by default, delete. No automatic screen/clipboard, tools/commands, agent execution or context collection. Treat responses as text/untrusted Markdown, no automatic link visits.
- Test unconfigured default sends zero traffic; invalid key, 429, timeout, cancellation, local unreachable, partial stream, malformed response, context budget, switch page preserves conversation, disable cancels streams and clears sensitive memory; no keys in logs. See architecture contract.

## F17 AI Usage Monitor — implement
- Implement `ai` to track supported Claude/Codex usage, quota/reset when available, shortcuts to explicitly configured AI apps (not a universal launcher). No required cloud account. Show unknown/unavailable, stale timestamp and manual refresh. Use supported CLI/service methods with consent; do not extract secrets from other apps without permission. Respect rate limits, no background usage requests unless enabled/gate and permitted. Test CLI absent, session expired, quota unknown, stale, gate off, disable no provider.

## F18 Coding Agents — implement/optional developer
- Show supported live sessions (Claude Code, Codex, T3 only if supported and verified), state working/waiting/completed/error, project association, attention-required alert, explicit open/resume session where supported. Implement a versioned, consented Nexora hook/consumer protocol, validate events and owner paths. Preserve external config; install/uninstall only own hook with consent. Never approve arbitrary tool commands on behalf of user; surface attention and safe link to original session, use explicit authenticated action only if the integration supports it safely.
- Test event ordering/duplicates, stale PID/session, unsupported adapter, hook uninstall, gate off, no residual polling, multiple sessions, notification module off.

## F19 Mini Developer Dashboard — new/optional developer
- User selects local project folders; read-only Git branch/dirty count/last commit, manually configured local server ports/health, explicit open IDE/folder/localhost/project link. Build status only from authenticated supported local integration events (not invented CI status). Compose optional agent/usage summaries via typed read-only snapshots when respective modules enabled; do not turn them on automatically. No contribution graph, GitHub login, terminal, API tester or arbitrary shell command execution.
- Use structured Git args, no network Git commands, bounded status output/timeouts, canonical paths, local ports only by default. Visible or low-rate user-configured checks, cancel on disable. Test no Git, detached HEAD, missing repo, spaces/symlinks, port down, stale results, malicious path/args, gate off.

## F20 Settings — core
- Always-visible fixed gear in expanded header across every page, empty state and animation; one click native singleton window. Tray/menu-bar and hotkey alternative. Full sidebar, search settings only, Island Studio, Module Layout Studio, feature manager, profiles, display/animation/appearance controls, activity priority, per-feature preferences, privacy/export/reset/about. Immediate safe apply + undo/reset, validation, atomic persistence. No grid editor. See DESIGN and UI_UX_CONTRACT for detailed criteria. Tests: all pages, zero modules, repeated open, change/undo/reset/restart, import invalid, accessibility and safe position rescue.
