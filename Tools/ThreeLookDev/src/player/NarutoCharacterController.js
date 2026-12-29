import * as THREE from 'three';
import * as SkeletonUtils from 'three/addons/utils/SkeletonUtils.js';
import { SHARED_SHADER_UNIFORMS } from '../shaders/AnimeCelEnhancer.js';

// Reusable scratch objects outside loop -> ZERO GC churn!
const _vMove = new THREE.Vector3();
const _vCamFwd = new THREE.Vector3();
const _vCamRight = new THREE.Vector3();
const _vCamTarget = new THREE.Vector3();
const _vCamDesired = new THREE.Vector3();
const _vHandWorld = new THREE.Vector3();
const _vLookLocal = new THREE.Vector3();
const _vKunaiDir = new THREE.Vector3();
const _vUp = new THREE.Vector3(0, 1, 0);
const _vRight = new THREE.Vector3(1, 0, 0);
const _vFwd = new THREE.Vector3(0, 0, 1);
const _qBank = new THREE.Quaternion();
const _qPitch = new THREE.Quaternion();
const _qLook = new THREE.Quaternion();
const _qSpring = new THREE.Quaternion();

function clamp(v, lo, hi) { return v < lo ? lo : (v > hi ? hi : v); }

/**
 * Lifelike Third-Person Playable Naruto Character Controller for Three.js:
 *   - Fixed-timestep 60Hz ground/slope/jump/dash/CHAKRA WATER-WALKING physics!
 *   - Velocity-matched locomotion crossfading (`Idle` <-> `Walk` <-> `Jog` <-> `Run` <-> `Jump/Fall/Land/Dash`)
 *   - Dynamic Shadow Clones (`Q`) that actually jog & sprint alongside Naruto in real-time flanking formation!
 *   - Flying 3D Kunai Throw (`R`), 3-Hit Taijutsu Combo (`J`), Swirling Rasengan (`E`), Cheer/Wave (`F`)
 *   - Procedural Lifelike Layer: Turn banking, acceleration pitch, Head & Chest Look-At IK,
 *     Spring-Damper Headband Tails / Hair / Jacket Hem physics, irregular Eye Blinking & Facial Expressions!
 */
export class NarutoCharacterController {
  constructor(scene, camera, navData, vfxSystem, audioEngine, callbacks = {}) {
    this.scene = scene;
    this.camera = camera;
    this.nav = navData;
    this.vfx = vfxSystem;
    this.audio = audioEngine;
    this.callbacks = callbacks;

    this.root = new THREE.Group();
    this.root.name = 'PlayableNarutoRoot';
    this.scene.add(this.root);

    this.visualPivot = new THREE.Group();
    this.root.add(this.visualPivot);

    const sp = navData?.spawn || [0, 1.81, 138];
    this.position = new THREE.Vector3(sp[0], sp[1], sp[2]);
    this.velocity = new THREE.Vector3();
    this.yaw = Math.PI;
    this.yawRate = 0;

    this.walkSpeed = 1.95;
    this.jogSpeed = 4.65;
    this.sprintSpeed = 8.40;
    this.dashSpeed = 16.5;
    this.jumpForce = 8.8;
    this.gravity = 23.0;

    this.grounded = true;
    this.onWater = false;
    this.waterWalkIntensity = 0;
    this.jumpsUsed = 0;
    this.coyoteTimer = 0;
    this.walkToggle = false;
    this.dashTimer = 0;
    this.dashDir = new THREE.Vector3(0, 0, -1);

    this.actionState = null;
    this.actionTimer = 0;
    this.actionDuration = 0;
    this.comboStep = 0;
    this.comboResetTimer = 0;

    this.hp = 1800;
    this.maxHp = 1800;
    this.chakra = 400;
    this.maxChakra = 400;
    this.stamina = 100;
    this.ryo = 650;
    this.ramenBowls = 1;

    // Exploration Quest Progress
    this.discoveredLandmarks = new Set(['south_gate']);
    this.team7Met = new Set();
    this.ateIchiraku = false;
    this.didWaterWalk = false;
    this.usedJutsu = new Set();

    // Third-person camera orbit
    this.camYaw = Math.PI;
    this.camPitch = 0.20;
    this.camDist = 4.35;
    this.camCurrentPos = new THREE.Vector3(sp[0], sp[1] + 2.3, sp[2] + 4.4);
    this.camCurrentTarget = new THREE.Vector3(sp[0], sp[1] + 1.38, sp[2]);

    // Procedural lifelike layer
    this.smoothedSpeed = 0;
    this.prevSpeed = 0;
    this.smoothedBank = 0;
    this.smoothedPitch = 0;
    this.lookYaw = 0;
    this.lookPitch = 0;
    this.stepPhase = 0;
    this.blinkTimer = 2.6;
    this.blinkPhase = 0;
    this.smileWeight = 0.28;
    this.shoutTimer = 0;
    this.rasenganIntensity = 0;
    this.elapsed = 0;

    this.model = null;
    this.mixer = null;
    this.actions = new Map();
    this.activeClipName = '';
    this.bones = {};
    this.springBones = [];
    this.faceMesh = null;
    this.morphDict = {};
    this.clones = [];

    this.keys = Object.create(null);
    this.isDragging = false;
    this.lastMouseX = 0;
    this.lastMouseY = 0;
    this.enabled = false;
  }

