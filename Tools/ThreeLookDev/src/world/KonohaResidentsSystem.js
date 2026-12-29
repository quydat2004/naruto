import * as THREE from 'three';
import { prepareLookDevAsset, applyRenderMode } from '../shaders/AnimeCelEnhancer.js';

const _vFrom = new THREE.Vector3();
const _vTo = new THREE.Vector3();
const _vDelta = new THREE.Vector3();
const _vDir = new THREE.Vector3();
const _vUp = new THREE.Vector3(0, 1, 0);
const _vRight = new THREE.Vector3(1, 0, 0);
const _vPole = new THREE.Vector3();
const _vElbow = new THREE.Vector3();
const _vLocalPlayer = new THREE.Vector3();
const _vTmp1 = new THREE.Vector3();
const _vTmp2 = new THREE.Vector3();
const _vTmp3 = new THREE.Vector3();
const _vTmp4 = new THREE.Vector3();
const _vTmp5 = new THREE.Vector3();
const _vTmp6 = new THREE.Vector3();
const _qTmp = new THREE.Quaternion();
const _qLookY = new THREE.Quaternion();
const _qLookP = new THREE.Quaternion();
const _mLook = new THREE.Matrix4();
const _dummy = new THREE.Object3D();

function clamp(v, lo, hi) { return v < lo ? lo : (v > hi ? hi : v); }
function smoothstep(a, b, x) {
  const t = clamp((x - a) / Math.max(1e-5, b - a), 0, 1);
  return t * t * (3 - 2 * t);
}
function pulse(f, a, b, c, d) {
  return smoothstep(a, b, f) * (1 - smoothstep(c, d, f));
}

function linkSegment(part, from, to, restLength) {
  _vDelta.subVectors(to, from);
  const len = Math.max(0.01, _vDelta.length());
  part.position.copy(from);
  _vDir.copy(_vDelta).divideScalar(len);
  part.quaternion.setFromUnitVectors(_vUp, _vDir);
  part.scale.set(1, len / restLength, 1);
}

function solveArmIK(upper, lower, hand, shoulder, grip, sideSign) {
  _vDelta.subVectors(grip, shoulder);
  const distSq = _vDelta.lengthSq();
  _vPole.set(sideSign * 0.52, -1.0, -0.46);
  const proj = _vPole.dot(_vDelta) / Math.max(1e-5, distSq);
  _vPole.addScaledVector(_vDelta, -proj).normalize();
  const bend = Math.sqrt(Math.max(0.0005, 0.28 * 0.28 - distSq * 0.25));
  _vElbow.copy(shoulder).addScaledVector(_vDelta, 0.49).addScaledVector(_vPole, bend);
  linkSegment(upper, shoulder, _vElbow, 0.235);
  linkSegment(lower, _vElbow, grip, 0.274);
  hand.position.copy(grip);
  _mLook.lookAt(_vElbow, grip, _vUp);
  hand.quaternion.setFromRotationMatrix(_mLook);
}

/**
 * Living Konoha Population System (Zero-GC + Instanced Fruit Market + Full Rigged Team 7 Companions!):
 *   1. Team 7 Heroes (65-bone Blender rigs with AnimationMixer, Head Look-At IK, blinking & interactive buffs!):
 *        - Hatake Kakashi (181cm) near Vermilion Bridge North Approach
 *        - Haruno Sakura (161cm) near Hokage Plaza Sakura Trees (heals HP & Chakra!)
 *        - Uchiha Sasuke (168cm) at Hokage Plaza East Vantage (rival banter & Guard stance!)
 *   2. Ichiraku Ramen Crew: Chú Teuchi (fixed non-blocking ladle!), Chị Ayame, 2 Seated Diners
 *   3. Instanced Fruit Market Stand + Vendor & Shopper (6 draw calls instead of 60!)
 *   4. 5 Strolling Konoha Villagers along Main Avenue, Bridge & Hokage Plaza!
 */
export class KonohaResidentsSystem {
  constructor(scene, sampleHeightFn) {
    this.scene = scene;
    this.sampleHeight = sampleHeightFn || (() => 0.8);
    this.root = new THREE.Group();
    this.root.name = 'KonohaLivingResidents';
    this.root.userData.isCustomEnv = true;
    this.scene.add(this.root);

    this.parts = new Map();
    this.residents = [];
    this.team7 = [];
    this.team7Prepared = [];
    this.sharedMat = null;
    this.loaded = false;
  }

  initFromGLTF(gltfScene) {
    this.parts.clear();
    this.sharedMat = new THREE.MeshStandardMaterial({
      color: 0xffffff,
      vertexColors: true,
      roughness: 0.78,
      metalness: 0.02,
      envMapIntensity: 0.26,
    });

    gltfScene.traverse((obj) => {
      if (obj.isMesh && obj.geometry) {
        const cleanName = obj.name.replace(/\.\d+$/, '');
        if (!this.parts.has(cleanName)) {
          this.parts.set(cleanName, obj.geometry);
        }
      }
    });

    this._spawnIchirakuCrew();
    this._spawnFruitMarketCrew();
    this._spawnStrollingVillagers();
    this.loaded = true;
  }

