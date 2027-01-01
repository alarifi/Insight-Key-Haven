<p align="center">
  <img src="src/InsightKeyHaven.App.Wpf/Assets/Brand/KeyHaven_AppIcon_128.png" alt="Insight KeyHaven" width="96" />
</p>

<h1 align="center">Insight KeyHaven — بيت الأسرار</h1>

<p align="center">
  <strong>Private, 100% Offline Windows Password, Desktop App, Software License &amp; Payment Card Vault</strong><br/>
  Built with C# / .NET 10, WPF, SQLite, Argon2id &amp; AES-256-GCM
</p>

<p align="center">
  <a href="docs/USER_GUIDE_EN.md">User Guide (EN)</a> •
  <a href="docs/USER_GUIDE_AR.md">دليل المستخدم (AR)</a> •
  <a href="docs/InsightKeyHaven_User_Guide_EN.pdf">PDF Guide</a> •
  <a href="SECURITY.md">Security Policy</a> •
  <a href="SHA256SUMS.txt">SHA-256 Checksums</a>
</p>

---

## Overview

**Insight KeyHaven** is a zero-cloud, privacy-first Windows vault designed to store and organize your most sensitive digital assets locally under military-grade encryption (**Argon2id** key derivation + **AES-256-GCM** record-level encryption).

- **Default Language:** English (`LTR`), with instant switching to **Arabic (`RTL`)** in Settings.
- **100% Offline Vault:** Your Master Password and encrypted SQLite database never leave your PC.
- **Themes:** Includes **Obsidian Dark** and **Daylight Light** themes.

---

## Key Features

| Module | Capabilities |
|---|---|
| **Websites & Multi-Logins** | Store website URLs, multiple accounts per site, TOTP 2FA secrets, tags, and favorites. |
| **Desktop Apps & Auto-Type** | Link Windows `.exe` files with automatic metadata & icon extraction (`FileVersionInfo` + `.ico`), foreground window matching, and `SendInput` Auto-Type (`Ctrl+Alt+K`). |
| **Software Licenses & Serials** | Hierarchical **Brand → Application → Keys** view with activation codes, registration emails, and status filtering. |
| **Payment Cards (Pro)** | Encrypted storage for payment cards (`CardNumber`, `Expiry`, `CVV`) with masked display, auto-clearing clipboard, and browser checkout autofill. |
| **Secure Notes & Documents** | Store API keys, SSH keys, recovery codes, and encrypted files (PDFs, IDs) inside the vault. |
| **Smart Import & Export** | Auto-detects Chrome, Edge, Bitwarden (CSV/JSON), KeePass CSV, 1Password CSV, Canonical CSV (52 columns), INI/TXT key lists, and ZIP archives; exports to 6 formats (`XLSX`, `Canonical CSV`, `JSON`, `XML`, `HTML`, `TXT`). |
| **Browser Extension (Edge / Chrome)** | Manifest V3 extension communicating strictly locally over Windows Native Messaging (`com.insight.keyhaven`, Edge Store CRX ID: `njbheeagbmedpeapcppihmmeofgiofae`). |
| **Encrypted Backups & Emergency Kit** | Portable `.ikhvault` encrypted backups, printable HTML Emergency Kit, DPAPI Fast Local Unlock, and Windows Hello prompt support. |

---

## Editions: Trial vs Pro

- **Trial Edition:** Up to **50** websites/desktop app accounts, **10** software serials, **10** secure notes, **2** encrypted documents, and up to **25** records per import. Reading, unlocking, and backing up existing data are always available.
- **Pro Enterprise Edition:** Unlimited accounts, apps, serials, notes, documents, unlimited Smart Import & 13-sheet XLSX export, and encrypted **Payment Cards** with browser autofill.

---

## Screenshots

<p align="center">
  <img src="docs/screenshots/dashboard_1366x768_100.png" alt="Dashboard" width="48%" />
  <img src="docs/screenshots/websites_100.png" alt="Websites" width="48%" />
</p>
<p align="center">
  <img src="docs/screenshots/apps_100.png" alt="Desktop Apps" width="48%" />
  <img src="docs/screenshots/licenses_100.png" alt="Licenses" width="48%" />
</p>
<p align="center">
  <img src="docs/screenshots/importcenter_100.png" alt="Smart Import Center" width="48%" />
  <img src="docs/screenshots/settings_100.png" alt="Settings" width="48%" />
</p>

---

## Installation & Build

### Option 1: Windows Installer (Recommended)
Download `InsightKeyHaven_Setup_v0.8.1.exe` from the **Releases** tab and verify its checksum against `SHA256SUMS.txt`. Installs cleanly to `C:\Program Files\Insight Software\Insight KeyHaven`.

### Option 2: Build from Source
Requirements: **Windows 10/11 x64** and **.NET 10 SDK**.

```powershell
dotnet restore src\InsightKeyHaven.App.Wpf\InsightKeyHaven.App.Wpf.csproj
dotnet publish src\InsightKeyHaven.App.Wpf\InsightKeyHaven.App.Wpf.csproj -c Release -o dist\app
dotnet test InsightKeyHaven.sln -c Release
```

---

## Verification & Integrity

- Official releases include `SHA256SUMS.txt` for verifying downloaded binaries.
- Built by **Insight Software**.
