import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';
import { SMAAPass } from 'three/addons/postprocessing/SMAAPass.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';

import { CrispSharpenShader } from '../shaders/CrispSharpenShader.js';
import {
  buildAnimeGradientMap,
  prepareLookDevAsset,
  applyRenderMode,
  disposeObjectTree,
} from '../shaders/AnimeCelEnhancer.js';
import { LIGHTING_PRESETS, createAnimeSkyDome } from './LightingPresets.js';

export const ASSET_CATALOG = {
  naruto: {
    label: 'Naruto V2 HD (2K + Normal)',
    url: './assets/Naruto_Hero_V2_HD.glb',
    pedestal: true,
    camPos: [0.95, 1.38, 2.35],
    camTarget: [0.0, 0.98, 0.0],
    shadowSize: 4.5,
    cameraPresets: [
      { id: 'full', label: 'Toàn thân 3/4', pos: [0.95, 1.38, 2.35], target: [0.0, 0.98, 0.0] },
      { id: 'face', label: 'Cận mặt & Băng trán', pos: [0.24, 1.50, 0.72], target: [0.0, 1.48, 0.0] },
      { id: 'back', label: 'Góc sau & Huy hiệu', pos: [0.65, 1.25, -2.15], target: [0.0, 1.05, 0.0] },
      { id: 'low',  label: 'Góc anh hùng', pos: [-1.15, 0.78, 2.05], target: [0.0, 1.02, 0.0] },
    ],
  },
  ichiraku: {
    label: 'Quán Mì Ichiraku HD',
    url: './assets/Konoha_Ichiraku_HD.glb',
    pedestal: false,
    camPos: [0.8, 3.2, 10.5],
    camTarget: [0.0, 1.8, 0.0],
    shadowSize: 22,
    cameraPresets: [
      { id: 'front', label: 'Mặt tiền Ichiraku', pos: [0.8, 3.2, 10.5], target: [0.0, 1.8, 0.0] },
      { id: 'counter', label: 'Quầy mì & Bát Ramen', pos: [-2.8, 1.9, 4.6], target: [0.2, 1.2, 0.2] },
      { id: 'iso', label: 'Góc trên chéo', pos: [11.0, 9.5, 11.0], target: [0.0, 1.8, 0.0] },
    ],
  },
  street: {
    label: 'Phố Chính Konoha HD',
    url: './assets/Konoha_StreetShowcase_HD.glb',
    pedestal: false,
    camPos: [0.0, 4.8, 24.0],
    camTarget: [0.0, 3.2, -6.0],
    shadowSize: 42,
    cameraPresets: [
      { id: 'avenue', label: 'Đại lộ Đèn lồng', pos: [0.0, 4.8, 24.0], target: [0.0, 3.2, -6.0] },
      { id: 'plaza', label: 'Quảng trường Dinh Hokage', pos: [8.0, 6.2, 8.0], target: [0.0, 5.5, -14.0] },
      { id: 'aerial', label: 'Toàn cảnh trên cao', pos: [22.0, 22.0, 26.0], target: [0.0, 2.5, -2.0] },
    ],
  },
  hokage: {
    label: '7 Tượng Hokage & Dinh HD',
    url: './assets/Konoha_HokageMonument_HD.glb',
    pedestal: false,
    camPos: [22.0, 36.0, 156.0],
    camTarget: [20.0, 44.0, -14.0],
    shadowSize: 130,
    cameraPresets: [
      { id: 'panorama', label: 'Toàn cảnh 7 Tượng', pos: [22.0, 36.0, 156.0], target: [20.0, 44.0, -14.0] },
      { id: 'faces', label: 'Cận cảnh 7 Mặt Tượng', pos: [14.0, 56.0, 118.0], target: [14.0, 55.0, -14.0] },
      { id: 'mansion', label: 'Dinh Hokage (火)', pos: [18.0, 14.0, 48.0], target: [2.0, 14.0, 8.0] },
    ],
  },
};

// Reusable scratch objects outside render loop -> ZERO GC churn!
const _tempSpherical = new THREE.Spherical();
const _tempSunPos = new THREE.Vector3();

