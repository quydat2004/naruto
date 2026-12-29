import * as THREE from 'three';

/**
 * Shared dynamic uniforms updated every frame (ZERO GC allocation!) so terrain, grass & water
 * react dynamically to Naruto's footsteps, contact shadow, and Chakra Water-Walking!
 */
export const SHARED_SHADER_UNIFORMS = {
  uPlayerPos: { value: new THREE.Vector4(0, -999, 0, 0) }, // xyz = player world pos, w = active (1)
  uWaterWalk: { value: 0.0 },                              // 0..1 intensity when walking/sprinting on canal water!
  uTime: { value: 0.0 },
  uFireflyAlpha: { value: 0.1 },
};

export function buildAnimeGradientMap() {
  const data = new Uint8Array([
    118, 118, 118, 255,
    186, 186, 186, 255,
    255, 255, 255, 255,
  ]);
  const tex = new THREE.DataTexture(data, 3, 1, THREE.RGBAFormat);
  tex.minFilter = THREE.NearestFilter;
  tex.magFilter = THREE.NearestFilter;
  tex.generateMipmaps = false;
  tex.needsUpdate = true;
  return tex;
}

export function createOutlineMesh(srcMesh, width = 0.0018, tint = 0x261a24) {
  if (!srcMesh.geometry) return null;
  const mat = new THREE.MeshBasicMaterial({
    color: tint,
    side: THREE.BackSide,
    depthWrite: true,
  });
  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uOutlineWidth = { value: width };
    mat.userData.uOutlineWidth = shader.uniforms.uOutlineWidth;
    shader.vertexShader = shader.vertexShader
      .replace('#include <common>', '#include <common>\nuniform float uOutlineWidth;')
      .replace(
        '#include <begin_vertex>',
        '#include <begin_vertex>\ntransformed += normalize(objectNormal) * uOutlineWidth;'
      );
  };

  let outline;
  if (srcMesh.isSkinnedMesh) {
    outline = new THREE.SkinnedMesh(srcMesh.geometry, mat);
    outline.bind(srcMesh.skeleton, srcMesh.bindMatrix);
    outline.morphTargetInfluences = srcMesh.morphTargetInfluences;
    outline.morphTargetDictionary = srcMesh.morphTargetDictionary;
  } else {
    outline = new THREE.Mesh(srcMesh.geometry, mat);
  }
  outline.name = `${srcMesh.name}__Outline`;
  outline.userData.isOutline = true;
  outline.castShadow = false;
  outline.receiveShadow = false;
  outline.frustumCulled = srcMesh.frustumCulled;
  return outline;
}

/**
 * Energy-conserving Lifelike Anime-PBR Hybrid Material:
 *   - Eliminates blinding white HDR blowout on skin, bandages, linen noren & cobblestones!
 *   - Adds warm Subsurface Scattering (SSS) exclusively in mid-to-shadow skin terminators
 *   - Adds silky Kajiya-Kay hair halo capped safely below bloom threshold
 *   - Adds soft grounded contact shadow directly beneath Naruto's feet!
 */
