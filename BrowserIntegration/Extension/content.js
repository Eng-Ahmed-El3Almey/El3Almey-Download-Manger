(() => {
  const ROOT_ID = "el3almey-download-manager-actions";
  const STYLE_ID = ROOT_ID + "-styles";
  let lastUrl = location.href;

  // Content scripts can outlive an extension reload in an already-open YouTube tab.
  // Guard every runtime call so an invalidated context cannot throw repeatedly.
  function getExtensionRuntime() {
    try {
      if (typeof chrome === "undefined" || !chrome.runtime || !chrome.runtime.id) return null;
      return chrome.runtime;
    } catch {
      return null;
    }
  }

  function sendExtensionMessage(message, callback) {
    const runtime = getExtensionRuntime();
    if (!runtime) {
      callback?.(null, { message: "Extension context is unavailable. Reload this YouTube tab." });
      return false;
    }
    try {
      runtime.sendMessage(message, response => {
        let lastError = null;
        try { lastError = runtime.lastError || null; } catch { /* Context was invalidated. */ }
        callback?.(response, lastError);
      });
      return true;
    } catch (error) {
      callback?.(null, error);
      return false;
    }
  }

  function getExtensionUrl(path) {
    const runtime = getExtensionRuntime();
    if (!runtime) return "";
    try { return runtime.getURL(path); } catch { return ""; }
  }
  const icons = {
    video: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="4" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="m10 9 5 3-5 3z" fill="currentColor"/></svg>'
  };

  function installStyles() {
    if (document.getElementById(STYLE_ID)) return;
    const style = document.createElement("style");
    style.id = STYLE_ID;
    style.textContent = `
      #${ROOT_ID} { position:fixed; z-index:2147483646; right:24px; bottom:24px; font-family:Inter,"Segoe UI",Arial,sans-serif; }
      #${ROOT_ID}.elm-rtl { left:24px; right:auto; }
      #${ROOT_ID} .elm-action-icon { width:20px;height:20px;object-fit:contain;flex:0 0 20px;filter:drop-shadow(0 1px 2px rgba(0,0,0,.22)); }
      #${ROOT_ID}[hidden] { display:none!important; }
      #${ROOT_ID} .elm-action { display:flex; align-items:center; gap:9px; min-height:44px; padding:0 17px; border:1px solid rgba(111,190,255,.5); border-radius:13px; color:#f7fbff; background:linear-gradient(135deg,#168cff,#0865dc); box-shadow:0 8px 24px rgba(0,90,210,.35),inset 0 1px 0 rgba(255,255,255,.2); cursor:pointer; font:650 13px Inter,"Segoe UI",Arial,sans-serif; transition:transform .18s ease,filter .18s ease; }
      #${ROOT_ID} .elm-action:hover { transform:translateY(-2px); filter:brightness(1.1); }
      #${ROOT_ID} .elm-action svg { width:19px;height:19px; }
      #${ROOT_ID}-panel { position:fixed!important;z-index:2147483647;left:50%!important;right:auto!important;top:50%;transform:translate(-50%,-48%) scale(.97);opacity:0;transition:opacity .19s cubic-bezier(.2,.75,.25,1),transform .19s cubic-bezier(.2,.75,.25,1);width:min(820px,calc(100vw - 36px));max-height:calc(100vh - 36px);overflow-y:auto;box-sizing:border-box;padding:22px;border:1px solid rgba(120,170,225,.34);border-radius:20px;background:rgba(6,21,43,.985);color:#edf5ff;box-shadow:0 24px 75px rgba(0,0,0,.62);font:13px/1.45 Inter,"Segoe UI",Arial,sans-serif;display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);grid-template-areas:"head head" "connection connection" "preview preview" "target format" "type quality" "advanced advanced" "start start" "status status" "classic classic";column-gap:16px;row-gap:12px; }
      #${ROOT_ID}-panel > .elm-head { grid-area:head; }
      #${ROOT_ID}-panel > .elm-connection { grid-area:connection; }\n      #${ROOT_ID}-panel > .elm-preview { grid-area:preview; }
      #${ROOT_ID}-panel > .elm-target-section { grid-area:target; }
      #${ROOT_ID}-panel > .elm-type-section { grid-area:type; }
      #${ROOT_ID}-panel > .elm-format-section { grid-area:format; }
      #${ROOT_ID}-panel > .elm-quality-section { grid-area:quality; }
      #${ROOT_ID}-panel > .elm-advanced { grid-area:advanced;align-self:start; }
      #${ROOT_ID}-panel > .elm-start { grid-area:start; }
      #${ROOT_ID}-panel > .elm-status { grid-area:status; }
      #${ROOT_ID}-panel > .elm-classic { grid-area:classic; }
      #${ROOT_ID}-panel .elm-quality-grid { grid-template-columns:repeat(3,minmax(0,1fr)); }\n      #${ROOT_ID}-panel > .elm-section { margin:0;padding:14px;border:1px solid rgba(105,151,202,.2);border-radius:13px;background:rgba(13,35,61,.62); }\n      #${ROOT_ID}-panel > .elm-advanced { margin:0;padding:14px;border:1px solid rgba(105,151,202,.2);border-radius:13px;background:rgba(13,35,61,.42); }\n      #${ROOT_ID}-panel .elm-switches { grid-template-columns:repeat(2,minmax(0,1fr));column-gap:24px;row-gap:0; }\n      #${ROOT_ID}-panel .elm-switch-row { min-width:0; }
      #${ROOT_ID}-panel .elm-quality-card { min-height:55px; }
      #${ROOT_ID}-panel .elm-start { margin-top:14px; }
      @media(max-width:620px){#${ROOT_ID}-panel{width:calc(100vw - 24px);max-height:calc(100vh - 24px);padding:14px;grid-template-columns:minmax(0,1fr);grid-template-areas:"head" "connection" "preview" "target" "type" "format" "quality" "advanced" "start" "status" "classic";row-gap:10px;}#${ROOT_ID}-panel .elm-switches{grid-template-columns:minmax(0,1fr);}}
      #${ROOT_ID}-panel.elm-panel-visible { opacity:1;transform:translate(-50%,-50%) scale(1); }\n
      #${ROOT_ID}-panel.elm-panel-closing { opacity:0;transform:translate(-50%,-48%) scale(.97);pointer-events:none; }
      #${ROOT_ID}-panel[hidden] { display:none!important; }
      #${ROOT_ID}-panel .elm-preview { display:flex;align-items:center;gap:11px;margin:0 0 14px;padding:9px;border:1px solid #294665;border-radius:11px;background:#0d2038;min-width:0; }
      #${ROOT_ID}-panel .elm-preview img { width:92px;height:58px;flex:0 0 92px;object-fit:cover;border-radius:7px;background:#172c45; }
      #${ROOT_ID}-panel .elm-preview-copy { min-width:0; }
      #${ROOT_ID}-panel .elm-preview-copy b { display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;color:#edf5ff;font-size:12px;line-height:1.35; }
      #${ROOT_ID}-panel .elm-preview-copy small { display:block;margin-top:5px;color:#8ea9c8;font-size:10px; }
      #${ROOT_ID}-panel .elm-status { display:flex;align-items:center;gap:8px;margin-top:10px;color:#9db9d8;font-size:11px; }
      #${ROOT_ID}-panel .elm-connection { display:flex;align-items:center;gap:9px;padding:10px 12px;border:1px solid rgba(105,151,202,.22);border-radius:11px;background:rgba(13,35,61,.48);color:#b8cbe2;font-size:11px; }
      #${ROOT_ID}-panel .elm-connection-dot { width:8px;height:8px;flex:0 0 8px;border-radius:50%;background:#d99a22;box-shadow:0 0 8px rgba(217,154,34,.45); }
      #${ROOT_ID}-panel .elm-connection[data-status="connected"] .elm-connection-dot { background:#19c37d;box-shadow:0 0 9px rgba(25,195,125,.65); }
      #${ROOT_ID}-panel .elm-connection[data-status="disconnected"] .elm-connection-dot { background:#e05252;box-shadow:0 0 9px rgba(224,82,82,.5); }
      #${ROOT_ID}-panel .elm-connection strong { color:#edf5ff;font-weight:650; }

      #${ROOT_ID}-panel .elm-status-dot { width:7px;height:7px;border-radius:50%;background:#36c98f;box-shadow:0 0 8px rgba(54,201,143,.55); }
      #${ROOT_ID}-panel .elm-head { display:flex;align-items:center;justify-content:space-between;margin-bottom:15px;font-size:16px;font-weight:700; }\n      #${ROOT_ID}-panel .elm-head-title { display:flex;align-items:center;gap:9px;min-width:0; }\n      #${ROOT_ID}-panel .elm-head-icon { display:block;width:28px;height:28px;object-fit:contain;flex:0 0 28px;padding:2px;box-sizing:border-box;border:1px solid rgba(125,181,242,.28);border-radius:7px;background:#102b4b; }
      #${ROOT_ID}-panel .elm-close { border:0;background:transparent;color:#aebfd4;font-size:22px;cursor:pointer; }
      #${ROOT_ID}-panel .elm-close:hover { color:#fff;background:#d9363e;border-radius:7px;box-shadow:0 2px 9px rgba(217,54,62,.28); }
      #${ROOT_ID}-panel .elm-close:focus-visible { outline:2px solid #ff777d;outline-offset:2px; }
      #${ROOT_ID}-panel label { display:block;margin:11px 0 6px;color:#b9cce2;font-size:12px;font-weight:600; }
            #${ROOT_ID}-panel .elm-section { margin-top:0; }
            #${ROOT_ID}-panel .elm-label { display:flex;align-items:center;justify-content:space-between;margin:0 0 8px;color:#b9cce2;font-size:12px;font-weight:700;letter-spacing:.2px; }
            #${ROOT_ID}-panel .elm-hint { color:#7898bb;font-size:10px;font-weight:500; }
            #${ROOT_ID}-panel .elm-choice-grid { display:grid;grid-template-columns:1fr;gap:8px; }
            #${ROOT_ID}-panel .elm-choice-grid.elm-two { grid-template-columns:1fr 1fr; }
            #${ROOT_ID}-panel .elm-choice { display:flex;align-items:center;gap:10px;min-width:0;padding:11px;border:1px solid #294665;border-radius:10px;background:#102641;color:#eaf3ff;text-align:left;cursor:pointer;font:13px Inter,"Segoe UI",Arial,sans-serif;transition:background .15s,border-color .15s; }
            #${ROOT_ID}-panel .elm-choice.is-selected { border-color:#318cff;background:#12345a;box-shadow:inset 0 0 0 1px rgba(49,140,255,.2); }
            #${ROOT_ID}-panel .elm-choice-icon { display:grid;place-items:center;flex:0 0 34px;width:34px;height:34px;border-radius:9px;background:#1c3b60;color:#8fc8ff;font-size:19px; }
            #${ROOT_ID}-panel .elm-choice b,      #${ROOT_ID}-panel .elm-choice small { display:block; }
            #${ROOT_ID}-panel .elm-choice small { margin-top:3px;color:#91a9c5;font-size:10px; }
            #${ROOT_ID}-panel .elm-chips { display:flex;gap:8px; }
            #${ROOT_ID}-panel .elm-chip { min-width:68px;height:34px;padding:0 14px;border:1px solid #345273;border-radius:8px;background:#102b4b;color:#c9def3;font:650 12px Inter,"Segoe UI",Arial,sans-serif;cursor:pointer; }
            #${ROOT_ID}-panel .elm-chip.is-selected { border-color:#318cff;background:#173d68;color:#fff; }
            #${ROOT_ID}-panel .elm-quality-grid { display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:7px; }
            #${ROOT_ID}-panel .elm-quality-card { min-width:0;padding:9px 5px;border:1px solid #345273;border-radius:9px;background:#102b4b;color:#eaf3ff;text-align:center;cursor:pointer;font:12px Inter,"Segoe UI",Arial,sans-serif; }
            #${ROOT_ID}-panel .elm-quality-card b,      #${ROOT_ID}-panel .elm-quality-card small { display:block; }
            #${ROOT_ID}-panel .elm-quality-card small { margin-top:4px;color:#86a5c6;font-size:9px; }
            #${ROOT_ID}-panel .elm-quality-card.is-selected { border-color:#318cff;background:#173d68;box-shadow:inset 0 0 0 1px rgba(49,140,255,.2); }
            #${ROOT_ID}-panel .elm-quality-card.is-disabled { border-color:#26384d;background:#101d2d;color:#60748b;opacity:.55;cursor:not-allowed; }
            #${ROOT_ID}-panel .elm-quality-card.is-disabled small { color:#60748b; }
            #${ROOT_ID}-panel .elm-row { display:grid;grid-template-columns:1fr 1fr;gap:10px; }
      #${ROOT_ID}-panel .elm-advanced { margin-top:0; }
      #${ROOT_ID}-panel .elm-advanced-toggle { display:flex;align-items:center;justify-content:space-between;gap:14px;width:100%;min-height:54px;padding:10px 13px;border:1px solid #345779;border-radius:11px;background:linear-gradient(110deg,rgba(25,66,108,.88),rgba(15,42,72,.92));color:#edf6ff;text-align:left;cursor:pointer;font:650 13px Inter,"Segoe UI",Arial,sans-serif;transition:border-color .16s,background .16s,box-shadow .16s; }
      #${ROOT_ID}-panel .elm-advanced-toggle:hover { border-color:#4c9fff;background:linear-gradient(110deg,rgba(31,83,137,.96),rgba(17,51,86,.98));box-shadow:0 4px 14px rgba(0,0,0,.18); }
      #${ROOT_ID}-panel .elm-advanced-toggle:focus-visible { outline:2px solid #8cc5ff;outline-offset:3px; }
      #${ROOT_ID}-panel .elm-advanced-toggle-copy { display:flex;flex-direction:column;gap:3px;min-width:0; }
      #${ROOT_ID}-panel .elm-advanced-toggle-copy small { color:#9ab6d4;font-size:10px;font-weight:450; }
      #${ROOT_ID}-panel .elm-advanced-indicator { display:grid;place-items:center;flex:0 0 28px;width:28px;height:28px;border:1px solid rgba(139,190,245,.28);border-radius:8px;background:rgba(55,112,172,.2);color:#a9d4ff;font-size:19px;line-height:1;transition:transform .18s,background .18s; }
      #${ROOT_ID}-panel .elm-advanced-toggle[aria-expanded="true"] .elm-advanced-indicator { background:#176fc0;transform:rotate(45deg);color:#fff;}
      #${ROOT_ID}-panel .elm-switches { display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:0 24px;margin-top:9px; }
      #${ROOT_ID}-panel .elm-switch-row { display:flex;align-items:center;justify-content:space-between;gap:12px;min-height:49px;padding:7px 2px;border-bottom:1px solid rgba(130,165,205,.13); }
      #${ROOT_ID}-panel .elm-switch-row:last-child { border-bottom:0; }
      #${ROOT_ID}-panel .elm-switch-row b,#${ROOT_ID}-panel .elm-switch-row small { display:block; }
      #${ROOT_ID}-panel .elm-switch-row b { color:#e5effc;font-size:12px;font-weight:600; }
      #${ROOT_ID}-panel .elm-switch-row small { margin-top:3px;color:#819bb9;font-size:10px; }
      #${ROOT_ID}-panel .elm-switch { position:relative;flex:0 0 40px;width:40px;height:22px;padding:0;border:1px solid #526784;border-radius:12px;background:#263654;cursor:pointer;transition:background .16s,border-color .16s; }
      #${ROOT_ID}-panel .elm-switch i { position:absolute;left:3px;top:3px;width:14px;height:14px;border-radius:50%;background:#fff;transition:transform .16s; }
      #${ROOT_ID}-panel .elm-switch.is-on { background:#2d84ff;border-color:#2d84ff; }
      #${ROOT_ID}-panel .elm-switch.is-on i { transform:translateX(18px); }
      #${ROOT_ID}-panel .elm-switch:disabled { opacity:.4;cursor:not-allowed; }
      #${ROOT_ID}-panel .elm-playlist-option { transition:opacity .15s; }
      #${ROOT_ID}-panel .elm-switch:focus-visible { outline:2px solid #8cc5ff;outline-offset:3px; }
      #${ROOT_ID}-panel .elm-start { width:100%;height:43px;margin-top:17px;border:0;border-radius:10px;background:linear-gradient(135deg,#168cff,#0865dc);color:white;font:700 13px Inter,"Segoe UI",Arial,sans-serif;cursor:pointer; }
      #${ROOT_ID}-panel .elm-start:disabled { opacity:.65;cursor:wait; }
      #${ROOT_ID}-panel .elm-classic { width:100%;height:36px;margin-top:8px;border:1px solid #345273;border-radius:9px;background:#102b4b;color:#c9def3;font:600 12px Inter,"Segoe UI",Arial,sans-serif;cursor:pointer; }
      #${ROOT_ID}-notice { position:fixed;z-index:2147483647;right:24px;bottom:88px;max-width:340px;padding:13px 17px;border:1px solid rgba(104,166,230,.38);border-radius:13px;background:rgba(5,22,46,.97);color:#f4f8ff;font:500 13px/1.5 Inter,"Segoe UI",Arial,sans-serif;box-shadow:0 12px 34px rgba(0,0,0,.35); }
      @media(max-width:520px){#${ROOT_ID}{right:12px;bottom:12px}#${ROOT_ID}.elm-rtl{left:12px;right:auto}#${ROOT_ID}-panel{left:50%!important;right:auto!important;width:calc(100vw - 24px)}}
      @media(prefers-reduced-motion:reduce){#${ROOT_ID} .elm-action{transition:none}#${ROOT_ID}-panel{transition:none!important}}
    `;
    document.documentElement.appendChild(style);
  }

  function isRightToLeftInterface() {
    let language = "";
    try {
      language = new URL(location.href).searchParams.get("hl") || "";
      language = language || window.ytcfg?.get?.("HL") || "";
    } catch (_) { }
    language = language || document.documentElement.lang || "";
    if (/^(ar|fa|ur|he)(-|$)/i.test(language)) return true;
    if (/^[a-z]{2,3}(-|$)/i.test(language)) return false;
    const direction = document.querySelector("ytd-app")?.getAttribute("dir") ||
      document.documentElement.dir || "";
    return direction.toLowerCase() === "rtl";
  }

  function getVideoUrl() {
    const url = new URL(location.href);
    let id = url.searchParams.get("v");
    if (!id && /^\/(shorts|live)\//i.test(url.pathname)) id = url.pathname.split("/").filter(Boolean)[1];
    if (!id && location.hostname === "youtu.be") id = url.pathname.split("/").filter(Boolean)[0];
    return id ? "https://www.youtube.com/watch?v=" + encodeURIComponent(id) : null;
  }

  function getPlaylistUrl() {
    const id = new URL(location.href).searchParams.get("list");
    return id ? "https://www.youtube.com/playlist?list=" + encodeURIComponent(id) : null;
  }

  function showNotice(message) {
    let notice = document.getElementById(ROOT_ID + "-notice");
    if (!notice) { notice = document.createElement("div"); notice.id = ROOT_ID + "-notice"; document.documentElement.appendChild(notice); }
    notice.textContent = message;
    clearTimeout(notice._hideTimer);
    notice._hideTimer = setTimeout(() => notice.remove(), 4000);
  }

  function dismissPanel(panel) {
    if (!panel || !panel.isConnected || panel.classList.contains("elm-panel-closing")) return;
    panel.classList.remove("elm-panel-visible");
    panel.classList.add("elm-panel-closing");
    window.setTimeout(() => panel.remove(), 190);
  }

  function sendQuick(action, url, settings, button) {
    button.disabled = true;
    button.textContent = "Starting…";
    const status = document.querySelector("#" + ROOT_ID + "-panel .elm-status span:last-child");
    if (status) status.textContent = "Sending request…";
    sendExtensionMessage({ action, url, quick:true, ...settings }, (response, lastError) => {
      button.disabled = false;
      button.textContent = "Start Download";
      if (lastError || !response?.ok) {
        const status = document.querySelector("#" + ROOT_ID + "-panel .elm-status span:last-child");
        if (status) status.textContent = "Could not start download";
        showNotice(response?.message || lastError?.message || "Could not contact the Download Manager.");
        return;
      }
      const status = document.querySelector("#" + ROOT_ID + "-panel .elm-status span:last-child");
      if (status) status.textContent = "Request accepted by Download Manager";
      dismissPanel(document.getElementById(ROOT_ID + "-panel"));
      showNotice("Request sent. The download will appear on the Downloads screen after the link is resolved.");
    });
  }

  function refreshConnectionIndicator(panel) {
    if (!panel?.isConnected) return;
    const indicator = panel.querySelector(".elm-connection");
    const label = indicator?.querySelector("strong");
    if (!indicator || !label) return;
    sendExtensionMessage({ type: "ELM_GET_CONNECTION_STATUS" }, (response, lastError) => {
      if (lastError || !response) {
        indicator.dataset.status = "disconnected";
        label.textContent = "Disconnected";
        return;
      }
      indicator.dataset.status = response.status || "connecting";
      label.textContent = response.status === "connected"
        ? "Connected"
        : response.status === "disconnected"
          ? "Disconnected"
          : "Connecting…";
      indicator.title = response.message || "";
    });
  }

  function createPanel(videoUrl, playlistUrl) {
    const existingPanel = document.getElementById(ROOT_ID + "-panel");
    if (existingPanel) { dismissPanel(existingPanel); return; }
    const panel = document.createElement("section");
    panel.id = ROOT_ID + "-panel";
    panel.setAttribute("aria-label","Quick Download settings");
    panel.innerHTML =
      '<div class="elm-head"><span class="elm-head-title"><img class="elm-head-icon" src="' + getExtensionUrl("icons/icon128.svg") + '" alt=""><span>Quick Download</span></span><button type="button" class="elm-close" aria-label="Close">×</button></div>' +
      '<div class="elm-connection" data-status="connecting"><span class="elm-connection-dot"></span><span>Application connection: <strong>Connecting…</strong></span></div>' +
      '<div class="elm-preview"><img class="elm-preview-image" alt="Video thumbnail"><div class="elm-preview-copy"><b class="elm-preview-title">Loading video details…</b><small class="elm-preview-meta">YouTube</small></div></div>' +
      '<div class="elm-section elm-target-section"><div class="elm-label">Download</div><div class="elm-choice-grid" id="elm-target">' +
      (videoUrl ? '<button type="button" class="elm-choice is-selected" data-value="video"><span class="elm-choice-icon">▶</span><span><b>Current video</b><small>Download this video</small></span></button>' : '') +
      (playlistUrl ? '<button type="button" class="elm-choice" data-value="playlist"><span class="elm-choice-icon">▤</span><span><b>Entire playlist</b><small>Download the playlist</small></span></button>' : '') +
      '</div></div>' +
      '<div class="elm-section elm-type-section"><div class="elm-label">Media type</div><div class="elm-choice-grid elm-two" id="elm-type">' +
      '<button type="button" class="elm-choice is-selected" data-value="video"><span class="elm-choice-icon">▣</span><span><b>Video</b><small>MP4 / MKV</small></span></button>' +
      '<button type="button" class="elm-choice" data-value="audio"><span class="elm-choice-icon">♫</span><span><b>Audio</b><small>MP3 / M4A</small></span></button>' +
      '</div></div>' +
      '<div class="elm-section elm-format-section"><div class="elm-label">Format</div><div class="elm-chips" id="elm-format"></div></div>' +
      '<div class="elm-section elm-quality-section"><div class="elm-label">Quality <span class="elm-hint" id="elm-quality-hint">Checking video qualities…</span></div><div class="elm-quality-grid" id="elm-quality"></div></div>' +
      '<div class="elm-advanced"><button type="button" class="elm-advanced-toggle" aria-expanded="false"><span class="elm-advanced-toggle-copy"><b>Advanced Options</b><small>Subtitles, thumbnail, chapters and playlist settings</small></span><span class="elm-advanced-indicator" aria-hidden="true">＋</span></button><div class="elm-switches" hidden>' +
      '<div class="elm-switch-row"><span><b>Subtitles</b><small>Include available captions</small></span><button type="button" class="elm-switch" data-option="subtitles" role="switch" aria-checked="false"><i></i></button></div>' +
      '<div class="elm-switch-row"><span><b>Embed thumbnail</b><small>Add the video thumbnail to the file</small></span><button type="button" class="elm-switch is-on" data-option="thumbnail" role="switch" aria-checked="true"><i></i></button></div>' +
      '<div class="elm-switch-row"><span><b>Include chapters</b><small>Keep YouTube chapter markers</small></span><button type="button" class="elm-switch" data-option="chapters" role="switch" aria-checked="false"><i></i></button></div>' +
      '<div class="elm-switch-row elm-playlist-option"><span><b>Number playlist items</b><small>Prefix files with their playlist order</small></span><button type="button" class="elm-switch" data-option="number" role="switch" aria-checked="false" disabled><i></i></button></div>' +
      '<div class="elm-switch-row elm-playlist-option"><span><b>Create playlist folder</b><small>Save playlist videos in one folder</small></span><button type="button" class="elm-switch" data-option="subfolder" role="switch" aria-checked="false" disabled><i></i></button></div>' +
      '</div></div><button type="button" class="elm-start">Start Download</button>' +
      '<div class="elm-status"><span class="elm-status-dot"></span><span>Ready to send to Download Manager</span></div>' +
      '<button type="button" class="elm-classic">Open Classic Add Video</button>';
    document.documentElement.appendChild(panel);
    refreshConnectionIndicator(panel);
    requestAnimationFrame(() => { if (panel.isConnected) panel.classList.add("elm-panel-visible"); });

    const previewImage = panel.querySelector(".elm-preview-image");
    const previewTitle = panel.querySelector(".elm-preview-title");
    const previewMeta = panel.querySelector(".elm-preview-meta");
    const readMeta = (selector) => document.querySelector(selector)?.content?.trim() || "";
    const videoTitle = readMeta('meta[property="og:title"]') || document.title.replace(/\s*-\s*YouTube$/, "");
    const thumbnailUrl = readMeta('meta[property="og:image"]');
    const channelName = document.querySelector("#owner #channel-name a, ytd-video-owner-renderer #channel-name a, ytd-channel-name #text")?.textContent?.trim() || readMeta('meta[itemprop="name"]') || "YouTube video";
    const videoElement = document.querySelector("video.html5-main-video") || document.querySelector("video");
    const durationSeconds = Number(videoElement?.duration || 0);
    const duration = Number.isFinite(durationSeconds) && durationSeconds > 0
      ? Math.floor(durationSeconds / 60) + ":" + String(Math.floor(durationSeconds % 60)).padStart(2, "0")
      : "";
    previewTitle.textContent = videoTitle || "YouTube video";
    previewMeta.textContent = [channelName, duration].filter(Boolean).join(" · ") || "Video preview";
    if (thumbnailUrl) previewImage.src = thumbnailUrl;
    else previewImage.hidden = true;

    const target = panel.querySelector("#elm-target");
    const type = panel.querySelector("#elm-type");
    const format = panel.querySelector("#elm-format");
    const quality = panel.querySelector("#elm-quality");
    const switches = panel.querySelector(".elm-switches");
    const optionState = { subtitles:false, thumbnail:true, chapters:false, number:false, subfolder:false };
    let selectedTarget = videoUrl ? "video" : "playlist";
    let selectedType = "video";
    let selectedFormat = "MP4";
    let selectedQuality = 1080;

    const persistSettings = () => {
      try {
        chrome.storage.local.set({ elmQuickDownloadSettings: {
          selectedTarget, selectedType, selectedFormat, selectedQuality, optionState
        }});
      } catch (_) { }
    };
    const restoreSettings = () => {
      try {
        chrome.storage.local.get("elmQuickDownloadSettings", result => {
          const saved = result?.elmQuickDownloadSettings;
          if (!saved || !panel.isConnected) return;
          if (saved.selectedTarget === "playlist" && playlistUrl) selectedTarget = "playlist";
          if (["video", "audio"].includes(saved.selectedType)) selectedType = saved.selectedType;
          const validFormats = selectedType === "audio" ? ["MP3", "M4A"] : ["MP4", "MKV"];
          if (validFormats.includes(saved.selectedFormat)) selectedFormat = saved.selectedFormat;
          if (Number.isInteger(saved.selectedQuality)) selectedQuality = saved.selectedQuality;
          if (saved.optionState && typeof saved.optionState === "object") {
            Object.keys(optionState).forEach(key => {
              if (typeof saved.optionState[key] === "boolean") optionState[key] = saved.optionState[key];
            });
          }
          selectCard(target, selectedTarget);
          selectCard(type, selectedType);
          renderFormats();
          renderQualities();
          panel.querySelectorAll(".elm-switch").forEach(button => updateOptionSwitch(button, Boolean(optionState[button.dataset.option])));
          updateOptionAvailability();
        });
      } catch (_) { }
    };

    const selectCard = (container, value) => {
      container.querySelectorAll("button").forEach(button => button.classList.toggle("is-selected", button.dataset.value === value));
    };
    const updateOptionSwitch = (button, enabled) => {
      button.classList.toggle("is-on", enabled);
      button.setAttribute("aria-checked", String(enabled));
    };
    const updateOptionAvailability = () => {
      panel.querySelectorAll(".elm-playlist-option .elm-switch").forEach(button => {
        const enabled = selectedTarget === "playlist";
        button.disabled = !enabled;
        if (!enabled) {
          optionState[button.dataset.option] = false;
          updateOptionSwitch(button, false);
        }
      });
      const thumbnail = panel.querySelector('[data-option="thumbnail"]');
      const chapters = panel.querySelector('[data-option="chapters"]');
      thumbnail.disabled = selectedType !== "video";
      chapters.disabled = selectedType !== "video";
      if (thumbnail.disabled) { optionState.thumbnail = false; updateOptionSwitch(thumbnail, false); }
      if (chapters.disabled) { optionState.chapters = false; updateOptionSwitch(chapters, false); }
    };
    const getAvailableVideoQualities = () => {
      const player = document.getElementById("movie_player") || document.querySelector(".html5-video-player");
      const map = { highres:4320, hd4320:4320, hd2160:2160, hd1440:1440, hd1080:1080, hd720:720, large:480, medium:360, small:240, tiny:144 };
      try {
        const levels = player && typeof player.getAvailableQualityLevels === "function" ? player.getAvailableQualityLevels() : null;
        if (Array.isArray(levels) && levels.length) {
          const mapped = [...new Set(levels.map(level => map[String(level).toLowerCase()]).filter(Boolean))];
          if (mapped.length) return { values:mapped, exact:true };
        }
      } catch (_) { }
      const video = document.querySelector("video.html5-main-video") || document.querySelector("video");
      const height = Number(video?.videoHeight || 0);
      if (height > 0) {
        const inferred = [4320,2160,1440,1080,720,480,360,240,144].filter(value => value <= height);
        return { values:inferred, exact:false };
      }
      return { values:[], exact:false };
    };
    const renderQualities = () => {
      const audio = selectedType === "audio";
      const options = audio ? [320,256,192,128] : [4320,2160,1440,1080,720,480,360,240,144];
      const result = audio ? { values:options, exact:true } : getAvailableVideoQualities();
      const available = result.values;
      quality.innerHTML = options.map(value => {
        const enabled = available.includes(value);
        const label = audio ? value + " kbps" : (value >= 1000 ? (value / 1000) + "K" : value + "p");
        return '<button type="button" class="elm-quality-card' + (enabled ? '' : ' is-disabled') +
          (value === selectedQuality && enabled ? ' is-selected' : '') + '" data-value="' + value + '"' +
          (enabled ? '' : ' disabled') + '><b>' + label + '</b><small>' +
          (enabled ? (audio ? 'Available' : 'Available on this video') : 'Not available') + '</small></button>';
      }).join("");
      const firstAvailable = options.find(value => available.includes(value));
      if (!available.includes(selectedQuality)) selectedQuality = firstAvailable || 0;
      quality.querySelectorAll("button").forEach(button => {
        button.classList.toggle("is-selected", Number(button.dataset.value) === selectedQuality && !button.disabled);
        button.addEventListener("click", () => {
          if (button.disabled) return;
          selectedQuality = Number(button.dataset.value);
          persistSettings();
          quality.querySelectorAll("button").forEach(item => item.classList.toggle("is-selected", item === button));
        });
      });
      panel.querySelector("#elm-quality-hint").textContent = audio
        ? "Audio conversion quality"
        : (available.length ? (result.exact ? "Available qualities detected from YouTube" : "Based on the current playback resolution") : "Waiting for YouTube video information");
    };
    const renderFormats = () => {
      const formats = selectedType === "audio" ? ["MP3","M4A"] : ["MP4","MKV"];
      if (!formats.includes(selectedFormat)) selectedFormat = formats[0];
      format.innerHTML = formats.map(value => '<button type="button" class="elm-chip' +
        (value === selectedFormat ? ' is-selected' : '') + '" data-value="' + value + '">' + value + '</button>').join("");
      format.querySelectorAll("button").forEach(button => button.addEventListener("click", () => {
        selectedFormat = button.dataset.value;
        selectCard(format, selectedFormat);
        persistSettings();
      }));
    };

    target?.querySelectorAll("button").forEach(button => button.addEventListener("click", () => {
      selectedTarget = button.dataset.value;
      selectCard(target, selectedTarget);
      updateOptionAvailability();
      persistSettings();
    }));
    type.querySelectorAll("button").forEach(button => button.addEventListener("click", () => {
      selectedType = button.dataset.value;
      selectedFormat = selectedType === "audio" ? "MP3" : "MP4";
      selectCard(type, selectedType);
      renderFormats();
      selectedQuality = selectedType === "audio" ? 320 : 1080;
      renderQualities();
      updateOptionAvailability();
      persistSettings();
    }));
    panel.querySelectorAll(".elm-switch").forEach(button => button.addEventListener("click", () => {
      if (button.disabled) return;
      const key = button.dataset.option;
      optionState[key] = !optionState[key];
      updateOptionSwitch(button, optionState[key]);
      persistSettings();
    }));
    panel.querySelector(".elm-close").addEventListener("click",()=>panel.remove());
    panel.querySelector(".elm-advanced-toggle").addEventListener("click",()=>{
      switches.hidden = !switches.hidden;
      panel.querySelector(".elm-advanced-toggle").setAttribute("aria-expanded", String(!switches.hidden));
    });
    panel.querySelector(".elm-classic").addEventListener("click",()=>{
      const url = selectedTarget === "playlist" ? playlistUrl : videoUrl;
      if (!url) { showNotice("The selected YouTube link is not available."); return; }
      sendExtensionMessage({ action:selectedTarget, url }, (response, lastError)=>{
        if (lastError || !response?.ok) {
          showNotice(response?.message || lastError?.message || "Could not contact the Download Manager.");
          return;
        }
        dismissPanel(panel);
        showNotice("Classic Add Video request sent to the Download Manager.");
      });
    });
    panel.querySelector(".elm-start").addEventListener("click",event=>{
      const url = selectedTarget === "playlist" ? playlistUrl : videoUrl;
      if (!url) { showNotice("The selected YouTube link is not available."); return; }
      if (!selectedQuality) { showNotice("No available quality was detected for this video."); return; }
      sendQuick(selectedTarget, url, {
        mediaType:selectedType, format:selectedFormat, quality:selectedQuality,
        includeSubtitles:optionState.subtitles,
        includeThumbnail:optionState.thumbnail,
        includeChapters:optionState.chapters,
        numberPlaylistItems:optionState.number,
        createPlaylistSubfolder:optionState.subfolder
      },event.currentTarget);
    });
    renderFormats();
    renderQualities();
    updateOptionAvailability();
    restoreSettings();
    const qualityCheckDeadline = Date.now() + 15000;
    const qualityTimer = setInterval(() => {
      if (!panel.isConnected || Date.now() >= qualityCheckDeadline) {
        clearInterval(qualityTimer);
        return;
      }
      if (selectedType === "video") {
        renderQualities();
        const hint = panel.querySelector("#elm-quality-hint")?.textContent || "";
        if (hint === "Available qualities detected from YouTube") clearInterval(qualityTimer);
      }
    }, 700);
  }

  function isFullscreen() {
    return Boolean(document.fullscreenElement || document.webkitFullscreenElement ||
      document.querySelector(".html5-video-player.ytp-fullscreen"));
  }
  function updateFullscreenVisibility() {
    const root=document.getElementById(ROOT_ID);
    if(root) root.hidden=isFullscreen();
    const panel=document.getElementById(ROOT_ID+"-panel");
    if(panel && isFullscreen()) panel.remove();
  }

  function render() {
    installStyles();
    const videoUrl=getVideoUrl(), playlistUrl=getPlaylistUrl();
    if(!videoUrl && !playlistUrl){document.getElementById(ROOT_ID)?.remove();document.getElementById(ROOT_ID+"-panel")?.remove();return;}
    let root=document.getElementById(ROOT_ID);
    if(!root){root=document.createElement("div");root.id=ROOT_ID;root.setAttribute("role","group");root.setAttribute("aria-label","El3Almey Download Manager");document.documentElement.appendChild(root);}
    root.replaceChildren();root.hidden=isFullscreen();root.classList.toggle("elm-rtl", isRightToLeftInterface());
    const button=document.createElement("button");
    button.type="button";button.className="elm-action";button.innerHTML='<img class="elm-action-icon" src="'+chrome.runtime.getURL("icons/icon128.svg")+'" alt="">'+icons.video+"<span>Quick Download</span>";
    button.addEventListener("click",()=>{const open=document.getElementById(ROOT_ID+"-panel");if(open)open.remove();else createPanel(videoUrl,playlistUrl);});
    root.appendChild(button);
  }

  const extensionRuntime = getExtensionRuntime();
  if (extensionRuntime) extensionRuntime.onMessage.addListener(message => {
    if (message?.type !== "ELM_OPEN_QUICK_DOWNLOAD") return;
    const videoUrl = getVideoUrl();
    const playlistUrl = getPlaylistUrl();
    if (!videoUrl && !playlistUrl) {
      showNotice("Open a YouTube video or playlist to use Quick Download.");
      return;
    }
    const openPanel = document.getElementById(ROOT_ID + "-panel");
    if (openPanel) dismissPanel(openPanel);
    else createPanel(videoUrl, playlistUrl);
  });

  document.addEventListener("keydown", event => {
    const panel = document.getElementById(ROOT_ID + "-panel");
    if (!panel || !panel.isConnected) return;
    if (event.key === "Escape") {
      panel.remove();
      event.preventDefault();
      return;
    }
    if (event.key === "Enter" && !event.repeat &&
        !["BUTTON", "INPUT", "TEXTAREA", "SELECT"].includes(event.target?.tagName)) {
      const start = panel.querySelector(".elm-start");
      if (start && !start.disabled) {
        start.click();
        event.preventDefault();
      }
    }
  });

  document.addEventListener("pointerdown", event => {
    const panel = document.getElementById(ROOT_ID + "-panel");
    if (!panel) return;
    const launcher = document.getElementById(ROOT_ID);
    if (panel.contains(event.target) || launcher?.contains(event.target)) return;
    panel.remove();
  }, true);

  const observer=new MutationObserver(()=>{
    if(location.href!==lastUrl){lastUrl=location.href;render();return;}
    updateFullscreenVisibility();
  });
  observer.observe(document,{childList:true,subtree:true,attributes:true,attributeFilter:["class"]});
  document.addEventListener("fullscreenchange",updateFullscreenVisibility);
  document.addEventListener("webkitfullscreenchange",updateFullscreenVisibility);
  window.addEventListener("popstate",render);
  setInterval(() => {
    const panel = document.getElementById(ROOT_ID + "-panel");
    if (panel) refreshConnectionIndicator(panel);
  }, 3000);
  render();
  setInterval(()=>{if(location.href!==lastUrl){lastUrl=location.href;render();}},1000);
})();