  attachModel(gltfScene, animations) {
    if (this.model) this.visualPivot.remove(this.model);
    this.model = gltfScene;
    this.visualPivot.add(this.model);

    this.bones = {};
    this.springBones = [];
    this.faceMesh = null;
    this.morphDict = {};

    const springSpecs = {
      HairCrown:      { stiff: 16, maxDeg: 10, wind: 0.35, upward: true },
      LeftSideHair:   { stiff: 15, maxDeg: 15, wind: 0.45, upward: false },
      RightSideHair:  { stiff: 15, maxDeg: 15, wind: 0.45, upward: false },
      HeadbandTailL1: { stiff: 11, maxDeg: 34, wind: 1.05, upward: false },
      HeadbandTailL2: { stiff: 9,  maxDeg: 44, wind: 1.45, upward: false },
      HeadbandTailR1: { stiff: 11, maxDeg: 34, wind: 1.05, upward: false },
      HeadbandTailR2: { stiff: 9,  maxDeg: 44, wind: 1.45, upward: false },
      JacketHemBack:  { stiff: 14, maxDeg: 20, wind: 0.55, upward: false },
      JacketHemL:     { stiff: 16, maxDeg: 14, wind: 0.40, upward: false },
      JacketHemR:     { stiff: 16, maxDeg: 14, wind: 0.40, upward: false },
    };

    this.model.traverse((obj) => {
      if (obj.isBone) {
        this.bones[obj.name] = obj;
        if (springSpecs[obj.name]) {
          this.springBones.push({
            bone: obj,
            spec: springSpecs[obj.name],
            drag: new THREE.Vector3(),
            phase: this.springBones.length * 1.27,
          });
        }
      }
      if (obj.isMesh && /face/i.test(obj.name) && obj.morphTargetDictionary && obj.morphTargetInfluences) {
        this.faceMesh = obj;
        this.morphDict = obj.morphTargetDictionary;
      }
    });

    this.mixer = new THREE.AnimationMixer(this.model);
    this.actions.clear();
    const loopSet = new Set(['Idle', 'Walk', 'Jog', 'Run', 'Fall', 'Climb', 'Swim', 'Guard']);
    for (const clip of animations || []) {
      const act = this.mixer.clipAction(clip);
      if (!loopSet.has(clip.name)) {
        act.setLoop(THREE.LoopOnce, 1);
        act.clampWhenFinished = true;
      }
      this.actions.set(clip.name, act);
    }

    this._crossFadeTo('Idle', 0.01);
    this._syncTransform();
  }

  isInCanalWater(x, z) {
    // Konoha Canal runs East-West at Z in [39.5 .. 54.5] outside the Vermilion Bridge corridor (|x| > 4.2)!
    return z >= 39.5 && z <= 54.5 && Math.abs(x) > 4.35 && Math.abs(x) < 42.0;
  }

  sampleGroundHeight(x, z) {
    const n = this.nav;
    if (!n) return 0.8;
    // Iconic Naruto Chakra Water-Walking surface on the Konoha Canal!
    if (this.isInCanalWater(x, z)) {
      return (n.waterY ?? -1.85) + 0.04;
    }
    const fx = clamp((x - n.xMin) / n.step, 0, n.nx - 1.001);
    const fz = clamp((z - n.zMin) / n.step, 0, n.nz - 1.001);
    const ix = Math.floor(fx), iz = Math.floor(fz);
    const tx = fx - ix, tz = fz - iz;
    const h00 = n.heights[iz * n.nx + ix];
    const h10 = n.heights[iz * n.nx + (ix + 1)];
    const h01 = n.heights[(iz + 1) * n.nx + ix];
    const h11 = n.heights[(iz + 1) * n.nx + (ix + 1)];
    const hx0 = h00 + (h10 - h00) * tx;
    const hx1 = h01 + (h11 - h01) * tx;
    return hx0 + (hx1 - hx0) * tz;
  }

  isBlocked(x, z) {
    const n = this.nav;
    if (!n) return false;
    if (x < n.xMin + 1 || x > n.xMax - 1 || z < n.zMin + 1 || z > n.zMax - 1) return true;
    // Allow Chakra Water-Walking across the open Konoha River Canal!
    if (this.isInCanalWater(x, z)) return false;
    const ix = Math.round((x - n.xMin) / n.step);
    const iz = Math.round((z - n.zMin) / n.step);
    return n.blocked[iz * n.nx + ix] === 1;
  }

  setEnabled(flag) {
    this.enabled = flag;
    this.root.visible = flag;
    if (!flag) {
      for (const k of Object.keys(this.keys)) this.keys[k] = false;
      SHARED_SHADER_UNIFORMS.uPlayerPos.value.set(0, -999, 0, 0);
      SHARED_SHADER_UNIFORMS.uWaterWalk.value = 0;
    } else {
      this._snapCameraImmediate();
    }
  }

