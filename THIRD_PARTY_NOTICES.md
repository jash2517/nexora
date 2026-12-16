# Third-Party Notices — Nexora 1.0

Nexora is independently authored original software licensed under the [MIT License](LICENSE).

## Runtime & Build Dependencies

- **Windows Runtime / WPF (.NET 10 SDK & Windows Desktop Runtime)**  
  - License: MIT License (Copyright .NET Foundation and Contributors)  
  - Included cleanly inside self-contained Windows release builds (`Nexora-Setup-x64.exe` and `Nexora-Portable-x64.zip`).  
  - System icon glyphs rendered at runtime from the host operating system font (`Segoe MDL2 Assets`) without redistributing proprietary font binaries.

- **Test Frameworks (Development & CI Only — Not Shipped in End-User Installers)**  
  - `xUnit` / `xunit.runner.visualstudio` / `Microsoft.NET.Test.Sdk` (Apache-2.0 / MIT).

## Original Assets

- Application icon (`installer/assets/nexora.ico`, `installer/assets/nexora-icon.png`), UI views, QrMatrixGenerator, Local LAN Share UI, and AI Assistant modules are 100% original code authored for Nexora.
- No third-party OAuth secrets, signing keys, analytics SDKs, or WebView/Chromium runtimes are embedded.
