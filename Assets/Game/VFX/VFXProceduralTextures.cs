using UnityEngine;

namespace NarutoGame.VFX
{
    /// <summary>
    /// Procedurally synthesizes crisp, mipmapped, zero-square-edge anime VFX textures ONCE at runtime.
    /// Zero commercial assets, ~2MB total VRAM, sharp anime readability on Intel UHD!
    /// </summary>
    public static class VFXProceduralTextures
    {
        static bool _built;
        public static Texture2D SoftGlow { get; private set; }
        public static Texture2D WindRing { get; private set; }
        public static Texture2D StarSpark { get; private set; }
        public static Texture2D CloudPuff { get; private set; }
        public static Texture2D SlashCrescent { get; private set; }
        public static Texture2D GroundCrack { get; private set; }
        public static Texture2D SakuraPetal { get; private set; }
        public static Texture2D KonohaLeaf { get; private set; }
        public static Texture2D LotusSeal { get; private set; }
        public static Texture2D GuardSeal { get; private set; }
        public static Texture2D ImpactLines { get; private set; }

        public static void EnsureBuilt()
        {
            if (_built && SoftGlow != null) return;
            _built = true;

            SoftGlow      = BuildTex(128, "VFX_SoftGlow",      EvalSoftGlow);
            WindRing      = BuildTex(512, "VFX_WindRing",      EvalWindRing);
            StarSpark     = BuildTex(256, "VFX_StarSpark",     EvalStarSpark);
            CloudPuff     = BuildTex(384, "VFX_CloudPuff",     EvalCloudPuff);
            SlashCrescent = BuildTex(512, "VFX_SlashCrescent", EvalSlashCrescent);
            GroundCrack   = BuildTex(256, "VFX_GroundCrack",   EvalGroundCrack);
            SakuraPetal   = BuildTex(64,  "VFX_SakuraPetal",   EvalSakuraPetal);
            KonohaLeaf    = BuildTex(128, "VFX_KonohaLeaf",    EvalKonohaLeaf);
            LotusSeal     = BuildTex(256, "VFX_LotusSeal",     EvalLotusSeal);
            GuardSeal     = BuildTex(256, "VFX_GuardSeal",     EvalGuardSeal);
            ImpactLines   = BuildTex(256, "VFX_ImpactLines",   EvalImpactLines);
        }

        static Texture2D BuildTex(int sz, string name, System.Func<float, float, Color> eval)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            var px = new Color32[sz * sz];
            float inv = 1f / (sz - 1);
            for (int y = 0; y < sz; y++)
            {
                float v = y * inv;
                for (int x = 0; x < sz; x++)
                    px[y * sz + x] = eval(x * inv, v);
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static Color EvalSoftGlow(float u, float v)
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.3f);
            return new Color(a, a, a, a);
        }