  teleportTo(x, z, faceYaw = Math.PI) {
    const gy = this.sampleGroundHeight(x, z);
    this.position.set(x, gy, z);
    this.velocity.set(0, 0, 0);
    this.yaw = faceYaw;
    this.camYaw = faceYaw;
    this.grounded = true;
    this.onWater = this.isInCanalWater(x, z);
    this.actionState = null;
    this.actionTimer = 0;
    this._crossFadeTo('Idle', 0.12);
    this._syncTransform();
    this._snapCameraImmediate();
    this.vfx?.spawnSmokePoof(x, gy, z);
    this.audio?.playSmokePoof();
  }

  _snapCameraImmediate() {
    const sinY = Math.sin(this.camYaw), cosY = Math.cos(this.camYaw);
    const cosP = Math.cos(this.camPitch), sinP = Math.sin(this.camPitch);
    this.camCurrentTarget.set(this.position.x, this.position.y + 1.38, this.position.z);
    this.camCurrentPos.set(
      this.position.x - sinY * cosP * this.camDist,
      this.position.y + 1.48 + sinP * this.camDist,
      this.position.z - cosY * cosP * this.camDist
    );
    this.camera.position.copy(this.camCurrentPos);
    this.camera.lookAt(this.camCurrentTarget);
  }

  handleKeyDown(code) {
    if (!this.enabled) return;
    this.audio?.unlock();
    const wasDown = this.keys[code];
    this.keys[code] = true;
    if (wasDown) return;

    if (code === 'CapsLock') this.walkToggle = !this.walkToggle;
    else if (code === 'Space') this._tryJump();
    else if (code === 'KeyC') this._tryDash();
    else if (code === 'KeyE') this.triggerRasengan();
    else if (code === 'KeyQ') this.triggerShadowClone();
    else if (code === 'KeyR') this.triggerKunaiThrow();
    else if (code === 'KeyJ') this.triggerCombo();
    else if (code === 'KeyH') this.eatRamenBowl();
    else if (code === 'KeyF') this.callbacks.onInteractPressed?.();
  }

  handleKeyUp(code) { this.keys[code] = false; }

  handlePointerDown(e) {
    if (!this.enabled) return;
    this.audio?.unlock();
    if (e.button === 0 || e.button === 2) {
      this.isDragging = true;
      this.lastMouseX = e.clientX;
      this.lastMouseY = e.clientY;
    }
  }

  handlePointerMove(e) {
    if (!this.enabled || !this.isDragging) return;
    const dx = e.clientX - this.lastMouseX;
    const dy = e.clientY - this.lastMouseY;
    this.lastMouseX = e.clientX;
    this.lastMouseY = e.clientY;
    this.camYaw -= dx * 0.0052;
    this.camPitch = clamp(this.camPitch + dy * 0.0042, -0.20, 0.92);
  }

  handlePointerUp() { this.isDragging = false; }

  handleWheel(e) {
    if (!this.enabled) return;
    this.camDist = clamp(this.camDist + e.deltaY * 0.0032, 2.2, 10.5);
  }

  _tryJump() {
    if (this.grounded || this.coyoteTimer > 0) {
      this.velocity.y = this.jumpForce;
      this.grounded = false;
      this.coyoteTimer = 0;
      this.jumpsUsed = 1;
      this.actionState = null;
      this._crossFadeTo('Jump', 0.08);
      this.vfx?.spawnFootstepDust(this.position.x, this.position.y, this.position.z, 0.9, this.onWater);
      this.audio?.playJump();
    } else if (this.jumpsUsed < 2) {
      this.velocity.y = this.jumpForce * 0.92;
      this.jumpsUsed = 2;
      this._crossFadeTo('Jump', 0.06, true);
      this.vfx?.spawnSmokePoof(this.position.x, this.position.y, this.position.z);
      this.audio?.playJump();
    }
  }

  _tryDash() {
    if (this.dashTimer > 0 || this.stamina < 16) return;
    this.stamina -= 16;
    this.dashTimer = 0.24;
    this.dashDir.set(Math.sin(this.yaw), 0, Math.cos(this.yaw));
    this._startAction('Dash', 0.26);
    this.vfx?.spawnFootstepDust(this.position.x, this.position.y, this.position.z, 1.35, this.onWater);
    this.audio?.playJump();
  }

  triggerCombo() {
    if (this.actionState && !this.actionState.startsWith('Combo')) return;
    this.comboStep = (this.comboStep % 3) + 1;
    this.comboResetTimer = 1.2;
    const clip = `Combo${this.comboStep}`;
    this._startAction(clip, clip === 'Combo3' ? 0.56 : 0.38);
    this.shoutTimer = 0.32;
    this.audio?.playJump();
  }

  triggerKunaiThrow() {
    if (this.actionState === 'KunaiThrow') return;
    this._startAction('KunaiThrow', 0.44);
    this.shoutTimer = 0.25;
    this.audio?.playKunai();
    _vHandWorld.set(
      this.position.x + Math.sin(this.yaw) * 0.45,
      this.position.y + 1.35,
      this.position.z + Math.cos(this.yaw) * 0.45
    );
    _vKunaiDir.set(Math.sin(this.yaw), 0.04, Math.cos(this.yaw));
    this.vfx?.spawnKunai(_vHandWorld, _vKunaiDir);
  }