function buildHybridMaterial(m, obj, isFace, isHair, isFoliage, isEmissive, isRoadOrGround, isMetal) {
  const mat = new THREE.MeshStandardMaterial({
    name: `${m.name}_Hybrid`,
    color: m.color ? m.color.clone() : new THREE.Color(0xffffff),
    map: m.map || null,
    normalMap: isFace ? null : (m.normalMap || null),
    normalScale: m.normalScale
      ? m.normalScale.clone().multiplyScalar(isHair ? 0.45 : 0.95)
      : new THREE.Vector2(isHair ? 0.45 : 0.92, isHair ? 0.45 : 0.92),
    roughnessMap: m.roughnessMap || null,
    metalnessMap: m.metalnessMap || null,
    aoMap: m.aoMap || null,
    emissive: m.emissive ? m.emissive.clone() : new THREE.Color(0x000000),
    emissiveMap: m.emissiveMap || null,
    // Keep daytime architectural emissives tasteful so lanterns glow warmly WITHOUT white-blinding bloom!
    emissiveIntensity: isEmissive ? Math.min(1.15, Math.max(0.55, (m.emissiveIntensity || 0.95) * 0.52)) : 0.0,
    roughness: isFace ? 0.68 : (isHair ? 0.44 : (isMetal ? 0.34 : Math.max(0.68, m.roughness ?? 0.78))),
    metalness: isFace ? 0.0 : (isHair ? 0.02 : (isMetal ? 0.72 : Math.min(0.08, m.metalness ?? 0.03))),
    envMapIntensity: isFace ? 0.16 : (isHair ? 0.32 : (isMetal ? 0.78 : 0.24)),
    vertexColors: Boolean(m.vertexColors) && Boolean(obj.geometry?.attributes?.color),
    side: (isHair || isFoliage) ? THREE.DoubleSide : m.side,
    transparent: isFoliage ? false : m.transparent,
    opacity: m.opacity,
    alphaTest: isFoliage ? Math.max(0.36, m.alphaTest || 0.36) : m.alphaTest,
  });

  // Gently tame over-bright pure white architectural linen/plaster so sunlit curtains retain crisp calligraphy & shadow depth
  const mlow = (m.name || '').toLowerCase();
  if (!isEmissive && (mlow.includes('noren') || mlow.includes('cloth_white') || mlow.includes('wall_cream'))) {
    mat.color.multiplyScalar(0.88);
  }
  if (isEmissive) {
    const isWindow = mlow.includes('window') || mlow.includes('shoji');
    // Cozy warm amber ONLY on true architectural lanterns & shoji windows — NEVER on characters or walls!
    if (mlow.includes('lantern') || isWindow) {
      mat.emissive.setHex(mlow.includes('orange') ? 0xff6e24 : (isWindow ? 0xffb24c : 0xffbd5c));
    }
    mat.userData.isLanternEmissive = true;
    mat.userData.baseEmissiveIntensity = isWindow ? 0.48 : 0.92;
    mat.emissiveIntensity = mat.userData.baseEmissiveIntensity * 0.45;
  }

  const isCharacter = obj.isSkinnedMesh || /naruto|sasuke|sakura|kakashi|face|hair|cloth|outfit|gear|body/i.test(obj.name);
  const sssStrength = isFace ? 0.28 : (isCharacter && !isHair ? 0.08 : 0.0);
  const hairSheen = isHair ? 0.24 : 0.0;
  const rimPower = isFace ? 0.08 : (isHair ? 0.18 : (isCharacter ? 0.14 : 0.04));

  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uPlayerPos = SHARED_SHADER_UNIFORMS.uPlayerPos;
    shader.uniforms.uSssStrength = { value: sssStrength };
    shader.uniforms.uHairSheen = { value: hairSheen };
    shader.uniforms.uRimPower = { value: rimPower };
    shader.uniforms.uEnableContactShadow = { value: isRoadOrGround ? 1.0 : 0.0 };

    shader.vertexShader = shader.vertexShader
      .replace('#include <common>', '#include <common>\nvarying vec3 vHybridWorldPos;\nvarying vec3 vHybridWorldNormal;')
      .replace(
        '#include <worldpos_vertex>',
        `#include <worldpos_vertex>
         vec4 hybridWp = vec4(transformed, 1.0);
         #ifdef USE_INSTANCING
           hybridWp = instanceMatrix * hybridWp;
         #endif
         hybridWp = modelMatrix * hybridWp;
         vHybridWorldPos = hybridWp.xyz;
         vHybridWorldNormal = normalize(mat3(modelMatrix) * objectNormal);`
      );

    shader.fragmentShader = shader.fragmentShader
      .replace(
        '#include <common>',
        `#include <common>
         uniform vec4 uPlayerPos;
         uniform float uSssStrength;
         uniform float uHairSheen;
         uniform float uRimPower;
         uniform float uEnableContactShadow;
         varying vec3 vHybridWorldPos;
         varying vec3 vHybridWorldNormal;`
      )
      .replace(
        '#include <dithering_fragment>',
        `vec3 vViewN = normalize(normal);
         vec3 vViewD = normalize(vViewPosition);
         float nv = saturate(dot(vViewN, vViewD));
         float fresnel = pow(1.0 - nv, 3.2);
         float curLum = dot(gl_FragColor.rgb, vec3(0.299, 0.587, 0.114));
         // Luminance guard: prevents ANY highlight from crossing into white nuclear bloom!
         float safeHeadroom = 1.0 - smoothstep(0.62, 1.28, curLum);

         // Warm Subsurface Scattering (SSS) wrap tinting shadow terminators on skin (peach-coral life!)
         if (uSssStrength > 0.01) {
           float shadowTerminator = smoothstep(0.08, 0.68, 1.0 - nv) * (1.0 - smoothstep(0.55, 1.05, curLum));
           gl_FragColor.rgb += diffuseColor.rgb * vec3(0.95, 0.36, 0.24) * shadowTerminator * uSssStrength * 0.55;
         }

         // Silky Kajiya-Kay Anisotropic Anime Hair Specular Halo ("Angel Ring")
         if (uHairSheen > 0.01) {
           float band = exp(-pow((vViewN.y - 0.34) / 0.22, 2.0)) * smoothstep(0.20, 0.78, nv);
           gl_FragColor.rgb += vec3(1.0, 0.92, 0.68) * band * uHairSheen * safeHeadroom;
         }

         // Delicate Sunlit Silhouette Rim Light (sculpts depth cleanly without neon hands!)
         if (uRimPower > 0.01) {
           float rim = smoothstep(0.32, 0.76, fresnel) * uRimPower * safeHeadroom;
           gl_FragColor.rgb += vec3(1.0, 0.90, 0.74) * rim * (0.28 + 0.72 * diffuseColor.rgb);
         }

         // Soft grounded contact shadow right beneath Naruto's feet on cobblestones, bridge & grass!
         if (uEnableContactShadow > 0.5 && uPlayerPos.w > 0.5 && vHybridWorldNormal.y > 0.55) {
           vec3 dP = vHybridWorldPos - uPlayerPos.xyz;
           float hDist = length(dP.xz);
           if (hDist < 0.80 && dP.y < 0.32 && dP.y > -2.6) {
             float radial = 1.0 - smoothstep(0.12, 0.80, hDist);
             float hFade = 1.0 - smoothstep(0.05, 2.2, max(0.0, -dP.y));
             gl_FragColor.rgb *= (1.0 - radial * hFade * 0.44);
           }
         }
         #include <dithering_fragment>`
      );
  };

  return mat;
}

