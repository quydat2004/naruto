import { LookDevApp, ASSET_CATALOG } from './scene/LookDevApp.js';
import { LIGHTING_PRESETS } from './scene/LightingPresets.js';

const canvas = document.getElementById('viewport');
const elStats = document.getElementById('stats-bar');
const elStudioTopBar = document.getElementById('studio-top-bar');
const elLoader = document.getElementById('loading-pill');
const elAssetTabs = document.getElementById('asset-tabs');
const elModeTabs = document.getElementById('mode-tabs');
const elLightTabs = document.getElementById('light-tabs');
const elCamBtns = document.getElementById('cam-presets');
const elAnimWrap = document.getElementById('anim-section');
const elAnimSelect = document.getElementById('anim-select');
const elStudioPanel = document.getElementById('studio-panel');
const elExploreHud = document.getElementById('explore-hud');
const elBtnExplore = document.getElementById('btn-mode-explore');
const elBtnStudio = document.getElementById('btn-mode-studio');
const elBtnOpenStudio = document.getElementById('btn-open-studio');
const elRegionName = document.getElementById('region-name');
const elHpFill = document.getElementById('hp-fill');
const elHpText = document.getElementById('hp-text');
const elCkFill = document.getElementById('ck-fill');
const elStFill = document.getElementById('st-fill');
const elRyoVal = document.getElementById('ryo-val');
const elPrompt = document.getElementById('interact-prompt');
const elToast = document.getElementById('toast-banner');
const elDialogue = document.getElementById('dialogue-box');
const elDlgSpeaker = document.getElementById('dlg-speaker');
const elDlgText = document.getElementById('dlg-text');
const elMapModal = document.getElementById('map-modal');
const elMapList = document.getElementById('map-landmarks');
const minimapCanvas = document.getElementById('minimap-canvas');
const minimapCtx = minimapCanvas ? minimapCanvas.getContext('2d') : null;

let toastTimer = null;
let dlgTimer = null;

function showToast(msg) {
  if (!elToast) return;
  elToast.textContent = msg;
  elToast.classList.remove('hidden');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => elToast.classList.add('hidden'), 3400);
}

function showDialogue(speaker, text) {
  if (!elDialogue) return;
  elDlgSpeaker.textContent = speaker;
  elDlgText.textContent = text;
  elDialogue.classList.remove('hidden');
  clearTimeout(dlgTimer);
  dlgTimer = setTimeout(() => elDialogue.classList.add('hidden'), 5200);
}

function drawMinimap(tel, nav, team7) {
  if (!minimapCtx || !nav) return;
  const ctx = minimapCtx;
  const w = minimapCanvas.width, h = minimapCanvas.height;
  ctx.clearRect(0, 0, w, h);

  ctx.save();
  ctx.beginPath();
  ctx.arc(w * 0.5, h * 0.5, w * 0.5, 0, Math.PI * 2);
  ctx.clip();

  ctx.fillStyle = 'rgba(13, 21, 35, 0.94)';
  ctx.fillRect(0, 0, w, h);

  const mapX = (wx) => ((wx - nav.xMin) / (nav.xMax - nav.xMin)) * w;
  const mapZ = (wz) => ((wz - nav.zMin) / (nav.zMax - nav.zMin)) * h;

  // River canal band (Z ~ 39..55)
  ctx.fillStyle = 'rgba(42, 168, 200, 0.60)';
  ctx.fillRect(0, mapZ(39), w, mapZ(55) - mapZ(39));

  // Main Cobblestone Avenue spine
  ctx.fillStyle = 'rgba(232, 198, 134, 0.62)';
  ctx.fillRect(mapX(-4.5), mapZ(-12), mapX(4.5) - mapX(-4.5), mapZ(148) - mapZ(-12));

  // Vermilion Bridge
  ctx.fillStyle = '#dc3c32';
  ctx.fillRect(mapX(-4.2), mapZ(38), mapX(4.2) - mapX(-4.2), mapZ(56) - mapZ(38));

  // Landmark markers
  for (const lm of nav.landmarks || []) {
    ctx.beginPath();
    ctx.arc(mapX(lm.pos[0]), mapZ(lm.pos[2]), 3.2, 0, Math.PI * 2);
    ctx.fillStyle = lm.id === 'ichiraku' ? '#fb923c' : (lm.id === 'hokage_monument' ? '#facc15' : '#e2e8f0');
    ctx.fill();
  }

  // Konoha companions
  if (team7) {
    for (const c of team7) {
      ctx.beginPath();
      ctx.arc(mapX(c.group.position.x), mapZ(c.group.position.z), 3.4, 0, Math.PI * 2);
      ctx.fillStyle = c.id === 'Sakura' ? '#f472b6' : (c.id === 'Sasuke' ? '#818cf8' : '#34d399');
      ctx.fill();
    }
  }

  // Naruto player chevron
  const px = mapX(tel.pos.x);
  const pz = mapZ(tel.pos.z);
  ctx.save();
  ctx.translate(px, pz);
  ctx.rotate(-tel.yaw + Math.PI);
  ctx.beginPath();
  ctx.moveTo(0, -6.2);
  ctx.lineTo(4.4, 5.0);
  ctx.lineTo(0, 2.4);
  ctx.lineTo(-4.4, 5.0);
  ctx.closePath();
  ctx.fillStyle = '#f97316';
  ctx.fill();
  ctx.strokeStyle = '#ffffff';
  ctx.lineWidth = 1.2;
  ctx.stroke();
  ctx.restore();
  ctx.restore();
}

