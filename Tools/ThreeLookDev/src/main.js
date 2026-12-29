import { LookDevApp, ASSET_CATALOG } from './scene/LookDevApp.js';
import { LIGHTING_PRESETS } from './scene/LightingPresets.js';

const canvas = document.getElementById('viewport');
const elStats = document.getElementById('stats-bar');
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
const elRegionName = document.getElementById('region-name');
const elDiscoveryCount = document.getElementById('discovery-count');
const elHpFill = document.getElementById('hp-fill');
const elHpText = document.getElementById('hp-text');
const elCkFill = document.getElementById('ck-fill');
const elCkText = document.getElementById('ck-text');
const elStFill = document.getElementById('st-fill');
const elRyoVal = document.getElementById('ryo-val');
const elRamenVal = document.getElementById('ramen-val');
const elStateBadge = document.getElementById('state-badge');
const elPrompt = document.getElementById('interact-prompt');
const elToast = document.getElementById('toast-banner');
const elDialogue = document.getElementById('dialogue-box');
const elDlgSpeaker = document.getElementById('dlg-speaker');
const elDlgText = document.getElementById('dlg-text');
const elMapModal = document.getElementById('map-modal');
const elMapList = document.getElementById('map-landmarks');
const minimapCanvas = document.getElementById('minimap-canvas');
const minimapCtx = minimapCanvas ? minimapCanvas.getContext('2d') : null;

const elQuestPct = document.getElementById('quest-pct');
const elQLandmarks = document.getElementById('q-landmarks');
const elQTeam7 = document.getElementById('q-team7');
const elQIchiraku = document.getElementById('q-ichiraku');
const elQWater = document.getElementById('q-water');
const elQJutsu = document.getElementById('q-jutsu');

let toastTimer = null;
let dlgTimer = null;

function showToast(msg) {
  if (!elToast) return;
  elToast.textContent = msg;
  elToast.classList.remove('hidden');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => elToast.classList.add('hidden'), 3600);
}

function showDialogue(speaker, text) {
  if (!elDialogue) return;
  elDlgSpeaker.textContent = speaker;
  elDlgText.textContent = text;
  elDialogue.classList.remove('hidden');
  clearTimeout(dlgTimer);
  dlgTimer = setTimeout(() => elDialogue.classList.add('hidden'), 5200);
}

function updateQuestTracker(tel) {
  const lmDone = tel.discoveredCount >= tel.totalLandmarks;
  const t7Done = tel.team7Count >= 6;
  const jutsuDone = tel.jutsuCount >= 2;
  const setLi = (el, done, text) => {
    if (!el) return;
    el.textContent = `${done ? '✅' : '⬜'} ${text}`;
    el.classList.toggle('done', done);
  };
  setLi(elQLandmarks, lmDone, `Khám phá địa danh Làng Lá (${tel.discoveredCount}/${tel.totalLandmarks})`);
  setLi(elQTeam7, t7Done, `Gặp Đồng đội Làng Lá (${tel.team7Count}/6)`);
  setLi(elQIchiraku, tel.ateIchiraku, 'Ăn Mì Ramen tại Quán Ichiraku');
  setLi(elQWater, tel.didWaterWalk, 'Vận Chakra đi trên mặt kênh Konoha');
  setLi(elQJutsu, jutsuDone, `Thi triển Rasengan & Phân Thân (${tel.jutsuCount}/2)`);

  const score =
    (tel.discoveredCount / Math.max(1, tel.totalLandmarks)) * 35 +
    (tel.team7Count / 6) * 25 +
    (tel.ateIchiraku ? 15 : 0) +
    (tel.didWaterWalk ? 15 : 0) +
    (tel.jutsuCount / 2) * 10;
  if (elQuestPct) elQuestPct.textContent = `${Math.round(score)}%`;
}

function drawMinimap(tel, nav, team7) {
  if (!minimapCtx || !nav) return;
  const ctx = minimapCtx;
  const w = minimapCanvas.width, h = minimapCanvas.height;
  ctx.clearRect(0, 0, w, h);

  ctx.fillStyle = 'rgba(13, 21, 35, 0.92)';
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
    ctx.arc(mapX(lm.pos[0]), mapZ(lm.pos[2]), 3.4, 0, Math.PI * 2);
    ctx.fillStyle = lm.id === 'ichiraku' ? '#fb923c' : (lm.id === 'hokage_monument' ? '#facc15' : '#e2e8f0');
    ctx.fill();
  }

  // Team 7 green/pink/indigo dots!
  if (team7) {
    for (const c of team7) {
      ctx.beginPath();
      ctx.arc(mapX(c.group.position.x), mapZ(c.group.position.z), 3.6, 0, Math.PI * 2);
      ctx.fillStyle = c.id === 'Sakura' ? '#f472b6' : (c.id === 'Sasuke' ? '#818cf8' : '#34d399');
      ctx.fill();
    }
  }

  // Naruto player arrow
  const px = mapX(tel.pos.x);
  const pz = mapZ(tel.pos.z);
  ctx.save();
  ctx.translate(px, pz);
  ctx.rotate(-tel.yaw + Math.PI);
  ctx.beginPath();
  ctx.moveTo(0, -6.5);
  ctx.lineTo(4.6, 5.2);
  ctx.lineTo(0, 2.5);
  ctx.lineTo(-4.6, 5.2);
  ctx.closePath();
  ctx.fillStyle = '#f97316';
  ctx.fill();
  ctx.strokeStyle = '#ffffff';
  ctx.lineWidth = 1.2;
  ctx.stroke();
  ctx.restore();
}

