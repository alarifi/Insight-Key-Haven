// Insight KeyHaven — In-Page Autofill & Form Detection Script
// 100% Offline, Zero-Cloud, English Interface

(function () {
  if (window.__insightKeyHavenLoaded) return;
  window.__insightKeyHavenLoaded = true;

  let activeDropdown = null;
  let showBadges = true;
  let promptToSave = true;

  // Load preferences
  chrome.storage.local.get(["showInFieldIcon", "promptToSave"], res => {
    if (res.showInFieldIcon !== undefined) showBadges = res.showInFieldIcon;
    if (res.promptToSave !== undefined) promptToSave = res.promptToSave;
    initFieldDetection();
  });

  // Listen to messages from popup or background
  chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
    if (request.action === "autofill") {
      const success = autofillCredentials(request.username, request.password);
      sendResponse({ success });
      return;
    }

    if (request.action === "fill_password_only") {
      const success = autofillPasswordOnly(request.password);
      sendResponse({ success });
      return;
    }
  });

  // Form detection and Badge injection
  function initFieldDetection() {
    scanForPasswordFields();

    // Re-scan dynamically added forms (e.g. modals, SPAs)
    const observer = new MutationObserver(() => {
      scanForPasswordFields();
    });
    observer.observe(document.body, { childList: true, subtree: true });

    // Close dropdown on outside click
    document.addEventListener("click", e => {
      if (activeDropdown && !activeDropdown.contains(e.target) && !e.target.classList.contains("ikh-field-badge")) {
        closeActiveDropdown();
      }
    });

    // Form submit listener for save password prompt
    document.addEventListener("submit", handleFormSubmit, true);
  }

  function scanForPasswordFields() {
    if (!showBadges) return;

    const passwordInputs = document.querySelectorAll('input[type="password"]:not([data-ikh-attached])');
    passwordInputs.forEach(input => {
      input.setAttribute("data-ikh-attached", "true");
      attachBadge(input);
    });

    const cardInputs = document.querySelectorAll('input[autocomplete="cc-number"]:not([data-ikh-card-attached]), input[name*="cardnumber" i]:not([data-ikh-card-attached]), input[id*="cardnumber" i]:not([data-ikh-card-attached])');
    cardInputs.forEach(input => {
      input.setAttribute("data-ikh-card-attached", "true");
      attachCardBadge(input);
    });
  }

  function attachCardBadge(input) {
    const badge = document.createElement("div");
    badge.className = "ikh-field-badge";
    badge.title = "Insight KeyHaven: Click to auto-fill payment card";
    document.body.appendChild(badge);

    function updatePos() {
      if (!input.isConnected || input.offsetParent === null) {
        badge.style.display = "none";
        return;
      }
      badge.style.display = "block";
      const rect = input.getBoundingClientRect();
      const scrollX = window.scrollX || document.documentElement.scrollLeft;
      const scrollY = window.scrollY || document.documentElement.scrollTop;
      badge.style.left = `${rect.right + scrollX - 26}px`;
      badge.style.top = `${rect.top + scrollY + (rect.height - 20) / 2}px`;
    }

    updatePos();
    window.addEventListener("resize", updatePos);
    window.addEventListener("scroll", updatePos);

    badge.addEventListener("click", e => {
      e.stopPropagation();
      closeActiveDropdown();
      chrome.runtime.sendMessage({ action: "get_payment_cards" }, response => {
        const cards = response?.cards || [];
        if (cards.length === 0) {
          showTemporaryNotice(badge, "No saved payment cards");
          return;
        }
        const dropdown = document.createElement("div");
        dropdown.className = "ikh-dropdown";
        const header = document.createElement("div");
        header.className = "ikh-dropdown-header";
        header.textContent = "Insight KeyHaven Cards";
        dropdown.appendChild(header);

        cards.forEach(card => {
          const itemEl = document.createElement("div");
          itemEl.className = "ikh-dropdown-item";
          const last4 = (card.cardNumber || "").replace(/\D/g, "").slice(-4);
          itemEl.innerHTML = `<span class="ikh-dropdown-item-user">${escapeHtml(card.label || card.brand || "Card")} (•••• ${escapeHtml(last4)})</span><span class="ikh-dropdown-item-meta">${escapeHtml(card.cardholderName || "")}</span>`;
          itemEl.addEventListener("click", () => {
            autofillPaymentCard(input, card);
            closeActiveDropdown();
          });
          dropdown.appendChild(itemEl);
        });

        document.body.appendChild(dropdown);
        activeDropdown = dropdown;
        const rect = input.getBoundingClientRect();
        dropdown.style.left = `${rect.left + (window.scrollX || document.documentElement.scrollLeft)}px`;
        dropdown.style.top = `${rect.bottom + (window.scrollY || document.documentElement.scrollTop) + 4}px`;
      });
    });
  }

  function autofillPaymentCard(numberInput, card) {
    const scope = numberInput.closest("form") || document;
    const fill = (selector, val) => {
      if (!val) return;
      const el = scope.querySelector(selector);
      if (el && isVisible(el)) {
        setNativeValue(el, val);
        triggerFieldEvents(el);
        flashField(el);
      }
    };
    setNativeValue(numberInput, card.cardNumber || "");
    triggerFieldEvents(numberInput);
    flashField(numberInput);
    fill('input[autocomplete="cc-name"], input[name*="cardholder" i], input[name*="ccname" i]', card.cardholderName);
    fill('input[autocomplete="cc-exp"], input[name*="exp" i]:not([name*="month" i]):not([name*="year" i])', `${card.expiryMonth || ""}/${(card.expiryYear || "").slice(-2)}`);
    fill('input[autocomplete="cc-exp-month"], select[autocomplete="cc-exp-month"]', card.expiryMonth);
    fill('input[autocomplete="cc-exp-year"], select[autocomplete="cc-exp-year"]', card.expiryYear);
    fill('input[autocomplete="cc-csc"], input[name*="cvv" i], input[name*="cvc" i]', card.cvv);
  }

  function attachBadge(input) {
    const badge = document.createElement("div");
    badge.className = "ikh-field-badge";
    badge.title = "Insight KeyHaven: Click to auto-fill";
    document.body.appendChild(badge);

    function updateBadgePosition() {
      if (!input.isConnected || input.offsetParent === null) {
        badge.style.display = "none";
        return;
      }
      badge.style.display = "block";
      const rect = input.getBoundingClientRect();
      const scrollX = window.scrollX || document.documentElement.scrollLeft;
      const scrollY = window.scrollY || document.documentElement.scrollTop;

      // Position badge inside field on the right (with RTL check)
      const isRtl = getComputedStyle(input).direction === "rtl";
      if (isRtl) {
        badge.style.left = `${rect.left + scrollX + 8}px`;
      } else {
        badge.style.left = `${rect.right + scrollX - 26}px`;
      }
      badge.style.top = `${rect.top + scrollY + (rect.height - 20) / 2}px`;
    }

    updateBadgePosition();
    window.addEventListener("resize", updateBadgePosition);
    window.addEventListener("scroll", updateBadgePosition);

    badge.addEventListener("click", e => {
      e.stopPropagation();
      openCredentialsDropdown(input, badge);
    });
  }

  function openCredentialsDropdown(input, badge) {
    closeActiveDropdown();

    chrome.runtime.sendMessage({ action: "get_logins_for_url", url: window.location.href }, response => {
      const logins = response?.logins || [];
      if (logins.length === 0) {
        showTemporaryNotice(badge, "No saved accounts for this site");
        return;
      }

      const dropdown = document.createElement("div");
      dropdown.className = "ikh-dropdown";

      const header = document.createElement("div");
      header.className = "ikh-dropdown-header";
      header.textContent = "Insight KeyHaven Accounts";
      dropdown.appendChild(header);

      logins.forEach(item => {
        const itemEl = document.createElement("div");
        itemEl.className = "ikh-dropdown-item";
        itemEl.innerHTML = `
          <span class="ikh-dropdown-item-user">${escapeHtml(item.username || item.email || "Account")}</span>
          <span class="ikh-dropdown-item-meta">${escapeHtml(item.siteName || item.label || "Login")}</span>
        `;
        itemEl.addEventListener("click", () => {
          fillPair(input, item.username || "", item.password || "");
          closeActiveDropdown();
        });
        dropdown.appendChild(itemEl);
      });

      document.body.appendChild(dropdown);
      activeDropdown = dropdown;

      // Position dropdown below input
      const rect = input.getBoundingClientRect();
      const scrollX = window.scrollX || document.documentElement.scrollLeft;
      const scrollY = window.scrollY || document.documentElement.scrollTop;

      dropdown.style.left = `${rect.left + scrollX}px`;
      dropdown.style.top = `${rect.bottom + scrollY + 4}px`;
    });
  }

  function closeActiveDropdown() {
    if (activeDropdown) {
      activeDropdown.remove();
      activeDropdown = null;
    }
  }

  function showTemporaryNotice(targetEl, msg) {
    const notice = document.createElement("div");
    notice.style.position = "absolute";
    notice.style.zIndex = "2147483646";
    notice.style.background = "#1E293B";
    notice.style.color = "#E2E8F0";
    notice.style.fontSize = "11.5px";
    notice.style.padding = "5px 10px";
    notice.style.borderRadius = "6px";
    notice.style.boxShadow = "0 4px 12px rgba(0,0,0,0.4)";
    notice.textContent = msg;

    document.body.appendChild(notice);
    const rect = targetEl.getBoundingClientRect();
    notice.style.left = `${rect.left + window.scrollX - 40}px`;
    notice.style.top = `${rect.bottom + window.scrollY + 6}px`;

    setTimeout(() => notice.remove(), 2500);
  }

  // --- Autofill Form Logic ---
  function autofillCredentials(username, password) {
    const passwordInputs = Array.from(document.querySelectorAll('input[type="password"]')).filter(el => isVisible(el));
    if (passwordInputs.length === 0) return false;

    const passInput = passwordInputs[0];
    const userInput = findAssociatedUserInput(passInput);

    if (userInput && username) {
      setNativeValue(userInput, username);
      triggerFieldEvents(userInput);
      flashField(userInput);
    }

    if (passInput && password) {
      setNativeValue(passInput, password);
      triggerFieldEvents(passInput);
      flashField(passInput);
    }

    return true;
  }

  function autofillPasswordOnly(password) {
    const activeEl = document.activeElement;
    if (activeEl && activeEl.tagName === "INPUT" && (activeEl.type === "password" || activeEl.type === "text")) {
      setNativeValue(activeEl, password);
      triggerFieldEvents(activeEl);
      flashField(activeEl);
      return true;
    }

    const passwordInputs = Array.from(document.querySelectorAll('input[type="password"]')).filter(el => isVisible(el));
    if (passwordInputs.length > 0) {
      setNativeValue(passwordInputs[0], password);
      triggerFieldEvents(passwordInputs[0]);
      flashField(passwordInputs[0]);
      return true;
    }

    return false;
  }

  function findAssociatedUserInput(passInput) {
    const form = passInput.form;
    if (form) {
      const inputs = Array.from(form.querySelectorAll('input[type="text"], input[type="email"], input[name*="user"], input[name*="email"], input[autocomplete="username"]'));
      const visible = inputs.filter(el => isVisible(el));
      if (visible.length > 0) return visible[0];
    }

    // Fallback: nearest preceding input in DOM
    const allInputs = Array.from(document.querySelectorAll('input[type="text"], input[type="email"]')).filter(el => isVisible(el));
    for (let i = allInputs.length - 1; i >= 0; i--) {
      if (allInputs[i].compareDocumentPosition(passInput) & Node.DOCUMENT_POSITION_FOLLOWING) {
        return allInputs[i];
      }
    }

    return null;
  }

  function fillPair(passInput, username, password) {
    const userInput = findAssociatedUserInput(passInput);
    if (userInput && username) {
      setNativeValue(userInput, username);
      triggerFieldEvents(userInput);
      flashField(userInput);
    }
    if (passInput && password) {
      setNativeValue(passInput, password);
      triggerFieldEvents(passInput);
      flashField(passInput);
    }
  }

  // Workaround for React / Vue / Angular controlled inputs
  function setNativeValue(element, value) {
    const proto = Object.getPrototypeOf(element);
    const set = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
    if (set) {
      set.call(element, value);
    } else {
      element.value = value;
    }
  }

  function triggerFieldEvents(element) {
    element.dispatchEvent(new Event("input", { bubbles: true }));
    element.dispatchEvent(new Event("change", { bubbles: true }));
    element.dispatchEvent(new Event("blur", { bubbles: true }));
  }

  function flashField(element) {
    element.classList.add("ikh-autofilled");
    setTimeout(() => {
      element.classList.remove("ikh-autofilled");
    }, 1500);
  }

  function isVisible(el) {
    return !!(el.offsetWidth || el.offsetHeight || el.getClientRects().length);
  }

  // --- Prompt to Save on Form Submit ---
  function handleFormSubmit(e) {
    if (!promptToSave) return;
    const form = e.target;
    if (!form || form.tagName !== "FORM") return;

    const passInputs = form.querySelectorAll('input[type="password"]');
    if (passInputs.length === 0) return;

    const password = passInputs[0].value;
    if (!password || password.length < 3) return;

    const userInput = findAssociatedUserInput(passInputs[0]);
    const username = userInput ? userInput.value : "";

    if (!username && !password) return;

    // Show prompt to save
    showSavePasswordPrompt(username, password);
  }

  function showSavePasswordPrompt(username, password) {
    if (document.getElementById("ikhSavePrompt")) return;

    const prompt = document.createElement("div");
    prompt.id = "ikhSavePrompt";
    prompt.className = "ikh-save-prompt";

    prompt.innerHTML = `
      <div class="ikh-prompt-header">
        <div class="ikh-prompt-brand">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"></path>
          </svg>
          Save to Insight KeyHaven?
        </div>
        <button class="ikh-prompt-close">&times;</button>
      </div>
      <div class="ikh-prompt-body">
        Would you like to securely save these credentials to your offline vault?
        <div class="ikh-prompt-account">${escapeHtml(username || "New Password")}</div>
      </div>
      <div class="ikh-prompt-actions">
        <button class="ikh-btn-dismiss">Never for this site</button>
        <button class="ikh-btn-save">Save to Vault</button>
      </div>
    `;

    document.body.appendChild(prompt);

    prompt.querySelector(".ikh-prompt-close").addEventListener("click", () => prompt.remove());
    prompt.querySelector(".ikh-btn-dismiss").addEventListener("click", () => prompt.remove());

    prompt.querySelector(".ikh-btn-save").addEventListener("click", () => {
      chrome.runtime.sendMessage({
        action: "save_login",
        url: window.location.href,
        username: username,
        password: password,
        siteName: document.title || window.location.hostname
      }, res => {
        const failed = chrome.runtime.lastError || res?.status !== "ok" || res?.success !== true;
        if (failed) {
          prompt.textContent = "Unable to save. Unlock Insight KeyHaven and check the desktop connection, then submit the form again.";
          prompt.style.color = "#F87171";
          setTimeout(() => prompt.remove(), 5000);
          return;
        }
        prompt.innerHTML = `
          <div style="color: #34D399; font-weight: 600; text-align: center; padding: 10px;">
            ✔ Successfully saved to Insight KeyHaven!
          </div>
        `;
        setTimeout(() => prompt.remove(), 1600);
      });
    });

    // Auto-dismiss after 15 seconds
    setTimeout(() => {
      if (prompt.isConnected) prompt.remove();
    }, 15000);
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
})();

