# Nexora — Reference feature: Quick Notes (F10)

This is the only reference feature supplied in this greenfield pack. It describes a useful established interaction pattern: a local scratchpad, immediate text updates, delayed atomic save, no work while idle. The pseudocode and architecture below are independently written for Nexora. No copied implementation, external application files, service endpoints, or code dependency is included. Treat it as the first real end-to-end vertical slice and a pattern for future modules, not a separate product capability.

## User behavior

Quick Notes is enabled by default, fourth in the horizontal sequence. Open the island, navigate to Notes, type immediately, see a subtle Editing → Saved indicator. Read existing note asynchronously; an edit made before load completion always wins, including an intentional empty edit. Keep one scratchpad for MVP; no multi-document editor, search across apps, rich text, sync or AI call. Support multiline Unicode, selection/caret, undo/redo and safe Clear with undo. Show last saved time and optional word count. Leave page and return without losing a character. Fixed Settings stays visible above the page, even while typing. Arrow keys belong to the editor when focused. No page swipe on text selection drag. Disable removes the page and stops pending work after safe flush; re-enable reloads the saved note.

## Independent design

Core state: `{text, editRevision, persistedRevision, loadGeneration, modifiedAt, saveStatus, selection, error}`. SaveStatus = loading/clean/dirty/saving/failed. Per-feature owner scope, lifetime cancellation, a single serialized write actor/worker. The file is `note.txt` UTF-8 under Nexora data root; max 100,000 Unicode scalar values, reject or visibly truncate excess without splitting grapheme clusters. Bound raw bytes before decode (e.g. 400 KiB plus BOM allowance); malformed file is preserved and surfaced, not silently overwritten. Only user-triggered edit or flush writes. Debounce 500 ms after last edit, not repeating timer. Save uses temporary file in same directory, flush according to durability policy, atomic replace; serialize writes; ensure older revisions cannot overwrite newer ones. Temporary files cleaned after failure, retain previous good note. No log of note content, no telemetry, no requests.

```text
start(owner):
  generation = owner.generation
  begin async read bounded file on worker
  on result on UI executor:
    if owner stale: discard
    if editRevision == revisionAtLoadStart: apply loaded text
    else: keep current draft and schedule save
    if read failed: show recovery, do not silently replace original

onUserEdit(text):
  enforce limit, increment revision, publish draft immediately
  status = dirty
  cancel prior debounce; schedule one-shot 500ms

saveLatest():
  enqueue latest immutable snapshot in serial writer
  writer persists snapshot atomically, never concurrently
  on completion: ignore stale owner; if current revision == snapshot revision
    mark saved only if successful; else mark dirty/failed and retain draft
  if newer unsaved revision exists: ensure another bounded save is scheduled

onPageLeave(): request flush; retain draft and caret in module state
onDisableOrQuit():
  stop input and invalidate UI owner generation
  cancel debounce, await serialized flush within documented timeout
  if failed: preserve recovery draft and show retry/cancel disable or quit
  unregister page and listeners; dispose writer and references
```

The shutdown coordinator owns flush completion even after UI generation is invalidated. Never block UI waiting on its own dispatcher. Use `CancellationTokenSource` plus `SemaphoreSlim` or bounded channel and async file IO in C#. Create clean storage and editor adapters. UI controls: WPF multiline TextBox bound to view model. Update editor only for external load/reset, not each status notification; avoid caret jump. Native accessibility label “Quick Notes”, save status announcement on failure, no screen-reader spam per keystroke.

## Suggested testable interfaces

`INoteStorage`/`NoteStorage`: load, saveAtomically(snapshot), recover; fake storage injects delayed load, disk full, access denied, interruption. `NoteController`: start, edit, flush, deactivate; owns state and persistence coordinator. Pure scheduler abstraction/fake clock for debounce tests. Module factory contributes a page descriptor, no extra global registry or recurring service. Settings may reset preferences, never delete note text without explicit confirmation. No public CLI for note content.

## First vertical slice acceptance

| Case | Setup/action | Expected |
|---|---|---|
| R01 | Fresh app, Notes enabled, navigate from Media to Notes | Empty editor or saved text, fixed gear, no fake sample note |
| R02 | Type ten edits within 500 ms | One final debounced write; immediate text response |
| R03 | Edit to empty while load held | Late load does not restore old note |
| R04 | Slow write revision A then edit B | Latest B eventually on disk; A completion cannot mark B saved |
| R05 | Disk failure | Explicit failed state; draft remains, retry works |
| R06 | Page switch during debounce | Flush or eventual save, draft and caret retained |
| R07 | Disable during save | Safe final flush, page/owner disposed, no timer/listener remains |
| R08 | Re-enable and restart | Saved content restored; no leaked callbacks |
| R09 | 100k scalar limit, emoji and invalid UTF-8 | No broken text; explicit error or safe limit; preserve original |
| R10 | Type/arrow/select text while horizontal navigation available | No unintentional page movement; keyboard shortcuts still work outside editor |
| R11 | Idle after save for 60 s | No recurring writes, note polling, network or animation work |
| R12 | Settings theme/resize during unsaved edit | No loss of text/focus/selection; same shell state |

Run tests on both platform cores plus real native editors. Record native screenshots/recordings, test output and file persistence proof without personal note content. This example is behavioral guidance and pseudocode, not tested source. Begin the core/test slice during N05 and wire the real native page by N09; validate the UI gate, then complete its full regression suite during N12. Do not bypass N04–N11 UI gate.
