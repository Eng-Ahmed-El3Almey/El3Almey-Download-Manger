(() => {
  const ROOT_ID = "el3almey-download-manager-actions";
  const STYLE_ID = ROOT_ID + "-styles";
  let lastUrl = location.href;
  const icons = {
    video: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="4" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="m10 9 5 3-5 3z" fill="currentColor"/></svg>'
  };

  function installStyles() {
    if (document.getElementById(STYLE_ID)) return;
    const style = document.createElement("style");
    style.id = STYLE_ID;
    style.textContent = `
      #${ROOT_ID} { position:fixed; z-index:2147483646; right:24px; bottom:24px; font-family:Inter,"Segoe UI",Arial,sans-serif; }
      #${ROOT_ID}[hidden] { display:none!important; }
      #${ROOT_ID} .elm-action { display:flex; align-items:center; gap:9px; min-height:44px; padding:0 17px; border:1px solid rgba(111,190,255,.5); border-radius:13px; color:#f7fbff; background:linear-gradient(135deg,#168cff,#0865dc); box-shadow:0 8px 24px rgba(0,90,210,.35),inset 0 1px 0 rgba(255,255,255,.2); cursor:pointer; font:650 13px Inter,"Segoe UI",Arial,sans-serif; transition:transform .18s ease,filter .18s ease; }
      #${ROOT_ID} .elm-action:hover { transform:translateY(-2px); filter:brightness(1.1); }
      #${ROOT_ID} .elm-action svg { width:19px;height:19px; }
      #${ROOT_ID}-panel { position:fixed; z-index:2147483647; right:24px; bottom:82px; width:min(350px,calc(100vw - 28px)); box-sizing:border-box; padding:19px; border:1px solid rgba(120,170,225,.3); border-radius:18px; background:rgba(6,21,43,.97); color:#edf5ff; box-shadow:0 18px 55px rgba(0,0,0,.48); font:13px/1.45 Inter,"Segoe UI",Arial,sans-serif; }
      #${ROOT_ID}-panel[hidden] { display:none!important; }
      #${ROOT_ID}-panel .elm-head { display:flex;align-items:center;justify-content:space-between;margin-bottom:15px;font-size:16px;font-weight:700; }
      #${ROOT_ID}-panel .elm-close { border:0;background:transparent;color:#aebfd4;font-size:22px;cursor:pointer; }
      #${ROOT_ID}-panel label { display:block;margin:11px 0 6px;color:#b9cce2;font-size:12px;font-weight:600; }
      #${ROOT_ID}-panel select { width:100%;height:39px;padding:0 10px;border:1px solid #345273;border-radius:9px;background:#102b4b;color:#f5f9ff;font:13px Inter,"Segoe UI",Arial,sans-serif; }
      #${ROOT_ID}-panel .elm-row { display:grid;grid-template-columns:1fr 1fr;gap:10px; }
      #${ROOT_ID}-panel .elm-advanced { margin-top:14px;padding-top:12px;border-top:1px solid rgba(150,185,220,.2); }
      #${ROOT_ID}-panel .elm-advanced-toggle { padding:0;border:0;background:none;color:#8fc8ff;font:600 12px Inter,"Segoe UI",Arial,sans-serif;cursor:pointer; }
      #${ROOT_ID}-panel .elm-checks { display:grid;grid-template-columns:1fr 1fr;gap:9px;margin-top:10px; }
      #${ROOT_ID}-panel .elm-checks label { display:flex;align-items:center;gap:7px;margin:0;color:#d5e3f2;font-weight:500; }
      #${ROOT_ID}-panel input { accent-color:#168cff; }
      #${ROOT_ID}-panel .elm-start { width:100%;height:43px;margin-top:17px;border:0;border-radius:10px;background:linear-gradient(135deg,#168cff,#0865dc);color:white;font:700 13px Inter,"Segoe UI",Arial,sans-serif;cursor:pointer; }
      #${ROOT_ID}-panel .elm-start:disabled { opacity:.65;cursor:wait; }
      #${ROOT_ID}-panel .elm-classic { width:100%;height:36px;margin-top:8px;border:1px solid #345273;border-radius:9px;background:#102b4b;color:#c9def3;font:600 12px Inter,"Segoe UI",Arial,sans-serif;cursor:pointer; }
      #${ROOT_ID}-notice { position:fixed;z-index:2147483647;right:24px;bottom:88px;max-width:340px;padding:13px 17px;border:1px solid rgba(104,166,230,.38);border-radius:13px;background:rgba(5,22,46,.97);color:#f4f8ff;font:500 13px/1.5 Inter,"Segoe UI",Arial,sans-serif;box-shadow:0 12px 34px rgba(0,0,0,.35); }
      @media(max-width:520px){#${ROOT_ID}{right:12px;bottom:12px}#${ROOT_ID}-panel{right:12px;bottom:70px}}
      @media(prefers-reduced-motion:reduce){#${ROOT_ID} .elm-action{transition:none}}
    `;
    document.documentElement.appendChild(style);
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

  function sendQuick(action, url, settings, button) {
    button.disabled = true;
    button.textContent = "Starting…";
    chrome.runtime.sendMessage({ action, url, quick:true, ...settings }, response => {
      button.disabled = false;
      button.textContent = "Start Download";
      if (chrome.runtime.lastError || !response?.ok) {
        showNotice(response?.message || chrome.runtime.lastError?.message || "Could not contact the Download Manager.");
        return;
      }
      document.getElementById(ROOT_ID + "-panel")?.remove();
      showNotice("Request sent. The download will appear on the Downloads screen after the link is resolved.");
    });
  }

  function createPanel(videoUrl, playlistUrl) {
    document.getElementById(ROOT_ID + "-panel")?.remove();
    const panel = document.createElement("section");
    panel.id = ROOT_ID + "-panel";
    panel.setAttribute("aria-label","Quick Download settings");
    panel.innerHTML = `
      <div class="elm-head"><span>Quick Download</span><button type="button" class="elm-close" aria-label="Close">×</button></div>
      <label for="elm-target">Download</label>
      <select id="elm-target">${videoUrl ? '<option value="video">Current video</option>' : ''}${playlistUrl ? '<option value="playlist">Entire playlist</option>' : ''}</select>
      <div class="elm-row">
        <div><label for="elm-type">Media type</label><select id="elm-type"><option value="video">Video</option><option value="audio">Audio</option></select></div>
        <div><label for="elm-format">Format</label><select id="elm-format"></select></div>
      </div>
      <label for="elm-quality">Quality</label><select id="elm-quality"></select>
      <div class="elm-advanced"><button type="button" class="elm-advanced-toggle">Advanced Options ▾</button><div class="elm-checks" hidden>
        <label><input type="checkbox" id="elm-subtitles"> Subtitles</label>
        <label><input type="checkbox" id="elm-thumbnail" checked> Embed thumbnail</label>
        <label><input type="checkbox" id="elm-chapters"> Chapters</label>
        <label><input type="checkbox" id="elm-number"> Number playlist items</label>
        <label><input type="checkbox" id="elm-subfolder"> Create playlist folder</label>
      </div></div>
      <button type="button" class="elm-start">Start Download</button>
      <button type="button" class="elm-classic">Open Classic Add Video</button>`;
    document.documentElement.appendChild(panel);

    const target = panel.querySelector("#elm-target");
    const type = panel.querySelector("#elm-type");
    const format = panel.querySelector("#elm-format");
    const quality = panel.querySelector("#elm-quality");
    const checks = panel.querySelector(".elm-checks");
    const fillOptions = () => {
      const audio = type.value === "audio";
      format.innerHTML = (audio ? ["MP3","M4A"] : ["MP4","MKV"]).map(x => `<option value="${x}">${x}</option>`).join("");
      const values = audio ? [320,256,192,128] : [2160,1440,1080,720,480,360];
      quality.innerHTML = values.map(x => `<option value="${x}">${audio ? x+" kbps" : x+"p"}</option>`).join("");
      quality.value = audio ? "320" : "1080";
      panel.querySelector("#elm-thumbnail").disabled = audio;
      panel.querySelector("#elm-chapters").disabled = audio;
    };
    type.addEventListener("change",fillOptions);
    panel.querySelector(".elm-close").addEventListener("click",()=>panel.remove());
    panel.querySelector(".elm-advanced-toggle").addEventListener("click",()=>{
      checks.hidden = !checks.hidden;
      panel.querySelector(".elm-advanced-toggle").textContent = checks.hidden ? "Advanced Options ▾" : "Advanced Options ▴";
    });
    panel.querySelector(".elm-classic").addEventListener("click",()=>{
      const isPlaylist = target.value === "playlist";
      const url = isPlaylist ? playlistUrl : videoUrl;
      if (!url) { showNotice("The selected YouTube link is not available."); return; }
      chrome.runtime.sendMessage({ action:isPlaylist ? "playlist" : "video", url }, response=>{
        if (chrome.runtime.lastError || !response?.ok) {
          showNotice(response?.message || chrome.runtime.lastError?.message || "Could not contact the Download Manager.");
          return;
        }
        panel.remove();
        showNotice("Classic Add Video request sent to the Download Manager.");
      });
    });
    panel.querySelector(".elm-start").addEventListener("click",event=>{
      const isPlaylist = target.value === "playlist";
      const url = isPlaylist ? playlistUrl : videoUrl;
      if (!url) { showNotice("The selected YouTube link is not available."); return; }
      sendQuick(isPlaylist ? "playlist" : "video",url,{
        mediaType:type.value,format:format.value,quality:Number(quality.value),
        includeSubtitles:panel.querySelector("#elm-subtitles").checked,
        includeThumbnail:panel.querySelector("#elm-thumbnail").checked,
        includeChapters:panel.querySelector("#elm-chapters").checked,
        numberPlaylistItems:panel.querySelector("#elm-number").checked,
        createPlaylistSubfolder:panel.querySelector("#elm-subfolder").checked
      },event.currentTarget);
    });
    fillOptions();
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
    root.replaceChildren();root.hidden=isFullscreen();
    const button=document.createElement("button");
    button.type="button";button.className="elm-action";button.innerHTML=icons.video+"<span>Quick Download</span>";
    button.addEventListener("click",()=>createPanel(videoUrl,playlistUrl));
    root.appendChild(button);
  }

  const observer=new MutationObserver(()=>{
    if(location.href!==lastUrl){lastUrl=location.href;render();return;}
    updateFullscreenVisibility();
  });
  observer.observe(document,{childList:true,subtree:true,attributes:true,attributeFilter:["class"]});
  document.addEventListener("fullscreenchange",updateFullscreenVisibility);
  document.addEventListener("webkitfullscreenchange",updateFullscreenVisibility);
  window.addEventListener("popstate",render);
  render();
  setInterval(()=>{if(location.href!==lastUrl){lastUrl=location.href;render();}},1000);
})();