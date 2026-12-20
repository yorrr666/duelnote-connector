# duelnote Connector · Windows x64

[Download v0.5.0](https://github.com/yorrr666/duelnote-connector/releases/tag/v0.5.0) · [繁體中文 / English / 日本語](QuickStart.txt) · [duelnote](https://duelnote.pages.dev/)

Optional companion for the duelnote match journal. **Pairing is invite-only.** Manual entry and scoring do not require this app. Independent project, unaffiliated with Konami or Untapped.gg.

## Installation

Choose the MSI for a per-user installation, or extract the portable ZIP. Use one copy at a time. Exit older versions from the tray before upgrading. Both builds are unsigned. Compare the result of `Get-FileHash .\duelnote-Connector-0.5.0-x64.msi -Algorithm SHA256` against the release checksums. This checks file integrity only. Do not disable Windows security features.

## Data flow

- Reader.cs reads Untapped Companion logs and deck data from the current user's roaming profile. It does not control gameplay or read game memory. The app keeps parsed matches locally even before pairing.
- Link.cs uses Windows user protection (DPAPI) for device pairing data. Local match JSON and language preferences under `%LOCALAPPDATA%\duelnote\ConnectorCloud3` are not encrypted by this application. Uninstalling retains them.
- Once paired, the app sends Companion running status and log timestamps to duelnote's Supabase service, and submits eligible new matches including time, deck names and lists, opening hand, draws, public cards, result and turn events. Raw log files are not uploaded. Replays require a separate action. Optional opponent matching uses your supplied public profile to request data from api.ygom.untapped.gg and sends matched opponent names to duelnote.
- Diagnostics.cs requests a public version number from duelnote.pages.dev at startup, every six hours and during diagnostics. It never installs updates. Diagnostics can refresh paired device status. Network requests expose your IP address to the receiving services.
- Exit to stop the app. Revoke access in Sync & devices before leaving a shared PC. Revocation does not erase prior uploads. For account or deletion requests contact the administrator who invited you. Never post pairing codes, profiles, logs or backups in issues.

## Inspect or build

This repository contains the standalone client source and name resources, not the hosted backend. On Windows x64 with .NET Framework 4.8 and Windows PowerShell, run `.\build.ps1`. It retrieves only the public web client configuration and compiles into build. For an MSI, install WiX 4.0.6 on PATH and use `.\build.ps1 -Msi`. Building does not start the client. Compiler metadata and packaging can differ between builds. No byte-for-byte reproducibility claim.

Card names belong to their respective rights holders. No card images or personal match histories are bundled.
