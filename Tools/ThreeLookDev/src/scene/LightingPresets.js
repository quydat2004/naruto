import * as THREE from 'three';

/**
 * Physically balanced, cinematic anime-realism lighting presets (ZERO blinding bloom washout!):
 *   - Calibrated HDR range so sunlit white cloth, cobblestones & Naruto's skin NEVER clip into bloom
 *   - Only true glowing lanterns, sunrise/sunset glow & cyan Chakra Rasengan trigger soft UnrealBloom!
 */
export const LIGHTING_PRESETS = {
  morning: {
    label: 'Bình Minh Sương Sớm',
    skyTop: 0x2c72c8,
    skyMid: 0x8bc6ee,
    skyHorizon: 0xfae1c3,
    fogColor: 0xd0e2f2,
    fogNear: 120,
    fogFar: 420,
    sunColor: 0xfff3de,
    sunIntensity: 1.48,
    sunElevation: 28,
    sunAzimuth: -52,
    hemiSky: 0x9acaff,
    hemiGround: 0x52463a,
    hemiIntensity: 0.48,
    fillColor: 0x7cb0f2,
    fillIntensity: 0.24,
    warmAccent: 0xffb86c,
    warmIntensity: 0.35,
    lanternIntensity: 0.35,
    envIntensity: 0.52,
    exposure: 0.94,
    bloomStrength: 0.14,
    bloomThreshold: 1.62,
    fireflyAlpha: 0.0,
  },
  golden: {
    label: 'Chiều Vàng Konoha',
    skyTop: 0x1e56b8,
    skyMid: 0x5d9be0,
    skyHorizon: 0xf2c58e,
    fogColor: 0xc2d8ec,
    fogNear: 135,
    fogFar: 440,
    sunColor: 0xffe8c2,
    sunIntensity: 1.64,
    sunElevation: 35,
    sunAzimuth: 38,
    hemiSky: 0x7cb4f4,
    hemiGround: 0x4a3b2e,
    hemiIntensity: 0.44,
    fillColor: 0x6794de,
    fillIntensity: 0.22,
    warmAccent: 0xff9d42,
    warmIntensity: 0.45,
    lanternIntensity: 0.50,
    envIntensity: 0.50,
    exposure: 0.93,
    bloomStrength: 0.14,
    bloomThreshold: 1.68,
    fireflyAlpha: 0.08,
  },
  sunset: {
    label: 'Hoàng Hôn Đỏ Làng Lá',
    skyTop: 0x1c1642,
    skyMid: 0xa6423e,
    skyHorizon: 0xee8a42,
    fogColor: 0xc87d5d,
    fogNear: 95,
    fogFar: 340,
    sunColor: 0xff9044,
    sunIntensity: 1.65,
    sunElevation: 16,
    sunAzimuth: 64,
    hemiSky: 0xe68464,
    hemiGround: 0x302238,
    hemiIntensity: 0.36,
    fillColor: 0x584ea8,
    fillIntensity: 0.24,
    warmAccent: 0xff7824,
    warmIntensity: 1.4,
    lanternIntensity: 1.9,
    envIntensity: 0.26,
    exposure: 0.92,
    bloomStrength: 0.20,
    bloomThreshold: 1.44,
    fireflyAlpha: 0.65,
  },
  night: {
    label: 'Đêm Hội Đèn Lồng',
    skyTop: 0x050918,
    skyMid: 0x0e1936,
    skyHorizon: 0x18264a,
    fogColor: 0x0d152c,
    fogNear: 68,
    fogFar: 255,
    sunColor: 0x7ca6ff,
    sunIntensity: 0.42,
    sunElevation: 44,
    sunAzimuth: -48,
    hemiSky: 0x263f78,
    hemiGround: 0x100d1c,
    hemiIntensity: 0.18,
    fillColor: 0x2c4888,
    fillIntensity: 0.12,
    warmAccent: 0xff8c2b,
    warmIntensity: 2.2,
    lanternIntensity: 2.4,
    envIntensity: 0.09,
    exposure: 0.90,
    bloomStrength: 0.20,
    bloomThreshold: 1.38,
    fireflyAlpha: 1.0,
  },
  studio: {
    label: 'Studio 3-Point Sắc Nét',
    skyTop: 0x121824,
    skyMid: 0x1d2636,
    skyHorizon: 0x2a3548,
    fogColor: 0x1b2434,
    fogNear: 150,
    fogFar: 480,
    sunColor: 0xfff5e8,
    sunIntensity: 1.38,
    sunElevation: 40,
    sunAzimuth: 32,
    hemiSky: 0xaec8ec,
    hemiGround: 0x323742,
    hemiIntensity: 0.42,
    fillColor: 0x88b4f0,
    fillIntensity: 0.34,
    warmAccent: 0xffc67a,
    warmIntensity: 0.40,
    lanternIntensity: 0.50,
    envIntensity: 0.65,
    exposure: 0.94,
    bloomStrength: 0.08,
    bloomThreshold: 1.82,
    fireflyAlpha: 0.0,
  },
};

