# Insight KeyHaven — User Guide

Welcome to **Insight KeyHaven**, your 100% offline Windows vault for managing website logins, desktop application accounts, software licenses & serials, payment cards, secure notes, and encrypted documents.

---

## 1. Security & Zero-Cloud Architecture
- **Local Military-Grade Encryption:** Your master password derives a protection key via **Argon2id**, and every record and attachment is encrypted locally using **AES-256-GCM** inside an isolated SQLite vault.
- **100% Offline:** No cloud servers, no telemetry, and no external sync.
- **Auto-Lock & Memory Protection:** Automatically locks on idle or Windows lock (`Win + L`), wipes sensitive keys from memory, and clears copied secrets from the clipboard.

---

## 2. Creating & Unlocking Your Vault
1. On first launch, choose a strong **Master Password**.
2. **Important:** Your Master Password is never stored. Save it safely and generate an **Emergency Kit** from the Backup Center.

![Create Vault](screenshots/create_vault_100.png)

3. Enter your Master Password to unlock your vault, or enable **Fast Local Unlock** (DPAPI) on your personal PC.

![Unlock Vault](screenshots/unlock_100.png)

---

## 3. Dashboard & Quick Search
- The Dashboard displays live vault metrics (Websites, Applications, Serials & Keys, Secure Notes), security status, and your local vault path.
- Press `Ctrl + K` inside the app for instant search, or `Ctrl + Alt + K` anywhere in Windows to open the **Quick Launcher**.

![Dashboard](screenshots/dashboard_1366x768_100.png)

---

## 4. Websites & Logins
- Click **+ Add Website** to store website URLs and multiple login accounts (email/username, password, TOTP 2FA).
- Filter by tags or search instantly, and expand any site card to copy credentials.

![Websites](screenshots/websites_100.png)

---

## 5. Desktop Applications & Auto-Type
Manage desktop software that requires email/username + password logins (e.g., Steam, Epic Games, Office, developer tools):
1. Click **+ Add Application** → **Browse (.exe)** and select the application's executable file.
2. KeyHaven automatically reads the **Product Name**, **Vendor**, **Install Path**, and extracts the real **Application Icon**.
3. Add one or more accounts, then use **Auto-Type** (or press `Ctrl + Alt + K` while the target app window is active) to type credentials automatically.

![Applications](screenshots/apps_100.png)

![Application Details](screenshots/appdetail_100.png)

---

## 6. Software Licenses & Serials
- Organize product keys, activation codes, and registration emails hierarchically by **Brand → Application → Keys**.
- Filter by brand, application, or status (`All` / `Active`).

![Licenses](screenshots/licenses_100.png)

---

## 7. Payment Cards
- Store encrypted payment cards (`Cardholder Name`, `Card Number`, `Expiry`, `CVV`, `Bank`, `Brand`).
- Card numbers are masked by default (`•••• •••• •••• 1234`) with reveal/hide and auto-clearing clipboard copy.
- With the Browser Extension connected, checkout card fields (`cc-number`, `cc-exp`, `cc-csc`) are detected for one-click autofill.

---

## 8. Secure Notes, Documents & Password Generator
- **Secure Notes & Encrypted Documents:** Store API keys, recovery codes, and sensitive files (PDFs, IDs) encrypted inside the vault.
- **Password Generator:** Generate cryptographically random passwords (`CSPRNG`) with customizable length, character sets, and ambiguous character exclusion.

![Secure Notes](screenshots/securenotes_100.png)

![Password Generator](screenshots/passwordgenerator_100.png)

---

## 9. Security Center & Smart Import / Export
- **Security Center:** Audits weak, reused, or compromised passwords.
- **Smart Import Center:** Auto-detects and imports from **Chrome / Edge CSV**, **Bitwarden (CSV/JSON)**, **KeePass CSV**, **1Password CSV**, **Canonical CSV (52 columns)**, INI/TXT key lists, folders, and ZIP archives, with duplicate detection.
- **Export Hub:** Export in 6 formats (`XLSX`, `Canonical CSV`, `JSON`, `XML`, `HTML`, `TXT`).

![Security Center](screenshots/securitycenter_100.png)

![Import Center](screenshots/importcenter_100.png)

---

## 10. Encrypted Backups & Emergency Kit
- Create portable encrypted `.ikhvault` backups protected by an independent backup password.
- Generate a printable **Emergency Kit** HTML sheet with recovery instructions.

![Backup Center](screenshots/backupcenter_100.png)

---

## 11. Browser Extension (Edge / Chrome)
1. Install **Insight KeyHaven — Password Manager** from Microsoft Edge Add-ons (Store CRX ID: `njbheeagbmedpeapcppihmmeofgiofae`), or load `BrowserExtension` unpacked in Developer Mode.
2. Open **Settings → System & Tray** in Insight KeyHaven and click **Register Browser Extension**.
3. Open any login or checkout page in your browser to autofill credentials and payment cards locally.

![Settings](screenshots/settings_100.png)
