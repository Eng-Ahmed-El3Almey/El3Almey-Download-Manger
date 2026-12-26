const HOST_NAME = "com.el3almey.download_manager";

let heartbeatPort = null;
let heartbeatTimer = null;
let reconnectTimer = null;
let connectionStatus = "connecting";
let connectionMessage = "Connecting to El3Almey Download Manager…";

function updateConnectionStatus(status, message) {
  connectionStatus = status;
  connectionMessage = message || status;
  const badgeText = status === "connected" ? "ON" : status === "connecting" ? "…" : "OFF";
  const badgeColor = status === "connected" ? "#19a66a" : status === "connecting" ? "#d99a22" : "#c44747";
  chrome.action.setBadgeText({ text: badgeText });
  chrome.action.setBadgeBackgroundColor({ color: badgeColor });
  chrome.action.setTitle({ title: "El3Almey Download Manager — " + connectionMessage });
  chrome.runtime.sendMessage({
    type: "ELM_CONNECTION_STATUS_CHANGED",
    status: connectionStatus,
    message: connectionMessage
  }).catch(() => {});
}


function getBrowserName() {
  return navigator.userAgent.includes("Edg/") ? "edge" : "chrome";
}

function startConnectionHeartbeat() {
  if (heartbeatPort) return;
  try {
    heartbeatPort = chrome.runtime.connectNative(HOST_NAME);
    updateConnectionStatus("connecting", "Checking Download Manager connection…");
    heartbeatPort.onMessage.addListener(response => {
      if (response?.ok) {
        updateConnectionStatus("connected", "Connected to Download Manager");
      } else {
        updateConnectionStatus("disconnected", response?.message || "Download Manager is not running");
      }
    });
    heartbeatPort.onMessage.addListener(response => {
      if (!response || response.action !== "heartbeat") return;
    });
    heartbeatPort.onDisconnect.addListener(() => {
      updateConnectionStatus("disconnected", chrome.runtime.lastError?.message || "Connection to Download Manager was lost");
      heartbeatPort = null;
      if (heartbeatTimer) clearInterval(heartbeatTimer);
      heartbeatTimer = null;
      if (reconnectTimer) clearTimeout(reconnectTimer);
      reconnectTimer = setTimeout(startConnectionHeartbeat, 5000);
    });
    const sendHeartbeat = () => {
      if (!heartbeatPort) return;
      try {
        heartbeatPort.postMessage({ action: "heartbeat", browser: getBrowserName() });
      } catch {
        try { heartbeatPort.disconnect(); } catch { /* The port is already closed. */ }
      }
    };
    sendHeartbeat();
    heartbeatTimer = setInterval(sendHeartbeat, 4000);
  } catch (error) {
    heartbeatPort = null;
    updateConnectionStatus("disconnected", error?.message || "Native messaging host is unavailable");
    reconnectTimer = setTimeout(startConnectionHeartbeat, 5000);
  }
}

updateConnectionStatus("connecting", "Connecting to Download Manager…");
chrome.runtime.onStartup.addListener(startConnectionHeartbeat);
chrome.runtime.onInstalled.addListener(startConnectionHeartbeat);
startConnectionHeartbeat();

chrome.action.onClicked.addListener(tab => {
  if (!tab.id) return;
  chrome.tabs.sendMessage(tab.id, { type: "ELM_OPEN_QUICK_DOWNLOAD" }, () => {
    // The content script is available on supported YouTube pages.
    void chrome.runtime.lastError;
  });
});

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (message?.type === "ELM_GET_CONNECTION_STATUS") {
    sendResponse({ status: connectionStatus, message: connectionMessage });
    return;
  }

  const validAction = message && ["video", "playlist"].includes(message.action);
  const validUrl = typeof message.url === "string";
  const validQuickOptions = !message.quick || (
    ["video", "audio"].includes(message.mediaType) &&
    ["MP4", "MKV", "MP3", "M4A"].includes(message.format) &&
    Number.isInteger(message.quality) &&
    message.quality >= 1 && message.quality <= 4320
  );

  if (!validAction || !validUrl || !validQuickOptions) {
    sendResponse({ ok: false, message: "Invalid download request." });
    return;
  }

  const port = chrome.runtime.connectNative(HOST_NAME);
  let completed = false;
  port.onMessage.addListener(response => {
    completed = true;
    sendResponse(response);
    port.disconnect();
  });
  port.onDisconnect.addListener(() => {
    if (!completed) {
      sendResponse({
        ok: false,
        message: chrome.runtime.lastError?.message || "Could not connect to El3Almey Download Manager."
      });
    }
  });

  port.postMessage({
    action: message.action,
    url: message.url,
    quick: Boolean(message.quick),
    mediaType: message.mediaType || "video",
    format: message.format || "MP4",
    quality: message.quality || 1080,
    outputFolder: message.outputFolder || null,
    includeSubtitles: Boolean(message.includeSubtitles),
    includeThumbnail: Boolean(message.includeThumbnail),
    includeChapters: Boolean(message.includeChapters),
    numberPlaylistItems: Boolean(message.numberPlaylistItems),
    createPlaylistSubfolder: Boolean(message.createPlaylistSubfolder)
  });
  return true;
});
