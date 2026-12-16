# Nexora 1.0 — Privacy Policy & Local-First Commitments

Nexora is a local-first Windows Dynamic Island with **zero telemetry**, **zero mandatory cloud accounts**, and **zero default network traffic**.

## 1. Data Storage & Encryption
- **Settings, Quick Notes, Tasks, Habits, AI config:** stored locally in `%APPDATA%\Nexora` using atomic file replacement.
- **API Keys (BYOK AI):** stored exclusively in encrypted Windows OS storage (**Windows DPAPI Vault** via `CryptProtectData`). Keys are never saved in `general.json`, `assistant.json`, logs, or portable exports.
- **Portable Config Exports:** exclude credentials, developer paths, and machine-specific data, and validate imports strictly (disallowing hidden module activation or Developer Mode escalation).

## 2. Network Traffic Policy
On fresh install and default operation, Nexora performs **zero outbound network requests**:
- **AI Assistant:** Disconnected (`Off`) by default. Requests occur **only** after you configure either:
  - **BYOK Cloud (Groq or Gemini):** sends only your explicit prompt/attached preview directly to `api.groq.com` or `generativelanguage.googleapis.com` using your own key.
  - **Local Llama (Ollama):** connects strictly to local loopback (`http://127.0.0.1:11434`) unless you explicitly allow a remote URL.
- **File Tray LAN Share:** Listener is off until manually started by you; creates an ephemeral 128-bit+ random token session restricted to your local network with strict filename/path sanitization and traversal rejection.
- **Update Checks:** Manual choice (`Manual`, `Notify`, `Off`); unsigned/dev builds never query production release endpoints automatically.

## 3. Data Retention & Deletion
- **Clipboard History:** module off by default; when enabled, password-manager concealed formats are ignored and persistent disk history stays opt-in.
- **AI Chat History:** session-only by default (cleared when you exit or disable the module) unless you enable local history in Settings.
- **Uninstall:** Uninstalling Nexora removes application binaries and shortcuts while keeping your local notes/settings untouched unless you delete `%APPDATA%\Nexora`.