  triggerRasengan() {
    if (this.chakra < 45 || this.actionState === 'Rasengan') return;
    this.chakra = Math.max(0, this.chakra - 45);
    this.usedJutsu.add('Rasengan');
    this._startAction('Rasengan', 1.12);
    this.shoutTimer = 0.88;
    this.audio?.playRasengan();
    this.callbacks.onToast?.('🌀 RASENGAN! Xoáy Phong Độn hội tụ chakra!');
  }

  triggerShadowClone() {
    if (this.chakra < 35 || this.actionState === 'ShadowClone') return;
    this.chakra = Math.max(0, this.chakra - 35);
    this.usedJutsu.add('ShadowClone');
    this._startAction('ShadowClone', 0.86);
    this.shoutTimer = 0.65;
    this.audio?.playSmokePoof();
    this._spawnShadowClones();
    this.callbacks.onToast?.('💨 KAGE BUNSHIN NO JUTSU! Ảnh Phân Thân chạy đội hình cùng Naruto!');
  }

  triggerWave() {
    this._startAction('Wave', 1.05);
    this.smileWeight = 0.92;
  }

  triggerCheer() {
    this._startAction(this.actions.has('Cheer') ? 'Cheer' : 'Wave', 1.12);
    this.smileWeight = 0.98;
  }

  buyRamen() {
    if (this.ryo < 120) {
      this.callbacks.onToast?.('Không đủ 120 Ryo để mua mì Ramen Ichiraku!');
      return false;
    }
    this.ryo -= 120;
    this.ramenBowls++;
    this.ateIchiraku = true;
    this.hp = Math.min(this.maxHp, this.hp + 450);
    this.chakra = Math.min(this.maxChakra, this.chakra + 180);
    this.triggerCheer();
    this.audio?.playChime();
    this.callbacks.onToast?.('🍜 Thưởng thức bát Miso Chashu Ramen nóng hổi! (+450 HP, +180 Chakra)');
    return true;
  }

  eatRamenBowl() {
    if (this.ramenBowls <= 0) {
      this.callbacks.onToast?.('Hết mì Ramen! Hãy ghé Quán Mì Ichiraku để mua thêm nhé.');
      return;
    }
    this.ramenBowls--;
    this.hp = Math.min(this.maxHp, this.hp + 450);
    this.chakra = Math.min(this.maxChakra, this.chakra + 150);
    this.triggerCheer();
    this.audio?.playChime();
    this.callbacks.onToast?.('🍜 Ăn mì Ichiraku cực ngon! Hồi +450 HP & +150 Chakra!');
  }

  healFullFromSakura() {
    this.hp = this.maxHp;
    this.chakra = this.maxChakra;
    this.stamina = 100;
    this.triggerWave();
    this.audio?.playChime();
    this.callbacks.onToast?.('💚 Sakura đã hồi phục 100% Sinh lực & Chakra cho Naruto!');
  }

  _spawnShadowClones() {
    if (!this.model) return;
    this._clearShadowClones();
    const rightX = Math.cos(this.yaw);
    const rightZ = -Math.sin(this.yaw);
    for (const side of [-1, 1]) {
      const cx = this.position.x + rightX * side * 1.45;
      const cz = this.position.z + rightZ * side * 1.45;
      const cy = this.sampleGroundHeight(cx, cz);
      const cloneObj = SkeletonUtils.clone(this.model);
      cloneObj.position.set(cx, cy, cz);
      cloneObj.rotation.y = this.yaw;
      this.scene.add(cloneObj);

      const mixer = new THREE.AnimationMixer(cloneObj);
      const clipMap = new Map();
      for (const name of ['Idle', 'Walk', 'Jog', 'Run', 'Guard']) {
        const srcAct = this.actions.get(name);
        if (srcAct) clipMap.set(name, mixer.clipAction(srcAct.getClip()));
      }
      const startAct = clipMap.get('Guard') || clipMap.get('Idle');
      if (startAct) startAct.play();

      this.vfx?.spawnSmokePoof(cx, cy, cz);
      this.clones.push({
        obj: cloneObj,
        mixer,
        clipMap,
        activeClip: 'Guard',
        side,
        life: 14.0,
        prevPos: new THREE.Vector3(cx, cy, cz),
      });
    }
  }

  _clearShadowClones() {
    for (const c of this.clones) {
      this.vfx?.spawnSmokePoof(c.obj.position.x, c.obj.position.y, c.obj.position.z);
      this.scene.remove(c.obj);
      c.mixer.stopAllAction();
    }
    this.clones.length = 0;
  }

  _startAction(name, duration) {
    this.actionState = name;
    this.actionTimer = duration;
    this.actionDuration = duration;
    this._crossFadeTo(name, 0.08, true);
  }