export class LookDevApp {
  constructor(canvas, callbacks = {}) {
    this.canvas = canvas;
    this.callbacks = callbacks;

    this.state = {
      assetKey: 'naruto',
      renderMode: 'anime',
      lightingKey: 'golden',
      showOutlines: true,
      outlineScale: 1.0,
      normalScale: 1.0,
      sharpness: 0.45,
      bloomStrength: 0.28,
      sunAzimuth: 38,
      turntable: false,
      animSpeed: 1.0,
      paused: false,
    };

    this.currentRoot = null;
    this.currentPrepared = null;
    this.mixer = null;
    this.actions = [];
    this.activeAction = null;
    this.pedestalGroup = null;
    this.loadToken = 0;

    this.fpsFrames = 0;
    this.fpsTime = 0;
    this.lastTime = performance.now();

    this._initRenderer();
    this._initScene();
    this._initPostProcessing();
    this._initEvents();
    this.applyLighting(this.state.lightingKey);
    this.loadAsset(this.state.assetKey);
    this._loop(performance.now());
  }

  _initRenderer() {
    this.renderer = new THREE.WebGLRenderer({
      canvas: this.canvas,
      antialias: true,
      powerPreference: 'high-performance',
      preserveDrawingBuffer: true,
    });
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.renderer.setPixelRatio(dpr);
    this.renderer.setSize(window.innerWidth, window.innerHeight);
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.06;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.renderer.info.autoReset = false;

    this.maxAniso = Math.min(16, this.renderer.capabilities.getMaxAnisotropy());
    this.gradientMap = buildAnimeGradientMap();
    this.loader = new GLTFLoader();
    this.texLoader = new THREE.TextureLoader();
  }

  _initScene() {
    this.scene = new THREE.Scene();
    this.scene.fog = new THREE.Fog(0xd9e6f5, 95, 360);

    // Subtle studio PMREM environment for metallic brushed steel headband & roof ceramic sheen
    const pmrem = new THREE.PMREMGenerator(this.renderer);
    this.envRT = pmrem.fromScene(new RoomEnvironment(), 0.04);
    this.scene.environment = this.envRT.texture;
    pmrem.dispose();

    this.camera = new THREE.PerspectiveCamera(45, window.innerWidth / window.innerHeight, 0.08, 900);
    this.camera.position.set(0.95, 1.38, 2.35);

    this.controls = new OrbitControls(this.camera, this.canvas);
    this.controls.enableDamping = true;
    this.controls.dampingFactor = 0.065;
    this.controls.maxDistance = 260;
    this.controls.minDistance = 0.35;
    this.controls.target.set(0, 0.98, 0);
    this.controls.update();

    this.skyDome = createAnimeSkyDome();
    this.scene.add(this.skyDome);

    // Primary Sun Key Light w/ Crisp 2048px PCF Soft Shadows
    this.sunLight = new THREE.DirectionalLight(0xfff0d4, 2.85);
    this.sunLight.castShadow = true;
    this.sunLight.shadow.mapSize.set(2048, 2048);
    this.sunLight.shadow.bias = -0.00035;
    this.sunLight.shadow.normalBias = 0.018;
    this.scene.add(this.sunLight);
    this.scene.add(this.sunLight.target);

    // Sky/Ground Hemisphere bounce
    this.hemiLight = new THREE.HemisphereLight(0x99ccff, 0x6b5848, 0.92);
    this.scene.add(this.hemiLight);

    // Cool Rim / Fill Light
    this.fillLight = new THREE.DirectionalLight(0x88b4ff, 0.45);
    this.fillLight.position.set(-12, 8, -14);
    this.scene.add(this.fillLight);

    // Warm Konoha Lantern Accent Point Light
    this.warmLight = new THREE.PointLight(0xffa44c, 1.8, 26, 1.5);
    this.warmLight.position.set(1.6, 2.4, 2.0);
    this.scene.add(this.warmLight);

    // Crisp Hand-Painted Cobblestone Pedestal for Hero Naruto Inspection!
    this._buildHeroPedestal();
  }