export function prepareLookDevAsset(root, maxAniso, gradientMap, options = {}) {
  const entries = [];
  const outlines = [];
  const allowOutlines = options.allowOutlines !== false;
  const isWorldScene = Boolean(options.isWorldScene);

  root.traverse((obj) => {
    if (!obj.isMesh || obj.userData.isOutline || obj.userData.isCustomEnv) return;
    const isFaceMesh = /face/i.test(obj.name);
    const isGroundOrCliff = isWorldScene && /(terrain|road|cliff|water|ground)/i.test(obj.name);

    // Performance boost: ground & distant Hokage cliff receive crisp shadows without doubling shadow-pass tris!
    obj.castShadow = !isGroundOrCliff;
    obj.receiveShadow = !isFaceMesh;

    const srcMats = Array.isArray(obj.material) ? obj.material : [obj.material];
    const hybridMats = [];
    const pbrMats = [];
    const animeMats = [];
    const normalMats = [];
    const wireMats = [];

    for (const m of srcMats) {
      if (!m) continue;
      for (const key of ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'aoMap', 'emissiveMap']) {
        if (m[key]) {
          m[key].anisotropy = maxAniso;
          m[key].needsUpdate = true;
        }
      }
      const mname = m.name || obj.name || '';
      const isFace = /face/i.test(mname) || isFaceMesh;
      const isHair = /hair/i.test(mname);
      const isMetal = /metal|steel|iron/i.test(mname);
      const isFoliage = /pine|oak|canopy|shrub|leaf/i.test(mname) || (m.alphaTest && m.alphaTest > 0.05);
      const hasNonZeroEmissive = Boolean(m.emissive && (m.emissive.r + m.emissive.g + m.emissive.b) > 0.05 && (m.emissiveIntensity ?? 1.0) > 0.15);
      const isEmissive = (hasNonZeroEmissive || /lantern|window_warm|shoji/i.test(mname)) && !/noren|foliage/i.test(mname);
      const isRoadOrGround = /road|ground|grass|bridge|stone|terrain|cobble|plank/i.test(mname) || /terrain|road/i.test(obj.name);

      // 1. Lifelike Hybrid Realistic-Anime PBR Material (Default!)
      const hybrid = buildHybridMaterial(m, obj, isFace, isHair, isFoliage, isEmissive, isRoadOrGround, isMetal);
      hybridMats.push(hybrid);

      // 2. Pure PBR Studio Material
      const pbr = m.clone();
      pbr.envMapIntensity = isFace ? 0.25 : 0.45;
      pbr.vertexColors = Boolean(m.vertexColors) && Boolean(obj.geometry?.attributes?.color);
      if (isEmissive) pbr.emissiveIntensity = Math.min(1.1, (m.emissiveIntensity || 1.0) * 0.5);
      if (isFoliage) {
        pbr.side = THREE.DoubleSide;
        pbr.transparent = false;
        pbr.alphaTest = Math.max(0.36, m.alphaTest || 0.36);
      }
      pbrMats.push(pbr);

      // 3. Crisp Anime Cel Material
      const anime = new THREE.MeshToonMaterial({
        name: `${m.name}_Anime`,
        color: m.color ? m.color.clone() : new THREE.Color(0xffffff),
        map: m.map || null,
        normalMap: isFace ? null : (m.normalMap || null),
        normalScale: m.normalScale ? m.normalScale.clone().multiplyScalar(0.95) : new THREE.Vector2(0.95, 0.95),
        emissive: m.emissive ? m.emissive.clone() : new THREE.Color(0x000000),
        emissiveMap: m.emissiveMap || null,
        emissiveIntensity: isEmissive ? Math.min(1.1, (m.emissiveIntensity || 1.0) * 0.5) : 0.0,
        gradientMap: gradientMap,
        vertexColors: Boolean(m.vertexColors) && Boolean(obj.geometry?.attributes?.color),
        side: (isHair || isFoliage) ? THREE.DoubleSide : m.side,
        transparent: isFoliage ? false : m.transparent,
        opacity: m.opacity,
        alphaTest: isFoliage ? Math.max(0.36, m.alphaTest || 0.36) : m.alphaTest,
      });

      anime.onBeforeCompile = (shader) => {
        shader.uniforms.uRimColor = { value: new THREE.Color(isHair ? 0xffe8a6 : 0xffdfbe) };
        shader.uniforms.uRimPower = { value: isFace ? 0.10 : (isHair ? 0.24 : 0.16) };
        shader.fragmentShader = shader.fragmentShader
          .replace('#include <common>', '#include <common>\nuniform vec3 uRimColor;\nuniform float uRimPower;')
          .replace(
            '#include <dithering_fragment>',
            `vec3 vViewDir = normalize(vViewPosition);
             float fresnel = pow(1.0 - saturate(dot(normalize(normal), vViewDir)), 3.2);
             float rimStep = smoothstep(0.32, 0.62, fresnel) * uRimPower;
             gl_FragColor.rgb += uRimColor * rimStep * (0.35 + 0.65 * diffuseColor.rgb);
             #include <dithering_fragment>`
          );
      };
      animeMats.push(anime);

      // 4. Normal Diagnostic & Wireframe
      normalMats.push(new THREE.MeshNormalMaterial({
        normalMap: m.normalMap || null,
        normalScale: new THREE.Vector2(1.0, 1.0),
        side: m.side,
      }));
      wireMats.push(new THREE.MeshBasicMaterial({ color: 0x38bdf8, wireframe: true }));
    }

    entries.push({
      mesh: obj,
      isArray: Array.isArray(obj.material),
      hybrid: hybridMats,
      pbr: pbrMats,
      anime: animeMats,
      normal: normalMats,
      wireframe: wireMats,
    });

    if (allowOutlines && obj.isSkinnedMesh) {
      const isFace = /face/i.test(obj.name);
      const baseW = isFace ? 0.0010 : 0.0018;
      const outMesh = createOutlineMesh(obj, baseW, isFace ? 0x4e2e2a : 0x221822);
      if (outMesh && obj.parent) {
        obj.parent.add(outMesh);
        outlines.push({ mesh: outMesh, baseWidth: baseW });
      }
    }
  });

  return { entries, outlines };
}