  /**
   * Attaches 6 ultra-detailed rigged Blender Konoha Icons (Kakashi, Sakura, Sasuke, Hinata, Iruka, Jiraiya)
   * across iconic village locations with AnimationMixer, Head Look-At IK, blinking & interactive dialogues!
   */
  addTeam7Companions(gltfMap, maxAniso, gradientMap, renderMode = 'hybrid', showOutlines = true) {
    const specs = [
      {
        id: 'Iruka',
        displayName: 'Thầy Umino Iruka (Học Viện Ninja)',
        x: -4.2, z: 124.5, yaw: 0.72,
        interactType: 'team7_iruka',
        defaultClip: 'Idle',
        greetClip: 'Special',
        greeting: 'Naruto! Hôm nay tan học sớm, lát nữa thầy mời em một bát Ramen Ichiraku ăn cho đã nhé!',
      },
      {
        id: 'Hinata',
        displayName: 'Hyuga Hinata (Làng Lá)',
        x: -4.6, z: 84.0, yaw: 0.85,
        interactType: 'team7_hinata',
        defaultClip: 'Idle',
        greetClip: 'Special',
        greeting: 'N-Naruto-kun! Cậu đang đi dạo quanh Làng Lá sao... Cố lên nhé, tớ luôn cổ vũ cho cậu!',
      },
      {
        id: 'Kakashi',
        displayName: 'Thầy Hatake Kakashi (Đội 7)',
        x: -4.2, z: 31.8, yaw: 0.55,
        interactType: 'team7_kakashi',
        defaultClip: 'Idle',
        greetClip: 'Special',
        greeting: 'Yo, Naruto! Thử nhảy xuống kênh Làng Lá vận Chakra đi trên mặt nước xem trình độ tới đâu rồi nào!',
      },
      {
        id: 'Jiraiya',
        displayName: 'Tiên Nhân Cóc Jiraiya (Sư Phụ)',
        x: 4.3, z: 31.2, yaw: -0.58,
        interactType: 'team7_jiraiya',
        defaultClip: 'Idle',
        greetClip: 'Special',
        greeting: 'Hahaha! Nhóc Naruto đấy à! Bấm [E] cho ta xem quả Rasengan xoáy mạnh đến mức nào đi nào!',
      },
      {
        id: 'Sakura',
        displayName: 'Haruno Sakura (Đội 7)',
        x: -3.4, z: 0.6, yaw: 0.38,
        interactType: 'team7_sakura',
        defaultClip: 'Idle',
        greetClip: 'Special',
        greeting: 'Naruto! Chạy khắp làng có mệt không? Để tớ dùng Y Thuật hồi đầy 100% HP và Chakra cho cậu nhé!',
      },
      {
        id: 'Sasuke',
        displayName: 'Uchiha Sasuke (Đội 7)',
        x: 3.6, z: -0.2, yaw: -0.45,
        interactType: 'team7_sasuke',
        defaultClip: 'Idle',
        greetClip: 'Special',
        greeting: 'Hừm... Đừng chỉ lo ăn mì Ichiraku đấy, đồ ngốc. Nhìn lên 7 bức tượng Hokage đi — ta sẽ không thua ngươi đâu!',
      },
    ];

    for (const sp of specs) {
      const gltf = gltfMap[sp.id];
      if (!gltf?.scene) continue;
      const g = new THREE.Group();
      g.name = `Team7_${sp.id}`;
      const gy = this.sampleHeight(sp.x, sp.z);
      g.position.set(sp.x, gy, sp.z);
      g.rotation.y = sp.yaw;
      g.add(gltf.scene);
      this.root.add(g);

      const prep = prepareLookDevAsset(gltf.scene, maxAniso, gradientMap, { allowOutlines: true });
      applyRenderMode(prep, renderMode, showOutlines, 1.0, 1.0);
      this.team7Prepared.push(prep);

      const bones = {};
      let faceMesh = null;
      gltf.scene.traverse((o) => {
        if (o.isBone) bones[o.name] = o;
        if (o.isMesh && /face/i.test(o.name) && o.morphTargetDictionary) faceMesh = o;
      });

      const mixer = new THREE.AnimationMixer(gltf.scene);
      const actions = new Map();
      for (const clip of gltf.animations || []) {
        const act = mixer.clipAction(clip);
        if (!['Idle', 'Walk', 'Jog', 'Guard'].includes(clip.name)) {
          act.setLoop(THREE.LoopOnce, 1);
          act.clampWhenFinished = true;
        }
        actions.set(clip.name, act);
      }
      const idleAct = actions.get(sp.defaultClip) || actions.values().next().value;
      if (idleAct) idleAct.play();

      this.team7.push({
        ...sp,
        group: g,
        prep,
        bones,
        faceMesh,
        mixer,
        actions,
        activeClip: sp.defaultClip,
        greetTimer: 0,
        lookYaw: 0,
        lookPitch: 0,
        blinkTimer: 1.8 + Math.random() * 2.5,
        blinkPhase: 0,
        met: false,
      });
    }
  }

