const HOST_NAME = "com.el3almey.download_manager";

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (!message || !["video", "playlist"].includes(message.action) || typeof message.url !== "string") {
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
  port.postMessage({ action: message.action, url: message.url });
  return true;
});
