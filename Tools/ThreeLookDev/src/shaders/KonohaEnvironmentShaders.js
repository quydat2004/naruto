import * as THREE from 'three';
import { SHARED_SHADER_UNIFORMS } from './AnimeCelEnhancer.js';

// =============================================================================
// PROCEDURAL CANVAS BOTANICAL & VFX TEXTURES (Crisp, Zero Extra HTTP Loads!)
// =============================================================================
function createSoftCloudTexture() {
  const c = document.createElement('canvas');
  c.width = c.height = 128;
  const ctx = c.getContext('2d');
  const g = ctx.createRadialGradient(64, 64, 4, 64, 64, 60);
  g.addColorStop(0.0, 'rgba(255,252,246,0.92)');
  g.addColorStop(0.42, 'rgba(255,250,242,0.52)');
  g.addColorStop(0.76, 'rgba(255,248,238,0.14)');
  g.addColorStop(1.0, 'rgba(255,248,238,0.0)');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, 128, 128);
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

function createPetalTexture() {
  const c = document.createElement('canvas');
  c.width = c.height = 64;
  const ctx = c.getContext('2d');
  ctx.clearRect(0, 0, 64, 64);
  ctx.save();
  ctx.translate(32, 34);
  const grad = ctx.createLinearGradient(0, -24, 0, 22);
  grad.addColorStop(0, '#fff4f8');
  grad.addColorStop(0.55, '#ffc2d6');
  grad.addColorStop(1, '#f48fb1');
  ctx.fillStyle = grad;
  // Authentic heart-notched Sakura petal silhouette
  ctx.beginPath();
  ctx.moveTo(0, 22);
  ctx.bezierCurveTo(-20, 12, -24, -14, -8, -24);
  ctx.lineTo(0, -15);
  ctx.lineTo(8, -24);
  ctx.bezierCurveTo(24, -14, 20, 12, 0, 22);
  ctx.closePath();
  ctx.fill();
  ctx.restore();
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

function createGrassTuftTexture() {
  const c = document.createElement('canvas');
  c.width = 256;
  c.height = 256;
  const ctx = c.getContext('2d');
  ctx.clearRect(0, 0, 256, 256);

  // Paint 15 layered organic curved sunlit Konoha olive-meadow grass blades!
  const blades = [
    [-0.44, 0.72, -0.18, 10, '#62843e', '#9ac062'],
    [-0.36, 0.88, -0.12, 11, '#5a7c38', '#90b85a'],
    [-0.28, 0.78, -0.22, 9,  '#698b44', '#a2c86a'],
    [-0.20, 0.96, -0.08, 12, '#567735', '#8cb456'],
    [-0.12, 0.84, -0.14, 10, '#6c9046', '#a8ce6e'],
    [-0.04, 1.00,  0.03, 12, '#5a7c38', '#94bc5e'],
    [ 0.04, 0.92, -0.04, 11, '#668842', '#a0c668'],
    [ 0.12, 0.96,  0.10, 11, '#587936', '#90b85a'],
    [ 0.20, 0.86,  0.16, 10, '#6a8e45', '#a5cb6c'],
    [ 0.28, 0.90,  0.12, 10, '#5c7e39', '#92ba5c'],
    [ 0.36, 0.78,  0.22, 9,  '#668842', '#9fc567'],
    [ 0.44, 0.68,  0.20, 9,  '#5b7d38', '#8fb759'],
  ];
  for (const [bx, h, lean, w, cBot, cTop] of blades) {
    const x0 = 128 + bx * 210;
    const tipX = x0 + lean * 150;
    const tipY = 252 - h * 232;
    const grad = ctx.createLinearGradient(x0, 254, tipX, tipY);
    grad.addColorStop(0.0, '#4a682e');
    grad.addColorStop(0.32, cBot);
    grad.addColorStop(1.0, cTop);
    ctx.fillStyle = grad;
    ctx.beginPath();
    ctx.moveTo(x0 - w * 0.5, 256);
    ctx.quadraticCurveTo(x0 + lean * 45 - w * 0.3, 256 - h * 115, tipX, tipY);
    ctx.quadraticCurveTo(x0 + lean * 45 + w * 0.3, 256 - h * 115, x0 + w * 0.5, 256);
    ctx.closePath();
    ctx.fill();
  }
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

function createFoliageClusterTexture(kind = 'green') {
  const c = document.createElement('canvas');
  c.width = c.height = 256;
  const ctx = c.getContext('2d');
  ctx.clearRect(0, 0, 256, 256);

  let seed = kind === 'sakura' ? 9123 : 4517;
  const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };

  const count = kind === 'sakura' ? 68 : 62;
  for (let i = 0; i < count; i++) {
    const ang = rand() * Math.PI * 2;
    const rad = Math.sqrt(rand()) * 92;
    const x = 128 + Math.cos(ang) * rad;
    const y = 128 + Math.sin(ang) * rad;
    const rot = rand() * Math.PI * 2;
    const sc = 0.72 + rand() * 0.72;
    // Upper-left sunlit highlight vs lower-right shade for painted Ghibli depth!
    const lit = Math.max(0, Math.min(1, 0.55 - (y - 128) / 220 - (x - 128) / 340 + (rand() - 0.5) * 0.25));

    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(rot);
    if (kind === 'sakura') {
      const r = Math.round(232 + lit * 23);
      const g = Math.round(148 + lit * 72);
      const b = Math.round(176 + lit * 56);
      ctx.fillStyle = `rgb(${r},${g},${b})`;
      // 5-petal sakura blossom cluster!
      for (let p = 0; p < 5; p++) {
        ctx.rotate((Math.PI * 2) / 5);
        ctx.beginPath();
        ctx.ellipse(0, -10 * sc, 5.8 * sc, 9.2 * sc, 0, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.fillStyle = '#f8c8d8';
      ctx.beginPath();
      ctx.arc(0, 0, 3.2 * sc, 0, Math.PI * 2);
      ctx.fill();
    } else {
      const r = Math.round(52 + lit * 68);
      const g = Math.round(92 + lit * 84);
      const b = Math.round(40 + lit * 34);
      ctx.fillStyle = `rgb(${r},${g},${b})`;
      ctx.beginPath();
      ctx.moveTo(0, -22 * sc);
      ctx.quadraticCurveTo(15 * sc, -6 * sc, 0, 20 * sc);
      ctx.quadraticCurveTo(-15 * sc, -6 * sc, 0, -22 * sc);
      ctx.closePath();
      ctx.fill();
    }
    ctx.restore();
  }
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

// =============================================================================
// 1. ANIMATED REFLECTIVE KONOHA CANAL WATER + CHAKRA WATER-WALKING RIPPLES!
// =============================================================================
export function createKonohaWaterMaterial() {
  return new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: true,
    side: THREE.DoubleSide,
    uniforms: {
      uTime: SHARED_SHADER_UNIFORMS.uTime,
      uPlayerPos: SHARED_SHADER_UNIFORMS.uPlayerPos,
      uWaterWalk: SHARED_SHADER_UNIFORMS.uWaterWalk,
      uSunDir: { value: new THREE.Vector3(0.45, 0.55, 0.65).normalize() },
      uSunColor: { value: new THREE.Color(0xffe8c2) },
      uSkyColor: { value: new THREE.Color(0x6ba6e0) },
      uShallowColor: { value: new THREE.Color(0x289eb4) },
      uDeepColor: { value: new THREE.Color(0x0f4264) },
      uFogColor: { value: new THREE.Color(0xc2d8ec) },
      uFogNear: { value: 125.0 },
      uFogFar: { value: 420.0 },
    },
    vertexShader: /* glsl */ `
      uniform float uTime;
      varying vec3 vWorldPos;
      void main() {
        vec4 wp = modelMatrix * vec4(position, 1.0);
        float w1 = sin(wp.x * 0.42 + uTime * 1.65) * 0.032;
        float w2 = cos(wp.z * 0.58 - uTime * 1.25 + wp.x * 0.25) * 0.024;
        wp.y += (w1 + w2);
        vWorldPos = wp.xyz;
        gl_Position = projectionMatrix * viewMatrix * wp;
      }
    `,
    fragmentShader: /* glsl */ `
      uniform float uTime;
      uniform vec4 uPlayerPos;
      uniform float uWaterWalk;
      uniform vec3 uSunDir;
      uniform vec3 uSunColor;
      uniform vec3 uSkyColor;
      uniform vec3 uShallowColor;
      uniform vec3 uDeepColor;
      uniform vec3 uFogColor;
      uniform float uFogNear;
      uniform float uFogFar;
      varying vec3 vWorldPos;

      void main() {
        vec2 p = vWorldPos.xz;
        float t = uTime;
        float r1 = sin(p.x * 1.35 + t * 2.1 + sin(p.y * 0.8 + t) * 0.6);
        float r2 = cos(p.y * 1.75 - t * 1.7 + cos(p.x * 0.9 - t * 0.8) * 0.5);
        float r3 = sin((p.x + p.y) * 2.9 + t * 2.8);
        vec3 n = normalize(vec3((r1 + r3 * 0.4) * 0.085, 1.0, (r2 - r3 * 0.4) * 0.085));

        vec3 V = normalize(cameraPosition - vWorldPos);
        vec3 L = normalize(uSunDir);
        float fresnel = pow(1.0 - max(dot(n, V), 0.0), 3.0);

        float bankDist = smoothstep(0.0, 7.5, abs(vWorldPos.z - 47.0));
        vec3 waterCol = mix(uDeepColor, uShallowColor, 0.34 + 0.56 * bankDist);
        // Dual-layer Genshin Fontaine/Liyue animated underwater caustic lattice!
        float cA = sin(p.x * 2.1 + t * 1.6 + sin(p.y * 1.4 - t * 0.9));
        float cB = cos(p.y * 2.3 - t * 1.4 + cos(p.x * 1.5 + t * 1.1));
        float causticWeb = 1.0 - smoothstep(0.04, 0.24, abs(cA - cB));
        waterCol += vec3(0.24, 0.52, 0.56) * causticWeb * (0.35 + 0.45 * bankDist);

        vec3 col = mix(waterCol, uSkyColor * 1.05, clamp(fresnel * 0.72 + 0.10, 0.0, 0.84));
        vec3 H = normalize(L + V);
        float spec = pow(max(dot(n, H), 0.0), 140.0);
        float broadSpec = pow(max(dot(n, H), 0.0), 22.0);
        float sparkle = smoothstep(0.90, 0.99, sin(p.x * 9.5 + t * 3.1 + r2 * 2.0) * cos(p.y * 8.8 - t * 2.4 + r1 * 1.8));
        col += uSunColor * (spec * 1.25 + broadSpec * 0.16 + sparkle * 0.48 * (0.4 + 0.6 * fresnel));

        // Bank foam crest lines
        float foam = smoothstep(0.76, 0.94, 0.5 + 0.5 * sin(p.x * 0.85 + t * 1.5 + sin(p.y * 1.1) * 1.2)) * smoothstep(0.62, 0.95, bankDist);
        col = mix(col, vec3(0.92, 0.97, 1.0), foam * 0.38);

        // ICONIC NARUTO CHAKRA WATER-WALKING RIPPLES right under Naruto's feet!
        if (uWaterWalk > 0.02 && uPlayerPos.w > 0.5) {
          float dFoot = length(vWorldPos.xz - uPlayerPos.xz);
          if (dFoot < 3.6) {
            float ringWave = smoothstep(0.62, 0.96, 0.5 + 0.5 * sin(dFoot * 12.0 - t * 10.5));
            float chakraRing = exp(-pow((dFoot - 0.52) / 0.22, 2.0));
            float falloff = (1.0 - smoothstep(0.2, 3.5, dFoot)) * uWaterWalk;
            vec3 chakraGlow = vec3(0.32, 0.88, 1.0) * (chakraRing * 1.15 + ringWave * 0.55) * falloff;
            col += chakraGlow;
          }
        }

        float dist = length(cameraPosition - vWorldPos);
        float fogF = smoothstep(uFogNear, uFogFar, dist);
        col = mix(col, uFogColor, fogF);
        gl_FragColor = vec4(col, 0.91);
      }
    `,
  });
}

function injectWindAndPlayerBend(material, swayAmp = 0.14, swayFreq = 1.65, reactToPlayer = false) {
  material.onBeforeCompile = (shader) => {
    shader.uniforms.uTime = SHARED_SHADER_UNIFORMS.uTime;
    shader.uniforms.uPlayerPos = SHARED_SHADER_UNIFORMS.uPlayerPos;
    shader.vertexShader = shader.vertexShader
      .replace('#include <common>', '#include <common>\nuniform float uTime;\nuniform vec4 uPlayerPos;\nvarying float vLeafLift;')
      .replace(
        '#include <begin_vertex>',
        `#include <begin_vertex>
         vec4 instOrigin = vec4(0.0, 0.0, 0.0, 1.0);
         #ifdef USE_INSTANCING
           instOrigin = instanceMatrix * instOrigin;
         #endif
         float phase = instOrigin.x * 0.31 + instOrigin.z * 0.27;
         float lift = clamp(position.y, 0.0, 2.4);
         vLeafLift = clamp((position.y + 1.4) * 0.35, 0.0, 1.0);
         transformed.x += sin(uTime * ${swayFreq.toFixed(2)} + phase) * ${(swayAmp).toFixed(3)} * lift;
         transformed.z += cos(uTime * ${(swayFreq * 0.82).toFixed(2)} + phase * 1.3) * ${(swayAmp * 0.72).toFixed(3)} * lift;
         ${reactToPlayer ? `
         if (uPlayerPos.w > 0.5 && lift > 0.05) {
           vec2 away = instOrigin.xz - uPlayerPos.xz;
           float d2 = dot(away, away);
           if (d2 < 1.35 && d2 > 0.0001) {
             float push = (1.0 - sqrt(d2) / 1.16) * 0.34 * lift;
             vec2 dir2 = normalize(away);
             transformed.x += dir2.x * push;
             transformed.z += dir2.y * push;
             transformed.y -= push * 0.28;
           }
         }` : ''}`
      );
    // Genshin backlit leaf crown warmth & soft translucent silhouette lift!
    shader.fragmentShader = shader.fragmentShader
      .replace('#include <common>', '#include <common>\nvarying float vLeafLift;')
      .replace(
        '#include <dithering_fragment>',
        `vec3 vD = normalize(vViewPosition);
         float leafRim = pow(1.0 - abs(dot(normalize(normal), vD)), 2.4);
         float lum = dot(gl_FragColor.rgb, vec3(0.299, 0.587, 0.114));
         float headroom = 1.0 - smoothstep(0.65, 1.20, lum);
         gl_FragColor.rgb += diffuseColor.rgb * vec3(1.08, 0.96, 0.74) * (vLeafLift * 0.14 + leafRim * 0.16) * headroom;
         #include <dithering_fragment>`
      );
  };
}

// =============================================================================
// 2. LIFELIKE BOTANICAL KONOHA TREES (BARK + SAKURA/MAPLE CANOPIES) & CURVED MEADOW GRASS!
// =============================================================================
function buildCrossedCanopyCardGeo() {
  // 3 intersecting curved organic leaf-cluster planes -> lush volumetric foliage from EVERY angle!
  const planes = [];
  const angles = [0, Math.PI / 3, (Math.PI * 2) / 3];
  const positions = [];
  const normals = [];
  const uvs = [];
  const indices = [];
  let vOff = 0;

  for (const ang of angles) {
    const ca = Math.cos(ang), sa = Math.sin(ang);
    const s = 1.85;
    const pts = [
      [-s, -s * 0.82, 0, 0, 0],
      [ s, -s * 0.82, 0, 1, 0],
      [ s,  s * 0.88, 0, 1, 1],
      [-s,  s * 0.88, 0, 0, 1],
    ];
    for (const [px, py, pz, u, v] of pts) {
      positions.push(px * ca - pz * sa, py, px * sa + pz * ca);
      // Soft spherical outward normal so tree foliage catches sunlit sky & shadows evenly (Ghibli look!)
      const len = Math.hypot(px, py + 0.65, pz) || 1;
      normals.push((px * ca) / len, (py + 0.85) / len, (px * sa) / len);
      uvs.push(u, v);
    }
    indices.push(vOff, vOff + 1, vOff + 2, vOff, vOff + 2, vOff + 3);
    vOff += 4;
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('normal', new THREE.Float32BufferAttribute(normals, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setIndex(indices);
  return geo;
}

function buildCrossedGrassTuftGeo() {
  const positions = [];
  const normals = [];
  const uvs = [];
  const indices = [];
  let vOff = 0;
  for (let k = 0; k < 3; k++) {
    const ang = (k / 3) * Math.PI;
    const ca = Math.cos(ang), sa = Math.sin(ang);
    const w = 0.36, h = 0.44;
    const pts = [
      [-w, 0, 0, 0, 0],
      [ w, 0, 0, 1, 0],
      [ w * 1.12, h, 0, 1, 1],
      [-w * 1.12, h, 0, 0, 1],
    ];
    for (const [px, py, pz, u, v] of pts) {
      positions.push(px * ca, py, px * sa);
      normals.push(0, 1, 0); // Upward normal matches meadow terrain lighting seamlessly!
      uvs.push(u, v);
    }
    indices.push(vOff, vOff + 1, vOff + 2, vOff, vOff + 2, vOff + 3);
    vOff += 4;
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('normal', new THREE.Float32BufferAttribute(normals, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setIndex(indices);
  return geo;
}

export function buildKonohaLivingFoliage(navData, sampleHeightFn, isBlockedFn, texLoader) {
  const group = new THREE.Group();
  group.name = 'KonohaLivingFoliage';
  group.userData.isCustomEnv = true;

  const dummy = new THREE.Object3D();
  const color = new THREE.Color();

  const barkAlbedo = texLoader ? texLoader.load('./assets/textures/VS_TreeBark_Albedo.png') : null;
  if (barkAlbedo) {
    barkAlbedo.colorSpace = THREE.SRGBColorSpace;
    barkAlbedo.wrapS = barkAlbedo.wrapT = THREE.RepeatWrapping;
    barkAlbedo.repeat.set(1.5, 3.0);
  }
  const barkNormal = texLoader ? texLoader.load('./assets/textures/VS_TreeBark_Normal.png') : null;
  if (barkNormal) {
    barkNormal.wrapS = barkNormal.wrapT = THREE.RepeatWrapping;
    barkNormal.repeat.set(1.5, 3.0);
  }

  const greenTex = createFoliageClusterTexture('green');
  const sakuraTex = createFoliageClusterTexture('sakura');

  const treeSpots = navData?.trees || [];
  const sakuraIndices = new Set();
  for (let i = 0; i < treeSpots.length; i++) {
    if ((i * 7 + 3) % 10 < 4) sakuraIndices.add(i);
  }

  if (treeSpots.length > 0) {
    const trunkGeo = new THREE.CylinderGeometry(0.16, 0.36, 3.8, 8);
    trunkGeo.translate(0, 1.9, 0);
    const trunkMat = new THREE.MeshStandardMaterial({
      color: 0xb89c82,
      map: barkAlbedo,
      normalMap: barkNormal,
      normalScale: new THREE.Vector2(1.1, 1.1),
      roughness: 0.90,
      metalness: 0.0,
      envMapIntensity: 0.22,
    });
    const trunks = new THREE.InstancedMesh(trunkGeo, trunkMat, treeSpots.length);
    trunks.castShadow = true;
    trunks.receiveShadow = true;
    trunks.userData.isCustomEnv = true;

    const canopyGeo = buildCrossedCanopyCardGeo();
    const greenMat = new THREE.MeshStandardMaterial({
      color: 0xffffff,
      map: greenTex,
      alphaTest: 0.42,
      side: THREE.DoubleSide,
      roughness: 0.82,
      metalness: 0.0,
      envMapIntensity: 0.24,
    });
    injectWindAndPlayerBend(greenMat, 0.09, 1.45, false);

    const sakuraMat = new THREE.MeshStandardMaterial({
      color: 0xffffff,
      map: sakuraTex,
      alphaTest: 0.40,
      side: THREE.DoubleSide,
      roughness: 0.74,
      metalness: 0.0,
      envMapIntensity: 0.26,
    });
    injectWindAndPlayerBend(sakuraMat, 0.11, 1.65, false);

    const greenCount = (treeSpots.length - sakuraIndices.size) * 4;
    const sakuraCount = sakuraIndices.size * 4;
    const greenMesh = new THREE.InstancedMesh(canopyGeo, greenMat, Math.max(1, greenCount));
    const sakuraMesh = new THREE.InstancedMesh(canopyGeo, sakuraMat, Math.max(1, sakuraCount));
    greenMesh.castShadow = true; greenMesh.receiveShadow = true; greenMesh.userData.isCustomEnv = true;
    sakuraMesh.castShadow = true; sakuraMesh.receiveShadow = true; sakuraMesh.userData.isCustomEnv = true;

    let gi = 0, si = 0;
    const puffOffsets = [
      [0.0, 1.15, 0.0, 1.18],
      [1.05, 0.52, 0.55, 0.92],
      [-0.95, 0.58, -0.52, 0.94],
      [0.18, 0.45, -1.02, 0.88],
    ];

    for (let i = 0; i < treeSpots.length; i++) {
      const [tx, ty, tz, th] = treeSpots[i];
      const sc = Math.max(0.76, Math.min(1.55, th / 6.2));
      dummy.position.set(tx, ty - 0.18, tz);
      dummy.rotation.set(0, (i * 2.39996) % (Math.PI * 2), 0);
      dummy.scale.set(sc, sc * 1.04, sc);
      dummy.updateMatrix();
      trunks.setMatrixAt(i, dummy.matrix);

      const isSakura = sakuraIndices.has(i);
      for (let p = 0; p < 4; p++) {
        const [ox, oy, oz, ps] = puffOffsets[p];
        const ang = i * 1.7 + p * 1.55;
        const rx = ox * Math.cos(ang) - oz * Math.sin(ang);
        const rz = ox * Math.sin(ang) + oz * Math.cos(ang);
        dummy.position.set(tx + rx * sc, ty + (3.25 + oy * 1.25) * sc, tz + rz * sc);
        dummy.rotation.set(0.08 * (p - 1), ang, 0.06 * (p - 2));
        dummy.scale.setScalar(sc * ps);
        dummy.updateMatrix();
        if (isSakura && si < sakuraCount) {
          sakuraMesh.setMatrixAt(si, dummy.matrix);
          color.setHSL(0.955 + ((i + p) % 3) * 0.008, 0.42, 0.82 + p * 0.02);
          sakuraMesh.setColorAt(si, color);
          si++;
        } else if (!isSakura && gi < greenCount) {
          greenMesh.setMatrixAt(gi, dummy.matrix);
          color.setHSL(0.27 + ((i + p) % 4) * 0.018, 0.24, 0.78 + p * 0.03);
          greenMesh.setColorAt(gi, color);
          gi++;
        }
      }
    }
    trunks.instanceMatrix.needsUpdate = true;
    greenMesh.count = gi;
    greenMesh.instanceMatrix.needsUpdate = true;
    if (greenMesh.instanceColor) greenMesh.instanceColor.needsUpdate = true;
    sakuraMesh.count = si;
    sakuraMesh.instanceMatrix.needsUpdate = true;
    if (sakuraMesh.instanceColor) sakuraMesh.instanceColor.needsUpdate = true;

    group.add(trunks, greenMesh, sakuraMesh);
  }

  // 2. Curved Interactive Multi-Blade Meadow Grass Tufts (STRICTLY on meadow soil, NEVER on stone/Ichiraku!)
  const grassGeo = buildCrossedGrassTuftGeo();
  const grassTex = createGrassTuftTexture();
  const grassMat = new THREE.MeshStandardMaterial({
    color: 0xffffff,
    map: grassTex,
    alphaTest: 0.36,
    side: THREE.DoubleSide,
    roughness: 0.88,
    metalness: 0.0,
    envMapIntensity: 0.18,
  });
  injectWindAndPlayerBend(grassMat, 0.16, 2.25, true);

  const grassSpots = [];
  let seed = 1337;
  const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };
  for (let i = 0; i < 650; i++) {
    const side = (i % 2 === 0) ? 1 : -1;
    const gx = side * (9.5 + rand() * 19.0);
    const gz = -4.0 + rand() * 145.0;
    // Strictly exclude River Canal, Ichiraku Ramen stone patio, Fruit Market & Hokage Plaza stones!
    if (gz > 30.0 && gz < 58.0) continue;
    if (gz < 16.0 && Math.abs(gx) < 18.0) continue;
    if (gx > 3.0 && gx < 11.5 && gz > 113.0 && gz < 123.0) continue;
    if (isBlockedFn && isBlockedFn(gx, gz)) continue;
    const gy = sampleHeightFn ? sampleHeightFn(gx, gz) : 0.6;
    if (gy < -0.2 || gy > 2.6) continue;
    grassSpots.push([gx, gy, gz, 0.72 + rand() * 0.62, rand() * Math.PI * 2]);
  }

  if (grassSpots.length > 0) {
    const grassInst = new THREE.InstancedMesh(grassGeo, grassMat, grassSpots.length);
    grassInst.receiveShadow = true;
    grassInst.castShadow = false;
    grassInst.userData.isCustomEnv = true;
    for (let i = 0; i < grassSpots.length; i++) {
      const [gx, gy, gz, gs, rotY] = grassSpots[i];
      dummy.position.set(gx, gy - 0.02, gz);
      dummy.rotation.set(0, rotY, 0);
      dummy.scale.set(gs * 1.1, gs, gs * 1.1);
      dummy.updateMatrix();
      grassInst.setMatrixAt(i, dummy.matrix);
      color.setHSL(0.26 + rand() * 0.05, 0.25 + rand() * 0.12, 0.76 + rand() * 0.16);
      grassInst.setColorAt(i, color);
    }
    grassInst.instanceMatrix.needsUpdate = true;
    if (grassInst.instanceColor) grassInst.instanceColor.needsUpdate = true;
    group.add(grassInst);
  }

  return group;
}

// =============================================================================
// 3. ZERO-GC ATMOSPHERIC & GAMEPLAY VFX (PETALS, WISPY STEAM, FIREFLIES, BIRDS, RASENGAN, KUNAI!)
// =============================================================================
const _vfxDummy = new THREE.Object3D();
const _vfxColor = new THREE.Color();
const _vLookCam = new THREE.Vector3();

export class KonohaVFXSystem {
  constructor(scene, ichirakuSteamPos = new THREE.Vector3(11.45, 1.45, 33.8)) {
    this.scene = scene;
    this.group = new THREE.Group();
    this.group.name = 'KonohaAtmosphereVFX';
    this.group.userData.isCustomEnv = true;
    this.scene.add(this.group);

    this.cloudTex = createSoftCloudTexture();
    this.petalTex = createPetalTexture();

    this._initSakuraPetals();
    this._initRamenSteam(ichirakuSteamPos);
    this._initFireflies();
    this._initSoaringBirds();
    this._initDustPool();
    this._initRasenganVFX();
    this._initKunaiPool();
  }

  _initSakuraPetals() {
    this.petalCount = 130;
    const geo = new THREE.PlaneGeometry(0.13, 0.13);
    const mat = new THREE.MeshBasicMaterial({
      color: 0xffffff,
      map: this.petalTex,
      side: THREE.DoubleSide,
      transparent: true,
      alphaTest: 0.12,
      opacity: 0.94,
      depthWrite: false,
    });
    this.petals = new THREE.InstancedMesh(geo, mat, this.petalCount);
    this.petals.frustumCulled = false;
    this.petals.userData.isCustomEnv = true;
    this.petalData = [];
    for (let i = 0; i < this.petalCount; i++) {
      const isLeaf = i % 5 === 0;
      _vfxColor.setHex(isLeaf ? 0x98cc60 : (i % 2 === 0 ? 0xffd2e2 : 0xffe8f0));
      this.petals.setColorAt(i, _vfxColor);
      this.petalData.push({
        ox: (Math.random() - 0.5) * 44,
        oy: Math.random() * 12 + 0.4,
        oz: (Math.random() - 0.5) * 44,
        vx: 0.42 + Math.random() * 0.52,
        vy: -(0.30 + Math.random() * 0.34),
        vz: (Math.random() - 0.5) * 0.38,
        phase: Math.random() * Math.PI * 2,
        spin: 1.3 + Math.random() * 2.0,
      });
    }
    if (this.petals.instanceColor) this.petals.instanceColor.needsUpdate = true;
    this.group.add(this.petals);
  }

  _initRamenSteam(origin) {
    this.steamOrigin = origin.clone();
    this.steamCount = 18;
    const geo = new THREE.PlaneGeometry(0.46, 0.46);
    const mat = new THREE.MeshBasicMaterial({
      color: 0xfffaf2,
      map: this.cloudTex,
      transparent: true,
      opacity: 0.24,
      depthWrite: false,
      side: THREE.DoubleSide,
    });
    this.steamMesh = new THREE.InstancedMesh(geo, mat, this.steamCount);
    this.steamMesh.frustumCulled = false;
    this.steamMesh.userData.isCustomEnv = true;
    this.steamData = [];
    for (let i = 0; i < this.steamCount; i++) {
      this.steamData.push({
        age: (i / this.steamCount) * 2.6,
        life: 2.6,
        angle: Math.random() * Math.PI * 2,
        drift: 0.14 + Math.random() * 0.15,
      });
    }
    this.group.add(this.steamMesh);
  }

  _initFireflies() {
    this.fireflyCount = 48;
    const geo = new THREE.PlaneGeometry(0.18, 0.18);
    this.fireflyMat = new THREE.MeshBasicMaterial({
      color: 0xffe482,
      map: this.cloudTex,
      transparent: true,
      opacity: 0.1,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
      side: THREE.DoubleSide,
    });
    this.fireflies = new THREE.InstancedMesh(geo, this.fireflyMat, this.fireflyCount);
    this.fireflies.frustumCulled = false;
    this.fireflies.userData.isCustomEnv = true;
    this.fireflyData = [];
    for (let i = 0; i < this.fireflyCount; i++) {
      this.fireflyData.push({
        bx: (Math.random() - 0.5) * 42,
        by: 0.7 + Math.random() * 3.8,
        bz: 24 + Math.random() * 52, // Around canal, bridge & Ichiraku!
        phase: Math.random() * Math.PI * 2,
        speed: 0.6 + Math.random() * 0.9,
      });
    }
    this.group.add(this.fireflies);
  }

  _initSoaringBirds() {
    // Graceful silhouetted Konoha birds gliding high above Hokage Monument & River!
    this.birdCount = 8;
    const geo = new THREE.BufferGeometry();
    const verts = new Float32Array([
      -0.42, 0.08, -0.05,  0.0, 0.0, 0.12,  0.0, 0.0, -0.14,
       0.42, 0.08, -0.05,  0.0, 0.0, -0.14, 0.0, 0.0, 0.12,
    ]);
    geo.setAttribute('position', new THREE.BufferAttribute(verts, 3));
    const mat = new THREE.MeshBasicMaterial({ color: 0x262e3e, side: THREE.DoubleSide });
    this.birds = new THREE.InstancedMesh(geo, mat, this.birdCount);
    this.birds.frustumCulled = false;
    this.birds.userData.isCustomEnv = true;
    this.birdData = [];
    for (let i = 0; i < this.birdCount; i++) {
      this.birdData.push({
        cx: (i % 2 === 0 ? -12 : 14),
        cz: -10 + (i % 3) * 38,
        alt: 24 + (i % 4) * 5.5,
        rad: 18 + (i % 3) * 7,
        speed: 0.18 + (i % 4) * 0.04,
        phase: i * 1.15,
      });
    }
    this.group.add(this.birds);
  }

  _initDustPool() {
    this.dustCount = 56;
    const geo = new THREE.PlaneGeometry(0.45, 0.45);
    const mat = new THREE.MeshBasicMaterial({
      color: 0xf4ece0,
      map: this.cloudTex,
      transparent: true,
      opacity: 0.56,
      depthWrite: false,
      side: THREE.DoubleSide,
    });
    this.dustMesh = new THREE.InstancedMesh(geo, mat, this.dustCount);
    this.dustMesh.frustumCulled = false;
    this.dustMesh.userData.isCustomEnv = true;
    this.dustPool = [];
    this.dustCursor = 0;
    for (let i = 0; i < this.dustCount; i++) {
      this.dustPool.push({
        active: false,
        x: 0, y: -999, z: 0,
        vx: 0, vy: 0, vz: 0,
        age: 0, life: 0.6, baseScale: 0.4,
      });
      _vfxDummy.position.set(0, -999, 0);
      _vfxDummy.scale.setScalar(0.001);
      _vfxDummy.updateMatrix();
      this.dustMesh.setMatrixAt(i, _vfxDummy.matrix);
    }
    this.dustMesh.instanceMatrix.needsUpdate = true;
    this.group.add(this.dustMesh);
  }

  _initRasenganVFX() {
    this.rasenganGroup = new THREE.Group();
    this.rasenganGroup.visible = false;
    this.rasenganGroup.userData.isCustomEnv = true;

    const core = new THREE.Mesh(
      new THREE.SphereGeometry(0.15, 20, 16),
      new THREE.MeshBasicMaterial({ color: 0xeeffff })
    );
    const shell = new THREE.Mesh(
      new THREE.SphereGeometry(0.24, 20, 16),
      new THREE.MeshBasicMaterial({
        color: 0x38bdf8,
        transparent: true,
        opacity: 0.58,
        blending: THREE.AdditiveBlending,
        depthWrite: false,
      })
    );
    this.rasenganRings = [];
    for (let i = 0; i < 4; i++) {
      const ring = new THREE.Mesh(
        new THREE.TorusGeometry(0.23 + i * 0.055, 0.011, 8, 28),
        new THREE.MeshBasicMaterial({
          color: i === 0 ? 0xffffff : 0x56d8ff,
          transparent: true,
          opacity: 0.85,
          blending: THREE.AdditiveBlending,
          depthWrite: false,
        })
      );
      ring.rotation.set(i * 1.1, i * 0.9, i * 0.7);
      this.rasenganGroup.add(ring);
      this.rasenganRings.push(ring);
    }
    // Wind shockwave halo swirling around Naruto's palm!
    this.rasenganWindRing = new THREE.Mesh(
      new THREE.RingGeometry(0.24, 0.52, 24),
      new THREE.MeshBasicMaterial({
        color: 0x8ae8ff,
        transparent: true,
        opacity: 0.36,
        blending: THREE.AdditiveBlending,
        side: THREE.DoubleSide,
        depthWrite: false,
      })
    );
    this.rasenganLight = new THREE.PointLight(0x38d4ff, 0.0, 11.0, 1.4);
    this.rasenganGroup.add(core, shell, this.rasenganWindRing, this.rasenganLight);
    this.group.add(this.rasenganGroup);
  }

  _initKunaiPool() {
    this.kunais = [];
    const bladeGeo = new THREE.ConeGeometry(0.028, 0.24, 4);
    bladeGeo.rotateX(Math.PI / 2);
    const bladeMat = new THREE.MeshStandardMaterial({ color: 0xcbd5e1, metalness: 0.85, roughness: 0.25 });
    const trailGeo = new THREE.PlaneGeometry(0.05, 0.85);
    trailGeo.rotateX(Math.PI / 2);
    trailGeo.translate(0, 0, -0.45);
    const trailMat = new THREE.MeshBasicMaterial({
      color: 0xe0f2fe,
      transparent: true,
      opacity: 0.55,
      blending: THREE.AdditiveBlending,
      side: THREE.DoubleSide,
      depthWrite: false,
    });

    for (let i = 0; i < 6; i++) {
      const g = new THREE.Group();
      g.visible = false;
      g.userData.isCustomEnv = true;
      const b = new THREE.Mesh(bladeGeo, bladeMat);
      const t = new THREE.Mesh(trailGeo, trailMat);
      g.add(b, t);
      this.group.add(g);
      this.kunais.push({ group: g, active: false, vel: new THREE.Vector3(), life: 0 });
    }
    this.kunaiCursor = 0;
  }

  spawnKunai(origin, dir) {
    const k = this.kunais[this.kunaiCursor];
    this.kunaiCursor = (this.kunaiCursor + 1) % this.kunais.length;
    k.active = true;
    k.life = 1.6;
    k.group.visible = true;
    k.group.position.copy(origin);
    k.vel.copy(dir).normalize().multiplyScalar(28.0);
    k.group.lookAt(origin.x + dir.x, origin.y + dir.y, origin.z + dir.z);
  }

  spawnFootstepDust(x, y, z, scale = 0.55, isWater = false) {
    for (let k = 0; k < 2; k++) {
      const p = this.dustPool[this.dustCursor];
      this.dustCursor = (this.dustCursor + 1) % this.dustCount;
      p.active = true;
      p.x = x + (Math.random() - 0.5) * 0.22;
      p.y = y + (isWater ? 0.12 : 0.08);
      p.z = z + (Math.random() - 0.5) * 0.22;
      p.vx = (Math.random() - 0.5) * (isWater ? 1.1 : 0.65);
      p.vy = (isWater ? 0.95 : 0.45) + Math.random() * 0.42;
      p.vz = (Math.random() - 0.5) * (isWater ? 1.1 : 0.65);
      p.age = 0;
      p.life = 0.45 + Math.random() * 0.22;
      p.baseScale = scale * (0.75 + Math.random() * 0.5);
    }
  }

  spawnSmokePoof(x, y, z) {
    for (let k = 0; k < 12; k++) {
      const p = this.dustPool[this.dustCursor];
      this.dustCursor = (this.dustCursor + 1) % this.dustCount;
      const a = (k / 12) * Math.PI * 2;
      p.active = true;
      p.x = x + Math.cos(a) * 0.30;
      p.y = y + 0.45 + Math.random() * 1.05;
      p.z = z + Math.sin(a) * 0.30;
      p.vx = Math.cos(a) * (1.0 + Math.random() * 0.8);
      p.vy = 0.55 + Math.random() * 0.8;
      p.vz = Math.sin(a) * (1.0 + Math.random() * 0.8);
      p.age = 0;
      p.life = 0.72 + Math.random() * 0.28;
      p.baseScale = 2.1 + Math.random() * 0.9;
    }
  }

  setRasenganState(active, worldPos, intensity = 1.0) {
    this.rasenganGroup.visible = active && intensity > 0.02;
    if (this.rasenganGroup.visible && worldPos) {
      this.rasenganGroup.position.copy(worldPos);
      this.rasenganGroup.scale.setScalar(0.35 + 0.88 * intensity);
      this.rasenganLight.intensity = 5.8 * intensity;
    } else {
      this.rasenganLight.intensity = 0;
    }
  }

  update(dt, time, focusPos, camera) {
    const fx = focusPos ? focusPos.x : 0;
    const fy = focusPos ? focusPos.y : 1;
    const fz = focusPos ? focusPos.z : 100;
    if (camera) _vLookCam.copy(camera.position);

    // 1. Heart-notched Drifting Sakura Petals & Leaves
    for (let i = 0; i < this.petalCount; i++) {
      const d = this.petalData[i];
      d.ox += (d.vx + Math.sin(time * 0.9 + d.phase) * 0.35) * dt;
      d.oy += d.vy * dt;
      d.oz += (d.vz + Math.cos(time * 0.7 + d.phase) * 0.28) * dt;
      if (d.oy < -0.5) d.oy = 11.5;
      if (d.ox > 22) d.ox -= 44;
      if (d.ox < -22) d.ox += 44;
      if (d.oz > 22) d.oz -= 44;
      if (d.oz < -22) d.oz += 44;

      _vfxDummy.position.set(fx + d.ox, fy + d.oy, fz + d.oz);
      _vfxDummy.rotation.set(time * d.spin + d.phase, time * d.spin * 0.7, Math.sin(time * 2 + d.phase));
      _vfxDummy.scale.setScalar(1.0);
      _vfxDummy.updateMatrix();
      this.petals.setMatrixAt(i, _vfxDummy.matrix);
    }
    this.petals.instanceMatrix.needsUpdate = true;

    // 2. Soft Feathered Billboarded Ichiraku Ramen Steam
    for (let i = 0; i < this.steamCount; i++) {
      const s = this.steamData[i];
      s.age = (s.age + dt) % s.life;
      const t = s.age / s.life;
      const swirl = s.angle + time * 0.9;
      const rad = s.drift * t * 2.0;
      _vfxDummy.position.set(
        this.steamOrigin.x + Math.cos(swirl) * rad,
        this.steamOrigin.y + t * 2.1,
        this.steamOrigin.z + Math.sin(swirl) * rad
      );
      if (camera) _vfxDummy.quaternion.copy(camera.quaternion);
      const env = Math.sin(t * Math.PI);
      _vfxDummy.scale.setScalar((0.55 + t * 1.65) * env);
      _vfxDummy.updateMatrix();
      this.steamMesh.setMatrixAt(i, _vfxDummy.matrix);
    }
    this.steamMesh.instanceMatrix.needsUpdate = true;

    // 3. Dusk/Night Glowing Konoha Fireflies
    const ffAlpha = SHARED_SHADER_UNIFORMS.uFireflyAlpha.value;
    this.fireflies.visible = ffAlpha > 0.02;
    if (this.fireflies.visible) {
      this.fireflyMat.opacity = ffAlpha * 0.85;
      for (let i = 0; i < this.fireflyCount; i++) {
        const f = this.fireflyData[i];
        const pulse = 0.45 + 0.55 * Math.sin(time * 2.8 * f.speed + f.phase);
        _vfxDummy.position.set(
          f.bx + Math.sin(time * 0.5 * f.speed + f.phase) * 1.8,
          f.by + Math.sin(time * 1.2 + f.phase * 1.7) * 0.55,
          f.bz + Math.cos(time * 0.45 * f.speed + f.phase) * 1.8
        );
        if (camera) _vfxDummy.quaternion.copy(camera.quaternion);
        _vfxDummy.scale.setScalar(0.6 + pulse * 0.9);
        _vfxDummy.updateMatrix();
        this.fireflies.setMatrixAt(i, _vfxDummy.matrix);
      }
      this.fireflies.instanceMatrix.needsUpdate = true;
    }

    // 4. Soaring Konoha Birds circling high above Hokage Monument
    for (let i = 0; i < this.birdCount; i++) {
      const b = this.birdData[i];
      const ang = time * b.speed + b.phase;
      const bx = b.cx + Math.cos(ang) * b.rad;
      const bz = b.cz + Math.sin(ang) * b.rad;
      const by = b.alt + Math.sin(time * 0.9 + b.phase) * 1.6;
      _vfxDummy.position.set(bx, by, bz);
      _vfxDummy.rotation.set(0, -ang, Math.sin(time * 6.5 + b.phase) * 0.25);
      _vfxDummy.scale.set(1.0, 0.7 + 0.5 * Math.sin(time * 7.5 + b.phase), 1.0);
      _vfxDummy.updateMatrix();
      this.birds.setMatrixAt(i, _vfxDummy.matrix);
    }
    this.birds.instanceMatrix.needsUpdate = true;

    // 5. Billboarded Soft Footstep Dust & Shadow Clone Smoke
    let dustDirty = false;
    for (let i = 0; i < this.dustCount; i++) {
      const p = this.dustPool[i];
      if (!p.active) continue;
      dustDirty = true;
      p.age += dt;
      if (p.age >= p.life) {
        p.active = false;
        _vfxDummy.position.set(0, -999, 0);
        _vfxDummy.scale.setScalar(0.001);
        _vfxDummy.updateMatrix();
        this.dustMesh.setMatrixAt(i, _vfxDummy.matrix);
        continue;
      }
      const t = p.age / p.life;
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.z += p.vz * dt;
      p.vx *= 0.93;
      p.vz *= 0.93;
      const sc = p.baseScale * (0.4 + 1.35 * Math.sin(t * Math.PI));
      _vfxDummy.position.set(p.x, p.y, p.z);
      if (camera) _vfxDummy.quaternion.copy(camera.quaternion);
      _vfxDummy.scale.setScalar(sc);
      _vfxDummy.updateMatrix();
      this.dustMesh.setMatrixAt(i, _vfxDummy.matrix);
    }
    if (dustDirty) this.dustMesh.instanceMatrix.needsUpdate = true;

    // 6. Spinning Rasengan Chakra Rings & Wind Halo
    if (this.rasenganGroup.visible) {
      this.rasenganRings[0].rotation.x += dt * 16.0;
      this.rasenganRings[0].rotation.y += dt * 10.5;
      this.rasenganRings[1].rotation.y -= dt * 17.5;
      this.rasenganRings[1].rotation.z += dt * 12.0;
      this.rasenganRings[2].rotation.x -= dt * 13.0;
      this.rasenganRings[2].rotation.z -= dt * 19.0;
      this.rasenganRings[3].rotation.x += dt * 14.0;
      this.rasenganRings[3].rotation.z += dt * 15.0;
      if (camera) this.rasenganWindRing.quaternion.copy(camera.quaternion);
    }

    // 7. Flying Kunai Projectiles
    for (const k of this.kunais) {
      if (!k.active) continue;
      k.life -= dt;
      k.group.position.addScaledVector(k.vel, dt);
      k.vel.y -= 3.2 * dt;
      if (k.life <= 0) {
        k.active = false;
        k.group.visible = false;
      }
    }
  }

  dispose() {
    this.scene.remove(this.group);
    this.cloudTex?.dispose();
    this.petalTex?.dispose();
    this.group.traverse((o) => {
      if (o.geometry) o.geometry.dispose();
      if (o.material) o.material.dispose();
    });
  }
}
