(() => {
  const ROOT_ID = "el3almey-download-manager-actions";
  const STYLE_ID = ROOT_ID + "-styles";
  let lastUrl = location.href;

  const icons = {
    video: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="4" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="m10 9 5 3-5 3z" fill="currentColor"/></svg>',
    playlist: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 6h11M4 11h11M4 16h7" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"/><path d="m16 14 5 3-5 3z" fill="currentColor"/></svg>'
  };

  function installStyles() {
    if (document.getElementById(STYLE_ID)) return;
    const style = document.createElement("style");
    style.id = STYLE_ID;
    style.textContent = `
      #${ROOT_ID} {
        position: fixed; z-index: 2147483646; right: 24px; bottom: 24px;
        display: flex; align-items: center; gap: 9px; padding: 8px;
        border: 1px solid rgba(130, 177, 230, .22); border-radius: 18px;
        background: rgba(5, 20, 42, .88); box-shadow: 0 12px 36px rgba(0, 0, 0, .34), inset 0 1px 0 rgba(255,255,255,.07);
        -webkit-backdrop-filter: blur(16px); backdrop-filter: blur(16px);
        font-family: Inter, "Segoe UI", Arial, sans-serif;
      }
      #${ROOT_ID}[hidden] { display: none !important; }
      #${ROOT_ID} .elm-action {
        display: inline-flex; align-items: center; justify-content: center; gap: 9px;
        min-height: 43px; padding: 0 16px; border: 1px solid transparent;
        border-radius: 12px; color: #f7fbff; cursor: pointer;
        font: 650 13px/1 Inter, "Segoe UI", Arial, sans-serif; letter-spacing: .1px;
        white-space: nowrap; transition: transform .18s ease, filter .18s ease, box-shadow .18s ease, background .18s ease;
        outline: none;
      }
      #${ROOT_ID} .elm-action svg { width: 18px; height: 18px; flex: 0 0 18px; }
      #${ROOT_ID} .elm-video {
        background: linear-gradient(135deg, #168cff 0%, #0865dc 100%);
        border-color: rgba(111, 190, 255, .5);
        box-shadow: 0 5px 16px rgba(0, 111, 255, .28), inset 0 1px 0 rgba(255,255,255,.2);
      }
      #${ROOT_ID} .elm-playlist {
        background: linear-gradient(135deg, rgba(25, 58, 96, .98), rgba(13, 39, 70, .98));
        border-color: rgba(115, 158, 204, .34);
        box-shadow: inset 0 1px 0 rgba(255,255,255,.08);
      }
      #${ROOT_ID} .elm-action:hover:not(:disabled) { transform: translateY(-2px); filter: brightness(1.12); }
      #${ROOT_ID} .elm-video:hover:not(:disabled) { box-shadow: 0 8px 22px rgba(0, 111, 255, .4); }
      #${ROOT_ID} .elm-playlist:hover:not(:disabled) { background: linear-gradient(135deg, #244e7c, #153b66); }
      #${ROOT_ID} .elm-action:active:not(:disabled) { transform: translateY(0) scale(.98); }
      #${ROOT_ID} .elm-action:focus-visible { outline: 2px solid #a8d7ff; outline-offset: 3px; }
      #${ROOT_ID} .elm-action:disabled { opacity: .68; cursor: wait; }
      #${ROOT_ID}-notice {
        position: fixed; z-index: 2147483647; right: 24px; bottom: 88px; max-width: 340px;
        padding: 13px 17px; border: 1px solid rgba(104, 166, 230, .38); border-radius: 13px;
        background: rgba(5, 22, 46, .96); color: #f4f8ff;
        font: 500 13px/1.5 Inter, "Segoe UI", Arial, sans-serif;
        box-shadow: 0 12px 34px rgba(0,0,0,.35); -webkit-backdrop-filter: blur(14px); backdrop-filter: blur(14px);
      }
      @media (max-width: 520px) {
        #${ROOT_ID} { right: 12px; bottom: 12px; gap: 6px; padding: 6px; }
        #${ROOT_ID} .elm-action { min-height: 40px; padding: 0 11px; gap: 7px; font-size: 12px; }
        #${ROOT_ID} .elm-action svg { width: 16px; height: 16px; }
      }
      @media (prefers-reduced-motion: reduce) {
        #${ROOT_ID} .elm-action { transition: none; }
      }
    `;
    document.documentElement.appendChild(style);
  }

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
    const original = button.innerHTML;
    button.innerHTML = '<span class="elm-spinner" aria-hidden="true">◌</span><span>Sending…</span>';
    chrome.runtime.sendMessage({ action, url }, response => {
      button.disabled = false;
      button.innerHTML = original;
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
    clearTimeout(notice._hideTimer);
    notice._hideTimer = setTimeout(() => notice.remove(), 3500);
  }

  function isFullscreen() {
    return Boolean(
      document.fullscreenElement ||
      document.webkitFullscreenElement ||
      document.querySelector(".html5-video-player.ytp-fullscreen")
    );
  }

  function updateFullscreenVisibility() {
    const root = document.getElementById(ROOT_ID);
    if (root) root.hidden = isFullscreen();
  }

  function render() {
    installStyles();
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
      root.setAttribute("role", "group");
      root.setAttribute("aria-label", "El3Almey Download Manager");
      document.documentElement.appendChild(root);
    }
    root.replaceChildren();
    root.hidden = isFullscreen();

    const makeButton = (label, action, url, kind) => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "elm-action elm-" + kind;
      button.setAttribute("aria-label", label);
      button.innerHTML = icons[kind] + "<span>" + label + "</span>";
      button.addEventListener("click", () => send(action, url, button));
      root.appendChild(button);
    };

    if (videoUrl) makeButton("Download Video", "video", videoUrl, "video");
    if (playlistUrl) makeButton("Download Playlist", "playlist", playlistUrl, "playlist");
  }

  const observer = new MutationObserver(() => {
    if (location.href !== lastUrl) {
      lastUrl = location.href;
      render();
      return;
    }
    updateFullscreenVisibility();
  });
  observer.observe(document, { childList: true, subtree: true, attributes: true, attributeFilter: ["class"] });
  document.addEventListener("fullscreenchange", updateFullscreenVisibility);
  document.addEventListener("webkitfullscreenchange", updateFullscreenVisibility);
  window.addEventListener("popstate", render);
  render();
  setInterval(() => {
    if (location.href !== lastUrl) {
      lastUrl = location.href;
      render();
    }
  }, 1000);
})();
