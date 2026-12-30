using System;
using System.Collections;
using System.Collections.Generic;
using NarutoGame.Characters;
using NarutoGame.Core;
using NarutoGame.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.VFX
{
    public enum AnimeVFXTheme
    {
        Chakra, Wind, Fire, Water, Lightning, Earth, Smoke, Leaf, Sakura, Ice, Medical, KamuiSpace
    }

    /// <summary>
    /// Shared Genshin-Inspired Anime VFX Library & Zero-GC Object Pool:
    ///   - 12 elemental/stylized palettes (luminous jewel-like colors, never blown-out flat white!)
    ///   - Pre-warmed pooled Quads (slashes, rings, decals, seals), Smoke Puffs, Rock Debris,
    ///     Particle Bursts, Lightning Arcs, and Dynamic Impact Point Lights
    ///   - Strict Quality Tier particle scaling (Low: 45%, Med: 75%, High: 100%) + Distance/Frustum Culling (>58m skipped!)
    /// </summary>
    public sealed class AnimeVFXLibrary : MonoBehaviour
    {
        public static AnimeVFXLibrary Instance { get; private set; }

        [Header("Serialized Shader Templates (Never Stripped in Win64 Build!)")]
        public Material additiveTemplate;
        public Material alphaTemplate;
        public Material kamuiTemplate;
        public Material chakraSphereTemplate;
        public Material rockDebrisMaterial;

        Transform _poolRoot;
        Mesh _quadMesh;
        Mesh _rockMesh;

        // Reusable Material Cache (zero runtime material leak!)
        readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();

        // Pre-warmed Object Pools
        readonly Stack<GameObject> _quadPool = new Stack<GameObject>(96);
        readonly Stack<GameObject> _rockPool = new Stack<GameObject>(32);
        readonly Stack<ParticleSystem> _burstPsPool = new Stack<ParticleSystem>(24);
        readonly Stack<Light> _lightPool = new Stack<Light>(8);

        public int ActivePooledCount { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeLibrary();
        }

        void Start()
        {
            HookPlayerVfxEvents();
        }

        void OnDestroy()
        {
            if (NinjaPlayerController.Instance != null)
            {
                NinjaPlayerController.Instance.OnFootstepWorld -= PlayFootDustOrWaterRipple;
                NinjaPlayerController.Instance.OnLandedImpact -= HandleLandingImpactVfx;
                NinjaPlayerController.Instance.OnDashTriggeredVfx -= HandleDashVfx;
            }
        }

        void HookPlayerVfxEvents()
        {
            var pc = NinjaPlayerController.Instance;
            if (pc == null) return;
            pc.OnFootstepWorld -= PlayFootDustOrWaterRipple;
            pc.OnFootstepWorld += PlayFootDustOrWaterRipple;
            pc.OnLandedImpact -= HandleLandingImpactVfx;
            pc.OnLandedImpact += HandleLandingImpactVfx;
            pc.OnDashTriggeredVfx -= HandleDashVfx;
            pc.OnDashTriggeredVfx += HandleDashVfx;
        }

        void HandleLandingImpactVfx(Vector3 pos, float downSpeed)
        {
            PlayLandingDustRing(pos, downSpeed);
        }

        void HandleDashVfx(Vector3 pos, Vector3 dir)
        {
            PlayDodgeBurst(pos, dir, AnimeVFXTheme.Wind);
        }

        public void InitializeLibrary()
        {
            if (_poolRoot != null) return;
            VFXProceduralTextures.EnsureBuilt();

            _poolRoot = new GameObject("VFX_ObjectPool").transform;
            _poolRoot.SetParent(transform, false);

            _quadMesh = BuildCenteredQuadMesh();
            _rockMesh = BuildFacetedRockMesh();

            // Pre-warm pools cleanly (zero runtime allocation during combat!)
            for (int i = 0; i < 48; i++) _quadPool.Push(CreatePoolQuad());
            for (int i = 0; i < 16; i++) _rockPool.Push(CreatePoolRock());
            for (int i = 0; i < 12; i++) _burstPsPool.Push(CreatePoolBurstPS());
            for (int i = 0; i < 4; i++)  _lightPool.Push(CreatePoolLight());
        }

        public static Color GetThemePrimaryColor(AnimeVFXTheme theme) => theme switch
        {
            AnimeVFXTheme.Chakra     => new Color(0.18f, 0.78f, 1.00f, 1f),
            AnimeVFXTheme.Wind       => new Color(0.32f, 0.94f, 0.86f, 1f),
            AnimeVFXTheme.Fire       => new Color(1.00f, 0.42f, 0.14f, 1f),
            AnimeVFXTheme.Water      => new Color(0.16f, 0.72f, 0.98f, 1f),
            AnimeVFXTheme.Lightning  => new Color(0.38f, 0.86f, 1.00f, 1f),
            AnimeVFXTheme.Earth      => new Color(0.84f, 0.64f, 0.36f, 1f),
            AnimeVFXTheme.Smoke      => new Color(0.95f, 0.97f, 1.00f, 0.92f),
            AnimeVFXTheme.Leaf       => new Color(0.46f, 0.86f, 0.34f, 0.95f),
            AnimeVFXTheme.Sakura     => new Color(1.00f, 0.48f, 0.72f, 1f),
            AnimeVFXTheme.Ice        => new Color(0.62f, 0.92f, 1.00f, 1f),
            AnimeVFXTheme.Medical    => new Color(0.24f, 0.96f, 0.56f, 1f),
            AnimeVFXTheme.KamuiSpace => new Color(0.88f, 0.18f, 0.34f, 1f),
            _                        => Color.white
        };

        public static AnimeVFXTheme FromElement(ChakraElement el) => el switch
        {
            ChakraElement.Wind      => AnimeVFXTheme.Wind,
            ChakraElement.Lightning => AnimeVFXTheme.Lightning,
            ChakraElement.Fire      => AnimeVFXTheme.Fire,
            ChakraElement.Water     => AnimeVFXTheme.Water,
            ChakraElement.Earth     => AnimeVFXTheme.Earth,
            ChakraElement.Medical   => AnimeVFXTheme.Medical,
            ChakraElement.Shadow    => AnimeVFXTheme.KamuiSpace,
            _                       => AnimeVFXTheme.Chakra
        };

        float GetQualityParticleMultiplier()
        {
            var tier = GraphicsQualityManager.Instance != null ? GraphicsQualityManager.Instance.CurrentTier : GraphicsQualityTier.Low;
            return tier == GraphicsQualityTier.High ? 1.0f : (tier == GraphicsQualityTier.Medium ? 0.75f : 0.48f);
        }

        bool IsVisibleToCamera(Vector3 worldPos, float maxDist = 58f)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            if ((cam.transform.position - worldPos).sqrMagnitude > maxDist * maxDist) return false;
            Vector3 vp = cam.WorldToViewportPoint(worldPos);
            return vp.z > -3.5f && vp.x > -0.35f && vp.x < 1.35f && vp.y > -0.35f && vp.y < 1.35f;
        }

        // =========================================================================
        // 1. DAYLIGHT-READABLE 3-LAYER STORM-4 ANIME SLASH ARC (Dark Alpha Backing + HDR Edge + Sparks!)
        // =========================================================================
        public void PlaySlashArc(Vector3 pos, Quaternion rot, float radius, AnimeVFXTheme theme, bool mirrorFlip = false)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color col = GetThemePrimaryColor(theme);
            Color deepBackdrop = new Color(col.r * 0.24f, col.g * 0.30f, Mathf.Min(1f, col.b * 0.55f + 0.12f), 0.88f);
            float tilt = mirrorFlip ? -16f : 16f;
            // Layer 1: High-contrast Alpha-blended elemental ink backdrop (100% punchy in bright daylight!)
            StartCoroutine(AnimateSlashQuad(pos - Vector3.up * 0.02f, rot, radius * 1.18f, deepBackdrop, mirrorFlip, useAlphaMat: true, intensity: 1.0f, tiltDeg: tilt));
            // Layer 2: Luminous elemental HDR blade arc
            StartCoroutine(AnimateSlashQuad(pos, rot, radius * 1.08f, col, mirrorFlip, useAlphaMat: false, intensity: 1.65f, tiltDeg: tilt));
            // Layer 3: Blazing inner white-gold cutting edge
            StartCoroutine(AnimateSlashQuad(pos + Vector3.up * 0.03f, rot, radius * 0.88f, new Color(0.98f, 0.99f, 1.0f, 0.96f), mirrorFlip, useAlphaMat: false, intensity: 1.85f, tiltDeg: tilt));
            SpawnParticleBurst(pos + rot * Vector3.forward * (radius * 0.46f), VFXProceduralTextures.StarSpark, col, additive: true,
                count: Mathf.RoundToInt(11 * GetQualityParticleMultiplier()),
                speedMin: 2.6f, speedMax: 6.8f, sizeMin: 0.09f, sizeMax: 0.20f, life: 0.28f, gravity: 0.15f);
        }

        IEnumerator AnimateSlashQuad(Vector3 pos, Quaternion rot, float radius, Color col, bool mirror, bool useAlphaMat = false, float intensity = 1.45f, float tiltDeg = 0f)
        {
            Material mat = useAlphaMat
                ? GetAlphaMat("SlashAlpha", VFXProceduralTextures.SlashCrescent)
                : GetAdditiveMat($"Slash_{intensity:F1}", VFXProceduralTextures.SlashCrescent, intensity);
            var go = RentQuad(mat);
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock();
            go.transform.position = pos;
            float dirSign = mirror ? -1f : 1f;
            float t = 0f;
            const float dur = 0.22f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float sweepDeg = Mathf.Lerp(-86f, 108f, Mathf.Pow(u, 0.48f)) * dirSign;
                go.transform.rotation = rot * Quaternion.Euler(90f + tiltDeg, sweepDeg, 0f);
                float sc = radius * Mathf.Lerp(0.76f, 1.30f, u);
                go.transform.localScale = new Vector3(sc * dirSign, sc, sc);

                float alpha = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                mpb.SetColor("_Color", new Color(col.r, col.g, col.b, col.a * alpha));
                mr.SetPropertyBlock(mpb);
                yield return null;
            }
            ReturnQuad(go);
        }

        // =========================================================================
        // 2. MULTI-LAYER STORM-4 HIT IMPACT (Comic Impact Lines + Dark-Backed Ring + Starburst + Sparks!)
        // =========================================================================
        public void PlayHitImpact(Vector3 pos, AnimeVFXTheme theme, bool heavy = false)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color col = GetThemePrimaryColor(theme);
            Color deepCol = new Color(col.r * 0.25f, col.g * 0.32f, Mathf.Min(1f, col.b * 0.55f + 0.15f), 0.82f);

            // Layer 1: Dark-rimmed daylight-readable impact shock ring
            StartCoroutine(AnimateBillboardPulse(pos, GetAlphaMat("RingAlpha", VFXProceduralTextures.WindRing), deepCol, 0.35f, heavy ? 3.0f : 1.85f, heavy ? 0.28f : 0.20f, spinSpeed: -140f));
            // Layer 2: Comic-anime radial impact speed spikes!
            StartCoroutine(AnimateBillboardPulse(pos, GetAdditiveMat("ImpactLines", VFXProceduralTextures.ImpactLines, 1.75f), col, heavy ? 0.6f : 0.4f, heavy ? 3.2f : 2.0f, heavy ? 0.22f : 0.15f, spinSpeed: 180f));
            // Layer 3: Luminous Starburst Core Flash
            StartCoroutine(AnimateBillboardPulse(pos, GetAdditiveMat("Star", VFXProceduralTextures.StarSpark, 1.65f), new Color(1f, 0.98f, 0.92f, 1f), heavy ? 0.55f : 0.34f, heavy ? 2.3f : 1.45f, heavy ? 0.20f : 0.14f, spinSpeed: 260f));
            // Layer 4: Radial Anime Sparks burst
            SpawnParticleBurst(pos, VFXProceduralTextures.StarSpark, col, additive: true,
                count: Mathf.RoundToInt((heavy ? 24 : 13) * GetQualityParticleMultiplier()),
                speedMin: 3.8f, speedMax: heavy ? 11.0f : 7.0f, sizeMin: 0.10f, sizeMax: heavy ? 0.26f : 0.17f, life: 0.35f, gravity: 0.35f);
            // Layer 5: Dynamic Impact Light Flash
            if (heavy) StartCoroutine(AnimateFlashLight(pos, col, 4.2f, 7.5f, 0.20f));
        }

        // =========================================================================
        // 3. PARRY / PERFECT DODGE / SHUNSHIN DASH & DOUBLE-JUMP CHAKRA BURST
        // =========================================================================
        public void PlayParrySpark(Vector3 pos, bool perfect)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color gold = perfect ? new Color(1.0f, 0.84f, 0.26f, 1f) : new Color(0.28f, 0.86f, 1.0f, 1f);
            Color deepRing = perfect ? new Color(0.75f, 0.35f, 0.06f, 0.88f) : new Color(0.08f, 0.36f, 0.68f, 0.80f);
            StartCoroutine(AnimateBillboardPulse(pos, GetAlphaMat("RingAlpha", VFXProceduralTextures.WindRing), deepRing, 0.35f, perfect ? 2.15f : 1.62f, 0.28f, -180f));
            StartCoroutine(AnimateBillboardPulse(pos, GetAdditiveMat("ImpactLines", VFXProceduralTextures.ImpactLines, 1.75f), gold, 0.45f, perfect ? 2.22f : 1.68f, 0.22f, 220f));
            StartCoroutine(AnimateBillboardPulse(pos, GetAdditiveMat("Star", VFXProceduralTextures.StarSpark, 1.7f), Color.white, 0.45f, perfect ? 1.49f : 1.18f, 0.18f, -180f));
            SpawnParticleBurst(pos, VFXProceduralTextures.StarSpark, gold, true, Mathf.RoundToInt((perfect ? 26 : 14) * GetQualityParticleMultiplier()), 4.2f, 11.5f, 0.11f, 0.24f, 0.38f, 0.4f);
            if (perfect) StartCoroutine(AnimateFlashLight(pos, gold, 2.4f, 3.2f, 0.18f));
        }

        public void PlayDodgeBurst(Vector3 pos, Vector3 dir, AnimeVFXTheme theme)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color col = GetThemePrimaryColor(theme);
            Color darkCyan = new Color(0.10f, 0.38f, 0.56f, 0.75f);
            Quaternion ringRot = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
            // Shunshin no Jutsu: dual wind-cone burst + swirling Konoha leaves + speed sparks!
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.92f, ringRot, GetAlphaMat("RingAlpha", VFXProceduralTextures.WindRing), darkCyan, 0.35f, 2.3f, 0.26f));
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.92f + dir * 0.25f, ringRot, GetAdditiveMat("Ring", VFXProceduralTextures.WindRing, 1.35f), col, 0.40f, 2.1f, 0.22f));
            SpawnParticleBurst(pos + Vector3.up * 0.90f, VFXProceduralTextures.KonohaLeaf, new Color(0.42f, 0.88f, 0.34f, 0.96f), false,
                Mathf.RoundToInt(10 * GetQualityParticleMultiplier()), 1.8f, 4.8f, 0.14f, 0.24f, 0.72f, 0.14f);
            SpawnParticleBurst(pos + Vector3.up * 0.90f, VFXProceduralTextures.StarSpark, col, true,
                Mathf.RoundToInt(12 * GetQualityParticleMultiplier()), 2.0f, 5.5f, 0.08f, 0.18f, 0.28f, -0.05f);
        }

        public void PlayDoubleJumpBurst(Vector3 pos)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color cyan = new Color(0.26f, 0.88f, 1.0f, 0.92f);
            Color deepCyan = new Color(0.10f, 0.42f, 0.68f, 0.78f);
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.08f, Quaternion.Euler(90f, 0f, 0f), GetAlphaMat("RingAlpha", VFXProceduralTextures.WindRing), deepCyan, 0.35f, 2.4f, 0.32f));
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.12f, Quaternion.Euler(90f, 0f, 0f), GetAdditiveMat("Ring", VFXProceduralTextures.WindRing, 1.35f), cyan, 0.30f, 2.2f, 0.26f));
            SpawnParticleBurst(pos + Vector3.up * 0.14f, VFXProceduralTextures.StarSpark, cyan, true,
                Mathf.RoundToInt(10 * GetQualityParticleMultiplier()), 1.8f, 4.2f, 0.08f, 0.16f, 0.30f, 0.1f);
        }

        // =========================================================================
        // 4. FOOTSTEP DUST / LANDING RING / WATER CHAKRA RIPPLES
        // =========================================================================
        public void PlayFootDustOrWaterRipple(Vector3 pos, string surface)
        {
            if (!IsVisibleToCamera(pos, 38f)) return;
            if (surface == "water")
            {
                Color aqua = new Color(0.35f, 0.90f, 1.0f, 0.85f);
                StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.04f, Quaternion.Euler(90f, 0f, 0f),
                    GetAdditiveMat("Ring", VFXProceduralTextures.WindRing, 1.1f), aqua, 0.25f, 1.45f, 0.42f));
                SpawnParticleBurst(pos + Vector3.up * 0.08f, VFXProceduralTextures.SoftGlow, aqua, true,
                    Mathf.RoundToInt(6 * GetQualityParticleMultiplier()), 1.2f, 2.8f, 0.07f, 0.13f, 0.28f, 0.8f);
            }
            else
            {
                Color dust = surface == "sand" ? new Color(0.92f, 0.80f, 0.56f, 0.55f)
                           : surface == "snow" ? new Color(0.92f, 0.96f, 1.00f, 0.60f)
                           : new Color(0.86f, 0.83f, 0.78f, 0.45f);
                SpawnParticleBurst(pos + Vector3.up * 0.08f, VFXProceduralTextures.CloudPuff, dust, false,
                    Mathf.RoundToInt(5 * GetQualityParticleMultiplier()), 0.6f, 1.8f, 0.18f, 0.32f, 0.42f, -0.08f);
            }
        }

        public void PlayLandingDustRing(Vector3 pos, float impactSpeed)
        {
            if (!IsVisibleToCamera(pos, 45f)) return;
            float s = Mathf.Clamp(impactSpeed / 10f, 0.6f, 1.5f);
            Color dust = new Color(0.90f, 0.86f, 0.78f, 0.62f);
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f),
                GetAlphaMat("RingAlpha", VFXProceduralTextures.WindRing), dust, 0.4f * s, 2.4f * s, 0.38f));
            SpawnParticleBurst(pos + Vector3.up * 0.12f, VFXProceduralTextures.CloudPuff, dust, false,
                Mathf.RoundToInt(10 * s * GetQualityParticleMultiplier()), 1.5f, 3.8f, 0.24f, 0.46f, 0.48f, -0.05f);
        }

        // =========================================================================
        // 5. KAGE BUNSHIN ANIME SMOKE + KONOHA LEAVES + POP FLASH (Lush White Clouds, ZERO Grey Dots!)
        // =========================================================================
        public void PlayKageBunshinSmoke(Vector3 pos, bool includePuffs = true)
        {
            if (!IsVisibleToCamera(pos)) return;
            // Layer 1: Crisp dark-edged expanding wind pop ring + soft warm chakra pop flash (lets billowing clouds shine cleanly!)
            StartCoroutine(AnimateBillboardPulse(pos, GetAlphaMat("RingAlpha", VFXProceduralTextures.WindRing), new Color(0.24f, 0.38f, 0.54f, 0.72f), 0.40f, 2.55f, 0.26f, -150f));
            StartCoroutine(AnimateBillboardPulse(pos, GetAdditiveMat("Glow", VFXProceduralTextures.SoftGlow, 1.15f), new Color(0.92f, 0.98f, 1.0f, 0.58f), 0.35f, 1.85f, 0.16f, 0f));
            // Layer 2: Storm-4 manga-outlined billowing anime cloud puffs (varied sizes & upward curling drift!)
            if (includePuffs) SpawnParticleBurst(pos, VFXProceduralTextures.CloudPuff, new Color(1.00f, 1.00f, 1.00f, 0.96f), false,
                Mathf.RoundToInt(10 * GetQualityParticleMultiplier()), 0.95f, 2.7f, 0.48f, 1.04f, 0.53f, -0.26f);
            // Layer 3: Crisp vibrant Konoha green leaves fluttering outward!
            SpawnParticleBurst(pos, VFXProceduralTextures.KonohaLeaf, new Color(0.42f, 0.88f, 0.34f, 0.98f), false,
                Mathf.RoundToInt(12 * GetQualityParticleMultiplier()), 2.0f, 4.6f, 0.16f, 0.28f, 0.96f, 0.18f);
        }

        // =========================================================================
        // 6. SAKURA CHERRY BLOSSOM IMPACT (Ground Crack Decal + Rock Debris + Petals + Shockwave!)
        // =========================================================================
        public void PlaySakuraGroundSlam(Vector3 pos)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color pink = GetThemePrimaryColor(AnimeVFXTheme.Sakura);
            Color dust = new Color(0.86f, 0.78f, 0.68f, 0.72f);

            // Layer 1: Persistent Radial Ground Crack Decal (fades smoothly after 4.2s!)
            StartCoroutine(AnimateGroundDecal(pos + Vector3.up * 0.05f, GetAlphaMat("Crack", VFXProceduralTextures.GroundCrack), Color.white, 4.8f, 4.2f));
            // Layer 2: Expanding Cherry-Blossom Pink Shockwave Ring
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.14f, Quaternion.Euler(90f, 0f, 0f),
                GetAdditiveMat("Ring", VFXProceduralTextures.WindRing, 1.4f), pink, 0.5f, 6.2f, 0.44f));
            // Layer 3: Swirling Cherry Blossom Petals
            SpawnParticleBurst(pos + Vector3.up * 0.35f, VFXProceduralTextures.SakuraPetal, new Color(1f, 0.68f, 0.82f, 0.96f), false,
                Mathf.RoundToInt(26 * GetQualityParticleMultiplier()), 2.8f, 7.5f, 0.15f, 0.26f, 1.15f, 0.18f);
            // Layer 4: Warm Earth Dust Plume
            SpawnParticleBurst(pos + Vector3.up * 0.25f, VFXProceduralTextures.CloudPuff, dust, false,
                Mathf.RoundToInt(16 * GetQualityParticleMultiplier()), 2.2f, 5.4f, 0.42f, 0.80f, 0.72f, -0.06f);
            // Layer 5: 3D Flying Faceted Rock Debris Chunks!
            int rocks = Mathf.RoundToInt(10 * GetQualityParticleMultiplier());
            for (int i = 0; i < rocks; i++)
                StartCoroutine(AnimateRockDebris(pos + Vector3.up * 0.18f));
            // Layer 6: Pink-gold impact light flash
            StartCoroutine(AnimateFlashLight(pos + Vector3.up * 0.8f, pink, 1.8f, 5.2f, 0.28f));
        }

        // =========================================================================
        // 7. SAKURA MYSTICAL PALM HEAL (Radiant Emerald Lotus Floor Seal + Rising Motes — Never Washes Out!)
        // =========================================================================
        public void PlaySakuraHealLotus(Transform followTarget)
        {
            if (followTarget == null || !IsVisibleToCamera(followTarget.position)) return;
            Color emerald = GetThemePrimaryColor(AnimeVFXTheme.Medical);
            StartCoroutine(AnimateFollowFloorSeal(followTarget, GetAdditiveMat("Lotus", VFXProceduralTextures.LotusSeal, 1.25f), emerald, 3.8f, 1.85f));
            SpawnParticleBurst(followTarget.position + Vector3.up * 0.25f, VFXProceduralTextures.StarSpark, emerald, true,
                Mathf.RoundToInt(24 * GetQualityParticleMultiplier()), 1.0f, 2.8f, 0.12f, 0.24f, 1.25f, -0.45f);
            StartCoroutine(AnimateFlashLight(followTarget.position + Vector3.up * 0.57f, emerald, 1.1f, 4.8f, 0.85f));
        }

        // =========================================================================
        // 8. KAKASHI KAMUI SPATIAL VORTEX (Compact, Focused Spiral Warp — Never Blocks Screen!)
        // =========================================================================
        public void PlayKamuiVortex(Vector3 pos)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color crimson = GetThemePrimaryColor(AnimeVFXTheme.KamuiSpace);
            StartCoroutine(AnimateKamuiBillboard(pos, 2.35f, 1.35f));
            StartCoroutine(AnimateBillboardPulse(pos, GetAdditiveMat("Ring", VFXProceduralTextures.WindRing, 1.2f), new Color(0.55f, 0.25f, 0.95f, 0.85f), 2.4f, 0.25f, 1.15f, -380f));
            SpawnParticleBurst(pos, VFXProceduralTextures.StarSpark, crimson, true,
                Mathf.RoundToInt(18 * GetQualityParticleMultiplier()), 0.8f, 3.2f, 0.08f, 0.18f, 0.75f, 0f);
            StartCoroutine(AnimateFlashLight(pos, crimson, 4.2f, 7.5f, 0.65f));
        }

        // =========================================================================
        // 9. RASENGAN HIGH-IMPACT GROUND SHOCKWAVE (Crater + Deep Cobalt Ring + 3D Rock Debris + Sparks!)
        // =========================================================================
        public void PlayRasenganGroundBurst(Vector3 pos)
        {
            if (!IsVisibleToCamera(pos)) return;
            Color cyan = GetThemePrimaryColor(AnimeVFXTheme.Chakra);
            Color deepCobalt = new Color(0.06f, 0.32f, 0.78f, 0.88f);
            // Ground impact crater decal + dual daylight-readable wind shockwave rings!
            StartCoroutine(AnimateGroundDecal(pos + Vector3.up * 0.05f, GetAlphaMat("Crack", VFXProceduralTextures.GroundCrack), new Color(0.24f, 0.20f, 0.18f, 0.85f), 3.4f, 3.2f));
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.09f, Quaternion.Euler(90f, 0f, 0f), GetAlphaMat("RingAlpha", VFXProceduralTextures.WindRing), deepCobalt, 0.45f, 5.2f, 0.46f));
            StartCoroutine(AnimateGroundRing(pos + Vector3.up * 0.13f, Quaternion.Euler(90f, 0f, 0f), GetAdditiveMat("Ring", VFXProceduralTextures.WindRing, 1.55f), cyan, 0.40f, 4.8f, 0.42f));
            StartCoroutine(AnimateBillboardPulse(pos + Vector3.up * 0.95f, GetAdditiveMat("ImpactLines", VFXProceduralTextures.ImpactLines, 1.80f), cyan, 0.6f, 4.2f, 0.26f, 200f));
            SpawnParticleBurst(pos + Vector3.up * 0.30f, VFXProceduralTextures.StarSpark, cyan, true,
                Mathf.RoundToInt(28 * GetQualityParticleMultiplier()), 3.2f, 8.2f, 0.11f, 0.24f, 0.52f, -0.15f);
            // Flying 3D rock pebbles kicked up by the hurricane wind blast!
            int rocks = Mathf.RoundToInt(7 * GetQualityParticleMultiplier());
            for (int i = 0; i < rocks; i++)
                StartCoroutine(AnimateRockDebris(pos + Vector3.up * 0.16f));
            StartCoroutine(AnimateFlashLight(pos + Vector3.up * 1.1f, cyan, 1.75f, 5.5f, 0.36f));
        }

        // =========================================================================
        // 10. BOSS DANGER TELEGRAPH RING (Crystal-clear Dodge Timing & Hitbox Readability!)
        // =========================================================================
        public void PlayBossDangerTelegraph(Vector3 pos, float radius, float duration = 0.85f)
        {
            if (!IsVisibleToCamera(pos, 75f)) return;
            StartCoroutine(AnimateGroundDecal(pos + Vector3.up * 0.07f, GetAdditiveMat("Ring", VFXProceduralTextures.WindRing, 1.35f),
                new Color(1.0f, 0.18f, 0.16f, 0.85f), radius * 2.0f, duration));
        }

        // =========================================================================
        // COROUTINE ANIMATORS (ZERO-GC POOL RETURN!)
        // =========================================================================
        IEnumerator AnimateBillboardPulse(Vector3 pos, Material mat, Color col, float startSc, float endSc, float dur, float spinSpeed)
        {
            var go = RentQuad(mat);
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock();
            go.transform.position = pos;
            float spin = UnityEngine.Random.Range(0f, 360f);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                spin += spinSpeed * Time.deltaTime;
                if (Camera.main != null)
                    go.transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, spin);
                float sc = Mathf.Lerp(startSc, endSc, Mathf.Pow(u, 0.55f));
                go.transform.localScale = Vector3.one * sc;
                float a = u < 0.2f ? (u / 0.2f) : (1f - (u - 0.2f) / 0.8f);
                mpb.SetColor("_Color", new Color(col.r, col.g, col.b, col.a * a));
                mr.SetPropertyBlock(mpb);
                yield return null;
            }
            ReturnQuad(go);
        }

        IEnumerator AnimateGroundRing(Vector3 pos, Quaternion rot, Material mat, Color col, float startSc, float endSc, float dur)
        {
            var go = RentQuad(mat);
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock();
            go.transform.position = pos;
            go.transform.rotation = rot;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float sc = Mathf.Lerp(startSc, endSc, Mathf.Pow(u, 0.45f));
                go.transform.localScale = Vector3.one * sc;
                go.transform.Rotate(0f, 0f, 120f * Time.deltaTime, Space.Self);
                float a = u < 0.15f ? (u / 0.15f) : (1f - (u - 0.15f) / 0.85f);
                mpb.SetColor("_Color", new Color(col.r, col.g, col.b, col.a * a));
                mr.SetPropertyBlock(mpb);
                yield return null;
            }
            ReturnQuad(go);
        }

        IEnumerator AnimateGroundDecal(Vector3 pos, Material mat, Color col, float scale, float dur)
        {
            var go = RentQuad(mat);
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock();
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * scale;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float a = u < 0.08f ? (u / 0.08f) : (u > 0.72f ? (1f - (u - 0.72f) / 0.28f) : 1f);
                mpb.SetColor("_Color", new Color(col.r, col.g, col.b, col.a * a));
                mr.SetPropertyBlock(mpb);
                yield return null;
            }
            ReturnQuad(go);
        }

        IEnumerator AnimateFollowFloorSeal(Transform target, Material mat, Color col, float scale, float dur)
        {
            var go = RentQuad(mat);
            var mr = go.GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock();
            float yaw = 0f;
            float t = 0f;
            while (t < dur && target != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                yaw += 75f * Time.deltaTime;
                go.transform.position = target.position + Vector3.up * 0.08f;
                go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                float sc = scale * (u < 0.18f ? Mathf.Lerp(0.35f, 1.0f, u / 0.18f) : 1.0f + 0.06f * Mathf.Sin(t * 6f));
                go.transform.localScale = Vector3.one * sc;
                float a = u < 0.15f ? (u / 0.15f) : (u > 0.72f ? (1f - (u - 0.72f) / 0.28f) : 0.90f);
                mpb.SetColor("_Color", new Color(col.r, col.g, col.b, a));
                mr.SetPropertyBlock(mpb);
                yield return null;
            }
            ReturnQuad(go);
        }

        IEnumerator AnimateKamuiBillboard(Vector3 pos, float maxScale, float dur)
        {
            var go = RentQuad(GetKamuiMat());
            go.transform.position = pos;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                if (Camera.main != null) go.transform.rotation = Camera.main.transform.rotation;
                float sc = maxScale * Mathf.Sin(u * Mathf.PI);
                go.transform.localScale = Vector3.one * Mathf.Max(0.05f, sc);
                yield return null;
            }
            ReturnQuad(go);
        }

        IEnumerator AnimateRockDebris(Vector3 origin)
        {
            var go = RentRock();
            go.transform.position = origin + new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), 0f, UnityEngine.Random.Range(-0.6f, 0.6f));
            go.transform.localScale = new Vector3(1f, 0.65f, 0.78f) * UnityEngine.Random.Range(0.075f, 0.19f);
            Vector3 vel = new Vector3(UnityEngine.Random.Range(-4.5f, 4.5f), UnityEngine.Random.Range(4.8f, 8.2f), UnityEngine.Random.Range(-4.5f, 4.5f));
            Vector3 spin = UnityEngine.Random.onUnitSphere * 380f;
            float floorY = origin.y - 0.12f;
            float t = 0f;
            const float dur = 1.15f;
            while (t < dur)
            {
                t += Time.deltaTime;
                vel.y -= 18.5f * Time.deltaTime;
                Vector3 p = go.transform.position + vel * Time.deltaTime;
                if (p.y < floorY) { p.y = floorY; vel.y = Mathf.Abs(vel.y) * 0.35f; vel.x *= 0.6f; vel.z *= 0.6f; }
                go.transform.position = p;
                go.transform.Rotate(spin * Time.deltaTime);
                if (t > dur * 0.75f) go.transform.localScale *= Mathf.Clamp01(1f - Time.deltaTime * 4f);
                yield return null;
            }
            ReturnRock(go);
        }

        IEnumerator AnimateFlashLight(Vector3 pos, Color col, float peakIntensity, float range, float dur)
        {
            if (_lightPool.Count == 0) yield break;
            var l = _lightPool.Pop();
            l.gameObject.SetActive(true);
            l.transform.position = pos;
            l.color = col;
            l.range = range;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                l.intensity = peakIntensity * (1f - Mathf.Clamp01(t / dur));
                yield return null;
            }
            l.intensity = 0f;
            l.gameObject.SetActive(false);
            _lightPool.Push(l);
        }

        public void SpawnParticleBurst(Vector3 pos, Texture2D tex, Color col, bool additive, int count,
            float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float gravity)
        {
            if (count <= 0) return;
            var ps = _burstPsPool.Count > 0 ? _burstPsPool.Pop() : CreatePoolBurstPS();
            ps.gameObject.SetActive(true);
            ps.transform.position = pos;

            var main = ps.main;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = col;
            main.gravityModifier = gravity;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = additive
                ? GetAdditiveMat("PS_Add_" + tex.name, tex, 1.25f)
                : GetAlphaMat("PS_Alp_" + tex.name, tex);

            ps.Clear();
            ps.Emit(count);
            StartCoroutine(ReturnBurstPSAfter(ps, life + 0.15f));
        }

        IEnumerator ReturnBurstPSAfter(ParticleSystem ps, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (ps != null)
            {
                ps.Clear();
                ps.gameObject.SetActive(false);
                _burstPsPool.Push(ps);
            }
        }

        // =========================================================================
        // MATERIAL & POOL HELPERS
        // =========================================================================
        Material GetAdditiveMat(string key, Texture2D tex, float intensity)
        {
            if (_matCache.TryGetValue(key, out var m)) return m;
            Shader sh = additiveTemplate != null ? additiveTemplate.shader : Shader.Find("Naruto/AnimeVFXAdditive");
            m = new Material(sh);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Intensity", intensity);
            _matCache[key] = m;
            return m;
        }

        Material GetAlphaMat(string key, Texture2D tex)
        {
            if (_matCache.TryGetValue(key, out var m)) return m;
            Shader sh = alphaTemplate != null ? alphaTemplate.shader : Shader.Find("Naruto/AnimeVFXAlpha");
            m = new Material(sh);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_Color", Color.white);
            _matCache[key] = m;
            return m;
        }

        Material GetKamuiMat()
        {
            if (_matCache.TryGetValue("Kamui", out var m)) return m;
            Shader sh = kamuiTemplate != null ? kamuiTemplate.shader : Shader.Find("Naruto/KamuiDistort");
            m = new Material(sh);
            _matCache["Kamui"] = m;
            return m;
        }

        GameObject RentQuad(Material mat)
        {
            var go = _quadPool.Count > 0 ? _quadPool.Pop() : CreatePoolQuad();
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.SetActive(true);
            ActivePooledCount++;
            return go;
        }

        void ReturnQuad(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            _quadPool.Push(go);
            ActivePooledCount = Mathf.Max(0, ActivePooledCount - 1);
        }

        GameObject RentRock()
        {
            var go = _rockPool.Count > 0 ? _rockPool.Pop() : CreatePoolRock();
            go.SetActive(true);
            return go;
        }

        void ReturnRock(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            _rockPool.Push(go);
        }

        GameObject CreatePoolQuad()
        {
            var go = new GameObject("VFX_Quad");
            go.transform.SetParent(_poolRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        GameObject CreatePoolRock()
        {
            var go = new GameObject("VFX_Rock");
            go.transform.SetParent(_poolRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = _rockMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            if (rockDebrisMaterial != null) mr.sharedMaterial = rockDebrisMaterial;
            go.SetActive(false);
            return go;
        }

        ParticleSystem CreatePoolBurstPS()
        {
            var go = new GameObject("VFX_BurstPS");
            go.transform.SetParent(_poolRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;

            var emit = ps.emission;
            emit.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var szLife = ps.sizeOverLifetime;
            szLife.enabled = true;
            szLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 0.1f));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            go.SetActive(false);
            return ps;
        }

        Light CreatePoolLight()
        {
            var go = new GameObject("VFX_FlashLight");
            go.transform.SetParent(_poolRoot, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            go.SetActive(false);
            return l;
        }

        static Mesh BuildCenteredQuadMesh()
        {
            var m = new Mesh { name = "VFX_QuadMesh" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        static Mesh BuildFacetedRockMesh()
        {
            var m = new Mesh { name = "VFX_RockMesh" };
            m.vertices = new[]
            {
                new Vector3(0, 0.5f, 0), new Vector3(0.48f, 0.08f, 0.22f), new Vector3(-0.42f, 0.12f, 0.34f),
                new Vector3(-0.35f, -0.05f, -0.45f), new Vector3(0.38f, -0.08f, -0.36f), new Vector3(0, -0.48f, 0)
            };
            // Outward winding keeps the ink pass behind the lit faces.
            m.triangles = new[] { 0,2,1, 0,3,2, 0,4,3, 0,1,4, 5,1,2, 5,2,3, 5,3,4, 5,4,1 };
            var cols = new Color32[6];
            for (int i = 0; i < 6; i++) cols[i] = new Color32(126, 114, 102, 255);
            m.colors32 = cols;
            m.RecalculateNormals();
            return m;
        }
    }
}