  applyRenderModeToTeam7(mode, showOutlines, outlineScale = 1.0, normalScale = 1.0) {
    for (const prep of this.team7Prepared) {
      applyRenderMode(prep, mode, showOutlines, outlineScale, normalScale);
    }
  }

  triggerTeam7Greet(comp) {
    if (!comp || !comp.actions) return;
    comp.met = true;
    comp.greetTimer = 2.4;
    const next = comp.actions.get(comp.greetClip);
    const prev = comp.actions.get(comp.activeClip);
    if (next && next !== prev) {
      if (prev) prev.fadeOut(0.18);
      next.reset().fadeIn(0.18).play();
      comp.activeClip = comp.greetClip;
    }
  }

  _makePart(id, parent, x = 0, y = 0, z = 0) {
    const geo = this.parts.get(id);
    const mesh = geo ? new THREE.Mesh(geo, this.sharedMat) : new THREE.Object3D();
    mesh.name = id;
    mesh.position.set(x, y, z);
    if (mesh.isMesh) {
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      mesh.userData.isCustomEnv = true;
    }
    parent.add(mesh);
    return mesh;
  }

  _createResident(cfg) {
    const g = new THREE.Group();
    g.name = `NPC_${cfg.id}`;
    g.position.set(cfg.x, cfg.y, cfg.z);
    g.rotation.y = cfg.yaw || 0;
    this.root.add(g);

    const role = cfg.role;
    const seated = !!cfg.seated;
    const hipY = seated ? 0.56 : 0.79;
    const rig = new THREE.Group();
    rig.position.y = hipY;
    g.add(rig);

    const body = this._makePart(`${role}Body`, rig);
    const head = this._makePart(`${role}Head`, rig, 0, 0.494, 0.016);
    const eyes = this._makePart('Eyes', head, 0, 0.128, 0);
    const mouth = this._makePart('Mouth', head, 0, 0.057, 0.12);

    const upper = [], lower = [], hand = [];
    const thigh = [], shin = [], foot = [];
    for (let i = 0; i < 2; i++) {
      const s = i === 0 ? -1 : 1;
      upper.push(this._makePart(`${role}Sleeve`, rig));
      lower.push(this._makePart('Forearm', rig));
      hand.push(this._makePart('Grip', rig));
      thigh.push(this._makePart('Thigh', rig));
      shin.push(this._makePart('Shin', rig));
      const f = this._makePart('Sandal', rig);
      foot.push(f);

      const hip = _vFrom.set(s * 0.088, 0, 0);
      const knee = _vTo.set(s * (seated ? 0.120 : 0.11), seated ? -0.036 : -0.36, seated ? 0.335 : 0.04);
      const ankle = _vElbow.set(s * (seated ? 0.128 : 0.115), seated ? -0.440 : -0.73, seated ? 0.220 : s * 0.03);
      linkSegment(thigh[i], hip, knee, 0.403);
      linkSegment(shin[i], knee, ankle, 0.38);
      f.position.copy(ankle);
      f.rotation.set(seated ? 0.18 : 0, s * 0.18, 0);
    }

    let tool = null, noodles = null, broth = null, ramen = null;
    if (seated) {
      ramen = this._makePart('Ramen', rig, 0.02, 0.18, 0.54);
      noodles = this._makePart('Noodles', rig);
      tool = this._makePart('Chopsticks', rig);
    } else if (role === 'Chef') {
      tool = this._makePart('Ladle', rig);
      ramen = this._makePart('Ramen', rig, 0.04, 0.18, 0.48);
      broth = this._makePart('Broth', rig);
    } else if (role === 'Tea') {
      tool = this._makePart('Towel', rig);
    } else if (cfg.stationaryProp) {
      tool = this._makePart(cfg.stationaryProp, rig);
    }

    const res = {
      ...cfg,
      group: g, rig, body, head, eyes, mouth,
      upper, lower, hand, thigh, shin, foot,
      tool, noodles, broth, ramen,
      time: cfg.phase || 0,
      interval: role === 'Chef' ? 6.4 : (seated ? 5.8 : 5.0),
      look: 0, turn: 0, greet: 0, walkT: cfg.phase || 0,
    };
    this.residents.push(res);
    return res;
  }