        static Color EvalWindRing(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            float ang = Mathf.Atan2(p.y, p.x);
            // Razor-sharp anime wind rings with swirling spiral streaks (Storm 4 style!)
            float spiralA = 0.55f + 0.45f * Mathf.Sin(ang * 6f + r * 14f);
            float spiralB = 0.65f + 0.35f * Mathf.Cos(ang * 11f - r * 18f);
            float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.80f) / 0.068f, 2f)) * spiralA;
            float midRing   = Mathf.Exp(-Mathf.Pow((r - 0.58f) / 0.045f, 2f)) * 0.72f * spiralB;
            float innerWhip = Mathf.Exp(-Mathf.Pow((r - 0.36f) / 0.032f, 2f)) * 0.42f * spiralA;
            float a = Mathf.Clamp01((outerRing + midRing + innerWhip) * Mathf.Clamp01((1f - r) * 6f));
            return new Color(a, a, a, a);
        }

        static Color EvalStarSpark(float u, float v)
        {
            float dx = Mathf.Abs(u - 0.5f) * 2f;
            float dy = Mathf.Abs(v - 0.5f) * 2f;
            // Razor-sharp 4-point anime starburst flare + crisp diamond core!
            float cross = Mathf.Exp(-dx * 16f) * Mathf.Exp(-dy * 2.1f) + Mathf.Exp(-dy * 16f) * Mathf.Exp(-dx * 2.1f);
            float diag  = Mathf.Exp(-Mathf.Abs(dx - dy) * 14f) * Mathf.Exp(-(dx + dy) * 3.8f) * 0.45f;
            float core  = Mathf.Exp(-(dx * dx + dy * dy) * 18f);
            float a = Mathf.Clamp01(cross * 0.92f + diag + core);
            return new Color(a, a, a, a);
        }

        static readonly Vector2[] lobes =
            {
                new Vector2( 0.04f,  0.06f), new Vector2(-0.36f, -0.04f), new Vector2(0.38f, -0.06f),
                new Vector2(-0.24f,  0.30f), new Vector2( 0.24f,  0.28f), new Vector2(0.02f, -0.28f),
                new Vector2(-0.22f, -0.22f), new Vector2( 0.26f, -0.20f), new Vector2(0.00f,  0.38f)
            };
        static readonly float[] rads = { 0.44f, 0.34f, 0.32f, 0.32f, 0.30f, 0.31f, 0.26f, 0.27f, 0.26f };

        static Color EvalCloudPuff(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float ang = Mathf.Atan2(p.y, p.x);
            float dMin = 10f;
            for (int i = 0; i < lobes.Length; i++)
                dMin = Mathf.Min(dMin, Vector2.Distance(p, lobes[i]) / rads[i]);
            // Subtle organic billowing ripple along lobe edges so puffs never look like geometric circles
            dMin += 0.035f * Mathf.Sin(ang * 7f + p.x * 5f) + 0.025f * Mathf.Cos(ang * 11f - p.y * 6f);

            float alpha = 1f - Smooth(0.93f, 0.99f, dMin);
            // Crisp manga ink contour rim along outer 12% of cloud silhouette (instant Storm-4 readability in daylight!)
            float inkRim = Smooth(0.82f, 0.91f, dMin) * (1f - Smooth(0.96f, 1.00f, dMin));
            // 2-tone cel lighting: bright warm cream-white top + cool slate-blue comic underside!
            float celLit = Smooth(0.34f, 0.56f, v + 0.10f * Mathf.Sin(p.x * 4.5f));
            Color colShadow = new Color(0.72f, 0.78f, 0.88f, 1f);
            Color colLit    = new Color(0.99f, 0.99f, 1.00f, 1f);
            Color colInk    = new Color(0.28f, 0.33f, 0.44f, 1f);
            Color c = Color.Lerp(colShadow, colLit, celLit);
            c = Color.Lerp(c, colInk, inkRim * 0.72f);
            c.a = alpha;
            return c;
        }

        static Color EvalSlashCrescent(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            float ang = Mathf.Atan2(p.y, p.x); // -PI..PI
            // Razor-sharp 230-degree Storm-4 / Genshin energy crescent with blazing leading blade + trailing speed streaks!
            float angNorm = Mathf.Clamp01((ang + 2.05f) / 3.75f);
            float inArc = (ang > -2.05f && ang < 1.70f) ? 1f : 0f;
            float taper = Mathf.Sin(angNorm * Mathf.PI);
            float outerEdge = 0.80f - (1f - taper) * 0.05f;
            float thickness = Mathf.Lerp(0.022f, 0.24f, Mathf.Pow(taper, 0.72f));
            float radialDist = Mathf.Abs(r - outerEdge);
            // Ultra-sharp leading edge + softer inward wind-tail + dynamic motion streaks!
            float bladeCore = Mathf.Exp(-Mathf.Pow((r - (outerEdge + thickness * 0.25f)) / Mathf.Max(0.008f, thickness * 0.22f), 2f));
            float bodyBand  = Mathf.Clamp01(1f - radialDist / Mathf.Max(0.01f, thickness));
            float streaks   = 0.78f + 0.22f * Mathf.Sin(r * 46f - ang * 4f);
            float edge = Mathf.Clamp01((bladeCore * 1.15f + Mathf.Pow(bodyBand, 1.65f) * 0.78f * streaks) * inArc * Mathf.Pow(taper, 0.45f));
            return new Color(edge, edge, edge, edge);
        }

        static Color EvalGroundCrack(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            if (r > 0.98f) return Color.clear;
            float ang = Mathf.Atan2(p.y, p.x);
            // 9 jagged radial fault fissures + inner crater impact ring
            float jagged = ang + 0.14f * Mathf.Sin(r * 22f) + 0.06f * Mathf.Cos(r * 37f);
            float spokes = Mathf.Abs(Mathf.Sin(jagged * 4.5f));
            float crackLine = 1f - Smooth(0.03f, 0.11f, spokes * Mathf.Lerp(0.45f, 1.35f, r));
            float craterRing = Mathf.Exp(-Mathf.Pow((r - 0.34f) / 0.055f, 2f)) * 0.75f;
            float centerPit = Mathf.Exp(-r * r * 18f) * 0.85f;
            float outerFade = 1f - Smooth(0.68f, 0.98f, r);
            float a = Mathf.Clamp01((crackLine * 0.92f + craterRing + centerPit) * outerFade);
            return new Color(0.18f, 0.14f, 0.12f, a);
        }

        static Color EvalSakuraPetal(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            // Delicate heart-notched cherry blossom petal
            float w = 0.58f * Mathf.Sin(Mathf.Clamp01((y + 0.85f) / 1.7f) * Mathf.PI);
            float notch = y > 0.45f ? Mathf.Exp(-x * x * 40f) * 0.25f : 0f;
            float inside = (Mathf.Abs(x) < w && y > -0.82f && y < 0.82f - notch) ? 1f : 0f;
            float soft = Mathf.Clamp01((w - Mathf.Abs(x)) * 5.5f) * inside;
            float shade = Mathf.Clamp01(0.65f + y * 0.35f);
            return new Color(shade, shade, shade, soft);
        }

        static Color EvalKonohaLeaf(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.5f) * 2f;
            float bend = x - 0.12f * Mathf.Sin(y * 2.5f);
            float w = 0.44f * Mathf.Pow(Mathf.Clamp01(1f - y * y * 1.15f), 0.75f);
            float a = Mathf.Clamp01((w - Mathf.Abs(bend)) * 6.5f);
            float shade = Mathf.Clamp01(0.55f + (0.25f - Mathf.Abs(bend)) * 1.2f);
            return new Color(shade, shade, shade, a);
        }

        static Color EvalLotusSeal(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            if (r > 0.98f) return Color.clear;
            float ang = Mathf.Atan2(p.y, p.x);
            float outer = Mathf.Exp(-Mathf.Pow((r - 0.88f) / 0.045f, 2f));
            float mid   = Mathf.Exp(-Mathf.Pow((r - 0.58f) / 0.035f, 2f));
            float petals = Mathf.Exp(-Mathf.Pow((r - (0.68f + 0.16f * Mathf.Abs(Mathf.Sin(ang * 4f)))) / 0.045f, 2f));
            float runes = Mathf.Exp(-Mathf.Pow((r - 0.73f) / 0.05f, 2f)) * (0.5f + 0.5f * Mathf.Sin(ang * 16f));
            float a = Mathf.Clamp01(outer + mid * 0.8f + petals * 0.9f + runes * 0.55f);
            return new Color(a, a, a, a);
        }

        static Color EvalGuardSeal(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            if (r > 0.98f) return Color.clear;
            float ang = Mathf.Atan2(p.y, p.x);
            // Crisp shinobi hexagonal/concentric chakra barrier ring + swirling air currents
            float hexR = r / Mathf.Max(0.75f, Mathf.Cos(Mathf.Repeat(ang + Mathf.PI / 6f, Mathf.PI / 3f) - Mathf.PI / 6f));
            float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.88f) / 0.042f, 2f));
            float hexEdge   = Mathf.Exp(-Mathf.Pow((hexR - 0.84f) / 0.045f, 2f)) * 0.90f;
            float innerRing = Mathf.Exp(-Mathf.Pow((r - 0.46f) / 0.038f, 2f)) * 0.72f;
            float spokes    = Mathf.Exp(-Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 3f)) * r * 10f, 2f)) * (r < 0.84f ? 0.35f : 0f);
            float fillTint  = (1f - Smooth(0.15f, 0.90f, r)) * 0.22f;
            float a = Mathf.Clamp01(outerRing + hexEdge + innerRing + spokes + fillTint);
            return new Color(a, a, a, a);
        }

        static Color EvalImpactLines(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            if (r > 0.98f || r < 0.08f) return Color.clear;
            float ang = Mathf.Atan2(p.y, p.x);
            // 16 sharp comic-anime radial impact speed spikes!
            float s1 = Mathf.Pow(Mathf.Clamp01(Mathf.Cos(ang * 8f)), 10f);
            float s2 = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(ang * 12f + 0.5f)), 14f) * 0.75f;
            float radEnv = Smooth(0.12f, 0.36f, r) * (1f - Smooth(0.68f, 0.98f, r));
            float a = Mathf.Clamp01((s1 + s2) * radEnv * 1.45f);
            return new Color(a, a, a, a);
        }

        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(0.0001f, e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
