import * as THREE from 'three';

/**
 * Contrast Adaptive Sharpening (CAS-inspired) Post-Processing Pass for Three.js.
 * Enhances crispness of cobblestones, anime outlines, eyes & wood seams without harsh ringing!
 */
export const CrispSharpenShader = {
  uniforms: {
    tDiffuse: { value: null },
    uResolution: { value: new THREE.Vector2(1920, 1080) },
    uStrength: { value: 0.42 },
  },
  vertexShader: /* glsl */ `
    varying vec2 vUv;
    void main() {
      vUv = uv;
      gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
    }
  `,
  fragmentShader: /* glsl */ `
    uniform sampler2D tDiffuse;
    uniform vec2 uResolution;
    uniform float uStrength;
    varying vec2 vUv;

    void main() {
      vec2 texel = 1.0 / max(uResolution, vec2(1.0));
      vec4 c = texture2D(tDiffuse, vUv);
      if (uStrength <= 0.001) {
        gl_FragColor = c;
        return;
      }
      vec3 n = texture2D(tDiffuse, vUv + vec2(0.0,  texel.y)).rgb;
      vec3 s = texture2D(tDiffuse, vUv + vec2(0.0, -texel.y)).rgb;
      vec3 e = texture2D(tDiffuse, vUv + vec2( texel.x, 0.0)).rgb;
      vec3 w = texture2D(tDiffuse, vUv + vec2(-texel.x, 0.0)).rgb;

      vec3 mn = min(c.rgb, min(min(n, s), min(e, w)));
      vec3 mx = max(c.rgb, max(max(n, s), max(e, w)));

      // Contrast-adaptive weight: suppresses sharpening on already high-contrast aliasing spikes
      vec3 contrast = clamp(mx - mn, 0.0, 1.0);
      vec3 adapt = clamp(1.0 - contrast * 1.15, 0.18, 1.0);
      vec3 blur = (n + s + e + w) * 0.25;
      vec3 sharp = c.rgb + (c.rgb - blur) * (uStrength * 1.35) * adapt;
      sharp = clamp(sharp, mn * 0.92, mx * 1.08);

      gl_FragColor = vec4(sharp, c.a);
    }
  `,
};
