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

        public static void EnsureBuilt()
        {
            if (_built && SoftGlow != null) return;
            _built = true;

            SoftGlow      = BuildTex(128, "VFX_SoftGlow",      EvalSoftGlow);
            WindRing      = BuildTex(256, "VFX_WindRing",      EvalWindRing);
            StarSpark     = BuildTex(128, "VFX_StarSpark",     EvalStarSpark);
            CloudPuff     = BuildTex(128, "VFX_CloudPuff",     EvalCloudPuff);
            SlashCrescent = BuildTex(256, "VFX_SlashCrescent", EvalSlashCrescent);
            GroundCrack   = BuildTex(256, "VFX_GroundCrack",   EvalGroundCrack);
            SakuraPetal   = BuildTex(64,  "VFX_SakuraPetal",   EvalSakuraPetal);
            KonohaLeaf    = BuildTex(64,  "VFX_KonohaLeaf",    EvalKonohaLeaf);
            LotusSeal     = BuildTex(256, "VFX_LotusSeal",     EvalLotusSeal);
        }

        static Texture2D BuildTex(int sz, string name, System.Func<float, float, Color> eval)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[sz * sz];
            float inv = 1f / (sz - 1);
            for (int y = 0; y < sz; y++)
            {
                float v = y * inv;
                for (int x = 0; x < sz; x++)
                    px[y * sz + x] = eval(x * inv, v);
            }
            tex.SetPixels(px);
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
            float mainRing = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.11f, 2f));
            float innerRing = Mathf.Exp(-Mathf.Pow((r - 0.52f) / 0.06f, 2f)) * 0.55f;
            float streaks = 0.65f + 0.35f * Mathf.Sin(ang * 7f + r * 8f);
            float a = Mathf.Clamp01((mainRing + innerRing) * streaks * Mathf.Clamp01((1f - r) * 5f));
            return new Color(a, a, a, a);
        }

        static Color EvalStarSpark(float u, float v)
        {
            float dx = Mathf.Abs(u - 0.5f) * 2f;
            float dy = Mathf.Abs(v - 0.5f) * 2f;
            float cross = Mathf.Exp(-dx * 11f) * Mathf.Exp(-dy * 2.2f) + Mathf.Exp(-dy * 11f) * Mathf.Exp(-dx * 2.2f);
            float core = Mathf.Exp(-(dx * dx + dy * dy) * 14f);
            float a = Mathf.Clamp01(cross * 0.85f + core);
            return new Color(a, a, a, a);
        }

        static Color EvalCloudPuff(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            // Multi-lobe stylized cel smoke puff (rounded hand-drawn Naruto cloud silhouette!)
            Vector2[] lobes =
            {
                new Vector2( 0.00f,  0.04f), new Vector2(-0.32f, -0.06f), new Vector2(0.32f, -0.04f),
                new Vector2(-0.18f,  0.26f), new Vector2( 0.20f,  0.24f), new Vector2(0.00f, -0.22f)
            };
            float[] rads = { 0.48f, 0.36f, 0.36f, 0.33f, 0.32f, 0.34f };
            float dMin = 10f;
            for (int i = 0; i < lobes.Length; i++)
                dMin = Mathf.Min(dMin, Vector2.Distance(p, lobes[i]) / rads[i]);
            float alpha = 1f - Smooth(0.78f, 1.02f, dMin);
            // Soft top-lit cel value stored in RGB for NarutoAnimeVFXAlpha!
            float shade = Mathf.Clamp01(0.55f + (v - 0.35f) * 0.85f - dMin * 0.25f);
            return new Color(shade, shade, shade, alpha);
        }

        static Color EvalSlashCrescent(float u, float v)
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            float ang = Mathf.Atan2(p.y, p.x); // -PI..PI
            // Sweeping 210-degree anime crescent thicker at leading edge, razor sharp at tail!
            float angNorm = Mathf.Clamp01((ang + 1.85f) / 3.45f);
            float inArc = (ang > -1.85f && ang < 1.60f) ? 1f : 0f;
            float taper = Mathf.Sin(angNorm * Mathf.PI);
            float thickness = Mathf.Lerp(0.03f, 0.22f, taper);
            float radialDist = Mathf.Abs(r - (0.76f - (1f - taper) * 0.04f));
            float band = Mathf.Clamp01(1f - radialDist / Mathf.Max(0.01f, thickness));
            float edge = Mathf.Pow(band, 1.45f) * inArc * Mathf.Pow(taper, 0.55f);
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

        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(0.0001f, e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
