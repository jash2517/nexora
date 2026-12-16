# Nexora 1.0 — Security, privacy, licensing and release contract

## 1. Trust model and threats

Nexora runs with the current desktop user's privileges. It can access sensitive local data, interact with OS, accept explicit local integrations and optionally contact cloud services. No mandatory account/backend. Trust boundary is not “everything local is safe”: malicious clipboard content, IPC clients, LAN peers, file paths, imported settings, agent event payloads, remote AI output and updates are untrusted. Do not request administrator/root access to bypass platform limitations. Minimize OS permissions; do not implement rejected capture monitoring or automation.

| Boundary | Threat | Required control |
|---|---|---|
| Clipboard/notes | secrets, unexpected persistence or upload | opt-in clipboard, exclusion formats, bounded history, history off default, explicit AI preview, local data deletion |
| Settings import | code execution, huge/deep input, unsafe placement, hidden enablement | schema allowlist, length/depth/count/range, no executable content, preview diff, explicit confirm, safe geometry, no permissions/gate activation |
| AI API | exposed keys, prompt injection, unauthorized actions | OS vault, explicit sends, bounded streaming, HTTPS, output untrusted text, no tools/commands/screen capture, no secret logs |
| Local AI | arbitrary endpoint or hostile response | loopback default, explicitly confirmed remote config if supported, timeout/limit, no auto model/daemon start |
| Calendar | token leakage, excess scope, unsafe join URL | read-only consent, own OAuth clients, PKCE where supported, vault, disconnect, explicit safe HTTPS link open |
| IPC/CLI | unauthorized notification/agent events, injection | current-user ACL/socket mode 0600, authenticated optional loopback, validate schema/origin/host/rate/size, no arbitrary commands |
| LAN sharing | unauthorized read/write, sniffing, traversal, DoS | user-started scoped session, 128-bit+ token, expiry, limits, safe names/destination, trusted-network warning or secure transport, stop listener |
| Developer dashboard | command injection, malicious repo/config, scanning | read-only Git structured args, timeout/output bounds, disable dangerous config/hooks where applicable, no remote fetch, canonical selected paths, configured loopback ports only |
| OS integration | privilege abuse, unexpected lock/sleep | explicit actions, supported API and permission checks, honest fallback, no admin hacks |
| Supply chain | malicious dependencies/updates | pinned reviewed deps, license audit, signed/verified channel, correct artifact, rollback, secrets in protected CI |

## 2. Independent identity and coexistence (mandatory before distribution)

Create independent identity from the first scaffold. Product executable `Nexora.exe`; proposed identifier `dev.nexora.desktop` only after ownership/uniqueness verification. Own `%APPDATA%\Nexora`, CLI, mutex, instance env, named pipes, Credential Manager/DPAPI Vault, notification endpoints and logs. Bind errors show unavailable, never steal ports. Separate update artifact metadata/channels. No default telemetry or analytics in MVP. Never embed third-party product keys, OAuth secrets, signing keys or update feeds. Use independent original icons, wordmark and website assets.

Use static search plus runtime network trace to confirm no unconsented destinations on launch, default settings, updates, website and optional integrations. Test isolated instances with distinct data roots and IPC, own hook targets and no cross-control. Uninstall removes only Nexora artifacts/hooks; preserve data unless explicitly deleted. No automatic import from other apps. Choose and publish an appropriate open-source license with owner approval (MIT recommended), include notices for actual dependencies/assets, audit native glyph/font/library redistribution. Never strip copyright or license notices from third-party code.

## 3. Data minimization and user controls

| Data | Default behavior / retention | Controls |
|---|---|---|
| Settings/profiles | local, persisted atomic bounded | export/import safe fields, undo/reset, delete separate |
| Notes | local, autosave | clear/undo/export, no cloud |
| Clipboard | module off; history persistence off when enabled | pause/disable, pins/snippets, clear, retention/exclusions; no guaranteed secret detection |
| Files | references, bounded previews, explicit copies/transfers | remove ref, session cancel, clear metadata; no automatic upload |
| Calendar | disconnected; bounded cache when authorized | revoke/disconnect/clear, show freshness |
| Tasks/habits | local bounded records; user-created | export/clear, no medical claims |
| AI | default visible but no provider traffic, history off | explicit provider/credential/model, prompt preview, cancel/delete, local option |
| Usage/agents/dev | off/gated, selected integrations only | consent, hook uninstall, clear cache, no arbitrary agent commands |
| Notifications | off, bounded history if enabled | mute/retention/clear, optional transport only |
| Logs | local technical diagnostics, rotate/cap | view/export sanitized logs, clear; no payloads/keys |

Store secrets only in native secure storage, never in JSON, clipboard export, config backups, crash reports, URL query strings, CI artifacts or screenshots. Protect files with user-only permissions; use secure OS APIs for OAuth refresh and deletion. No reliance on plain local persistence as encryption; be honest that notes/other data at rest may be readable by same user or backups. AI prompt contains only user text/explicit chosen context; cloud provider receives that content under its terms. Warn about charges/quotas; no promises of unlimited free AI. Local model separate runtime and hardware. Do not send diagnostic payloads to remote services. Redact credentials and paths/content before support export; allow user review. No network access until feature/provider configured, except explicitly authorized update check. A revoked OS permission produces actionable unavailable state and stops dependent operations.

