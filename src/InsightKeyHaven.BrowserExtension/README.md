# Insight KeyHaven — Browser Extension (Manifest V3)
*Private, Offline Password Manager & Secure Auto-Fill Extension*

The **Insight KeyHaven** browser extension seamlessly integrates your local, encrypted vault directly into your web browser (Google Chrome, Microsoft Edge, Brave, Opera, and Chromium-based browsers) with **zero cloud dependencies** and **100% offline privacy**.

---

## 🌟 Key Features (100% in English)

1. **Intelligent In-Page Auto-Fill**:
   - Automatically detects login forms, username, and password fields.
   - Displays a sleek Insight KeyHaven shield badge inside credential fields.
   - Fills credentials with a single click and works flawlessly with modern Single Page Applications (React, Vue, Angular).

2. **Automatic Password Capture (Auto-Save)**:
   - When you log in or register on a new website, a discreet banner appears: *"Save password to Insight KeyHaven?"*.
   - Saves new credentials directly into your local encrypted SQLite vault.

3. **Built-in Secure Password Generator**:
   - Generates cryptographically secure, high-entropy passwords.
   - Customizable character sets (uppercase, lowercase, digits, symbols, ambiguous filter).
   - 1-click auto-fill directly into registration fields.

4. **Zero-Cloud Offline Native Messaging Protocol**:
   - Communicates strictly on your local PC via Windows standard Native Messaging (STDIN/STDOUT).
   - Zero telemetry, zero analytics, zero external network requests.
   - State-synchronized with your desktop vault: if your desktop vault is locked, the extension remains locked.

---

## 🚀 How to Install in Your Browser (1-Minute Setup)

### In Google Chrome / Brave:
1. Open Chrome and navigate to: `chrome://extensions`
2. Turn ON **"Developer mode"** in the top-right corner.
3. Click **"Load unpacked"** in the top-left corner.
4. Select the extension directory:
   ```text
   E:\PortableApps\insight software\بيت الاسرار\InsightKeyHaven_Master_v0.8\InsightKeyHaven_App_Executable\BrowserExtension
   ```
5. Pin the **Insight KeyHaven** shield icon to your browser toolbar!

### In Microsoft Edge:
1. Open Edge and navigate to: `edge://extensions`
2. Turn ON **"Developer mode"** in the left sidebar.
3. Click **"Load unpacked"**.
4. Select the same extension directory above.

---

## 🔒 Security Architecture
- **Standard**: Manifest V3 compliant.
- **IPC Protocol**: Local Windows Named Pipe (`\\.\pipe\InsightKeyHaven_IPC_Pipe`) connecting the lightweight native messaging proxy to the running Insight KeyHaven desktop application.
- **Encryption**: AES-256-GCM + Argon2id handled exclusively by the desktop core in RAM.
