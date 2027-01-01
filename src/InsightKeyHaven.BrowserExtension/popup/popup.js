// Insight KeyHaven — Browser Extension Popup Controller
// 100% Offline, Zero-Cloud, English Interface

document.addEventListener("DOMContentLoaded", async () => {
  // Elements
  const tabButtons = document.querySelectorAll(".tab-btn");
  const viewPanels = document.querySelectorAll(".view-panel");
  const vaultStatusPill = document.getElementById("vaultStatusPill");
  const vaultStatusText = document.getElementById("vaultStatusText");
  const btnLockVault = document.getElementById("btnLockVault");
  const viewLocked = document.getElementById("viewLocked");
  const tabLogins = document.getElementById("tabLogins");
  const btnOpenDesktopApp = document.getElementById("btnOpenDesktopApp");
  const btnRetryConnection = document.getElementById("btnRetryConnection");

  // Search
  const searchInput = document.getElementById("searchInput");
  const btnClearSearch = document.getElementById("btnClearSearch");
  const currentDomainBadge = document.getElementById("currentDomainBadge");
  const currentSiteLogins = document.getElementById("currentSiteLogins");
  const allVaultLogins = document.getElementById("allVaultLogins");
  const allLoginsCount = document.getElementById("allLoginsCount");

  // Generator
  const generatedPassword = document.getElementById("generatedPassword");
  const btnRegenerate = document.getElementById("btnRegenerate");
  const btnCopyGenerated = document.getElementById("btnCopyGenerated");
  const btnFillGenerated = document.getElementById("btnFillGenerated");
  const copyAlert = document.getElementById("copyAlert");
  const lengthSlider = document.getElementById("lengthSlider");
  const lengthValue = document.getElementById("lengthValue");
  const chkUppercase = document.getElementById("chkUppercase");
  const chkLowercase = document.getElementById("chkLowercase");
  const chkNumbers = document.getElementById("chkNumbers");
  const chkSymbols = document.getElementById("chkSymbols");
  const chkAvoidAmbiguous = document.getElementById("chkAvoidAmbiguous");

  // Settings
  const nativeHostDot = document.getElementById("nativeHostDot");
  const nativeHostText = document.getElementById("nativeHostText");
  const btnTestNative = document.getElementById("btnTestNative");
  const chkShowInFieldIcon = document.getElementById("chkShowInFieldIcon");
  const chkPromptToSave = document.getElementById("chkPromptToSave");

  let currentTabUrl = "";
  let currentDomain = "";
  let allLoginsData = [];
  let currentSiteLoginsData = [];

  // Tab Switching
  tabButtons.forEach(btn => {
    btn.addEventListener("click", () => {
      tabButtons.forEach(b => b.classList.remove("active"));
      viewPanels.forEach(p => p.classList.remove("active"));
      btn.classList.add("active");
      const targetPanel = document.getElementById(btn.dataset.tab);
      if (targetPanel) targetPanel.classList.add("active");
    });
  });

  // Get active browser tab
  try {
    const tabs = await chrome.tabs.query({ active: true, currentWindow: true });
    if (tabs && tabs.length > 0 && tabs[0].url) {
      currentTabUrl = tabs[0].url;
      try {
        const urlObj = new URL(currentTabUrl);
        currentDomain = urlObj.hostname.replace(/^www\./, "");
        currentDomainBadge.textContent = currentDomain || "active tab";
      } catch {
        currentDomain = "";
        currentDomainBadge.textContent = "active tab";
      }
    }
  } catch (err) {
    console.error("Failed to query active tab", err);
  }

  // Check vault status
  async function refreshVaultStatus() {
    vaultStatusText.textContent = "Checking...";
    vaultStatusPill.className = "status-pill status-locked";

    chrome.runtime.sendMessage({ action: "get_vault_status" }, response => {
      if (chrome.runtime.lastError || !response) {
        setLockedState("Host Disconnected", "Cannot reach native messaging host. Please verify installation.", "Host Disconnected");
        updateNativeStatus(false, "Host offline");
        return;
      }

      if (response.isUnlocked) {
        setUnlockedState();
        updateNativeStatus(true, `Connected (v${response.version || "0.8.1"})`);
        loadLogins();
      } else if (response.connected) {
        if (response.appRunning) {
          setLockedState("Vault is Locked", "Unlock Insight KeyHaven on your PC to access your passwords and enable auto-fill.", "Locked");
          updateNativeStatus(true, "App Running (Locked)");
        } else {
          setLockedState("Insight KeyHaven is Closed", "The desktop app is closed. Click below to open Insight KeyHaven and unlock your vault.", "App Closed");
          updateNativeStatus(true, "Host Ready • App Closed");
        }
      } else {
        setLockedState("Host Disconnected", response.error || "Cannot reach native messaging bridge.", "Host Disconnected");
        updateNativeStatus(false, response.error || "Host Disconnected");
      }
    });
  }

  function setUnlockedState() {
    vaultStatusPill.className = "status-pill status-unlocked";
    vaultStatusText.textContent = "Unlocked";
    btnLockVault.style.display = "flex";
    viewLocked.style.display = "none";
    tabLogins.style.display = "block";
  }

  function setLockedState(title, subtitle, statusText) {
    vaultStatusPill.className = "status-pill status-locked";
    vaultStatusText.textContent = statusText || "Locked";
    btnLockVault.style.display = "none";
    viewLocked.style.display = "flex";
    tabLogins.style.display = "none";
    const titleEl = document.getElementById("lockedTitle");
    const subEl = document.getElementById("lockedSubtitle");
    if (titleEl) titleEl.textContent = title;
    if (subEl) subEl.textContent = subtitle;
  }

  function updateNativeStatus(connected, text) {
    if (connected) {
      nativeHostDot.style.background = "#10B981";
      nativeHostText.textContent = text;
    } else {
      nativeHostDot.style.background = "#F59E0B";
      nativeHostText.textContent = text;
    }
  }

  // Load logins from vault
  function loadLogins() {
    // Current site
    if (currentTabUrl) {
      chrome.runtime.sendMessage({ action: "get_logins_for_url", url: currentTabUrl }, res => {
        if (res && res.logins) {
          currentSiteLoginsData = res.logins;
          renderCurrentSiteLogins(res.logins);
        } else {
          currentSiteLogins.innerHTML = '<div class="empty-state">No credentials found for this site.</div>';
        }
      });
    }

    // All vault logins
    chrome.runtime.sendMessage({ action: "get_all_logins" }, res => {
      if (res && res.logins) {
        allLoginsData = res.logins;
        allLoginsCount.textContent = allLoginsData.length;
        renderAllLogins(allLoginsData);
      } else {
        allVaultLogins.innerHTML = '<div class="empty-state">Vault is empty.</div>';
      }
    });
  }

  function renderCurrentSiteLogins(logins) {
    if (!logins || logins.length === 0) {
      currentSiteLogins.innerHTML = `<div class="empty-state">No saved accounts for ${currentDomain || "this site"}.</div>`;
      return;
    }

    currentSiteLogins.innerHTML = "";
    logins.forEach(item => {
      const card = createLoginCard(item, true);
      currentSiteLogins.appendChild(card);
    });
  }

  function renderAllLogins(logins) {
    if (!logins || logins.length === 0) {
      allVaultLogins.innerHTML = '<div class="empty-state">No matching credentials.</div>';
      return;
    }

    allVaultLogins.innerHTML = "";
    logins.forEach(item => {
      const card = createLoginCard(item, false);
      allVaultLogins.appendChild(card);
    });
  }

  function createLoginCard(item, isCurrentSite) {
    const card = document.createElement("div");
    card.className = "login-card";

    const titleText = item.siteName || item.label || "Login";
    const usernameText = item.username || item.email || "No username";

    card.innerHTML = `
      <div class="login-card-main">
        <span class="login-card-title">${escapeHtml(titleText)}</span>
        <div class="login-actions">
          <button class="btn-pill btn-copy-user" title="Copy Username">
            <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"></path>
              <circle cx="12" cy="7" r="4"></circle>
            </svg>
            User
          </button>
          <button class="btn-pill btn-copy-pass" title="Copy Password">
            <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <rect x="9" y="9" width="13" height="13" rx="2" ry="2"></rect>
              <path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"></path>
            </svg>
            Pass
          </button>
          <button class="btn-pill btn-fill" title="Auto-fill Credentials in Page">
            <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="20 6 9 17 4 12"></polyline>
            </svg>
            Fill
          </button>
        </div>
      </div>
      <div class="login-card-meta">
        <span class="login-username">${escapeHtml(usernameText)}</span>
      </div>
    `;

    // Copy user
    card.querySelector(".btn-copy-user").addEventListener("click", e => {
      e.stopPropagation();
      navigator.clipboard.writeText(item.username || "");
      showToast("Username copied!");
    });

    // Copy pass
    card.querySelector(".btn-copy-pass").addEventListener("click", e => {
      e.stopPropagation();
      navigator.clipboard.writeText(item.password || "");
      showToast("Password copied!");
    });

    // Auto-fill
    card.querySelector(".btn-fill").addEventListener("click", async e => {
      e.stopPropagation();
      const tabs = await chrome.tabs.query({ active: true, currentWindow: true });
      if (tabs[0]?.id) {
        chrome.tabs.sendMessage(tabs[0].id, {
          action: "autofill",
          username: item.username || "",
          password: item.password || ""
        }, () => {
          showToast("Form auto-filled!");
        });
      }
    });

    return card;
  }

  // Realtime search
  searchInput.addEventListener("input", () => {
    const q = searchInput.value.trim().toLowerCase();
    btnClearSearch.style.display = q ? "block" : "none";

    if (!q) {
      renderCurrentSiteLogins(currentSiteLoginsData);
      renderAllLogins(allLoginsData);
      return;
    }

    const filteredCurrent = currentSiteLoginsData.filter(x =>
      (x.siteName && x.siteName.toLowerCase().includes(q)) ||
      (x.label && x.label.toLowerCase().includes(q)) ||
      (x.username && x.username.toLowerCase().includes(q))
    );
    renderCurrentSiteLogins(filteredCurrent);

    const filteredAll = allLoginsData.filter(x =>
      (x.siteName && x.siteName.toLowerCase().includes(q)) ||
      (x.label && x.label.toLowerCase().includes(q)) ||
      (x.username && x.username.toLowerCase().includes(q))
    );
    renderAllLogins(filteredAll);
  });

  btnClearSearch.addEventListener("click", () => {
    searchInput.value = "";
    btnClearSearch.style.display = "none";
    renderCurrentSiteLogins(currentSiteLoginsData);
    renderAllLogins(allLoginsData);
  });

  // Lock Vault button
  btnLockVault.addEventListener("click", () => {
    chrome.runtime.sendMessage({ action: "lock_vault" }, () => {
      setLockedState(true, "Vault Locked");
    });
  });

  // Open Desktop App
  btnOpenDesktopApp.addEventListener("click", () => {
    chrome.runtime.sendMessage({ action: "open_desktop_app" });
  });

  btnRetryConnection.addEventListener("click", refreshVaultStatus);
  btnTestNative.addEventListener("click", refreshVaultStatus);

  // --- Password Generator Logic ---
  function generatePassword() {
    const len = parseInt(lengthSlider.value, 10);
    const useUpper = chkUppercase.checked;
    const useLower = chkLowercase.checked;
    const useNumbers = chkNumbers.checked;
    const useSymbols = chkSymbols.checked;
    const avoidAmbiguous = chkAvoidAmbiguous.checked;

    let chars = "";
    if (useUpper) chars += avoidAmbiguous ? "ABCDEFGHJKLMNPQRSTUVWXYZ" : "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    if (useLower) chars += avoidAmbiguous ? "abcdefghijkmnpqrstuvwxyz" : "abcdefghijklmnopqrstuvwxyz";
    if (useNumbers) chars += avoidAmbiguous ? "23456789" : "0123456789";
    if (useSymbols) chars += "!@#$%^&*()-_=+[]{}|;:,.<>?";

    if (!chars) chars = "abcdefghijklmnopqrstuvwxyz";

    const randomBytes = new Uint8Array(len);
    crypto.getRandomValues(randomBytes);

    let res = "";
    for (let i = 0; i < len; i++) {
      res += chars[randomBytes[i] % chars.length];
    }

    generatedPassword.value = res;
  }

  lengthSlider.addEventListener("input", () => {
    lengthValue.textContent = lengthSlider.value;
    generatePassword();
  });

  [chkUppercase, chkLowercase, chkNumbers, chkSymbols, chkAvoidAmbiguous].forEach(el => {
    el.addEventListener("change", generatePassword);
  });

  btnRegenerate.addEventListener("click", generatePassword);

  btnCopyGenerated.addEventListener("click", () => {
    navigator.clipboard.writeText(generatedPassword.value);
    copyAlert.style.display = "block";
    setTimeout(() => { copyAlert.style.display = "none"; }, 2000);
  });

  btnFillGenerated.addEventListener("click", async () => {
    const tabs = await chrome.tabs.query({ active: true, currentWindow: true });
    if (tabs[0]?.id) {
      chrome.tabs.sendMessage(tabs[0].id, {
        action: "fill_password_only",
        password: generatedPassword.value
      }, () => {
        showToast("Generated password filled!");
      });
    }
  });

  // Settings storage
  chrome.storage.local.get(["showInFieldIcon", "promptToSave"], res => {
    if (res.showInFieldIcon !== undefined) chkShowInFieldIcon.checked = res.showInFieldIcon;
    if (res.promptToSave !== undefined) chkPromptToSave.checked = res.promptToSave;
  });

  chkShowInFieldIcon.addEventListener("change", () => {
    chrome.storage.local.set({ showInFieldIcon: chkShowInFieldIcon.checked });
  });

  chkPromptToSave.addEventListener("change", () => {
    chrome.storage.local.set({ promptToSave: chkPromptToSave.checked });
  });

  function showToast(msg) {
    const toast = document.createElement("div");
    toast.className = "toast-notification";
    toast.textContent = msg;
    document.body.appendChild(toast);
    setTimeout(() => { toast.classList.add("show"); }, 10);
    setTimeout(() => {
      toast.classList.remove("show");
      setTimeout(() => toast.remove(), 200);
    }, 1800);
  }

  function escapeHtml(str) {
    return (str || "").replace(/[&<>"']/g, m => ({
      "&": "&amp;",
      "<": "&lt;",
      ">": "&gt;",
      '"': "&quot;",
      "'": "&#39;"
    })[m]);
  }

  // Toast CSS dynamically injected
  const style = document.createElement("style");
  style.textContent = `
    .toast-notification {
      position: fixed;
      bottom: 14px;
      left: 50%;
      transform: translateX(-50%) translateY(20px);
      background: #10B981;
      color: white;
      font-size: 11.5px;
      font-weight: 600;
      padding: 6px 14px;
      border-radius: 9999px;
      opacity: 0;
      transition: all 0.2s ease;
      pointer-events: none;
      z-index: 9999;
      box-shadow: 0 4px 12px rgba(0,0,0,0.4);
    }
    .toast-notification.show {
      transform: translateX(-50%) translateY(0);
      opacity: 1;
    }
  `;
  document.head.appendChild(style);

  // Initial calls
  generatePassword();
  refreshVaultStatus();
});
