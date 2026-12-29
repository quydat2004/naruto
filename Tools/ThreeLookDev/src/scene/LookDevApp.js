import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';

import { CrispSharpenShader } from '../shaders/CrispSharpenShader.js';
import {
  SHARED_SHADER_UNIFORMS,
  buildAnimeGradientMap,
  prepareLookDevAsset,
  applyRenderMode,
  setLanternEmissiveScale,
  disposeObjectTree,
} from '../shaders/AnimeCelEnhancer.js';
import {
  createKonohaWaterMaterial,
  buildKonohaLivingFoliage,
  KonohaVFXSystem,
} from '../shaders/KonohaEnvironmentShaders.js';
import { LIGHTING_PRESETS, createAnimeSkyDome } from './LightingPresets.js';
import { KonohaResidentsSystem } from '../world/KonohaResidentsSystem.js';
import { NarutoCharacterController } from '../player/NarutoCharacterController.js';
import { KonohaAudioEngine } from '../audio/KonohaAudioEngine.js';

export const ASSET_CATALOG = {
  naruto: {
    label: 'Naruto V7 HD (2K + 21 Clips)',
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
  kakashi: {
    label: 'Thầy Kakashi (181cm)',
    url: './assets/Kakashi_HD.glb',
    pedestal: true,
    camPos: [1.0, 1.46, 2.5],
    camTarget: [0.0, 1.04, 0.0],
    shadowSize: 4.8,
    cameraPresets: [
      { id: 'full', label: 'Toàn thân 3/4', pos: [1.0, 1.46, 2.5], target: [0.0, 1.04, 0.0] },
      { id: 'face', label: 'Cận mặt & Mặt nạ', pos: [0.26, 1.62, 0.78], target: [0.0, 1.58, 0.0] },
    ],
  },
  sakura: {
    label: 'Sakura (161cm)',
    url: './assets/Sakura_HD.glb',
    pedestal: true,
    camPos: [0.92, 1.32, 2.3],
    camTarget: [0.0, 0.94, 0.0],
    shadowSize: 4.5,
    cameraPresets: [
      { id: 'full', label: 'Toàn thân 3/4', pos: [0.92, 1.32, 2.3], target: [0.0, 0.94, 0.0] },
      { id: 'face', label: 'Cận mặt', pos: [0.24, 1.45, 0.72], target: [0.0, 1.43, 0.0] },
    ],
  },
  sasuke: {
    label: 'Sasuke (Uchiha)',
    url: './assets/Sasuke_HD.glb',
    pedestal: true,
    camPos: [0.98, 1.38, 2.42],
    camTarget: [0.0, 0.98, 0.0],
    shadowSize: 4.6,
    cameraPresets: [
      { id: 'full', label: 'Toàn thân 3/4', pos: [0.98, 1.38, 2.42], target: [0.0, 0.98, 0.0] },
      { id: 'face', label: 'Cận mặt', pos: [0.24, 1.50, 0.75], target: [0.0, 1.48, 0.0] },
    ],
  },
  hinata: {
    label: 'Hinata',
    url: './assets/Hinata_HD.glb',
    pedestal: true,
    camPos: [0.92, 1.32, 2.30],
    camTarget: [0.0, 0.94, 0.0],
    shadowSize: 4.5,
    cameraPresets: [
      { id: 'full', label: 'Toàn thân 3/4', pos: [0.92, 1.32, 2.30], target: [0.0, 0.94, 0.0] },
      { id: 'face', label: 'Cận mặt', pos: [0.22, 1.44, 0.72], target: [0.0, 1.42, 0.0] },
    ],
  },
  iruka: {
    label: 'Thầy Iruka',
    url: './assets/Iruka_HD.glb',
    pedestal: true,
    camPos: [0.98, 1.42, 2.45],
    camTarget: [0.0, 1.00, 0.0],
    shadowSize: 4.6,
    cameraPresets: [
      { id: 'full', label: 'Toàn thân 3/4', pos: [0.98, 1.42, 2.45], target: [0.0, 1.00, 0.0] },
      { id: 'face', label: 'Cận mặt', pos: [0.24, 1.56, 0.76], target: [0.0, 1.54, 0.0] },
    ],
  },
  jiraiya: {
    label: 'Sư phụ Jiraiya',
    url: './assets/Jiraiya_HD.glb',
    pedestal: true,
    camPos: [1.10, 1.50, 2.65],
    camTarget: [0.0, 1.08, 0.0],
    shadowSize: 5.0,
    cameraPresets: [
      { id: 'full', label: 'Toàn thân 3/4', pos: [1.10, 1.50, 2.65], target: [0.0, 1.08, 0.0] },
      { id: 'face', label: 'Cận mặt', pos: [0.28, 1.66, 0.85], target: [0.0, 1.64, 0.0] },
    ],
  },
  npcs: {
    label: 'Dân Làng & Quán Mì (Living NPCs)',
    url: './assets/Konoha_NPCs_HD.glb',
    pedestal: true,
    isNpcShowcase: true,
    camPos: [0.2, 1.65, 4.4],
    camTarget: [0.0, 1.05, 0.0],
    shadowSize: 7.0,
    cameraPresets: [
      { id: 'lineup', label: 'Đội hình Dân Làng', pos: [0.2, 1.65, 4.4], target: [0.0, 1.05, 0.0] },
      { id: 'teuchi', label: 'Cận cảnh Chú Teuchi', pos: [-1.6, 1.45, 2.0], target: [-1.8, 1.22, 0.0] },
      { id: 'ramen',  label: 'Đồ ăn & Đạo cụ', pos: [1.5, 1.4, 2.2], target: [0.6, 0.9, 0.0] },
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

const _tempSpherical = new THREE.Spherical();
const _tempSunPos = new THREE.Vector3();
const _tempSunDir = new THREE.Vector3();
const FIXED_STEP = 1 / 60;
const MAX_ACCUMULATED_TIME = 0.25;

export class LookDevApp {
  constructor(canvas, callbacks = {}) {
    this.canvas = canvas;
    this.callbacks = callbacks;

    this.state = {
      appMode: 'explore',
      assetKey: 'naruto',
      renderMode: 'hybrid',
      lightingKey: 'golden',
      showOutlines: true,
      outlineScale: 1.0,
      normalScale: 1.0,
      sharpness: 0.36,
      bloomStrength: 0.14,
      sunAzimuth: 38,
      turntable: false,
      animSpeed: 1.0,
      paused: false,
    };

    this.studioGroup = new THREE.Group();
    this.studioGroup.name = 'StudioRoot';
    this.currentRoot = null;
    this.currentPrepared = null;
    this.mixer = null;
    this.actions = [];
    this.activeAction = null;
    this.studioNpcSystem = null;
    this.pedestalGroup = null;
    this.loadToken = 0;

    this.exploreGroup = new THREE.Group();
    this.exploreGroup.name = 'ExploreWorldRoot';
    this.exploreLoaded = false;
    this.exploreWorldRoot = null;
    this.exploreWorldPrepared = null;
    this.exploreNarutoPrepared = null;
    this.exploreWaterMat = null;
    this.exploreFoliage = null;
    this.exploreVfx = null;
    this.exploreResidents = null;
    this.exploreNav = null;
    this.player = null;
    this.lanternLights = [];
    this.activeNpc = null;

    this.audio = new KonohaAudioEngine();

    this.fpsFrames = 0;
    this.fpsTime = 0;
    this.hudSyncTimer = 0;
    this.accumulator = 0;
    this.elapsed = 0;
    this.lastTime = performance.now();

    this._initRenderer();
    this._initScene();
    this._initPostProcessing();
    this._initEvents();
    this.applyLighting(this.state.lightingKey);

    this.setAppMode('explore');
    this._loop(performance.now());
  }

  _initRenderer() {
    this.renderer = new THREE.WebGLRenderer({
      canvas: this.canvas,
      antialias: true,
      powerPreference: 'high-performance',
      preserveDrawingBuffer: true,
    });
    const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    this.renderer.setPixelRatio(dpr);
    this.renderer.setSize(window.innerWidth, window.innerHeight);
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 0.93;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.renderer.info.autoReset = false;

    this.maxAniso = Math.min(8, this.renderer.capabilities.getMaxAnisotropy());
    this.gradientMap = buildAnimeGradientMap();
    this.loader = new GLTFLoader();
    this.texLoader = new THREE.TextureLoader();
  }

  _initScene() {
    this.scene = new THREE.Scene();
    this.scene.fog = new THREE.Fog(0xc2d8ec, 135, 440);

    const pmrem = new THREE.PMREMGenerator(this.renderer);
    this.envRT = pmrem.fromScene(new RoomEnvironment(), 0.04);
    this.scene.environment = this.envRT.texture;
    pmrem.dispose();

    this.camera = new THREE.PerspectiveCamera(45, window.innerWidth / window.innerHeight, 0.10, 950);
    this.camera.position.set(0, 4.2, 143);

    this.controls = new OrbitControls(this.camera, this.canvas);
    this.controls.enableDamping = true;
    this.controls.dampingFactor = 0.065;
    this.controls.maxDistance = 260;
    this.controls.minDistance = 0.35;
    this.controls.enabled = false;

    this.skyDome = createAnimeSkyDome();
    this.scene.add(this.skyDome);

    this.scene.add(this.studioGroup);
    this.scene.add(this.exploreGroup);

    // Primary Sun Key Light w/ crisp 1024px tight-frustum soft shadows (2x faster & super sharp around Naruto!)
    this.sunLight = new THREE.DirectionalLight(0xffe8c2, 1.64);
    this.sunLight.castShadow = true;
    this.sunLight.shadow.mapSize.set(1024, 1024);
    this.sunLight.shadow.bias = -0.0004;
    this.sunLight.shadow.normalBias = 0.025;
    this.scene.add(this.sunLight);
    this.scene.add(this.sunLight.target);

    this.hemiLight = new THREE.HemisphereLight(0x7cb4f4, 0x4a3b2e, 0.44);
    this.scene.add(this.hemiLight);

    this.fillLight = new THREE.DirectionalLight(0x6794de, 0.22);
    this.fillLight.position.set(-14, 10, -16);
    this.scene.add(this.fillLight);

    this.warmLight = new THREE.PointLight(0xff9d42, 0.45, 22, 1.6);
    this.warmLight.position.set(1.6, 2.4, 2.0);
    this.studioGroup.add(this.warmLight);

    // Warm Konoha Street & Ichiraku Lantern Lights (soft in day, cozy glow at sunset & night!)
    const lanternPositions = [
      [0, 5.2, 136],
      [4.5, 4.4, 114],
      [11.4, 2.8, 34.4],
      [0, 5.5, 4.0],
    ];
    for (const [lx, ly, lz] of lanternPositions) {
      const pl = new THREE.PointLight(0xff9b42, 0.5, 28, 1.6);
      pl.position.set(lx, ly, lz);
      this.exploreGroup.add(pl);
      this.lanternLights.push(pl);
    }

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
      color: 0xc8bca6,
      map: cobbleAlbedo,
      normalMap: cobbleNormal,
      normalScale: new THREE.Vector2(1.1, 1.1),
      roughness: 0.84,
      metalness: 0.02,
      envMapIntensity: 0.22,
    });
    const rimMat = new THREE.MeshStandardMaterial({
      color: 0xb2ada4,
      map: stoneAlbedo,
      roughness: 0.82,
      metalness: 0.03,
      envMapIntensity: 0.22,
    });

    const disc = new THREE.Mesh(new THREE.CylinderGeometry(2.35, 2.48, 0.16, 48), [rimMat, topMat, rimMat]);
    disc.position.y = -0.08;
    disc.receiveShadow = true;
    disc.castShadow = false;
    this.pedestalGroup.add(disc);

    const groundShadow = new THREE.Mesh(
      new THREE.CircleGeometry(8.5, 48),
      new THREE.ShadowMaterial({ opacity: 0.28 })
    );
    groundShadow.rotation.x = -Math.PI / 2;
    groundShadow.position.y = -0.159;
    groundShadow.receiveShadow = true;
    this.pedestalGroup.add(groundShadow);

    this.studioGroup.add(this.pedestalGroup);
  }

  _initPostProcessing() {
    const w = window.innerWidth;
    const h = window.innerHeight;
    this.composer = new EffectComposer(this.renderer);
    this.composer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
    this.composer.setSize(w, h);

    this.renderPass = new RenderPass(this.scene, this.camera);
    this.composer.addPass(this.renderPass);

    // Subtle selective bloom (high threshold 1.68 -> ONLY glowing lanterns & cyan Rasengan bloom!)
    this.bloomPass = new UnrealBloomPass(new THREE.Vector2(Math.floor(w * 0.5), Math.floor(h * 0.5)), 0.14, 0.42, 1.68);
    this.composer.addPass(this.bloomPass);

    this.outputPass = new OutputPass();
    this.composer.addPass(this.outputPass);

    this.sharpenPass = new ShaderPass(CrispSharpenShader);
    const dpr = this.renderer.getPixelRatio();
    this.sharpenPass.uniforms.uResolution.value.set(w * dpr, h * dpr);
    this.sharpenPass.uniforms.uStrength.value = this.state.sharpness;
    this.composer.addPass(this.sharpenPass);
  }

  _initEvents() {
    this._onResize = () => {
      const w = window.innerWidth;
      const h = window.innerHeight;
      const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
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

    window.addEventListener('keydown', (e) => {
      if (e.target && (e.target.tagName === 'INPUT' || e.target.tagName === 'SELECT')) return;
      if (e.code === 'Tab') {
        e.preventDefault();
        this.setAppMode(this.state.appMode === 'explore' ? 'studio' : 'explore');
        return;
      }
      if (e.code === 'KeyM' && this.state.appMode === 'explore') {
        this.callbacks.onToggleMap?.();
        return;
      }
      if (this.state.appMode === 'explore') {
        if (e.code === 'Digit1') this.applyLighting('morning');
        else if (e.code === 'Digit2') this.applyLighting('golden');
        else if (e.code === 'Digit3') this.applyLighting('sunset');
        else if (e.code === 'Digit4') this.applyLighting('night');
        else this.player?.handleKeyDown(e.code);
      }
    });
    window.addEventListener('keyup', (e) => this.player?.handleKeyUp(e.code));

    this.canvas.addEventListener('pointerdown', (e) => {
      if (this.state.appMode === 'explore') this.player?.handlePointerDown(e);
    });
    window.addEventListener('pointermove', (e) => {
      if (this.state.appMode === 'explore') this.player?.handlePointerMove(e);
    });
    window.addEventListener('pointerup', () => {
      if (this.state.appMode === 'explore') this.player?.handlePointerUp();
    });
    this.canvas.addEventListener('wheel', (e) => {
      if (this.state.appMode === 'explore') this.player?.handleWheel(e);
    }, { passive: true });
    this.canvas.addEventListener('contextmenu', (e) => {
      if (this.state.appMode === 'explore') e.preventDefault();
    });
  }

  async setAppMode(mode) {
    this.state.appMode = mode;
    const isExplore = mode === 'explore';
    this.exploreGroup.visible = isExplore;
    this.studioGroup.visible = !isExplore;
    this.controls.enabled = !isExplore;
    this.callbacks.onAppModeChanged?.(mode);

    if (isExplore) {
      if (!this.exploreLoaded) {
        await this._loadExploreWorld();
      }
      if (this.player) this.player.setEnabled(true);
      this.camera.fov = 45;
      this.camera.updateProjectionMatrix();
      this._configureShadowFrustum(22);
    } else {
      if (this.player) this.player.setEnabled(false);
      this.camera.fov = 45;
      this.camera.updateProjectionMatrix();
      if (!this.currentRoot) {
        await this.loadAsset(this.state.assetKey);
      } else {
        const cfg = ASSET_CATALOG[this.state.assetKey];
        if (cfg) {
          this.setCameraView(cfg.camPos, cfg.camTarget);
          this._configureShadowFrustum(cfg.shadowSize);
        }
      }
    }
  }

  async _loadExploreWorld() {
    this.callbacks.onLoadState?.(true, 'Đang tải Làng Lá Konoha HD + Naruto V7 + Đội 7, Hinata, Iruka & Jiraiya...');
    try {
      const [navRes, worldGltf, narutoGltf, npcGltf, kakashiGltf, sakuraGltf, sasukeGltf, hinataGltf, irukaGltf, jiraiyaGltf] = await Promise.all([
        fetch('./assets/konoha_world_nav.json').then((r) => r.json()),
        this.loader.loadAsync('./assets/Konoha_World_Playable.glb'),
        this.loader.loadAsync('./assets/Naruto_Hero_V2_HD.glb'),
        this.loader.loadAsync('./assets/Konoha_NPCs_HD.glb'),
        this.loader.loadAsync('./assets/Kakashi_HD.glb').catch(() => null),
        this.loader.loadAsync('./assets/Sakura_HD.glb').catch(() => null),
        this.loader.loadAsync('./assets/Sasuke_HD.glb').catch(() => null),
        this.loader.loadAsync('./assets/Hinata_HD.glb').catch(() => null),
        this.loader.loadAsync('./assets/Iruka_HD.glb').catch(() => null),
        this.loader.loadAsync('./assets/Jiraiya_HD.glb').catch(() => null),
      ]);

      this.exploreNav = navRes;
      this.exploreWorldRoot = worldGltf.scene;
      this.exploreGroup.add(this.exploreWorldRoot);

      // Hide raw low-poly inverted canal water mesh and spawn a lush subdivided DoubleSide GLSL Canal Water surface!
      this.exploreWaterMat = createKonohaWaterMaterial();
      this.exploreWorldRoot.traverse((obj) => {
        if (obj.isMesh) {
          const matName = Array.isArray(obj.material)
            ? obj.material.map((m) => m?.name || '').join(' ')
            : (obj.material?.name || '');
          if (/(river_water|canalwater|water)/i.test(obj.name) || /water/i.test(matName)) {
            obj.visible = false;
            obj.userData.isCustomEnv = true;
          }
          // Fix any legacy pale-transparent planter foliage cubes from Blender export -> lush opaque olive greenery!
          if (/foliage_olive|canopy_shrub|canopy_grass/i.test(matName)) {
            const mats = Array.isArray(obj.material) ? obj.material : [obj.material];
            for (const m of mats) {
              if (!m) continue;
              m.transparent = false;
              m.opacity = 1.0;
              m.emissive?.setHex(0x000000);
              m.emissiveIntensity = 0;
              m.color?.setHex(0x4d7a36);
            }
          }
        }
      });

      const waterGeo = new THREE.PlaneGeometry(140, 26, 72, 20);
      waterGeo.rotateX(-Math.PI / 2);
      const waterSurface = new THREE.Mesh(waterGeo, this.exploreWaterMat);
      waterSurface.name = 'KonohaAnimatedCanalWater';
      waterSurface.position.set(0, navRes.waterY ?? -2.75, 47.0);
      waterSurface.userData.isCustomEnv = true;
      waterSurface.castShadow = false;
      waterSurface.receiveShadow = false;
      this.exploreGroup.add(waterSurface);

      this.exploreWorldPrepared = prepareLookDevAsset(this.exploreWorldRoot, this.maxAniso, this.gradientMap, {
        allowOutlines: false,
        isWorldScene: true,
      });
      applyRenderMode(this.exploreWorldPrepared, this.state.renderMode, false, 1.0, this.state.normalScale);

      // Performance optimization: keep shadow-casting on crisp medium geometry & characters, skip massive >25K background meshes
      this.exploreWorldRoot.traverse((obj) => {
        if (obj.isMesh && obj.castShadow) {
          const tris = obj.geometry.index ? obj.geometry.index.count / 3 : (obj.geometry.attributes.position?.count || 0) / 3;
          if (tris > 25000) obj.castShadow = false;
        }
      });

      const ichirakuY = navRes.landmarks?.find((l) => l.id === 'ichiraku')?.pos?.[1] ?? 0.35;
      this.exploreVfx = new KonohaVFXSystem(this.exploreGroup, new THREE.Vector3(11.45, ichirakuY + 1.35, 33.8));

      this.player = new NarutoCharacterController(
        this.exploreGroup,
        this.camera,
        navRes,
        this.exploreVfx,
        this.audio,
        {
          onToast: (msg) => this.callbacks.onToast?.(msg),
          onLandmarkDiscovered: (lm) => this.callbacks.onLandmarkDiscovered?.(lm),
          onInteractPressed: () => this.interactWithNearest(),
        }
      );

      this.exploreNarutoPrepared = prepareLookDevAsset(narutoGltf.scene, this.maxAniso, this.gradientMap, {
        allowOutlines: true,
      });
      applyRenderMode(
        this.exploreNarutoPrepared,
        this.state.renderMode,
        this.state.showOutlines,
        this.state.outlineScale,
        this.state.normalScale
      );
      this.player.attachModel(narutoGltf.scene, narutoGltf.animations);

      this.exploreFoliage = buildKonohaLivingFoliage(
        navRes,
        (x, z) => this.player.sampleGroundHeight(x, z),
        (x, z) => this.player.isBlocked(x, z),
        this.texLoader
      );
      this.exploreGroup.add(this.exploreFoliage);

      this.exploreResidents = new KonohaResidentsSystem(
        this.exploreGroup,
        (x, z) => this.player.sampleGroundHeight(x, z)
      );
      this.exploreResidents.initFromGLTF(npcGltf.scene);
      this.exploreResidents.addTeam7Companions(
        {
          Kakashi: kakashiGltf,
          Sakura: sakuraGltf,
          Sasuke: sasukeGltf,
          Hinata: hinataGltf,
          Iruka: irukaGltf,
          Jiraiya: jiraiyaGltf,
        },
        this.maxAniso,
        this.gradientMap,
        this.state.renderMode,
        this.state.showOutlines
      );

      this.exploreLoaded = true;
      this.applyLighting(this.state.lightingKey);
      this.callbacks.onWorldReady?.(navRes);
      this.callbacks.onLoadState?.(false, '');
    } catch (err) {
      console.error('[KonohaWorld] Failed loading playable world:', err);
      this.callbacks.onLoadState?.(false, `Lỗi tải Thế Giới Konoha: ${err.message}`);
    }
  }

  interactWithNearest() {
    if (!this.player || !this.exploreResidents) return;
    const npc = this.exploreResidents.findNearestInteractable(this.player.position, 5.4);
    if (npc) {
      if (npc.interactType === 'ramen') {
        this.player.buyRamen();
        this.callbacks.onDialogue?.(npc.displayName, npc.greeting);
      } else if (npc.interactType?.startsWith('team7_')) {
        this.exploreResidents.triggerTeam7Greet(npc);
        this.player.team7Met.add(npc.id);
        if (npc.interactType === 'team7_sakura') {
          this.player.healFullFromSakura();
        } else {
          this.player.triggerWave();
          this.audio.playChime();
        }
        this.callbacks.onDialogue?.(npc.displayName, npc.greeting);
      } else {
        this.player.triggerWave();
        this.audio.playChime();
        this.callbacks.onDialogue?.(npc.displayName, npc.greeting);
      }
      return;
    }
    if (this.exploreNav?.landmarks) {
      for (const lm of this.exploreNav.landmarks) {
        const dx = this.player.position.x - lm.pos[0];
        const dz = this.player.position.z - lm.pos[2];
        if (dx * dx + dz * dz < lm.radius * lm.radius) {
          this.player.triggerWave();
          this.callbacks.onDialogue?.(lm.name, lm.desc);
          return;
        }
      }
    }
  }

  fastTravelTo(landmarkId) {
    if (!this.player || !this.exploreNav) return;
    const lm = this.exploreNav.landmarks?.find((l) => l.id === landmarkId);
    if (!lm) return;
    const [lx, , lz] = lm.pos;
    // Place Naruto cleanly on the open cobblestone plaza right in front of Ichiraku Ramen (ZERO bench/beam clip!)
    const tx = landmarkId === 'ichiraku' ? 10.8 : lx;
    const tz = landmarkId === 'ichiraku' ? 37.9 : lz;
    const yaw = landmarkId === 'fruit_market' ? Math.PI * 0.72 : Math.PI;
    this.player.teleportTo(tx, tz, yaw);
    this.callbacks.onToast?.(`🌀 Dịch chuyển nhanh tới: ${lm.name}`);
  }

  _configureShadowFrustum(s) {
    this.sunLight.shadow.camera.left = -s;
    this.sunLight.shadow.camera.right = s;
    this.sunLight.shadow.camera.top = s;
    this.sunLight.shadow.camera.bottom = -s;
    this.sunLight.shadow.camera.near = 0.5;
    this.sunLight.shadow.camera.far = Math.max(160, s * 5.0);
    this.sunLight.shadow.camera.updateProjectionMatrix();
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

    const lanternInt = p.lanternIntensity ?? 0.5;
    for (const pl of this.lanternLights) {
      pl.color.setHex(p.warmAccent);
      pl.intensity = lanternInt;
    }

    // Scale IBL environment cleanly with time-of-day so Night is rich moonlit indigo instead of daylight white!
    this.scene.environmentIntensity = p.envIntensity ?? 0.50;

    // Dynamically adjust lantern emissive glow (soft in daytime -> cozy warm lantern festival at sunset & night!)
    const lanternScale = presetKey === 'night' ? 1.15 : (presetKey === 'sunset' ? 0.92 : 0.35);
    setLanternEmissiveScale(this.exploreWorldPrepared, lanternScale);
    setLanternEmissiveScale(this.currentPrepared, lanternScale);
    SHARED_SHADER_UNIFORMS.uFireflyAlpha.value = p.fireflyAlpha ?? 0.0;

    if (this.exploreWaterMat) {
      this.exploreWaterMat.uniforms.uSunColor.value.setHex(p.sunColor);
      this.exploreWaterMat.uniforms.uSkyColor.value.setHex(p.skyMid);
      this.exploreWaterMat.uniforms.uFogColor.value.setHex(p.fogColor);
      this.exploreWaterMat.uniforms.uFogNear.value = p.fogNear;
      this.exploreWaterMat.uniforms.uFogFar.value = p.fogFar;
    }

    this.renderer.toneMappingExposure = p.exposure;
    this.bloomPass.strength = p.bloomStrength;
    this.bloomPass.threshold = p.bloomThreshold;

    this.updateSunAngle(p.sunAzimuth, p.sunElevation);
    this.callbacks.onLightingApplied?.(p, presetKey);
  }

  updateSunAngle(azimuthDeg, elevationDeg) {
    const p = LIGHTING_PRESETS[this.state.lightingKey] || LIGHTING_PRESETS.golden;
    const elev = elevationDeg ?? p.sunElevation;
    this.state.sunAzimuth = azimuthDeg;
    const phi = THREE.MathUtils.degToRad(90 - elev);
    const theta = THREE.MathUtils.degToRad(azimuthDeg);
    _tempSpherical.set(72, phi, theta);
    _tempSunPos.setFromSpherical(_tempSpherical);
    _tempSunDir.copy(_tempSunPos).normalize();
    this.sunLight.position.copy(_tempSunPos);
    this.sunLight.target.position.set(0, 0, 0);
    this.skyDome.material.uniforms.uSunDir.value.copy(_tempSunDir);
    if (this.exploreWaterMat) {
      this.exploreWaterMat.uniforms.uSunDir.value.copy(_tempSunDir);
    }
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

      if (this.mixer) { this.mixer.stopAllAction(); this.mixer = null; }
      if (this.studioNpcSystem) { this.studioNpcSystem.dispose(); this.studioNpcSystem = null; }
      if (this.currentRoot) {
        this.studioGroup.remove(this.currentRoot);
        disposeObjectTree(this.currentRoot, this.currentPrepared);
        this.currentRoot = null;
        this.currentPrepared = null;
      }

      if (cfg.isNpcShowcase) {
        const showcase = new THREE.Group();
        showcase.name = 'KonohaNpcShowcase';
        this.studioGroup.add(showcase);
        const sys = new KonohaResidentsSystem(showcase, () => 0.0);
        sys.parts.clear();
        sys.sharedMat = new THREE.MeshStandardMaterial({
          color: 0xffffff,
          vertexColors: true,
          roughness: 0.78,
          metalness: 0.02,
          envMapIntensity: 0.25,
        });
        gltf.scene.traverse((o) => {
          if (o.isMesh && o.geometry) sys.parts.set(o.name.replace(/\.\d+$/, ''), o.geometry);
        });
        const roles = [
          { id: 'Chef', role: 'Chef', x: -1.75 },
          { id: 'Tea', role: 'Tea', x: -1.05 },
          { id: 'Blue', role: 'Blue', x: -0.35 },
          { id: 'Rose', role: 'Rose', x: 0.35 },
          { id: 'Vendor', role: 'Vendor', x: 1.05, stationaryProp: 'Apple' },
          { id: 'Buyer', role: 'Buyer', x: 1.75, stationaryProp: 'Apple' },
        ];
        roles.forEach((rc, i) => sys._createResident({ ...rc, y: 0, z: 0, yaw: 0, phase: i * 0.9 }));
        sys.loaded = true;
        this.studioNpcSystem = sys;
        this.currentRoot = showcase;
        this.currentPrepared = null;
      } else {
        this.currentRoot = gltf.scene;
        this.studioGroup.add(this.currentRoot);
        this.currentPrepared = prepareLookDevAsset(this.currentRoot, this.maxAniso, this.gradientMap);
        applyRenderMode(
          this.currentPrepared,
          this.state.renderMode,
          this.state.showOutlines,
          this.state.outlineScale,
          this.state.normalScale
        );
      }

      this.pedestalGroup.visible = !!cfg.pedestal;
      this._configureShadowFrustum(cfg.shadowSize);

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
    if (this.currentPrepared) {
      applyRenderMode(this.currentPrepared, mode, this.state.showOutlines, this.state.outlineScale, this.state.normalScale);
    }
    if (this.exploreWorldPrepared) {
      applyRenderMode(this.exploreWorldPrepared, mode, false, 1.0, this.state.normalScale);
    }
    if (this.exploreNarutoPrepared) {
      applyRenderMode(this.exploreNarutoPrepared, mode, this.state.showOutlines, this.state.outlineScale, this.state.normalScale);
    }
    if (this.exploreResidents) {
      this.exploreResidents.applyRenderModeToTeam7(mode, this.state.showOutlines, this.state.outlineScale, this.state.normalScale);
    }
  }

  setOutlines(enabled, scale = this.state.outlineScale) {
    this.state.showOutlines = enabled;
    this.state.outlineScale = scale;
    this.setRenderMode(this.state.renderMode);
  }
  setNormalScale(scale) { this.state.normalScale = scale; this.setRenderMode(this.state.renderMode); }
  setSharpness(val) { this.state.sharpness = val; this.sharpenPass.uniforms.uStrength.value = val; }
  setBloom(val) { this.state.bloomStrength = val; this.bloomPass.strength = val; }
  setTurntable(enabled) { this.state.turntable = enabled; }
  setAnimSpeed(speed) { this.state.animSpeed = speed; }
  setAudioMuted(muted) { this.audio.setMuted(muted); }

  capturePNG() {
    this.composer.render();
    const url = this.canvas.toDataURL('image/png');
    const a = document.createElement('a');
    a.href = url;
    a.download = `naruto_${this.state.appMode}_${this.state.renderMode}.png`;
    a.click();
  }

  _loop(now) {
    requestAnimationFrame((t) => this._loop(t));
    if (this.state.paused) return;

    let dt = (now - this.lastTime) / 1000;
    this.lastTime = now;
    if (dt > MAX_ACCUMULATED_TIME) dt = MAX_ACCUMULATED_TIME;

    this.elapsed += dt;
    SHARED_SHADER_UNIFORMS.uTime.value = this.elapsed;
    this.skyDome.material.uniforms.uTime.value = this.elapsed;

    if (this.state.appMode === 'explore' && this.exploreLoaded && this.player) {
      this.accumulator += dt;
      while (this.accumulator >= FIXED_STEP) {
        this.player.fixedUpdate(FIXED_STEP);
        this.accumulator -= FIXED_STEP;
      }

      const nearNpc = this.exploreResidents?.findNearestInteractable(this.player.position, 5.4) || null;
      this.activeNpc = nearNpc;
      this.player.renderUpdate(dt, nearNpc ? nearNpc.group.position : null);
      this.exploreResidents?.update(dt, this.player.position);
      this.exploreVfx?.update(dt, this.elapsed, this.player.position, this.camera);

      const px = Math.round(this.player.position.x * 2) * 0.5;
      const pz = Math.round(this.player.position.z * 2) * 0.5;
      this.sunLight.target.position.set(px, this.player.position.y, pz);
      this.sunLight.position.set(px + _tempSunPos.x, this.player.position.y + _tempSunPos.y, pz + _tempSunPos.z);
      this.sunLight.target.updateMatrixWorld();

      this.hudSyncTimer += dt;
      if (this.hudSyncTimer >= 0.08) {
        this.hudSyncTimer = 0;
        this.callbacks.onExploreHud?.(this.player.getTelemetry(), nearNpc, this.exploreNav);
      }
    } else {
      if (this.mixer) this.mixer.update(dt * this.state.animSpeed);
      if (this.studioNpcSystem) this.studioNpcSystem.update(dt, this.camera.position);
      if (this.state.turntable && this.currentRoot) {
        this.currentRoot.rotation.y += dt * 0.42;
        if (this.pedestalGroup.visible) this.pedestalGroup.rotation.y += dt * 0.42;
      }
      this.controls.update();
    }

    this.renderer.info.reset();
    this.composer.render();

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