  _spawnIchirakuCrew() {
    const gy = this.sampleHeight(11.0, 35.8);
    // Chú Teuchi & Chị Ayame behind the Ichiraku Ramen counter facing south (+Z toward Naruto!)
    this._createResident({
      id: 'Teuchi',
      displayName: 'Chú Teuchi (Bếp trưởng Ichiraku)',
      role: 'Chef',
      x: 11.45, y: gy + 0.02, z: 33.42,
      yaw: 0, phase: 0.2,
      interactType: 'ramen',
      greeting: 'Chào Naruto! Vào làm một bát Miso Chashu nóng hổi nghi ngút khói nào cháu trai!',
    });
    this._createResident({
      id: 'Ayame',
      displayName: 'Chị Ayame (Quán Mì Ichiraku)',
      role: 'Tea',
      x: 13.05, y: gy + 0.02, z: 33.48,
      yaw: -0.15, phase: 1.6,
      interactType: 'ramen',
      greeting: 'Naruto đến chơi à? Hôm nay nước dùng hầm xương thơm lừng luôn đấy!',
    });
    // 2 Seated Diners aligned cleanly on the wooden ramen stools!
    this._createResident({
      id: 'DinerBlue',
      displayName: 'Thực khách Ichiraku',
      role: 'Blue',
      seated: true,
      x: 9.72, y: gy + 0.02, z: 34.92,
      yaw: Math.PI, phase: 0.7,
      interactType: 'chat',
      greeting: 'Mì ramen ở Ichiraku lúc nào cũng ngon số một Làng Lá!',
    });
    this._createResident({
      id: 'DinerRose',
      displayName: 'Thực khách Ichiraku',
      role: 'Rose',
      seated: true,
      x: 12.18, y: gy + 0.02, z: 34.92,
      yaw: Math.PI, phase: 3.1,
      interactType: 'chat',
      greeting: 'Chiều nay nắng vàng Konoha đẹp quá, đi dạo quanh cầu đỏ mát thật đấy.',
    });
  }

  _spawnFruitMarketCrew() {
    const gy = this.sampleHeight(5.5, 118.0);
    const stand = new THREE.Group();
    stand.position.set(5.55, gy, 118.0);
    stand.rotation.y = -Math.PI / 2;
    this.root.add(stand);

    // Instanced Fruit Market Props -> 8 draw calls total instead of 55!
    const addInstanced = (partName, transforms) => {
      const geo = this.parts.get(partName);
      if (!geo || transforms.length === 0) return;
      const inst = new THREE.InstancedMesh(geo, this.sharedMat, transforms.length);
      inst.castShadow = true;
      inst.receiveShadow = true;
      inst.userData.isCustomEnv = true;
      transforms.forEach(([x, y, z, sx, sy, sz], i) => {
        _dummy.position.set(x, y, z);
        _dummy.rotation.set(0, 0, 0);
        _dummy.scale.set(sx ?? 1, sy ?? 1, sz ?? 1);
        _dummy.updateMatrix();
        inst.setMatrixAt(i, _dummy.matrix);
      });
      inst.instanceMatrix.needsUpdate = true;
      stand.add(inst);
    };

    addInstanced('Timber0', [[0, 0.43, 0, 2.10, 0.86, 0.60]]);
    addInstanced('Timber1', [[0, 0.86, 0, 2.26, 0.13, 0.69]]);
    addInstanced('Timber2', [[-1.06, 1.18, 0.28, 0.08, 2.32, 0.08], [1.06, 1.18, 0.28, 0.08, 2.32, 0.08]]);
    const t3 = [], t4 = [];
    for (let i = -4; i <= 4; i++) {
      (i % 2 === 0 ? t3 : t4).push([i * 0.26, 2.32, 0, 0.26, 0.06, 1.48]);
    }
    addInstanced('Timber3', t3);
    addInstanced('Timber4', t4);

    const apples = [], pears = [], citrus = [];
    for (let sec = -1; sec <= 1; sec++) {
      const arr = sec === 0 ? apples : (sec < 0 ? pears : citrus);
      for (let i = 0; i < 4; i++) {
        for (let j = -1; j <= 1; j++) {
          arr.push([sec * 0.66 + (i - 1.5) * 0.15, 0.99, j * 0.15, 1, 1, 1]);
        }
      }
    }
    addInstanced('Apple', apples);
    addInstanced('Pear', pears);
    addInstanced('Citrus', citrus);

    this._createResident({
      id: 'FruitVendor',
      displayName: 'Bác bán trái cây Konoha',
      role: 'Vendor',
      x: 6.18, y: gy, z: 118.35,
      yaw: -Math.PI / 2, phase: 0.4,
      stationaryProp: 'Apple',
      interactType: 'chat',
      greeting: 'Táo tươi vườn Làng Lá đây Naruto ơi! Cháu đang đi tuần quanh làng à?',
    });
    this._createResident({
      id: 'FruitBuyer',
      displayName: 'Khách mua trái cây',
      role: 'Buyer',
      x: 4.82, y: gy, z: 117.65,
      yaw: Math.PI / 2, phase: 2.2,
      stationaryProp: 'Apple',
      interactType: 'chat',
      greeting: 'Mấy quả lê hôm nay thơm quá! Cẩn thận chạy nhanh va trúng sạp nhé Naruto!',
    });
  }

