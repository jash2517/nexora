# Nexora 1.0 — Shared Data & Persistence Schemas

All persisted files use UTF-8 JSON (except `note.txt` plain UTF-8 text) with `schemaVersion: 1`, atomic temp-file write + replace, and last-known-good `.bak` recovery. Corrupt files are quarantined to `<filename>.corrupt.<timestamp>` without deleting user content.

## `general.json`
- `schemaVersion`: `1`
- `enabledModuleIds`: `string[]` — default `["media", "volume", "stats", "note", "assistant"]`; filtered strictly against `spec/features.json` configurable IDs; unknown/excluded IDs ignored.
- `developerMode`: `bool` — default `false`. Gate required for `ai`, `agents`, `devdashboard`.
- `activeProfileId`: `string` (UUID) — default `"00000000-0000-4000-8000-000000000001"` (`Default` profile).
- `material`: `"solid" | "glass" | "hybrid" | "custom"` — default `"solid"`.
- `theme`: `"dark" | "light" | "system" | "custom"` — default `"dark"`.
- `customAppearance`: `{ backgroundHex, surfaceHex, textPrimaryHex, textSecondaryHex, accentHex, borderHex, opacity (60..100), cornerRadius (8..32), sizeScale (85..125), fontScale (90..130), borderWidth (0..2), shadow ("off"|"subtle"|"medium"), animationSpeed (0.75..1.5) }`
- `openingMode`: `"both" | "hover" | "click"` — default `"both"`.
- `hoverDwellMs`: `0..500` — default `120`.
- `closeDelayMs`: `100..1200` — default `250`.
- `pinned`: `bool` — default `false`.
- `placementMode`: `"floating" | "attached"` — Windows default `"floating"`.
- `fullscreenMode`: `"hide" | "compact" | "visible"` — default `"compact"`.
- `reducedMotionOverride`: `"system" | "on" | "off"` — default `"system"`.
- `activityDisplayMode`: `"single" | "multiple"` — default `"single"`.
- `activityMaxSegments`: `1..3` — default `2`.
- `activityPriorities`: `string[]` — ordered owner/module IDs.
- `quietHours`: `{ enabled: bool, startMinuteOfDay: 0..1439, endMinuteOfDay: 0..1439 }`.
- `showTrayOrMenuBarIcon`: `bool` — default `true`.
- `launchAtLogin`: `bool` — default `false`.
- `onboardingCompleted`: `bool` — default `false`.
- `updateChoice`: `"manual" | "notify" | "off"` — default `"manual"`.

## `profiles.json`
- `schemaVersion`: `1`
- `profiles`: array of max 30 profiles:
  - `id`: UUID string
  - `name`: string length `1..64`
  - `orderedPageIds`: `string[]` (preserves slots even for hidden or disabled modules)
  - `hiddenPageIds`: `string[]`
  - `pageSizes`: `map<string, { preset: "small"|"standard"|"large"|"custom", width: number, height: number }>`
  - `selectedPageId`: `string?`
  - `appearanceOverride`: optional partial appearance object
  - `activityPriorityOverride`: optional `string[]`
- Portable export excludes credentials, OS permissions, display fingerprints, developer roots, and never activates disabled features or developerMode.

## `displays.json`
- `schemaVersion`: `1`
- `displays`: platform-local entries `{ fingerprint, placementMode, horizontalOffset, topGap, scale, lastSafeFrame }`. Never exported in portable backups.

## `note.txt` & `note.meta.json`
- Plain UTF-8 text bounded to `100,000` Unicode scalar values (max raw decode read `400 KiB + BOM`).
- `note.meta.json`: `{ schemaVersion: 1, modifiedAtUtc, caretStart, caretLength }`.
