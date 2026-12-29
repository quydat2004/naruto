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

const app = new LookDevApp(canvas, {
  onLoadState(loading, msg) {
    elLoader.textContent = msg || 'Đang tải...';
    elLoader.classList.toggle('hidden', !loading && !msg);
  },
  onAssetLoaded(key, cfg, animNames) {
    // Update active asset button
    for (const btn of elAssetTabs.querySelectorAll('button')) {
      btn.classList.toggle('active', btn.dataset.key === key);
    }
    // Render camera presets for this scene
    elCamBtns.innerHTML = '';
    for (const cp of cfg.cameraPresets) {
      const b = document.createElement('button');
      b.className = 'chip';
      b.textContent = cp.label;
      b.addEventListener('click', () => app.setCameraView(cp.pos, cp.target));
      elCamBtns.appendChild(b);
    }
    // Populate animations if model is rigged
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
  onLightingApplied(p) {
    document.getElementById('sun-slider').value = String(p.sunAzimuth);
    document.getElementById('sun-val').textContent = `${p.sunAzimuth}°`;
    document.getElementById('bloom-slider').value = String(p.bloomStrength);
    document.getElementById('bloom-val').textContent = p.bloomStrength.toFixed(2);
  },
  onStats(s) {
    elStats.innerHTML =
      `<span><b>${s.fps}</b> FPS (${s.ms} ms)</span>` +
      `<span>Draw: <b>${s.calls}</b></span>` +
      `<span>Tris: <b>${(s.tris / 1000).toFixed(1)}K</b></span>` +
      `<span>GPU Mem: <b>${s.geoms}</b> geo / <b>${s.texs}</b> tex</span>`;
  },
});

// Expose handle for automated inspection & debugging
window.__lookDevApp = app;

// Build Asset selector buttons
for (const [key, cfg] of Object.entries(ASSET_CATALOG)) {
  const b = document.createElement('button');
  b.className = 'pill-btn' + (key === 'naruto' ? ' active' : '');
  b.dataset.key = key;
  b.textContent = cfg.label;
  b.addEventListener('click', () => app.loadAsset(key));
  elAssetTabs.appendChild(b);
}

// Render Mode buttons
const MODES = [
  ['anime', 'Anime Cel'],
  ['pbr', 'PBR Studio'],
  ['normal', 'Normal Map'],
  ['wireframe', 'Wireframe'],
];
for (const [mKey, label] of MODES) {
  const b = document.createElement('button');
  b.className = 'seg-btn' + (mKey === 'anime' ? ' active' : '');
  b.textContent = label;
  b.addEventListener('click', () => {
    for (const x of elModeTabs.querySelectorAll('button')) x.classList.remove('active');
    b.classList.add('active');
    app.setRenderMode(mKey);
  });
  elModeTabs.appendChild(b);
}

// Lighting Preset buttons
for (const [lKey, p] of Object.entries(LIGHTING_PRESETS)) {
  const b = document.createElement('button');
  b.className = 'chip' + (lKey === 'golden' ? ' active' : '');
  b.textContent = p.label;
  b.addEventListener('click', () => {
    for (const x of elLightTabs.querySelectorAll('button')) x.classList.remove('active');
    b.classList.add('active');
    app.applyLighting(lKey);
  });
  elLightTabs.appendChild(b);
}

// Sliders & toggles
document.getElementById('chk-outline').addEventListener('change', (e) => {
  app.setOutlines(e.target.checked);
});
document.getElementById('chk-turntable').addEventListener('change', (e) => {
  app.setTurntable(e.target.checked);
});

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
