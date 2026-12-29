import * as THREE from 'three';

export const LIGHTING_PRESETS = {
  golden: {
    label: 'Chiều Vàng Konoha',
    skyTop: 0x2663c4,
    skyMid: 0x6ba6e0,
    skyHorizon: 0xf4cfa0,
    fogColor: 0xc2d8ec,
    fogNear: 135,
    fogFar: 420,
    sunColor: 0xfff0d4,
    sunIntensity: 1.72,
    sunElevation: 34,
    sunAzimuth: 38,
    hemiSky: 0x8ec5ff,
    hemiGround: 0x5c4a3a,
    hemiIntensity: 0.56,
    fillColor: 0x7baaf5,
    fillIntensity: 0.30,
    warmAccent: 0xff9f45,
    warmIntensity: 1.4,
    exposure: 0.96,
    bloomStrength: 0.22,
    bloomThreshold: 1.18,
  },
  sunset: {
    label: 'Hoàng Hôn Đỏ Làng Lá',
    skyTop: 0x221b48,
    skyMid: 0xb04842,
    skyHorizon: 0xf09248,
    fogColor: 0xcf8464,
    fogNear: 95,
    fogFar: 320,
    sunColor: 0xff9d52,
    sunIntensity: 1.95,
    sunElevation: 16,
    sunAzimuth: 62,
    hemiSky: 0xf08c6c,
    hemiGround: 0x32243a,
    hemiIntensity: 0.52,
    fillColor: 0x6256b8,
    fillIntensity: 0.36,
    warmAccent: 0xff7b28,
    warmIntensity: 2.6,
    exposure: 0.96,
    bloomStrength: 0.32,
    bloomThreshold: 1.05,
  },
  night: {
    label: 'Đêm Hội Đèn Lồng',
    skyTop: 0x070c1e,
    skyMid: 0x132042,
    skyHorizon: 0x24345c,
    fogColor: 0x14203c,
    fogNear: 65,
    fogFar: 250,
    sunColor: 0x8ab2ff,
    sunIntensity: 0.82,
    sunElevation: 44,
    sunAzimuth: -48,
    hemiSky: 0x324a7d,
    hemiGround: 0x16121e,
    hemiIntensity: 0.45,
    fillColor: 0x3e5b96,
    fillIntensity: 0.25,
    warmAccent: 0xff9136,
    warmIntensity: 5.5,
    exposure: 1.02,
    bloomStrength: 0.52,
    bloomThreshold: 0.82,
  },
  studio: {
    label: 'Studio 3-Point Sắc Nét',
    skyTop: 0x141a26,
    skyMid: 0x1f2838,
    skyHorizon: 0x2b364a,
    fogColor: 0x1e2736,
    fogNear: 140,
    fogFar: 460,
    sunColor: 0xfff8ef,
    sunIntensity: 1.68,
    sunElevation: 42,
    sunAzimuth: 32,
    hemiSky: 0xc2d8f5,
    hemiGround: 0x3a3f4a,
    hemiIntensity: 0.58,
    fillColor: 0x99c4ff,
    fillIntensity: 0.48,
    warmAccent: 0xffcf88,
    warmIntensity: 0.7,
    exposure: 0.96,
    bloomStrength: 0.14,
    bloomThreshold: 1.25,
  },
};

export function createAnimeSkyDome() {
  const geo = new THREE.SphereGeometry(420, 32, 20);
  const mat = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    depthWrite: false,
    uniforms: {
      uTop: { value: new THREE.Color(0x3b7ad9) },
      uMid: { value: new THREE.Color(0x87b8e8) },
      uHorizon: { value: new THREE.Color(0xffe0b2) },
      uSunDir: { value: new THREE.Vector3(0.5, 0.5, 0.5).normalize() },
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
      varying vec3 vWorldDir;
      void main() {
        vec3 d = normalize(vWorldDir);
        float h = clamp(d.y, -0.2, 1.0);
        vec3 col = mix(uHorizon, uMid, smoothstep(0.0, 0.28, max(h, 0.0)));
        col = mix(col, uTop, smoothstep(0.24, 0.85, max(h, 0.0)));
        float sunAmt = max(dot(d, normalize(uSunDir)), 0.0);
        col += vec3(1.0, 0.90, 0.70) * pow(sunAmt, 24.0) * 0.45;
        col += vec3(1.0, 0.97, 0.88) * smoothstep(0.996, 0.9994, sunAmt) * 0.95;
        gl_FragColor = vec4(col, 1.0);
      }
    `,
  });
  const mesh = new THREE.Mesh(geo, mat);
  mesh.name = 'AnimeSkyDome';
  mesh.frustumCulled = false;
  return mesh;
}