  _spawnStrollingVillagers() {
    const routes = [
      {
        id: 'Stroll_AvenueWest',
        displayName: 'Cư dân Đại Lộ Konoha',
        role: 'Blue', speed: 1.32, phase: 0.0,
        greeting: 'Chào Naruto! Hôm nay thầy Kakashi và Sakura đang đợi cậu ở phía Quảng trường đấy!',
        waypoints: [[-3.6, 128], [-3.8, 96], [-3.5, 68], [-3.8, 96]],
      },
      {
        id: 'Stroll_AvenueEast',
        displayName: 'Thiếu nữ Làng Lá',
        role: 'Rose', speed: 1.24, phase: 1.8,
        greeting: 'Cánh hoa anh đào bay khắp phố đẹp quá phải không Naruto?',
        waypoints: [[3.6, 106], [3.8, 72], [3.4, 104]],
      },
      {
        id: 'Stroll_Bridge',
        displayName: 'Nhẫn giả tuần tra Cầu Đỏ',
        role: 'Buyer', speed: 1.38, phase: 0.9,
        greeting: 'Đứng trên Cầu Đỏ ngắm dòng kênh xanh Làng Lá thật yên bình!',
        waypoints: [[-2.0, 58], [-2.0, 38], [2.0, 38], [2.0, 58]],
      },
      {
        id: 'Stroll_PlazaWest',
        displayName: 'Học viên Học Viện Ninja',
        role: 'Tea', speed: 1.28, phase: 2.5,
        greeting: 'Anh Naruto! Em cũng muốn học Rasengan và Ảnh Phân Thân ngầu như anh!',
        waypoints: [[-10.5, 10], [-7.5, -5], [-12.0, -7], [-10.5, 10]],
      },
      {
        id: 'Stroll_PlazaEast',
        displayName: 'Trưởng lão Làng Lá',
        role: 'Vendor', speed: 1.12, phase: 3.7,
        greeting: 'Nhìn 7 bức tượng Hokage uy nghiêm kia, cháu hãy bảo vệ Làng Lá nhé Naruto!',
        waypoints: [[10.5, 10], [8.5, -5], [12.0, -4], [10.5, 10]],
      },
    ];

    for (const r of routes) {
      const [sx, sz] = r.waypoints[0];
      const sy = this.sampleHeight(sx, sz);
      this._createResident({
        ...r, x: sx, y: sy, z: sz, yaw: Math.PI,
        interactType: 'chat', wpIdx: 0, wpNext: 1, wpProg: 0,
      });
    }
  }

  findNearestInteractable(playerPos, maxDist = 5.4) {
    let best = null;
    let bestScore = maxDist;
    // Priority: Ichiraku Ramen counter chefs get slight priority when player is right at Ichiraku!
    for (const c of this.team7) {
      const d = Math.hypot(c.group.position.x - playerPos.x, c.group.position.z - playerPos.z);
      if (d < bestScore) { bestScore = d; best = c; }
    }
    for (const r of this.residents) {
      const d = Math.hypot(r.group.position.x - playerPos.x, r.group.position.z - playerPos.z);
      const eff = r.interactType === 'ramen' ? d - 1.65 : d;
      if (d <= maxDist && eff < bestScore) { bestScore = eff; best = r; }
    }
    return best;
  }