  _buildHeroPedestal() {
    this.pedestalGroup = new THREE.Group();
    this.pedestalGroup.name = 'KonohaCobblestonePedestal';

    const cobbleAlbedo = this.texLoader.load('./assets/textures/VS_Cobblestone_Albedo.png');
    cobbleAlbedo.colorSpace = THREE.SRGBColorSpace;
    cobbleAlbedo.wrapS = cobbleAlbedo.wrapT = THREE.RepeatWrapping;
    cobbleAlbedo.repeat.set(2.4, 2.4);
    cobbleAlbedo.anisotropy = this.maxAniso;

    const cobbleNormal = this.texLoader.load('./assets/textures/VS_Cobblestone_Normal.png');
    cobbleNormal.wrapS = cobbleNormal.wrapT = THREE.RepeatWrapping;
    cobbleNormal.repeat.set(2.4, 2.4);
    cobbleNormal.anisotropy = this.maxAniso;

    const stoneAlbedo = this.texLoader.load('./assets/textures/VS_StoneMasonry_Albedo.png');
    stoneAlbedo.colorSpace = THREE.SRGBColorSpace;
    stoneAlbedo.wrapS = stoneAlbedo.wrapT = THREE.RepeatWrapping;
    stoneAlbedo.repeat.set(4, 1);
    stoneAlbedo.anisotropy = this.maxAniso;

    const topMat = new THREE.MeshStandardMaterial({
      color: 0xd8cdb8,
      map: cobbleAlbedo,
      normalMap: cobbleNormal,
      normalScale: new THREE.Vector2(1.25, 1.25),
      roughness: 0.82,
      metalness: 0.02,
      envMapIntensity: 0.35,
    });
    const rimMat = new THREE.MeshStandardMaterial({
      color: 0xc2bdb4,
      map: stoneAlbedo,
      roughness: 0.78,
      metalness: 0.04,
      envMapIntensity: 0.35,
    });

    const disc = new THREE.Mesh(new THREE.CylinderGeometry(1.45, 1.56, 0.16, 48), [rimMat, topMat, rimMat]);
    disc.position.y = -0.08;
    disc.receiveShadow = true;
    disc.castShadow = true;
    this.pedestalGroup.add(disc);

    // Subtle soft shadow catcher plane around pedestal
    const groundShadow = new THREE.Mesh(
      new THREE.CircleGeometry(7.5, 48),
      new THREE.ShadowMaterial({ opacity: 0.24 })
    );
    groundShadow.rotation.x = -Math.PI / 2;
    groundShadow.position.y = -0.159;
    groundShadow.receiveShadow = true;
    this.pedestalGroup.add(groundShadow);

    this.scene.add(this.pedestalGroup);
  }

  _initPostProcessing() {
    const w = window.innerWidth;
    const h = window.innerHeight;
    this.composer = new EffectComposer(this.renderer);
    this.composer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    this.composer.setSize(w, h);

    this.renderPass = new RenderPass(this.scene, this.camera);
    this.composer.addPass(this.renderPass);

    this.bloomPass = new UnrealBloomPass(new THREE.Vector2(w, h), 0.28, 0.55, 0.92);
    this.composer.addPass(this.bloomPass);

    this.outputPass = new OutputPass();
    this.composer.addPass(this.outputPass);

    this.sharpenPass = new ShaderPass(CrispSharpenShader);
    this.sharpenPass.uniforms.uResolution.value.set(w * this.renderer.getPixelRatio(), h * this.renderer.getPixelRatio());
    this.sharpenPass.uniforms.uStrength.value = this.state.sharpness;
    this.composer.addPass(this.sharpenPass);

    this.smaaPass = new SMAAPass(w * this.renderer.getPixelRatio(), h * this.renderer.getPixelRatio());
    this.composer.addPass(this.smaaPass);
  }

  _initEvents() {
    this._onResize = () => {
      const w = window.innerWidth;
      const h = window.innerHeight;
      const dpr = Math.min(window.devicePixelRatio || 1, 2);
      this.camera.aspect = w / h;
      this.camera.updateProjectionMatrix();
      this.renderer.setPixelRatio(dpr);
      this.renderer.setSize(w, h);
      this.composer.setPixelRatio(dpr);
      this.composer.setSize(w, h);
      this.sharpenPass.uniforms.uResolution.value.set(w * dpr, h * dpr);
    };
    window.addEventListener('resize', this._onResize);

    this._onVisibility = () => {
      this.state.paused = document.hidden;
      if (!document.hidden) this.lastTime = performance.now();
    };
    document.addEventListener('visibilitychange', this._onVisibility);
  }

