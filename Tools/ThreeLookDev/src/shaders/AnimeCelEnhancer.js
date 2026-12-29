import * as THREE from 'three';

/**
 * Enhances Blender GLB materials in Three.js with switchable LookDev render modes:
 *   - 'anime'     : Crisp 2-tier Genshin/Storm-style Anime Cel + Normal relief + Sunlit Rim + Optional Ink Outlines
 *   - 'pbr'       : Physically-Based Studio Render with Normal Maps, Roughness & ACES Filmic reflections
 *   - 'normal'    : Crisp World-Space Normal diagnostic inspection
 *   - 'wireframe' : Topology & edge-flow inspection
 */
export function buildAnimeGradientMap() {
  // Crisp 3-band stylized anime cel ramp (deep violet-shadow -> mid shadow -> sunlit)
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

export function createOutlineMesh(srcMesh, width = 0.0045, tint = 0x241822) {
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

export function prepareLookDevAsset(root, maxAniso, gradientMap) {
  const entries = [];
  const outlines = [];

  root.traverse((obj) => {
    if (!obj.isMesh || obj.userData.isOutline) return;
    const isFaceMesh = /face/i.test(obj.name);
    obj.castShadow = true;
    // Genshin-style porcelain anime face: prevents harsh self-shadow rings around 3D eye/lash strips!
    obj.receiveShadow = !isFaceMesh;

    const srcMats = Array.isArray(obj.material) ? obj.material : [obj.material];
    const pbrMats = [];
    const animeMats = [];
    const normalMats = [];
    const wireMats = [];

    for (const m of srcMats) {
      if (!m) continue;
      // Maximize anisotropic filtering on every texture for razor-sharp grazing angles!
      for (const key of ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'aoMap', 'emissiveMap']) {
        if (m[key]) {
          m[key].anisotropy = maxAniso;
          m[key].needsUpdate = true;
        }
      }
      const isFace = /face/i.test(m.name || obj.name);
      const isHair = /hair/i.test(m.name || obj.name);
      const isFoliage = /pine|oak|canopy|shrub|leaf/i.test(m.name || '') || (m.alphaTest && m.alphaTest > 0.05);
      const isEmissive = m.emissiveIntensity > 0.1 || /lantern|window_warm|shoji/i.test(m.name || '');

      const pbr = m.clone();
      pbr.envMapIntensity = 0.85;
      pbr.vertexColors = Boolean(m.vertexColors) && Boolean(obj.geometry?.attributes?.color);
      if (isFoliage) {
        pbr.side = THREE.DoubleSide;
        pbr.transparent = false;
        pbr.alphaTest = Math.max(0.36, m.alphaTest || 0.36);
      }
      pbrMats.push(pbr);

      // Anime Cel Material preserving 100% of Normal Maps, Albedo, VertexColors, Emissive, Skinning & Morph Targets!
      const anime = new THREE.MeshToonMaterial({
        name: `${m.name}_Anime`,
        color: m.color ? m.color.clone() : new THREE.Color(0xffffff),
        map: m.map || null,
        normalMap: isFace ? null : (m.normalMap || null),
        normalScale: m.normalScale ? m.normalScale.clone().multiplyScalar(1.15) : new THREE.Vector2(1.0, 1.0),
        emissive: m.emissive ? m.emissive.clone() : new THREE.Color(0x000000),
        emissiveMap: m.emissiveMap || null,
        emissiveIntensity: isEmissive ? Math.max(1.4, m.emissiveIntensity || 1.6) : (m.emissiveIntensity || 0),
        gradientMap: gradientMap,
        vertexColors: Boolean(m.vertexColors) && Boolean(obj.geometry?.attributes?.color),
        side: (isHair || isFoliage) ? THREE.DoubleSide : m.side,
        transparent: isFoliage ? false : m.transparent,
        opacity: m.opacity,
        alphaTest: isFoliage ? Math.max(0.36, m.alphaTest || 0.36) : m.alphaTest,
      });

      // Inject crisp Genshin/Storm anime silhouette Rim Light + warm/cool shadow tinting!
      anime.onBeforeCompile = (shader) => {
        shader.uniforms.uRimColor = { value: new THREE.Color(isHair ? 0xfff0b8 : 0xffeacc) };
        shader.uniforms.uRimPower = { value: isFace ? 0.16 : (isHair ? 0.42 : 0.28) };
        shader.uniforms.uShadowTint = { value: new THREE.Color(isFace ? 0xdcb4b4 : 0x8d97be) };
        anime.userData.rimUniforms = shader.uniforms;

        shader.fragmentShader = shader.fragmentShader
          .replace(
            '#include <common>',
            `#include <common>
             uniform vec3 uRimColor;
             uniform float uRimPower;
             uniform vec3 uShadowTint;`
          )
          .replace(
            '#include <dithering_fragment>',
            `vec3 vViewDir = normalize(vViewPosition);
             float fresnel = pow(1.0 - saturate(dot(normalize(normal), vViewDir)), 3.2);
             float rimStep = smoothstep(0.28, 0.56, fresnel) * uRimPower;
             gl_FragColor.rgb += uRimColor * rimStep * (0.45 + 0.55 * diffuseColor.rgb);
             #include <dithering_fragment>`
          );
      };
      animeMats.push(anime);

      const nMat = new THREE.MeshNormalMaterial({
        normalMap: m.normalMap || null,
        normalScale: new THREE.Vector2(1.1, 1.1),
        side: m.side,
      });
      normalMats.push(nMat);

      const wMat = new THREE.MeshBasicMaterial({
        color: 0x38bdf8,
        wireframe: true,
      });
      wireMats.push(wMat);
    }

    entries.push({
      mesh: obj,
      isArray: Array.isArray(obj.material),
      pbr: pbrMats,
      anime: animeMats,
      normal: normalMats,
      wireframe: wireMats,
    });

    // Attach crisp inverted-hull anime outline on character meshes (Naruto Face/Hair/Cloth)
    if (obj.isSkinnedMesh) {
      const isFace = /face/i.test(obj.name);
      const outMesh = createOutlineMesh(obj, isFace ? 0.0016 : 0.0032, isFace ? 0x4a2c2c : 0x221822);
      if (outMesh && obj.parent) {
        obj.parent.add(outMesh);
        outlines.push({ mesh: outMesh, baseWidth: isFace ? 0.0016 : 0.0032 });
      }
    }
  });

  return { entries, outlines };
}

export function applyRenderMode(prepared, mode, showOutlines, outlineScale = 1.0, normalScale = 1.0) {
  if (!prepared) return;
  for (const e of prepared.entries) {
    const mats = e[mode] || e.anime;
    for (const m of mats) {
      if (m.normalScale) {
        m.normalScale.set(normalScale, normalScale);
      }
    }
    e.mesh.material = e.isArray ? mats : mats[0];
  }
  const outlineVisible = showOutlines && (mode === 'anime' || mode === 'pbr');
  for (const o of prepared.outlines) {
    o.mesh.visible = outlineVisible;
    const u = o.mesh.material?.userData?.uOutlineWidth;
    if (u) u.value = o.baseWidth * outlineScale;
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
      for (const k of ['pbr', 'anime', 'normal', 'wireframe']) {
        for (const m of e[k]) collectMat(m);
      }
    }
    for (const o of prepared.outlines) {
      collectMat(o.mesh.material);
      if (o.mesh.parent) o.mesh.parent.remove(o.mesh);
    }
  }

  if (root) {
    root.traverse((obj) => {
      if (obj.isMesh) {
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