  update(dt, playerPos) {
    if (!this.loaded) return;

    // 1. Update Living Rigged Konoha Cast Icons (Distance LOD culling + Mixer + Head Look-At IK + Blinking!)
    for (const c of this.team7) {
      let playerDistSq = 0;
      if (playerPos) {
        const dx = c.group.position.x - playerPos.x;
        const dz = c.group.position.z - playerPos.z;
        playerDistSq = dx * dx + dz * dz;
      }
      // Performance optimization: skip skinning & draw calls for distant companions >68m away, fade outlines >28m
      const isVisible = !playerPos || playerDistSq < 68 * 68;
      c.group.visible = isVisible;
      if (!isVisible) continue;
      if (c.prep?.outlines) {
        const showNearOutlines = !playerPos || playerDistSq < 28 * 28;
        for (const o of c.prep.outlines) o.mesh.visible = showNearOutlines;
      }

      c.mixer.update(dt);
      if (c.greetTimer > 0) {
        c.greetTimer -= dt;
        if (c.greetTimer <= 0 && c.activeClip !== c.defaultClip) {
          const prev = c.actions.get(c.activeClip);
          const idle = c.actions.get(c.defaultClip);
          if (idle) {
            if (prev) prev.fadeOut(0.24);
            idle.reset().fadeIn(0.24).play();
            c.activeClip = c.defaultClip;
          }
        }
      }

      // Smooth Head & Chest Look-At IK toward Naruto when he walks nearby!
      let targetYaw = 0, targetPitch = 0;
      if (playerPos) {
        _vLocalPlayer.copy(playerPos);
        c.group.worldToLocal(_vLocalPlayer);
        const d2 = _vLocalPlayer.x * _vLocalPlayer.x + _vLocalPlayer.z * _vLocalPlayer.z;
        if (d2 < 49 && _vLocalPlayer.z > -1.0) {
          targetYaw = clamp(Math.atan2(_vLocalPlayer.x, Math.max(0.4, _vLocalPlayer.z)), -0.78, 0.78);
          targetPitch = clamp(-(_vLocalPlayer.y - 1.48) * 0.14, -0.22, 0.22);
        }
      }
      c.lookYaw += (targetYaw - c.lookYaw) * (1 - Math.exp(-6.5 * dt));
      c.lookPitch += (targetPitch - c.lookPitch) * (1 - Math.exp(-6.5 * dt));
      if (c.bones.UpperChest) {
        _qLookY.setFromAxisAngle(_vUp, c.lookYaw * 0.28);
        c.bones.UpperChest.quaternion.premultiply(_qLookY);
      }
      if (c.bones.Head) {
        _qLookY.setFromAxisAngle(_vUp, c.lookYaw * 0.70);
        _qLookP.setFromAxisAngle(_vRight, c.lookPitch);
        c.bones.Head.quaternion.premultiply(_qLookY).premultiply(_qLookP);
      }

      // Irregular organic eye blink morphs!
      if (c.faceMesh?.morphTargetInfluences) {
        c.blinkTimer -= dt;
        if (c.blinkTimer <= 0) {
          c.blinkPhase = 0.18;
          c.blinkTimer = 2.4 + Math.random() * 2.8;
        }
        let bVal = 0;
        if (c.blinkPhase > 0) {
          c.blinkPhase = Math.max(0, c.blinkPhase - dt);
          bVal = Math.sin((c.blinkPhase / 0.18) * Math.PI);
        }
        const bIdx = c.faceMesh.morphTargetDictionary?.Blink;
        if (bIdx !== undefined) c.faceMesh.morphTargetInfluences[bIdx] = bVal;
      }
    }

    // 2. Update Konoha Villagers (Zero-GC & Null-Safe for Studio Showcase!)
    for (let idx = 0; idx < this.residents.length; idx++) {
      const r = this.residents[idx];
      r.time += dt;
      const f = (r.time / r.interval) % 1.0;
      const wave = Math.sin(r.time * 2.15);

      const blinkCycle = Math.abs(((r.time + idx * 0.7) % (2.5 + 0.25 * r.interval)) - 1.3);
      r.eyes.scale.set(1, THREE.MathUtils.lerp(0.06, 1.0, smoothstep(0.014, 0.085, blinkCycle)), 1);

      let nearby = false;
      let targetTurn = 0;
      if (playerPos) {
        _vLocalPlayer.copy(playerPos);
        r.group.worldToLocal(_vLocalPlayer);
        const d2 = _vLocalPlayer.x * _vLocalPlayer.x + _vLocalPlayer.z * _vLocalPlayer.z;
        nearby = d2 < 20.25 && _vLocalPlayer.z > -1.2;
        if (nearby) {
          targetTurn = clamp(Math.atan2(_vLocalPlayer.x, Math.max(0.25, _vLocalPlayer.z)), -0.82, 0.82);
        }
      }
      if (nearby && r.look <= 0.05) r.greet = 1.0;
      r.greet = Math.max(0, r.greet - dt * 0.85);
      r.look = clamp(r.look + (nearby ? 1 : -1) * dt * 2.6, 0, 1);
      r.turn += (targetTurn - r.turn) * (1 - Math.exp(-dt * 6.5));
      const nod = Math.sin(Math.PI * r.greet);

      // A. Strolling Villagers
      if (r.waypoints && r.waypoints.length > 1) {
        const pausedToGreet = nearby && r.greet > 0.15;
        const speedScale = pausedToGreet ? 0.0 : 1.0;
        const p0 = r.waypoints[r.wpIdx];
        const p1 = r.waypoints[r.wpNext];
        const segLen = Math.max(0.1, Math.hypot(p1[0] - p0[0], p1[1] - p0[1]));
        r.wpProg += (r.speed * speedScale * dt) / segLen;
        if (r.wpProg >= 1.0) {
          r.wpProg -= 1.0;
          r.wpIdx = r.wpNext;
          r.wpNext = (r.wpNext + 1) % r.waypoints.length;
        }
        const a = r.waypoints[r.wpIdx], b = r.waypoints[r.wpNext];
        const wx = THREE.MathUtils.lerp(a[0], b[0], r.wpProg);
        const wz = THREE.MathUtils.lerp(a[1], b[1], r.wpProg);
        r.group.position.set(wx, this.sampleHeight(wx, wz), wz);

        const desiredYaw = pausedToGreet
          ? Math.atan2(playerPos.x - wx, playerPos.z - wz)
          : Math.atan2(b[0] - a[0], b[1] - a[1]);
        let diff = desiredYaw - r.group.rotation.y;
        while (diff > Math.PI) diff -= Math.PI * 2;
        while (diff < -Math.PI) diff += Math.PI * 2;
        r.group.rotation.y += diff * (1 - Math.exp(-dt * 6.5));

        r.walkT += dt * (pausedToGreet ? 0.0 : r.speed * 4.2);
        const stride = pausedToGreet ? 0.0 : 1.0;
        const c = Math.sin(r.walkT);
        const bob = Math.abs(Math.cos(r.walkT)) * 0.026 * stride;

        r.body.position.set(0, bob + 0.005 * wave, 0);
        r.body.rotation.set(0.06 * stride + nod * 0.10, -c * 0.09 * stride, c * 0.03 * stride);
        r.head.position.set(0, 0.494 + bob, 0.016);
        r.head.rotation.set(0.04 + nod * 0.16, r.turn * 0.85 + Math.sin(r.time * 0.8) * 0.08, 0.03 * wave);
        r.mouth.scale.set(1, 0.1 + 0.75 * r.greet * Math.abs(wave), 1);

        for (let i = 0; i < 2; i++) {
          const s = i === 0 ? -1 : 1;
          const ph = r.walkT + (i === 1 ? Math.PI : 0);
          const sw = Math.sin(ph) * stride;
          const lift = Math.max(0, Math.cos(ph)) * stride;
          const hip = _vFrom.set(s * 0.088, bob, 0);
          const knee = _vTo.set(s * 0.095, -0.35 + lift * 0.09 + bob, sw * 0.18 + 0.05);
          const ankle = _vElbow.set(s * 0.095, -0.73 + lift * 0.10, sw * 0.28);
          linkSegment(r.thigh[i], hip, knee, 0.403);
          linkSegment(r.shin[i], knee, ankle, 0.38);
          r.foot[i].position.copy(ankle);
          r.foot[i].rotation.set(-sw * 0.26, s * 0.08, 0);

          const sh = _vFrom.set(s * 0.165, 0.378 + bob, 0);
          if (i === 1 && pausedToGreet) {
            _vTo.set(0.26 + Math.sin(r.time * 9) * 0.06, 0.62, 0.24);
          } else {
            _vTo.set(s * 0.21, -0.02 + Math.abs(sw) * 0.05 + bob, -sw * 0.24 + 0.04);
          }
          solveArmIK(r.upper[i], r.lower[i], r.hand[i], sh, _vTo, s);
        }
        continue;
      }

      // B. Stationary Interactive Residents (Zero-GC scratch vectors + null-safe tool!)
      const bite = r.seated ? pulse(f, 0.22, 0.43, 0.58, 0.76) : 0;
      const glance = r.seated ? pulse(f, 0.72, 0.81, 0.92, 1.0) : r.look;
      const lean = ((r.seated ? 11 + 9 * bite : 5 + 2 * wave) + nod * 6) * (Math.PI / 180);
      const sway = r.role === 'Tea' ? 0.072 * Math.sin(r.time * 2.5) : 0.012 * wave;
      r.body.position.set(sway, 0.007 * wave, 0);
      r.body.rotation.set(lean, 0.05 * wave, -0.02 * wave);

      r.head.position.set(sway, 0.494 + 0.007 * wave, 0.025 + Math.sin(lean) * 0.22);
      const headPitch = (10 + 3 * wave + 9 * bite + nod * 10 - 11 * glance) * (Math.PI / 180);
      const headYaw = r.seated ? (r.role === 'Blue' ? 0.42 : -0.42) * glance : (r.turn + wave * 0.08);
      r.head.rotation.set(headPitch, headYaw, 0.03 * wave);

      const chew = r.seated ? pulse(f, 0.43, 0.49, 0.76, 0.81) * (0.6 + 0.4 * Math.sin(r.time * 16)) : r.greet * Math.abs(wave);
      r.mouth.scale.set(1, 0.09 + 0.88 * chew, 1);

      const shL = _vTmp1.set(sway - 0.165, 0.378, 0.03);
      const shR = _vTmp2.set(sway + 0.165, 0.378, 0.03);
      const leftGrip = _vTmp3.set(-0.21, 0.04 + 0.02 * wave, 0.18);
      const rightGrip = _vTmp4.set(0.21, 0.04 - 0.02 * wave, 0.18);

      if (r.seated && r.tool) {
        const lift = pulse(f, 0.17, 0.43, 0.56, 0.74);
        const swallow = smoothstep(0.42, 0.56, f);
        const bowlTop = _vTmp5.set(0.02, 0.28, 0.54);
        const tip = _vTmp6.set(0.01, r.head.position.y + 0.05, r.head.position.z + 0.14);
        tip.lerpVectors(bowlTop, tip, lift);
        tip.y += 0.038 * Math.sin(Math.PI * lift);
        _vDir.set(0.52, 0.58, -0.73).lerp(_vFrom.set(0.88, 0.05, 0.36), lift).normalize();
        r.tool.position.copy(tip);
        r.tool.quaternion.setFromUnitVectors(_vUp, _vDir);
        rightGrip.copy(tip).addScaledVector(_vDir, 0.155);
        leftGrip.set(-0.12, 0.24, 0.46);
        if (r.noodles) {
          const showNoodles = lift > 0.04 && swallow < 0.98;
          r.noodles.visible = showNoodles;
          if (showNoodles) {
            _vFrom.lerpVectors(bowlTop, tip, swallow);
            _vFrom.x += 0.012 * Math.sin(r.time * 10);
            linkSegment(r.noodles, _vFrom, tip, 1.0);
          }
        }
      } else if (r.role === 'Chef' && r.tool) {
        const pour = pulse(f, 0.46, 0.65, 0.76, 0.93);
        const raise = pulse(f, 0.38, 0.52, 0.90, 1.0);
        const angle = Math.min(f / 0.44, 1.0) * 4 * Math.PI;
        const pot = _vTmp5.set(0.36 + 0.065 * Math.cos(angle), 0.24, 0.44 + 0.065 * Math.sin(angle));
        const tip = _vTmp6.set(0.06, 0.31, 0.47).lerpVectors(pot, _vFrom.set(0.06, 0.31, 0.47), pour);
        tip.y += 0.070 * raise;
        _vDir.set(0.55 - 0.18 * pour, 0.56, -0.58).normalize();
        r.tool.position.copy(tip);
        const tilt = pulse(f, 0.65, 0.70, 0.75, 0.81);
        _qTmp.setFromAxisAngle(_vFrom.set(0, 0, 1), 0.58 * tilt);
        r.tool.quaternion.setFromUnitVectors(_vUp, _vDir).multiply(_qTmp);
        if (r.broth) {
          r.broth.visible = tilt > 0.08;
          if (r.broth.visible) {
            _vFrom.copy(tip).add(_vTo.set(-0.03, -0.025, 0));
            _vTo.set(_vFrom.x, 0.24, _vFrom.z);
            linkSegment(r.broth, _vFrom, _vTo, 1.0);
            r.broth.scale.x = tilt;
            r.broth.scale.z = tilt;
          }
        }
        rightGrip.copy(tip).addScaledVector(_vDir, 0.24);
        leftGrip.set(-0.18, 0.24, 0.44);
      } else if (r.role === 'Tea' && r.tool) {
        const scrub = 1 - pulse(f, 0.67, 0.76, 0.92, 1.0);
        rightGrip.set(0.11 + scrub * 0.20 * Math.sin(4 * Math.PI * f), 0.20, 0.39 + scrub * 0.08 * Math.sin(8 * Math.PI * f));
        r.tool.position.set(rightGrip.x, 0.16, rightGrip.z);
        r.tool.rotation.set(0, 0.28 * Math.sin(4 * Math.PI * f), 0);
        leftGrip.set(-0.22, 0.20, 0.34);
      } else if (r.tool) {
        const examine = pulse(f, 0.10, 0.34, 0.66, 0.92);
        const ex = r.role === 'Buyer' ? -0.05 : 0.07;
        r.tool.position.set(
          THREE.MathUtils.lerp(ex, 0.04, examine),
          THREE.MathUtils.lerp(0.24, 0.37 + 0.02 * wave, examine),
          THREE.MathUtils.lerp(0.48, 0.35, examine)
        );
        r.tool.rotation.set(0.2 * wave, 1.6 * Math.sin(Math.PI * f), 0);
        rightGrip.copy(r.tool.position).add(_vFrom.set(0.06, -0.035, -0.03));
        _vTmp5.copy(r.tool.position).add(_vFrom.set(-0.06, -0.03, -0.02));
        leftGrip.set(-0.20, 0.22, 0.36).lerp(_vTmp5, examine);
      } else {
        // Standing unarmed villager in Studio Showcase: relaxed waving idle!
        leftGrip.set(-0.21, 0.02 + 0.02 * wave, 0.12);
        rightGrip.set(0.21, 0.04 - 0.02 * wave, 0.14);
      }

      solveArmIK(r.upper[0], r.lower[0], r.hand[0], shL, leftGrip, -1);
      solveArmIK(r.upper[1], r.lower[1], r.hand[1], shR, rightGrip, 1);
    }
  }

  dispose() {
    this.scene.remove(this.root);
    this.residents = [];
    this.team7 = [];
    this.team7Prepared = [];
    if (this.sharedMat) this.sharedMat.dispose();
  }
}