export function createAnimeSkyDome() {
  const geo = new THREE.SphereGeometry(520, 36, 24);
  const mat = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    depthWrite: false,
    uniforms: {
      uTop: { value: new THREE.Color(0x1e56b8) },
      uMid: { value: new THREE.Color(0x5d9be0) },
      uHorizon: { value: new THREE.Color(0xf2c58e) },
      uSunDir: { value: new THREE.Vector3(0.5, 0.5, 0.5).normalize() },
      uTime: { value: 0.0 },
    },
    vertexShader: /* glsl */ `
      varying vec3 vWorldDir;
      void main() {
        vec4 wp = modelMatrix * vec4(position, 1.0);
        vWorldDir = normalize(position);
        gl_Position = projectionMatrix * viewMatrix * wp;
      }
    `,
    fragmentShader: /* glsl */ `
      uniform vec3 uTop;
      uniform vec3 uMid;
      uniform vec3 uHorizon;
      uniform vec3 uSunDir;
      uniform float uTime;
      varying vec3 vWorldDir;

      float hash(vec2 p) {
        return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
      }
      float noise(vec2 p) {
        vec2 i = floor(p);
        vec2 f = fract(p);
        f = f * f * (3.0 - 2.0 * f);
        return mix(
          mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x),
          mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x),
          f.y
        );
      }
      float fbm(vec2 p) {
        float v = 0.0;
        v += 0.52 * noise(p); p *= 2.04;
        v += 0.28 * noise(p); p *= 2.02;
        v += 0.14 * noise(p); p *= 2.01;
        v += 0.06 * noise(p);
        return v;
      }

      void main() {
        vec3 d = normalize(vWorldDir);
        float h = clamp(d.y, -0.2, 1.0);
        vec3 col = mix(uHorizon, uMid, smoothstep(0.0, 0.26, max(h, 0.0)));
        col = mix(col, uTop, smoothstep(0.22, 0.84, max(h, 0.0)));

        // Subtle starry sparkle ONLY at true night (luminance-gated -> ZERO daytime sky specks!)
        float skyLum = dot(uTop, vec3(0.299, 0.587, 0.114));
        float nightMask = smoothstep(0.055, 0.012, skyLum);
        if (nightMask > 0.05 && d.y > 0.10) {
          vec2 uvS = d.xz / (d.y + 0.35) * 85.0;
          vec2 sg = floor(uvS);
          vec2 sf = fract(uvS) - 0.5;
          float st = hash(sg);
          if (st > 0.988) {
            float dotStar = smoothstep(0.26, 0.04, length(sf));
            float tw = 0.55 + 0.45 * sin(uTime * 3.0 + st * 400.0);
            col += vec3(0.88, 0.94, 1.0) * dotStar * tw * nightMask * smoothstep(0.10, 0.36, d.y);
          }
        }

        // Soft painted Makoto Shinkai / Ghibli drifting cumulus clouds
        if (d.y > 0.03) {
          vec2 uv = d.xz / (d.y + 0.24) * 1.45 + vec2(uTime * 0.007, uTime * 0.003);
          float c = fbm(uv);
          float cloudMask = smoothstep(0.50, 0.78, c) * smoothstep(0.03, 0.22, d.y) * smoothstep(0.92, 0.42, d.y);
          float sunEdge = max(dot(d, normalize(uSunDir)), 0.0);
          vec3 cloudCol = mix(uHorizon * 0.98 + vec3(0.10), vec3(0.98, 0.94, 0.86), 0.42 + 0.35 * sunEdge);
          col = mix(col, cloudCol, cloudMask * (0.55 * (1.0 - nightMask * 0.65)));
        }

        // Balanced solar glow + crisp sun disc (stays below runaway bloom)
        float sunAmt = max(dot(d, normalize(uSunDir)), 0.0);
        col += vec3(1.0, 0.86, 0.62) * pow(sunAmt, 18.0) * 0.32 * (1.0 - nightMask * 0.8);
        col += vec3(1.0, 0.96, 0.88) * smoothstep(0.9965, 0.9994, sunAmt) * 0.85;
        gl_FragColor = vec4(col, 1.0);
      }
    `,
  });
  const mesh = new THREE.Mesh(geo, mat);
  mesh.name = 'AnimeSkyDome';
  mesh.frustumCulled = false;
  return mesh;
}