  _crossFadeTo(name, fadeSec = 0.16, forceRestart = false) {
    if (!forceRestart && this.activeClipName === name) return;
    const next = this.actions.get(name);
    if (!next) return;
    const prev = this.actions.get(this.activeClipName);
    if (prev && prev !== next) prev.fadeOut(fadeSec);
    next.reset().setEffectiveWeight(1.0).fadeIn(fadeSec).play();
    this.activeClipName = name;
  }

  fixedUpdate(dt) {
    if (!this.enabled) return;

    this.stamina = Math.min(100, this.stamina + dt * 16);
    this.chakra = Math.min(this.maxChakra, this.chakra + dt * 10);
    if (this.comboResetTimer > 0) {
      this.comboResetTimer -= dt;
      if (this.comboResetTimer <= 0) this.comboStep = 0;
    }

    const fwdIn = (this.keys.KeyW || this.keys.ArrowUp ? 1 : 0) - (this.keys.KeyS || this.keys.ArrowDown ? 1 : 0);
    const rightIn = (this.keys.KeyD || this.keys.ArrowRight ? 1 : 0) - (this.keys.KeyA || this.keys.ArrowLeft ? 1 : 0);
    const isGuarding = Boolean(this.keys.KeyT || this.keys.ControlLeft);
    const isWalking = this.walkToggle || Boolean(this.keys.AltLeft);
    const wantsSprint = Boolean(this.keys.ShiftLeft || this.keys.ShiftRight) && this.stamina > 2 && !isWalking;

    _vCamFwd.set(Math.sin(this.camYaw), 0, Math.cos(this.camYaw)).normalize();
    _vCamRight.set(-_vCamFwd.z, 0, _vCamFwd.x);
    _vMove.set(0, 0, 0).addScaledVector(_vCamFwd, fwdIn).addScaledVector(_vCamRight, rightIn);
    const hasInput = _vMove.lengthSq() > 0.001;
    if (hasInput) _vMove.normalize();

    if (this.actionTimer > 0) {
      this.actionTimer -= dt;
      if (this.actionTimer <= 0) {
        this.actionState = null;
        this.actionTimer = 0;
      }
    }

    const prevYaw = this.yaw;
    if (this.dashTimer > 0) {
      this.dashTimer -= dt;
      this.velocity.x = this.dashDir.x * this.dashSpeed;
      this.velocity.z = this.dashDir.z * this.dashSpeed;
    } else if (this.actionState === 'Rasengan' || this.actionState === 'ShadowClone' || this.actionState === 'Wave' || this.actionState === 'Cheer') {
      const prog = 1 - this.actionTimer / Math.max(0.01, this.actionDuration);
      if (this.actionState === 'Rasengan' && prog > 0.45 && prog < 0.78) {
        this.velocity.x = Math.sin(this.yaw) * 4.8;
        this.velocity.z = Math.cos(this.yaw) * 4.8;
      } else {
        this.velocity.x *= Math.exp(-14 * dt);
        this.velocity.z *= Math.exp(-14 * dt);
      }
    } else if (hasInput && !isGuarding) {
      let targetSpeed = this.jogSpeed;
      if (isWalking) targetSpeed = this.walkSpeed;
      else if (wantsSprint) {
        targetSpeed = this.sprintSpeed;
        this.stamina = Math.max(0, this.stamina - dt * 10);
      }
      const accel = this.grounded ? 14.5 : 8.5;
      this.velocity.x += (_vMove.x * targetSpeed - this.velocity.x) * (1 - Math.exp(-accel * dt));
      this.velocity.z += (_vMove.z * targetSpeed - this.velocity.z) * (1 - Math.exp(-accel * dt));

      const desiredYaw = Math.atan2(_vMove.x, _vMove.z);
      let dYaw = desiredYaw - this.yaw;
      while (dYaw > Math.PI) dYaw -= Math.PI * 2;
      while (dYaw < -Math.PI) dYaw += Math.PI * 2;
      this.yaw += dYaw * (1 - Math.exp(-12.5 * dt));
    } else {
      const decel = this.grounded ? 20.0 : 2.5;
      this.velocity.x *= Math.exp(-decel * dt);
      this.velocity.z *= Math.exp(-decel * dt);
      if (Math.hypot(this.velocity.x, this.velocity.z) < 0.05) {
        this.velocity.x = 0;
        this.velocity.z = 0;
      }
    }

    let deltaYaw = this.yaw - prevYaw;
    while (deltaYaw > Math.PI) deltaYaw -= Math.PI * 2;
    while (deltaYaw < -Math.PI) deltaYaw += Math.PI * 2;
    this.yawRate = THREE.MathUtils.lerp(this.yawRate, clamp(deltaYaw / dt, -8, 8), 1 - Math.exp(-10 * dt));

    const nextX = this.position.x + this.velocity.x * dt;
    if (!this.isBlocked(nextX, this.position.z)) this.position.x = nextX;
    else this.velocity.x = 0;
    const nextZ = this.position.z + this.velocity.z * dt;
    if (!this.isBlocked(this.position.x, nextZ)) this.position.z = nextZ;
    else this.velocity.z = 0;

    // Ground & Chakra Water-Walking adherence
    const wasOnWater = this.onWater;
    this.onWater = this.isInCanalWater(this.position.x, this.position.z);
    if (this.onWater && !wasOnWater && !this.didWaterWalk) {
      this.didWaterWalk = true;
      this.ryo += 100;
      this.audio?.playChime();
      this.callbacks.onToast?.('💧 CHAKRA ĐI TRÊN NƯỚC! Naruto đang vận chakra lướt trên mặt kênh Làng Lá! (+100 Ryo)');
    }
    this.waterWalkIntensity += ((this.onWater && this.grounded ? 1 : 0) - this.waterWalkIntensity) * (1 - Math.exp(-10 * dt));
    SHARED_SHADER_UNIFORMS.uWaterWalk.value = this.waterWalkIntensity;

    const groundY = this.sampleGroundHeight(this.position.x, this.position.z);
    if (!this.grounded) {
      this.velocity.y -= this.gravity * dt;
      this.position.y += this.velocity.y * dt;
      if (this.position.y <= groundY) {
        const impact = -this.velocity.y;
        this.position.y = groundY;
        this.velocity.y = 0;
        this.grounded = true;
        this.jumpsUsed = 0;
        if (impact > 7.5 && Math.hypot(this.velocity.x, this.velocity.z) < 1.5) {
          this._startAction('Land', 0.28);
        }
        this.vfx?.spawnFootstepDust(this.position.x, groundY, this.position.z, 1.05, this.onWater);
        this.audio?.playFootstep(true, this.onWater);
      }
    } else {
      this.position.y += (groundY - this.position.y) * Math.min(1, dt * 22);
      this.coyoteTimer = 0.12;
    }

    // Landmark discovery
    if (this.nav?.landmarks) {
      for (const lm of this.nav.landmarks) {
        if (this.discoveredLandmarks.has(lm.id)) continue;
        const dx = this.position.x - lm.pos[0];
        const dz = this.position.z - lm.pos[2];
        if (dx * dx + dz * dz <= lm.radius * lm.radius) {
          this.discoveredLandmarks.add(lm.id);
          this.ryo += 100;
          this.audio?.playChime();
          this.callbacks.onLandmarkDiscovered?.(lm);
        }
      }
    }

    // Dynamic Living Shadow Clones — they run, jog & idle smoothly with Naruto in flanking formation!
    for (let i = this.clones.length - 1; i >= 0; i--) {
      const c = this.clones[i];
      c.life -= dt;
      if (c.life <= 0) {
        this.vfx?.spawnSmokePoof(c.obj.position.x, c.obj.position.y, c.obj.position.z);
        this.scene.remove(c.obj);
        c.mixer.stopAllAction();
        this.clones.splice(i, 1);
        continue;
      }
      const rx = Math.cos(this.yaw) * c.side * 1.55 - Math.sin(this.yaw) * 1.05;
      const rz = -Math.sin(this.yaw) * c.side * 1.55 - Math.cos(this.yaw) * 1.05;
      const tx = this.position.x + rx;
      const tz = this.position.z + rz;
      const ty = this.sampleGroundHeight(tx, tz);
      c.prevPos.copy(c.obj.position);
      c.obj.position.lerp(_vCamTarget.set(tx, ty, tz), 1 - Math.exp(-dt * 5.2));
      const cSpeed = c.obj.position.distanceTo(c.prevPos) / Math.max(0.001, dt);
      const desiredClip = cSpeed > 5.4 ? 'Run' : (cSpeed > 2.2 ? 'Jog' : (cSpeed > 0.35 ? 'Walk' : 'Guard'));
      if (desiredClip !== c.activeClip && c.clipMap.has(desiredClip)) {
        const prevA = c.clipMap.get(c.activeClip);
        const nextA = c.clipMap.get(desiredClip);
        if (prevA) prevA.fadeOut(0.16);
        nextA.reset().fadeIn(0.16).play();
        c.activeClip = desiredClip;
      }
      c.obj.rotation.y = this.yaw;
      c.mixer.update(dt);
    }

    const planarSpeed = Math.hypot(this.velocity.x, this.velocity.z);
    this.smoothedSpeed += (planarSpeed - this.smoothedSpeed) * (1 - Math.exp(-15 * dt));

    if (!this.actionState) {
      if (!this.grounded) {
        if (this.velocity.y < -1.5) this._crossFadeTo('Fall', 0.14);
      } else if (isGuarding) {
        this._crossFadeTo('Guard', 0.12);
      } else if (this.smoothedSpeed < 0.28) {
        this._crossFadeTo('Idle', 0.18);
      } else if (this.smoothedSpeed < 3.1) {
        this._crossFadeTo('Walk', 0.16);
      } else if (this.smoothedSpeed < 6.2) {
        this._crossFadeTo('Jog', 0.15);
      } else {
        this._crossFadeTo('Run', 0.14);
      }
    }

    const active = this.actions.get(this.activeClipName);
    if (active) {
      if (this.activeClipName === 'Walk') active.timeScale = clamp(this.smoothedSpeed / this.walkSpeed, 0.55, 1.35);
      else if (this.activeClipName === 'Jog') active.timeScale = clamp(this.smoothedSpeed / this.jogSpeed, 0.72, 1.32);
      else if (this.activeClipName === 'Run') active.timeScale = clamp(this.smoothedSpeed / this.sprintSpeed, 0.78, 1.25);
      else active.timeScale = 1.0;
    }

    if (this.grounded && this.smoothedSpeed > 0.65 && !this.actionState) {
      const prevStep = Math.floor(this.stepPhase);
      this.stepPhase += dt * (this.smoothedSpeed * 0.52);
      if (Math.floor(this.stepPhase) !== prevStep) {
        const isSprint = this.smoothedSpeed > 6.0;
        this.vfx?.spawnFootstepDust(this.position.x, this.position.y, this.position.z, isSprint ? 0.80 : 0.44, this.onWater);
        this.audio?.playFootstep(isSprint, this.onWater);
      }
    }
  }

