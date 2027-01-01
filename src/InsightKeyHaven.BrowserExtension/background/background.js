// Insight KeyHaven — Background Service Worker (Manifest V3)
// 100% Offline, Native Messaging Bridge to InsightKeyHaven.exe

const NATIVE_HOST_NAME = "com.insight.keyhaven";

// Listen to messages from popup and content scripts
chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
  const action = request.action;

  if (action === "get_vault_status") {
    handleNativeRequest({ type: "ping" }, res => {
      if (res && res.status === "ok") {
        sendResponse({
          isUnlocked: !!res.isUnlocked,
          version: res.version || "0.8.1",
          connected: true,
          appRunning: res.appRunning !== false,
          message: res.message || ""
        });
      } else {
        sendResponse({
          isUnlocked: false,
          connected: false,
          appRunning: false,
          error: res?.error || "Host offline"
        });
      }
    });
    return true; // async
  }

  if (action === "get_logins_for_url") {
    handleNativeRequest({ type: "get_logins_for_url", url: request.url }, res => {
      sendResponse(res || { logins: [] });
    });
    return true;
  }

  if (action === "get_all_logins") {
    handleNativeRequest({ type: "get_all_logins" }, res => {
      sendResponse(res || { logins: [] });
    });
    return true;
  }

  if (action === "get_payment_cards") {
    handleNativeRequest({ type: "get_payment_cards" }, res => {
      sendResponse(res || { cards: [] });
    });
    return true;
  }

  if (action === "save_login") {
    handleNativeRequest({
      type: "save_login",
      url: request.url,
      username: request.username,
      password: request.password,
      siteName: request.siteName
    }, res => {
      sendResponse(res || { success: false });
    });
    return true;
  }

  if (action === "lock_vault") {
    handleNativeRequest({ type: "lock_vault" }, res => {
      sendResponse(res || { success: true });
    });
    return true;
  }

  if (action === "open_desktop_app") {
    handleNativeRequest({ type: "open_gui" }, res => {
      sendResponse(res || { success: true });
    });
    return true;
  }

  return false;
});

// Helper to communicate with Native Messaging Host
function handleNativeRequest(payload, callback) {
  try {
    chrome.runtime.sendNativeMessage(NATIVE_HOST_NAME, payload, response => {
      if (chrome.runtime.lastError) {
        console.warn("[InsightKeyHaven Native Bridge] Error:", chrome.runtime.lastError.message);
        callback({ status: "error", error: chrome.runtime.lastError.message, connected: false });
      } else {
        callback(response || { status: "ok" });
      }
    });
  } catch (ex) {
    console.error("[InsightKeyHaven Native Bridge] Exception:", ex);
    callback({ status: "error", error: ex.message, connected: false });
  }
}
