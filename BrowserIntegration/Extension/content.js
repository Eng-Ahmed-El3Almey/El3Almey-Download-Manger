(() => {
  const ROOT_ID = "el3almey-download-manager-actions";
  let lastUrl = location.href;

  function getVideoUrl() {
    const url = new URL(location.href);
    let videoId = url.searchParams.get("v");
    if (!videoId && /^\/(shorts|live)\//i.test(url.pathname)) {
      videoId = url.pathname.split("/").filter(Boolean)[1];
    }
    if (!videoId && location.hostname === "youtu.be") {
      videoId = url.pathname.split("/").filter(Boolean)[0];
    }
    if (!videoId) return null;
    return "https://www.youtube.com/watch?v=" + encodeURIComponent(videoId);
  }

  function getPlaylistUrl() {
    const url = new URL(location.href);
    const listId = url.searchParams.get("list");
    if (!listId) return null;
    return "https://www.youtube.com/playlist?list=" + encodeURIComponent(listId);
  }

  function send(action, url, button) {
    button.disabled = true;
    const original = button.textContent;
    button.textContent = "Sending...";
    chrome.runtime.sendMessage({ action, url }, response => {
      button.disabled = false;
      button.textContent = original;
      if (chrome.runtime.lastError || !response?.ok) {
        showNotice(response?.message || chrome.runtime.lastError?.message || "Could not contact the Download Manager.");
        return;
      }
      showNotice("Request sent. Check El3Almey Download Manager.");
    });
  }

  function showNotice(message) {
    let notice = document.getElementById(ROOT_ID + "-notice");
    if (!notice) {
      notice = document.createElement("div");
      notice.id = ROOT_ID + "-notice";
      document.documentElement.appendChild(notice);
    }
    notice.textContent = message;
    notice.style.cssText = "position:fixed;z-index:2147483647;right:22px;bottom:86px;max-width:340px;padding:12px 16px;border:1px solid #315782;border-radius:10px;background:#071a35;color:#f4f8ff;font:13px Segoe UI,Arial,sans-serif;box-shadow:0 8px 28px #0008";
    clearTimeout(notice._hideTimer);
    notice._hideTimer = setTimeout(() => notice.remove(), 3500);
  }

  function render() {
    const videoUrl = getVideoUrl();
    const playlistUrl = getPlaylistUrl();
    if (!videoUrl && !playlistUrl) {
      document.getElementById(ROOT_ID)?.remove();
      return;
    }

    let root = document.getElementById(ROOT_ID);
    if (!root) {
      root = document.createElement("div");
      root.id = ROOT_ID;
      root.style.cssText = "position:fixed;z-index:2147483646;right:22px;bottom:22px;display:flex;gap:9px;align-items:center";
      document.documentElement.appendChild(root);
    }
    root.replaceChildren();

    const makeButton = (label, action, url, primary) => {
      const button = document.createElement("button");
      button.type = "button";
      button.textContent = label;
      button.style.cssText = "border:1px solid " + (primary ? "#1685ff" : "#41658d") + ";border-radius:9px;padding:11px 15px;background:" + (primary ? "#087bff" : "#102b4e") + ";color:#fff;font:600 13px Segoe UI,Arial,sans-serif;cursor:pointer;box-shadow:0 5px 18px #0005";
      button.addEventListener("mouseenter", () => button.style.filter = "brightness(1.15)");
      button.addEventListener("mouseleave", () => button.style.filter = "none");
      button.addEventListener("click", () => send(action, url, button));
      root.appendChild(button);
    };

    if (videoUrl) makeButton("Download Video", "video", videoUrl, true);
    if (playlistUrl) makeButton("Download Playlist", "playlist", playlistUrl, false);
  }

  const observer = new MutationObserver(() => {
    if (location.href !== lastUrl) {
      lastUrl = location.href;
      render();
    }
  });
  observer.observe(document, { childList: true, subtree: true });
  window.addEventListener("popstate", render);
  render();
  setInterval(() => {
    if (location.href !== lastUrl) {
      lastUrl = location.href;
      render();
    }
  }, 1000);
})();