const app = new LookDevApp(canvas, {
  onLoadState(loading, msg) {
    elLoader.textContent = msg || 'Đang tải...';
    elLoader.classList.toggle('hidden', !loading && !msg);
  },
  onAppModeChanged(mode) {
    const isExplore = mode === 'explore';
    elBtnExplore.classList.toggle('active', isExplore);
    elBtnStudio.classList.toggle('active', !isExplore);
    elExploreHud.classList.toggle('hidden', !isExplore);
    elStudioPanel.classList.toggle('hidden', isExplore);
    elAssetTabs.classList.toggle('hidden', isExplore);
    if (!isExplore) elMapModal.classList.add('hidden');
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
    showToast('🍃 Chào mừng đến Làng Lá Konoha! Hãy gặp Đội 7, ghé Quán Mì Ichiraku và vận Chakra đi trên nước!');
  },
  onExploreHud(tel, nearNpc, nav) {
    if (nav?.landmarks) {
      let best = nav.landmarks[0], bestD = Infinity;
      for (const lm of nav.landmarks) {
        const d = Math.hypot(tel.pos.x - lm.pos[0], tel.pos.z - lm.pos[2]);
        if (d < bestD) { bestD = d; best = lm; }
      }
      elRegionName.textContent = best.name;
    }
    elDiscoveryCount.textContent = `Địa danh: ${tel.discoveredCount}/${tel.totalLandmarks} • Đồng đội: ${tel.team7Count}/6`;
    elHpFill.style.width = `${(tel.hp / tel.maxHp) * 100}%`;
    elHpText.textContent = `${tel.hp} / ${tel.maxHp}`;
    elCkFill.style.width = `${(tel.chakra / tel.maxChakra) * 100}%`;
    elCkText.textContent = `${tel.chakra} / ${tel.maxChakra}`;
    elStFill.style.width = `${tel.stamina}%`;
    elRyoVal.textContent = `${tel.ryo} Ryo`;
    elRamenVal.textContent = `🍜 ${tel.ramenBowls}`;
    elStateBadge.textContent = `${tel.state} • ${tel.speed.toFixed(1)} m/s`;

    if (nearNpc) {
      if (nearNpc.interactType === 'ramen') {
        elPrompt.textContent = `[F] Mua & Ăn Mì Ramen Ichiraku (120 Ryo) — ${nearNpc.displayName}`;
      } else if (nearNpc.interactType === 'team7_sakura') {
        elPrompt.textContent = `[F] Trò chuyện & Hồi phục Chakra — ${nearNpc.displayName}`;
      } else {
        elPrompt.textContent = `[F] Chào hỏi & Trò chuyện — ${nearNpc.displayName}`;
      }
      elPrompt.classList.remove('hidden');
    } else {
      elPrompt.classList.add('hidden');
    }

    updateQuestTracker(tel);
    drawMinimap(tel, nav, app.exploreResidents?.team7);
  },
  onLandmarkDiscovered(lm) {
    showToast(`✨ KHÁM PHÁ ĐỊA DANH MỚI: ${lm.name} (+100 Ryo!)`);
  },
  onToast(msg) { showToast(msg); },
  onDialogue(speaker, text) { showDialogue(speaker, text); },
  onToggleMap() { elMapModal.classList.toggle('hidden'); },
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
    elStats.innerHTML =
      `<span><b>${s.fps}</b> FPS (${s.ms} ms)</span>` +
      `<span>Draw: <b>${s.calls}</b></span>` +
      `<span>Tris: <b>${(s.tris / 1000).toFixed(1)}K</b></span>` +
      `<span>GPU: <b>${s.geoms}</b> geo / <b>${s.texs}</b> tex</span>`;
  },
});

window.__narutoApp = app;
window.__lookDevApp = app;

elBtnExplore.addEventListener('click', () => app.setAppMode('explore'));
elBtnStudio.addEventListener('click', () => app.setAppMode('studio'));

document.getElementById('btn-map')?.addEventListener('click', () => elMapModal.classList.toggle('hidden'));
document.getElementById('btn-close-map')?.addEventListener('click', () => elMapModal.classList.add('hidden'));
document.getElementById('btn-skill-e')?.addEventListener('click', () => app.player?.triggerRasengan());
document.getElementById('btn-skill-q')?.addEventListener('click', () => app.player?.triggerShadowClone());
document.getElementById('btn-skill-r')?.addEventListener('click', () => app.player?.triggerKunaiThrow());
document.getElementById('btn-skill-f')?.addEventListener('click', () => app.interactWithNearest());
document.getElementById('btn-skill-h')?.addEventListener('click', () => app.player?.eatRamenBowl());

let muted = false;
const btnMute = document.getElementById('btn-mute');
btnMute?.addEventListener('click', () => {
  muted = !muted;
  app.setAudioMuted(muted);
  btnMute.textContent = muted ? '🔇 Tắt tiếng' : '🔊 Âm thanh';
});

for (const btn of document.querySelectorAll('.tod-btn')) {
  btn.addEventListener('click', () => app.applyLighting(btn.dataset.lightKey));
}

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