const app = new LookDevApp(canvas, {
  onLoadState(loading, msg) {
    if (!elLoader) return;
    elLoader.textContent = msg || 'Đang tải...';
    elLoader.classList.toggle('hidden', !loading && !msg);
  },
  onAppModeChanged(mode) {
    const isExplore = mode === 'explore';
    elBtnExplore?.classList.toggle('active', isExplore);
    elBtnStudio?.classList.toggle('active', !isExplore);
    elExploreHud?.classList.toggle('hidden', !isExplore);
    elStudioPanel?.classList.toggle('hidden', isExplore);
    elStudioTopBar?.classList.toggle('hidden', isExplore);
    elAssetTabs?.classList.toggle('hidden', isExplore);
    elStats?.classList.toggle('hidden', isExplore);
    if (!isExplore) elMapModal?.classList.add('hidden');
  },
  onWorldReady(nav) {
    if (!elMapList) return;
    elMapList.innerHTML = '';
    for (const lm of nav.landmarks || []) {
      const btn = document.createElement('button');
      btn.className = 'map-item';
      btn.innerHTML = `<strong>${lm.name}</strong><small>${lm.desc}</small>`;
      btn.addEventListener('click', () => {
        app.fastTravelTo(lm.id);
        elMapModal.classList.add('hidden');
      });
      elMapList.appendChild(btn);
    }
  },
  onExploreHud(tel, nearNpc, nav) {
    if (nav?.landmarks && elRegionName) {
      let best = nav.landmarks[0], bestD = Infinity;
      for (const lm of nav.landmarks) {
        const d = Math.hypot(tel.pos.x - lm.pos[0], tel.pos.z - lm.pos[2]);
        if (d < bestD) { bestD = d; best = lm; }
      }
      elRegionName.textContent = best.name;
    }
    if (elHpFill) elHpFill.style.width = `${(tel.hp / tel.maxHp) * 100}%`;
    if (elHpText) elHpText.textContent = `${tel.hp} / ${tel.maxHp}`;
    if (elCkFill) elCkFill.style.width = `${(tel.chakra / tel.maxChakra) * 100}%`;
    if (elStFill) elStFill.style.width = `${tel.stamina}%`;
    if (elRyoVal) elRyoVal.textContent = `${tel.ryo} Ryo`;

    if (elPrompt) {
      if (nearNpc) {
        elPrompt.textContent = nearNpc.interactType === 'ramen'
          ? `🍜 ${nearNpc.displayName}`
          : nearNpc.displayName;
        elPrompt.classList.remove('hidden');
      } else {
        elPrompt.classList.add('hidden');
      }
    }

    drawMinimap(tel, nav, app.exploreResidents?.team7);
  },
  onLandmarkDiscovered(lm) {
    showToast(`✨ ${lm.name}`);
  },
  onToast(msg) { showToast(msg); },
  onDialogue(speaker, text) { showDialogue(speaker, text); },
  onToggleMap() { elMapModal?.classList.toggle('hidden'); },
  onAssetLoaded(key, cfg, animNames) {
    for (const btn of elAssetTabs.querySelectorAll('button')) {
      btn.classList.toggle('active', btn.dataset.key === key);
    }
    elCamBtns.innerHTML = '';
    for (const cp of cfg.cameraPresets) {
      const b = document.createElement('button');
      b.className = 'chip';
      b.textContent = cp.label;
      b.addEventListener('click', () => app.setCameraView(cp.pos, cp.target));
      elCamBtns.appendChild(b);
    }
    elAnimWrap.classList.toggle('hidden', animNames.length === 0);
    elAnimSelect.innerHTML = '';
    for (const name of animNames) {
      const opt = document.createElement('option');
      opt.value = name;
      opt.textContent = name;
      if (/^idle$/i.test(name)) opt.selected = true;
      elAnimSelect.appendChild(opt);
    }
  },
  onLightingApplied(p, key) {
    document.getElementById('sun-slider').value = String(p.sunAzimuth);
    document.getElementById('sun-val').textContent = `${p.sunAzimuth}°`;
    document.getElementById('bloom-slider').value = String(p.bloomStrength);
    document.getElementById('bloom-val').textContent = p.bloomStrength.toFixed(2);
    for (const b of document.querySelectorAll('[data-light-key]')) {
      b.classList.toggle('active', b.dataset.lightKey === key);
    }
  },
  onStats(s) {
    if (!elStats) return;
    elStats.innerHTML =
      `<span><b>${s.fps}</b> FPS (${s.ms} ms)</span>` +
      `<span>Draw: <b>${s.calls}</b></span>` +
      `<span>Tris: <b>${(s.tris / 1000).toFixed(1)}K</b></span>` +
      `<span>GPU: <b>${s.geoms}</b> geo / <b>${s.texs}</b> tex</span>`;
  },
});