  renderUpdate(dt, nearbyNpcPos = null) {
    if (!this.enabled) return;
    this.elapsed += dt;
    this._syncTransform();

    if (this.mixer) this.mixer.update(dt);

    const accel = clamp((this.smoothedSpeed - this.prevSpeed) / Math.max(0.005, dt), -18, 18);
    this.prevSpeed = this.smoothedSpeed;
    const moveMask = this.actionState ? 0 : clamp(this.smoothedSpeed / 5.5, 0, 1);

    const targetBank = clamp(-this.yawRate * 0.055 * moveMask, -0.22, 0.22);
    const targetPitch = clamp(accel * 0.010 * moveMask, -0.10, 0.10);
    this.smoothedBank += (targetBank - this.smoothedBank) * (1 - Math.exp(-9 * dt));
    this.smoothedPitch += (targetPitch - this.smoothedPitch) * (1 - Math.exp(-8 * dt));
    this.visualPivot.rotation.set(this.smoothedPitch, 0, this.smoothedBank);

    // Dynamic Head & UpperChest Look-At IK
    let targetLookYaw = 0, targetLookPitch = 0;
    if (nearbyNpcPos && !this.actionState) {
      _vLookLocal.copy(nearbyNpcPos);
      this.root.worldToLocal(_vLookLocal);
      if (_vLookLocal.z > -0.25 && _vLookLocal.lengthSq() < 36) {
        targetLookYaw = clamp(Math.atan2(_vLookLocal.x, Math.max(0.4, _vLookLocal.z)), -0.68, 0.68);
        targetLookPitch = clamp(-(_vLookLocal.y - 1.45) * 0.14, -0.22, 0.22);
      }
    } else if (!this.actionState && this.smoothedSpeed < 0.25) {
      targetLookYaw = Math.sin(this.elapsed * 0.62) * 0.16;
      targetLookPitch = Math.sin(this.elapsed * 0.44) * 0.05;
    }
    this.lookYaw += (targetLookYaw - this.lookYaw) * (1 - Math.exp(-6.5 * dt));
    this.lookPitch += (targetLookPitch - this.lookPitch) * (1 - Math.exp(-6.5 * dt));

    if (this.bones.UpperChest) {
      _qLook.setFromAxisAngle(_vUp, this.lookYaw * 0.30);
      this.bones.UpperChest.quaternion.premultiply(_qLook);
    }
    if (this.bones.Head) {
      _qLook.setFromAxisAngle(_vUp, this.lookYaw * 0.68);
      _qPitch.setFromAxisAngle(_vRight, this.lookPitch);
      this.bones.Head.quaternion.premultiply(_qLook).premultiply(_qPitch);
    }

    // Real-time Spring-Damper Secondary Physics
    const speed01 = clamp(this.smoothedSpeed / this.sprintSpeed, 0, 1);
    for (let i = 0; i < this.springBones.length; i++) {
      const sb = this.springBones[i];
      const sp = sb.spec;
      const flutter = Math.sin(this.elapsed * (3.4 + sp.wind * 1.4) + sb.phase) * 0.18 * sp.wind
                    + Math.cos(this.elapsed * 5.8 + sb.phase * 1.5) * 0.07 * sp.wind;
      const tx = -this.yawRate * 0.09 + flutter * 0.65;
      const ty = clamp(-this.velocity.y * 0.06, -0.35, 0.45);
      const tz = -this.smoothedSpeed * 0.085 - 0.12 * sp.wind * (1 + speed01 * 1.5) + flutter * 0.4;
      const alpha = 1 - Math.exp(-sp.stiff * dt);
      sb.drag.x += (tx - sb.drag.x) * alpha;
      sb.drag.y += (ty - sb.drag.y) * alpha;
      sb.drag.z += (tz - sb.drag.z) * alpha;

      const sign = sp.upward ? -1 : 1;
      const maxRad = (sp.maxDeg * Math.PI) / 180;
      const rx = clamp((-sb.drag.z * 0.58 - sb.drag.y * 0.38) * sign, -maxRad, maxRad);
      const rz = clamp(sb.drag.x * 0.48 * sign, -maxRad, maxRad);
      _qSpring.setFromAxisAngle(_vRight, rx);
      _qBank.setFromAxisAngle(_vFwd, rz);
      sb.bone.quaternion.multiply(_qSpring).multiply(_qBank);
    }

    // Procedural Facial Life: Eye Blinking + Smile + Battle Shout
    if (this.faceMesh?.morphTargetInfluences) {
      this.blinkTimer -= dt;
      if (this.blinkTimer <= 0) {
        this.blinkPhase = 0.18;
        this.blinkTimer = 2.4 + Math.random() * 2.8;
      }
      let blinkVal = 0;
      if (this.blinkPhase > 0) {
        this.blinkPhase = Math.max(0, this.blinkPhase - dt);
        blinkVal = Math.sin((this.blinkPhase / 0.18) * Math.PI);
      }
      if (this.shoutTimer > 0) this.shoutTimer = Math.max(0, this.shoutTimer - dt);
      const shoutW = this.shoutTimer > 0 ? Math.sin(clamp(this.shoutTimer / 0.85, 0, 1) * Math.PI) : 0;
      const targetSmile = this.shoutTimer > 0 ? 0 : (this.smoothedSpeed < 0.4 ? 0.32 : 0.12);
      this.smileWeight += (targetSmile - this.smileWeight) * (1 - Math.exp(-4.5 * dt));

      const setMorph = (k, val) => {
        const idx = this.morphDict[k];
        if (idx !== undefined) this.faceMesh.morphTargetInfluences[idx] = clamp(val, 0, 1);
      };
      setMorph('Blink', blinkVal);
      setMorph('Smile', this.smileWeight);
      setMorph('Angry', shoutW * 0.82);
      setMorph('Talk', shoutW * 0.72);
    }

    // Track Rasengan VFX sphere on RightHand bone!
    const rasActive = this.actionState === 'Rasengan';
    const targetRas = rasActive ? 1.0 : 0.0;
    this.rasenganIntensity += (targetRas - this.rasenganIntensity) * (1 - Math.exp(-(rasActive ? 14 : 18) * dt));
    if (this.vfx) {
      if (this.rasenganIntensity > 0.02 && this.bones.RightHand) {
        this.bones.RightHand.getWorldPosition(_vHandWorld);
        _vHandWorld.x += Math.sin(this.yaw) * 0.22;
        _vHandWorld.z += Math.cos(this.yaw) * 0.22;
        _vHandWorld.y += 0.06;
        this.vfx.setRasenganState(true, _vHandWorld, this.rasenganIntensity);
      } else {
        this.vfx.setRasenganState(false, null, 0);
      }
    }

    // Smooth Spring-Follow Third-Person Camera + Dynamic Sprint FOV!
    const targetFov = 45 + speed01 * 7.5 + (this.dashTimer > 0 ? 5.0 : 0);
    if (Math.abs(this.camera.fov - targetFov) > 0.05) {
      this.camera.fov += (targetFov - this.camera.fov) * (1 - Math.exp(-7 * dt));
      this.camera.updateProjectionMatrix();
    }

    const sinY = Math.sin(this.camYaw), cosY = Math.cos(this.camYaw);
    const cosP = Math.cos(this.camPitch), sinP = Math.sin(this.camPitch);
    _vCamTarget.set(this.position.x, this.position.y + 1.42, this.position.z);
    _vCamDesired.set(
      _vCamTarget.x - sinY * cosP * this.camDist,
      _vCamTarget.y + sinP * this.camDist + 0.25,
      _vCamTarget.z - cosY * cosP * this.camDist
    );
    const camFloor = this.sampleGroundHeight(_vCamDesired.x, _vCamDesired.z) + 0.45;
    if (_vCamDesired.y < camFloor) _vCamDesired.y = camFloor;

    const camAlpha = 1 - Math.exp(-10.5 * dt);
    this.camCurrentPos.lerp(_vCamDesired, camAlpha);
    this.camCurrentTarget.lerp(_vCamTarget, 1 - Math.exp(-14 * dt));
    this.camera.position.copy(this.camCurrentPos);
    this.camera.lookAt(this.camCurrentTarget);
  }

  _syncTransform() {
    this.root.position.copy(this.position);
    this.root.rotation.y = this.yaw;
    SHARED_SHADER_UNIFORMS.uPlayerPos.value.set(this.position.x, this.position.y, this.position.z, 1.0);
  }

  getTelemetry() {
    return {
      pos: this.position,
      yaw: this.yaw,
      speed: this.smoothedSpeed,
      state: this.onWater && this.grounded ? `WaterWalk (${this.activeClipName})` : (this.actionState || this.activeClipName || 'Idle'),
      hp: Math.round(this.hp),
      maxHp: this.maxHp,
      chakra: Math.round(this.chakra),
      maxChakra: this.maxChakra,
      stamina: Math.round(this.stamina),
      ryo: this.ryo,
      ramenBowls: this.ramenBowls,
      discoveredCount: this.discoveredLandmarks.size,
      totalLandmarks: this.nav?.landmarks?.length || 7,
      team7Count: this.team7Met.size,
      ateIchiraku: this.ateIchiraku,
      didWaterWalk: this.didWaterWalk,
      jutsuCount: this.usedJutsu.size,
    };
  }
}