  applyLighting(presetKey) {
    const p = LIGHTING_PRESETS[presetKey] || LIGHTING_PRESETS.golden;
    this.state.lightingKey = presetKey;
    this.state.sunAzimuth = p.sunAzimuth;
    this.state.bloomStrength = p.bloomStrength;

    this.skyDome.material.uniforms.uTop.value.setHex(p.skyTop);
    this.skyDome.material.uniforms.uMid.value.setHex(p.skyMid);
    this.skyDome.material.uniforms.uHorizon.value.setHex(p.skyHorizon);

    this.scene.fog.color.setHex(p.fogColor);
    this.scene.fog.near = p.fogNear;
    this.scene.fog.far = p.fogFar;

    this.sunLight.color.setHex(p.sunColor);
    this.sunLight.intensity = p.sunIntensity;
    this.hemiLight.color.setHex(p.hemiSky);
    this.hemiLight.groundColor.setHex(p.hemiGround);
    this.hemiLight.intensity = p.hemiIntensity;
    this.fillLight.color.setHex(p.fillColor);
    this.fillLight.intensity = p.fillIntensity;
    this.warmLight.color.setHex(p.warmAccent);
    this.warmLight.intensity = p.warmIntensity;

    this.renderer.toneMappingExposure = p.exposure;
    this.bloomPass.strength = p.bloomStrength;
    this.bloomPass.threshold = p.bloomThreshold;

    this.updateSunAngle(p.sunAzimuth, p.sunElevation);
    this.callbacks.onLightingApplied?.(p);
  }

  updateSunAngle(azimuthDeg, elevationDeg) {
    const p = LIGHTING_PRESETS[this.state.lightingKey] || LIGHTING_PRESETS.golden;
    const elev = elevationDeg ?? p.sunElevation;
    this.state.sunAzimuth = azimuthDeg;
    const phi = THREE.MathUtils.degToRad(90 - elev);
    const theta = THREE.MathUtils.degToRad(azimuthDeg);
    _tempSpherical.set(70, phi, theta);
    _tempSunPos.setFromSpherical(_tempSpherical);
    this.sunLight.position.copy(_tempSunPos);
    this.skyDome.material.uniforms.uSunDir.value.copy(_tempSunPos).normalize();
  }

  setCameraView(pos, target) {
    this.camera.position.set(pos[0], pos[1], pos[2]);
    this.controls.target.set(target[0], target[1], target[2]);
    this.controls.update();
  }

  async loadAsset(assetKey) {
    const cfg = ASSET_CATALOG[assetKey];
    if (!cfg) return;
    const token = ++this.loadToken;
    this.state.assetKey = assetKey;
    this.callbacks.onLoadState?.(true, `Đang tải ${cfg.label}...`);

    try {
      const gltf = await this.loader.loadAsync(cfg.url);
      if (token !== this.loadToken) return;

      // Properly dispose previous GPU geometry/textures/materials before replacing
      if (this.mixer) {
        this.mixer.stopAllAction();
        this.mixer = null;
      }
      if (this.currentRoot) {
        this.scene.remove(this.currentRoot);
        disposeObjectTree(this.currentRoot, this.currentPrepared);
        this.currentRoot = null;
        this.currentPrepared = null;
      }

      this.currentRoot = gltf.scene;
      this.scene.add(this.currentRoot);
      this.pedestalGroup.visible = !!cfg.pedestal;

      // Fit sun shadow frustum tightly around loaded asset for razor-sharp PCF shadows!
      const s = cfg.shadowSize;
      this.sunLight.shadow.camera.left = -s;
      this.sunLight.shadow.camera.right = s;
      this.sunLight.shadow.camera.top = s;
      this.sunLight.shadow.camera.bottom = -s;
      this.sunLight.shadow.camera.near = 0.5;
      this.sunLight.shadow.camera.far = Math.max(180, s * 4.5);
      this.sunLight.shadow.camera.updateProjectionMatrix();

      this.currentPrepared = prepareLookDevAsset(this.currentRoot, this.maxAniso, this.gradientMap);
      applyRenderMode(
        this.currentPrepared,
        this.state.renderMode,
        this.state.showOutlines,
        this.state.outlineScale,
        this.state.normalScale
      );

      // Setup GLB Animations if available (e.g. Naruto V2 Idle/Walk/Run/Rasengan/ShadowClone)
      this.actions = [];
      this.activeAction = null;
      if (gltf.animations && gltf.animations.length > 0) {
        this.mixer = new THREE.AnimationMixer(this.currentRoot);
        const sorted = [...gltf.animations].sort((a, b) => a.name.localeCompare(b.name));
        for (const clip of sorted) {
          this.actions.push({ name: clip.name, action: this.mixer.clipAction(clip) });
        }
        const preferred = this.actions.find((a) => /^idle$/i.test(a.name)) || this.actions[0];
        if (preferred) this.playAnimation(preferred.name);
      }

      this.setCameraView(cfg.camPos, cfg.camTarget);
      this.callbacks.onAssetLoaded?.(assetKey, cfg, this.actions.map((a) => a.name));
      this.callbacks.onLoadState?.(false, '');
    } catch (err) {
      console.error('[LookDev] Failed loading asset:', err);
      this.callbacks.onLoadState?.(false, `Lỗi tải ${cfg.url}: ${err.message}`);
    }
  }