## 4. Secure implementation specifics

**IPC/notifications/agents:** bound JSON depth, body size, fields, IDs, queue and retention; validate current owner and generation; loopback only for HTTP with bearer token, reject unsafe host/origin, no permissive CORS, rate-limit; named pipe current-user ACL. Consumer queries read bounded existing memory, never initialize off providers. Actions tied to notification ID/session, expire and resolve once; no executable command fields. Agent hooks explicit opt-in, backup user config, merge exact owned entries, uninstall only own entries; no credential scraping or arbitrary PID kill. Unsupported usage adapters show unavailable.

**LAN:** Implement short-lived token sessions; evaluate confidentiality and do not claim encryption if not present. Prefer encrypted/authenticated transport if practical for browser devices; if trusted LAN HTTP is used, clear warning before start, no sensitive transfer suggestion, no public bind/tunnel/port forward, session token at least 128 bits random and single scope, no logging full URL. Require explicit destination, reject traversal, symlinks/alias escapes, control chars, reserved names, oversized bodies, unknown routes and ambiguous lengths; stream with bounded memory, safe temp file then atomic final placement, collision-safe naming, quotas, idle/total timeout, cancellation cleanup. Never execute uploads. Stop on sleep/expiry/module off/quit. Test hostile peer cases using isolated LAN.

**External adapters:** HTTPS verify certificates, no disabling validation; allowlist endpoints, bounded redirect policy; timeouts and cancellation, no automatic expensive retry. Local model endpoint loopback default. Render AI/remote text as untrusted, safe links explicitly opened, no HTML script/tool execution. Validate calendar URLs and external links before OS open. Git subprocess args not shell strings, disable unneeded optional locks/config execution; audit malicious repo paths, local probes only approved port list and loopback, no scan. No OS credential borrowing. Permission requests follow explicit feature enablement, not preview or default launch.

## 5. Release and update pipeline

Create independent release workflows and updater checks for Windows (`x64` Setup & Portable). Windows signed installer and signed update manifest when signing identity is configured. Configure verified release repository, keys and signing identities privately; no production update until trust chain verified. Checksums alone are not authenticity: verify signatures and hash before extraction/replace; reject wrong OS/arch/variant/version/signature/hash, enforce safe paths and no unsigned downgrade, rollback/recover interrupted update. Unsigned dev builds never query production feed. Manual update choice; no mandatory hosted server.

Release artifact plan: Windows native installer and portable archive consistent with tested packaging profiles. Do not claim Store/MSIX distribution unless verified. Provide SHA-256 manifest and signed release information, source revision, supported OS/hardware, license/credits, changelog, privacy policy, install/uninstall guide, known platform gaps. Website uses own download URLs and original assets, no analytics. Build provenance, pinned dependency versions, dependency/SBOM inventory where feasible. CI secrets restricted to authorized release workflow/environment, least privilege, no secrets exposed on PR from fork. Review artifact contents before publication. Code signing may require paid developer account; user must authorize expenses and publication. Never overwrite a release artifact silently.

## 6. Security release gates (test IDs)

| ID | Required evidence |
|---|---|
| S01 Identity | static executable/resource/config audit + runtime network capture; coexistence no shared roots/mutex/IPC/hooks/updates |
| S02 Secrets | scan source/build artifacts/settings export/logs/crash/test captures; test key removal and revoked account; no secrets |
| S03 Default network | fresh launch and five default pages no unconfigured cloud/AI/LAN/clipboard/dev traffic; update choice respected |
| S04 Lifecycle | per-module off cancels resources, no delayed requests or callbacks, shared lease only if active owner |
| S05 IPC | unauthenticated, wrong owner/token/Origin/Host, oversized/malformed, duplicate/expired action all rejected; disabled endpoint closed |
| S06 LAN | wrong/expired token, traversal/symlink, oversized, cancellation, collision, disk full, sleep; listener stops, trusted LAN warning or verified secure transport |
| S07 Imports | invalid/large/deep/unknown keys, offscreen geometry, feature activation via profile, executable content all safe/rejected; rollback |
| S08 AI/calendar | auth error/quota/cancel/malformed, invalid TLS, unsafe links, no automatic send/action, token stored securely |
| S09 Developer | malicious repo path, argument injection, missing Git, malicious event, invalid port, gate off, hook uninstall preserves unrelated config |
| S10 Updates | wrong signature/hash/variant/OS, unsafe archive, interruption/recovery, independent feed, signed Mac and Win trust path, no unintended downgrade |
| S11 Licensing | Nexora license and dependency notices included, dependency/asset audit, original brand, no borrowed credentials |
| S12 Release | actual verified install/upgrade/uninstall on both native OS, documented gaps, user authorization, no untested claims |

If any gate fails, stop release and remediate. A proposed integration or mock is not proof of real provider functionality. Record exact evidence, blockers and remaining costs. No security guarantee beyond verified implementation and tests.
