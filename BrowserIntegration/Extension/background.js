const HOST_NAME = "com.el3almey.download_manager";

let heartbeatPort = null;
let heartbeatTimer = null;
let reconnectTimer = null;

function getBrowserName() {
  return navigator.userAgent.includes("Edg/") ? "edge" : "chrome";
}

function startConnectionHeartbeat() {
  if (heartbeatPort) return;
  try {
    heartbeatPort = chrome.runtime.connectNative(HOST_NAME);
    heartbeatPort.onMessage.addListener(response => {
      if (!response || response.action !== "heartbeat") return;
    });
    heartbeatPort.onDisconnect.addListener(() => {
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
  } catch {
    heartbeatPort = null;
    reconnectTimer = setTimeout(startConnectionHeartbeat, 5000);
  }
}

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