  playAnimation(name) {
    if (!this.mixer) return;
    const target = this.actions.find((a) => a.name === name);
    if (!target) return;
    if (this.activeAction && this.activeAction !== target.action) {
      this.activeAction.fadeOut(0.18);
    }
    target.action.reset().fadeIn(0.18).play();
    this.activeAction = target.action;
  }

  setRenderMode(mode) {
    this.state.renderMode = mode;
    applyRenderMode(
      this.currentPrepared,
      mode,
      this.state.showOutlines,
      this.state.outlineScale,
      this.state.normalScale
    );
  }

  setOutlines(enabled, scale = this.state.outlineScale) {
    this.state.showOutlines = enabled;
    this.state.outlineScale = scale;
    applyRenderMode(
      this.currentPrepared,
      this.state.renderMode,
      enabled,
      scale,
      this.state.normalScale
    );
  }

  setNormalScale(scale) {
    this.state.normalScale = scale;
    applyRenderMode(
      this.currentPrepared,
      this.state.renderMode,
      this.state.showOutlines,
      this.state.outlineScale,
      scale
    );
  }

  setSharpness(val) {
    this.state.sharpness = val;
    this.sharpenPass.uniforms.uStrength.value = val;
  }

  setBloom(val) {
    this.state.bloomStrength = val;
    this.bloomPass.strength = val;
  }

  setTurntable(enabled) {
    this.state.turntable = enabled;
  }

  setAnimSpeed(speed) {
    this.state.animSpeed = speed;
  }

  capturePNG() {
    this.composer.render();
    const url = this.canvas.toDataURL('image/png');
    const a = document.createElement('a');
    a.href = url;
    a.download = `naruto_lookdev_${this.state.assetKey}_${this.state.renderMode}.png`;
    a.click();
  }

  _loop(now) {
    requestAnimationFrame((t) => this._loop(t));
    if (this.state.paused) return;

    const dt = Math.min((now - this.lastTime) / 1000, 0.1);
    this.lastTime = now;

    if (this.mixer) {
      this.mixer.update(dt * this.state.animSpeed);
    }

    if (this.state.turntable && this.currentRoot) {
      this.currentRoot.rotation.y += dt * 0.42;
      if (this.pedestalGroup.visible) {
        this.pedestalGroup.rotation.y += dt * 0.42;
      }
    }

    this.controls.update();
    this.renderer.info.reset();
    this.composer.render();

    // Update HUD telemetry ~3 times/sec (zero DOM thrashing)
    this.fpsFrames++;
    this.fpsTime += dt;
    if (this.fpsTime >= 0.35) {
      const fps = Math.round(this.fpsFrames / this.fpsTime);
      const ms = (this.fpsTime / this.fpsFrames) * 1000;
      const info = this.renderer.info;
      this.callbacks.onStats?.({
        fps,
        ms: ms.toFixed(1),
        calls: info.render.calls,
        tris: info.render.triangles,
        geoms: info.memory.geometries,
        texs: info.memory.textures,
      });
      this.fpsFrames = 0;
      this.fpsTime = 0;
    }
  }
}