window.__narutoApp = app;
window.__lookDevApp = app;

elBtnExplore?.addEventListener('click', () => app.setAppMode('explore'));
elBtnStudio?.addEventListener('click', () => app.setAppMode('studio'));
elBtnOpenStudio?.addEventListener('click', () => app.setAppMode('studio'));

document.getElementById('btn-map')?.addEventListener('click', () => elMapModal?.classList.toggle('hidden'));
document.getElementById('btn-close-map')?.addEventListener('click', () => elMapModal?.classList.add('hidden'));

let muted = false;
const btnMute = document.getElementById('btn-mute');
btnMute?.addEventListener('click', () => {
  muted = !muted;
  app.setAudioMuted(muted);
  btnMute.textContent = muted ? '🔇' : '🔊';
});

for (const [key, cfg] of Object.entries(ASSET_CATALOG)) {
  const b = document.createElement('button');
  b.className = 'pill-btn' + (key === 'naruto' ? ' active' : '');
  b.dataset.key = key;
  b.textContent = cfg.label;
  b.addEventListener('click', () => app.loadAsset(key));
  elAssetTabs.appendChild(b);
}

const MODES = [
  ['hybrid', 'Chân Thực Anime'],
  ['anime', 'Anime Cel'],
  ['pbr', 'PBR Studio'],
  ['normal', 'Normal Map'],
  ['wireframe', 'Wireframe'],
];
for (const [mKey, label] of MODES) {
  const b = document.createElement('button');
  b.className = 'seg-btn' + (mKey === 'hybrid' ? ' active' : '');
  b.textContent = label;
  b.addEventListener('click', () => {
    for (const x of elModeTabs.querySelectorAll('button')) x.classList.remove('active');
    b.classList.add('active');
    app.setRenderMode(mKey);
  });
  elModeTabs.appendChild(b);
}

for (const [lKey, p] of Object.entries(LIGHTING_PRESETS)) {
  const b = document.createElement('button');
  b.className = 'chip' + (lKey === 'golden' ? ' active' : '');
  b.dataset.lightKey = lKey;
  b.textContent = p.label;
  b.addEventListener('click', () => app.applyLighting(lKey));
  elLightTabs.appendChild(b);
}

document.getElementById('chk-outline').addEventListener('change', (e) => app.setOutlines(e.target.checked));
document.getElementById('chk-turntable').addEventListener('change', (e) => app.setTurntable(e.target.checked));

const bindSlider = (id, valId, fmt, fn) => {
  const inp = document.getElementById(id);
  const out = document.getElementById(valId);
  inp.addEventListener('input', () => {
    const v = Number(inp.value);
    out.textContent = fmt(v);
    fn(v);
  });
};

bindSlider('sharp-slider', 'sharp-val', (v) => v.toFixed(2), (v) => app.setSharpness(v));
bindSlider('normal-slider', 'normal-val', (v) => v.toFixed(2), (v) => app.setNormalScale(v));
bindSlider('outline-slider', 'outline-val', (v) => `${v.toFixed(1)}x`, (v) => app.setOutlines(document.getElementById('chk-outline').checked, v));
bindSlider('bloom-slider', 'bloom-val', (v) => v.toFixed(2), (v) => app.setBloom(v));
bindSlider('sun-slider', 'sun-val', (v) => `${Math.round(v)}°`, (v) => app.updateSunAngle(v));
bindSlider('speed-slider', 'speed-val', (v) => `${v.toFixed(2)}x`, (v) => app.setAnimSpeed(v));

elAnimSelect.addEventListener('change', () => app.playAnimation(elAnimSelect.value));
document.getElementById('btn-shot').addEventListener('click', () => app.capturePNG());