export function setLanternEmissiveScale(prepared, scale) {
  if (!prepared) return;
  for (const e of prepared.entries) {
    for (const k of ['hybrid', 'pbr', 'anime']) {
      const mats = e[k];
      if (!mats) continue;
      for (const m of mats) {
        if (m.userData?.isLanternEmissive) {
          m.emissiveIntensity = (m.userData.baseEmissiveIntensity || 0.8) * scale;
        }
      }
    }
  }
}

export function applyRenderMode(prepared, mode, showOutlines, outlineScale = 1.0, normalScale = 1.0) {
  if (!prepared) return;
  for (const e of prepared.entries) {
    const mats = e[mode] || e.hybrid || e.anime;
    for (const m of mats) {
      if (m.normalScale) {
        m.normalScale.set(normalScale, normalScale);
      }
    }
    e.mesh.material = e.isArray ? mats : mats[0];
  }
  const outlineVisible = showOutlines && (mode === 'anime' || mode === 'hybrid');
  for (const o of prepared.outlines) {
    o.mesh.visible = outlineVisible;
    const u = o.mesh.material?.userData?.uOutlineWidth;
    if (u) u.value = o.baseWidth * outlineScale * (mode === 'hybrid' ? 0.78 : 1.15);
  }
}

export function disposeObjectTree(root, prepared) {
  const mats = new Set();
  const geos = new Set();
  const texs = new Set();

  const collectMat = (m) => {
    if (!m || mats.has(m)) return;
    mats.add(m);
    for (const k of Object.keys(m)) {
      const v = m[k];
      if (v && v.isTexture) texs.add(v);
    }
  };

  if (prepared) {
    for (const e of prepared.entries) {
      for (const k of ['hybrid', 'pbr', 'anime', 'normal', 'wireframe']) {
        if (e[k]) for (const m of e[k]) collectMat(m);
      }
    }
    for (const o of prepared.outlines) {
      collectMat(o.mesh.material);
      if (o.mesh.parent) o.mesh.parent.remove(o.mesh);
    }
  }

  if (root) {
    root.traverse((obj) => {
      if (obj.isMesh || obj.isInstancedMesh || obj.isPoints) {
        if (obj.geometry) geos.add(obj.geometry);
        if (Array.isArray(obj.material)) obj.material.forEach(collectMat);
        else collectMat(obj.material);
      }
    });
  }

  geos.forEach((g) => g.dispose());
  texs.forEach((t) => t.dispose());
  mats.forEach((m) => m.dispose());
}
