using System.Collections.Generic;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    /// <summary>
    /// High-Craft Genshin-Inspired Anime HUD for the Naruto + Konoha Vertical Slice:
    ///   - Bottom-left: Golden-rimmed circular Hand-Painted Naruto Portrait (`Portrait_Naruto_HUD`) +
    ///     sleek emerald HP bar with delayed warm-gold damage lag + radiant cerulean Chakra bar +
    ///     amber Stamina bar + clean hero name badge ("UZUMAKI NARUTO • Lv.28")
    ///   - Bottom-right: Circular painted Jutsu skill buttons (`Icon_Rasengan`, `Icon_ShadowClone`,
    ///     `Icon_Kunai`, Dodge) with real cooldown fills & clean minimal keycaps
    ///   - Top-left: Subtle Konoha location & landmark pill (auto-updates as Naruto runs from South Gate
    ///     -> Đại Lộ Konoha -> Cầu Konoha -> Quán Mì Ichiraku -> Quảng Trường Hokage!)
    ///   - Top-center: Sleek anime Boss / Rival Duel HP Bar during the Konoha Plaza fight
    ///   - Floating 3D-to-2D anime damage numbers & reaction banners
    ///   - STRICTLY NO DEBUG BOXES AND NO SUBTITLES (TODO_SUBTITLE preserved cleanly!)
    /// </summary>
    public sealed class VerticalSliceAnimeHUD : MonoBehaviour
    {
        public static VerticalSliceAnimeHUD Instance { get; private set; }

        [Header("Hand-Painted Anime HUD Textures (Serialized in Scene)")]
        public Texture2D portraitNaruto;
        public Texture2D iconRasengan;
        public Texture2D iconShadowClone;
        public Texture2D iconKunai;

        [Header("Display Control")]
        public bool hideHudForPortraitShot = false;
        public EnemyAIController featuredRival;

        // TODO_SUBTITLE: Subtitle slot intentionally disabled & empty per user specification.
        public const bool SubtitlesEnabled = false;

        Texture2D _whiteTex;
        Texture2D _circleMaskTex;
        Texture2D _circleBorderTex;
        Texture2D _portraitCircularTex;
        Texture2D _rasenganCircTex;
        Texture2D _cloneCircTex;
        Texture2D _kunaiCircTex;
        Texture2D _barGradGreen;
        Texture2D _barGradBlue;
        Texture2D _barGradRed;

        GUIStyle _titleStyle;
        GUIStyle _subStyle;
        GUIStyle _keyStyle;
        GUIStyle _numStyle;
        GUIStyle _dmgStyle;
        GUIStyle _locStyle;
        GUIStyle _bossStyle;

        float _hpDisplay = 1f;
        float _hpLag = 1f;
        float _chakraDisplay = 1f;
        float _staminaDisplay = 1f;
        float _bossHpDisplay = 1f;
        float _bossHpLag = 1f;

        string _currentLandmark = "CỔNG NAM LÀNG LÁ • KONOHAGAKURE";
        float _landmarkBannerTimer = 3.5f;

        struct FloatingDmg
        {
            public Vector3 worldPos;
            public string text;
            public Color color;
            public float age;
            public bool isCrit;
        }
        readonly List<FloatingDmg> _dmgs = new List<FloatingDmg>(24);

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildProceduralGuiTextures();
        }

        void Start()
        {
            if (CombatController.Instance != null)
            {
                CombatController.Instance.OnHitLanded -= HandleHitLanded;
                CombatController.Instance.OnHitLanded += HandleHitLanded;
            }
        }

        void OnDestroy()
        {
            if (CombatController.Instance != null)
                CombatController.Instance.OnHitLanded -= HandleHitLanded;
        }

        void HandleHitLanded(string reaction, Vector3 pos, float dmg, bool isCrit)
        {
            _dmgs.Add(new FloatingDmg
            {
                worldPos = pos + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.25f), 0f),
                text = isCrit ? $"{Mathf.RoundToInt(dmg)}!" : $"{Mathf.RoundToInt(dmg)}",
                color = isCrit ? new Color(1.0f, 0.84f, 0.22f, 1f) : new Color(0.96f, 0.99f, 1.0f, 1f),
                age = 0f,
                isCrit = isCrit
            });
            if (!string.IsNullOrEmpty(reaction))
            {
                _dmgs.Add(new FloatingDmg
                {
                    worldPos = pos + Vector3.up * 0.45f,
                    text = reaction,
                    color = new Color(0.35f, 0.92f, 1.0f, 1f),
                    age = 0f,
                    isCrit = true
                });
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var active = PartyManager.Instance != null ? PartyManager.Instance.ActiveMember : null;
            if (active != null)
            {
                float hpTarget = Mathf.Clamp01(active.currentHp / Mathf.Max(1f, active.maxHp));
                float ckTarget = Mathf.Clamp01(active.currentChakra / Mathf.Max(1f, active.maxChakra));
                float stTarget = Mathf.Clamp01(active.currentStamina / Mathf.Max(1f, active.maxStamina));
                _hpDisplay = Mathf.Lerp(_hpDisplay, hpTarget, dt * 12f);
                _hpLag = _hpLag > _hpDisplay ? Mathf.MoveTowards(_hpLag, _hpDisplay, dt * 0.24f) : _hpDisplay;
                _chakraDisplay = Mathf.Lerp(_chakraDisplay, ckTarget, dt * 12f);
                _staminaDisplay = Mathf.Lerp(_staminaDisplay, stTarget, dt * 14f);

                if (active.actorObject != null)
                    UpdateLandmark(active.actorObject.transform.position);
            }

            if (featuredRival != null && featuredRival.IsAlive)
            {
                float bHp = Mathf.Clamp01(featuredRival.CurrentHp / Mathf.Max(1f, featuredRival.MaxHp));
                _bossHpDisplay = Mathf.Lerp(_bossHpDisplay, bHp, dt * 10f);
                _bossHpLag = _bossHpLag > _bossHpDisplay ? Mathf.MoveTowards(_bossHpLag, _bossHpDisplay, dt * 0.22f) : _bossHpDisplay;
            }

            if (_landmarkBannerTimer > 0f) _landmarkBannerTimer -= dt;

            for (int i = _dmgs.Count - 1; i >= 0; i--)
            {
                var d = _dmgs[i];
                d.age += dt;
                d.worldPos += Vector3.up * (1.25f * dt);
                if (d.age > 0.95f) _dmgs.RemoveAt(i);
                else _dmgs[i] = d;
            }
        }

        void UpdateLandmark(Vector3 pos)
        {
            // Unity Z corresponds to Konoha South->North avenue (SouthGate Z≈-154, Bridge Z≈-47, Ichiraku Z≈-32, Hokage Plaza Z≈+5)
            string next;
            if (pos.z < -125f) next = "CỔNG NAM LÀNG LÁ • KONOHAGAKURE";
            else if (pos.z < -58f) next = "ĐẠI LỘ NAM KONOHA";
            else if (pos.z < -36f) next = "CẦU GỖ SÔNG KONOHA";
            else if (pos.z < -18f && pos.x > 2f) next = "QUÁN MÌ ICHIRAKU RAMEN";
            else if (pos.z < -6f) next = "PHỐ CHÍNH LÀNG LÁ";
            else if (pos.z < 26f) next = "QUẢNG TRƯỜNG DINH HOKAGE";
            else next = "CHÂN VÁCH TƯỢNG 7 ĐỜI HOKAGE";

            if (next != _currentLandmark)
            {
                _currentLandmark = next;
                _landmarkBannerTimer = 3.2f;
            }
        }

        void OnGUI()
        {
            if (hideHudForPortraitShot) return;
            EnsureStyles();

            float s = Mathf.Clamp(Screen.height / 1080f, 0.55f, 1.35f);
            float w = Screen.width;
            float h = Screen.height;

            DrawTopLocationPill(s);
            DrawBossBar(w, s);
            DrawBottomLeftHeroCard(h, s);
            DrawBottomRightJutsuCluster(w, h, s);
            DrawFloatingDamageNumbers(s);
        }

        void DrawTopLocationPill(float s)
        {
            float px = 28f * s;
            float py = 22f * s;
            float pw = 390f * s;
            float ph = 42f * s;

            // Sleek dark translucent obsidian-navy ribbon with gold left accent bar (Genshin-inspired!)
            DrawSolid(new Rect(px, py, pw, ph), new Color(0.06f, 0.09f, 0.14f, 0.68f));
            DrawSolid(new Rect(px, py, 5f * s, ph), new Color(0.98f, 0.72f, 0.24f, 0.96f));
            DrawSolid(new Rect(px, py + ph - 2f * s, pw, 2f * s), new Color(0.95f, 0.80f, 0.45f, 0.42f));

            _locStyle.fontSize = Mathf.RoundToInt(17 * s);
            GUI.Label(new Rect(px + 16f * s, py + 2f * s, pw - 22f * s, ph - 4f * s), _currentLandmark, _locStyle);
        }

        void DrawBossBar(float w, float s)
        {
            if (featuredRival == null || !featuredRival.IsAlive) return;
            var pc = NinjaPlayerController.Instance;
            if (pc != null && pc.ActiveActor != null && Vector3.Distance(pc.ActiveActor.position, featuredRival.transform.position) > 36f)
                return;

            float bw = 560f * s;
            float bx = (w - bw) * 0.5f;
            float by = 22f * s;

            _bossStyle.fontSize = Mathf.RoundToInt(19 * s);
            _bossStyle.wordWrap = false;
            DrawShadowText(new Rect(bx - 80f * s, by, bw + 160f * s, 26f * s), featuredRival.DisplayName.ToUpperInvariant(), _bossStyle);

            float barY = by + 32f * s;
            float barH = 15f * s;
            DrawSolid(new Rect(bx - 3f * s, barY - 3f * s, bw + 6f * s, barH + 6f * s), new Color(0.08f, 0.07f, 0.09f, 0.80f));
            DrawSolid(new Rect(bx, barY, bw, barH), new Color(0.18f, 0.10f, 0.12f, 0.90f));
            DrawSolid(new Rect(bx, barY, bw * _bossHpLag, barH), new Color(1.0f, 0.82f, 0.35f, 0.85f));
            GUI.DrawTexture(new Rect(bx, barY, bw * _bossHpDisplay, barH), _barGradRed);
            DrawBorder(new Rect(bx - 2f * s, barY - 2f * s, bw + 4f * s, barH + 4f * s), 1.5f * s, new Color(0.96f, 0.78f, 0.42f, 0.80f));
        }

        void DrawBottomLeftHeroCard(float h, float s)
        {
            var active = PartyManager.Instance != null ? PartyManager.Instance.ActiveMember : null;
            float cardX = 28f * s;
            float portSize = 98f * s;
            float cardY = h - portSize - 26f * s;

            // Translucent warm-slate status plate behind bars
            float plateX = cardX + portSize * 0.54f;
            float plateW = 330f * s;
            float plateH = 82f * s;
            float plateY = cardY + 10f * s;
            DrawSolid(new Rect(plateX, plateY, plateW, plateH), new Color(0.07f, 0.10f, 0.16f, 0.72f));
            DrawSolid(new Rect(plateX, plateY, plateW, 2f * s), new Color(0.98f, 0.78f, 0.36f, 0.70f));
            DrawSolid(new Rect(plateX, plateY + plateH - 2f * s, plateW, 2f * s), new Color(0.98f, 0.78f, 0.36f, 0.38f));

            // Hero Name + Level
            float bx = cardX + portSize + 10f * s;
            float bw = plateW - (portSize * 0.46f) - 22f * s;
            _titleStyle.fontSize = Mathf.RoundToInt(18 * s);
            DrawShadowText(new Rect(bx, plateY + 6f * s, bw, 24f * s), "UZUMAKI NARUTO", _titleStyle);
            _subStyle.fontSize = Mathf.RoundToInt(13 * s);
            GUI.Label(new Rect(bx, plateY + 8f * s, bw, 22f * s), "Lv.28", _subStyle);

            // Emerald HP Bar with Gold Lag Trail
            float hpY = plateY + 34f * s;
            float hpH = 14f * s;
            DrawSolid(new Rect(bx, hpY, bw, hpH), new Color(0.08f, 0.12f, 0.14f, 0.92f));
            DrawSolid(new Rect(bx, hpY, bw * _hpLag, hpH), new Color(1.0f, 0.85f, 0.36f, 0.90f));
            GUI.DrawTexture(new Rect(bx, hpY, bw * _hpDisplay, hpH), _barGradGreen);
            DrawBorder(new Rect(bx, hpY, bw, hpH), 1.2f * s, new Color(0.95f, 0.96f, 0.90f, 0.45f));

            // Cerulean Chakra Bar
            float ckY = hpY + hpH + 6f * s;
            float ckH = 10f * s;
            DrawSolid(new Rect(bx, ckY, bw, ckH), new Color(0.08f, 0.12f, 0.18f, 0.92f));
            GUI.DrawTexture(new Rect(bx, ckY, bw * _chakraDisplay, ckH), _barGradBlue);
            DrawBorder(new Rect(bx, ckY, bw, ckH), 1.0f * s, new Color(0.65f, 0.92f, 1.0f, 0.45f));

            // Slim Golden Stamina Bar
            float stY = ckY + ckH + 5f * s;
            float stH = 5f * s;
            DrawSolid(new Rect(bx, stY, bw * 0.72f, stH), new Color(0.10f, 0.10f, 0.12f, 0.82f));
            DrawSolid(new Rect(bx, stY, bw * 0.72f * _staminaDisplay, stH), new Color(1.0f, 0.78f, 0.24f, 0.95f));

            // Numeric HP readout
            if (active != null)
            {
                _numStyle.fontSize = Mathf.RoundToInt(11 * s);
                GUI.Label(new Rect(bx + 6f * s, hpY - 1f * s, bw - 10f * s, hpH + 2f * s),
                    $"{Mathf.CeilToInt(active.currentHp)} / {Mathf.CeilToInt(active.maxHp)}", _numStyle);
            }

            // Circular Hand-Painted Naruto Portrait + Golden Rim Frame!
            Rect pRect = new Rect(cardX, cardY, portSize, portSize);
            if (_portraitCircularTex != null)
                GUI.DrawTexture(pRect, _portraitCircularTex, ScaleMode.ScaleToFit, true);
            GUI.color = new Color(1.0f, 0.82f, 0.36f, 0.98f);
            GUI.DrawTexture(pRect, _circleBorderTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
        }

        void DrawBottomRightJutsuCluster(float w, float h, float s)
        {
            var active = PartyManager.Instance != null ? PartyManager.Instance.ActiveMember : null;
            float skCd = active != null ? active.skillCooldown : 0f;
            float ultCd = active != null ? active.ultimateCooldown : 0f;

            float baseY = h - 108f * s;
            float rX = w - 108f * s;

            // Main Jutsu Circular Buttons (Genshin-style spacing & hierarchy!)
            DrawJutsuOrb(new Rect(rX - 186f * s, baseY + 12f * s, 68f * s, 68f * s), _kunaiCircTex, "R", "Kunai", 0f, 0.5f, new Color(0.86f, 0.90f, 0.96f, 1f), s);
            DrawJutsuOrb(new Rect(rX - 102f * s, baseY + 4f * s,  78f * s, 78f * s), _rasenganCircTex, "E", "Rasengan", skCd, 5.5f, new Color(0.28f, 0.88f, 1.0f, 1f), s);
            DrawJutsuOrb(new Rect(rX - 6f * s,   baseY - 10f * s, 88f * s, 88f * s), _cloneCircTex, "X", "Phân Thân", ultCd, 14.0f, new Color(1.0f, 0.68f, 0.22f, 1f), s);
        }

        void DrawJutsuOrb(Rect rect, Texture2D iconTex, string keyLabel, string skillLabel, float cd, float maxCd, Color rimCol, float s)
        {
            // Dark circular backing
            GUI.color = new Color(0.06f, 0.09f, 0.15f, 0.86f);
            GUI.DrawTexture(rect, _circleMaskTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            Rect inner = new Rect(rect.x + 4f * s, rect.y + 4f * s, rect.width - 8f * s, rect.height - 8f * s);
            if (iconTex != null)
            {
                GUI.color = cd > 0.05f ? new Color(0.45f, 0.48f, 0.54f, 0.92f) : Color.white;
                GUI.DrawTexture(inner, iconTex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }

            // Crisp luminous outer ring
            GUI.color = cd > 0.05f ? new Color(0.45f, 0.48f, 0.55f, 0.72f) : rimCol;
            GUI.DrawTexture(rect, _circleBorderTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            // Cooldown readout if cooling
            if (cd > 0.05f)
            {
                _titleStyle.fontSize = Mathf.RoundToInt(22 * s);
                var prevAlign = _titleStyle.alignment;
                _titleStyle.alignment = TextAnchor.MiddleCenter;
                DrawShadowText(rect, $"{cd:F1}", _titleStyle);
                _titleStyle.alignment = prevAlign;
            }

            // Clean minimal Keycap badge at bottom center
            float kw = 28f * s;
            float kh = 20f * s;
            Rect kRect = new Rect(rect.x + (rect.width - kw) * 0.5f, rect.yMax - kh * 0.68f, kw, kh);
            DrawSolid(kRect, new Color(0.08f, 0.11f, 0.17f, 0.92f));
            DrawBorder(kRect, 1.2f * s, rimCol * 0.85f);
            _keyStyle.fontSize = Mathf.RoundToInt(12 * s);
            GUI.Label(kRect, keyLabel, _keyStyle);
        }

        void DrawFloatingDamageNumbers(float s)
        {
            var cam = Camera.main;
            if (cam == null || _dmgs.Count == 0) return;

            for (int i = 0; i < _dmgs.Count; i++)
            {
                var d = _dmgs[i];
                Vector3 sp = cam.WorldToScreenPoint(d.worldPos);
                if (sp.z < 0.2f) continue;

                float alpha = d.age > 0.60f ? (1f - (d.age - 0.60f) / 0.35f) : 1f;
                float scalePop = d.age < 0.12f ? Mathf.Lerp(1.45f, 1.0f, d.age / 0.12f) : 1.0f;
                _dmgStyle.fontSize = Mathf.RoundToInt((d.isCrit ? 28 : 22) * s * scalePop);
                Rect r = new Rect(sp.x - 110f * s, Screen.height - sp.y - 22f * s, 220f * s, 44f * s);
                Color c = d.color; c.a = alpha;
                _dmgStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.85f);
                GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), d.text, _dmgStyle);
                _dmgStyle.normal.textColor = c;
                GUI.Label(r, d.text, _dmgStyle);
            }
        }

        void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _titleStyle.normal.textColor = new Color(0.99f, 0.98f, 0.94f, 1f);

            _subStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _subStyle.normal.textColor = new Color(0.98f, 0.82f, 0.42f, 1f);

            _keyStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _keyStyle.normal.textColor = Color.white;

            _numStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _numStyle.normal.textColor = new Color(0.96f, 1.0f, 0.96f, 0.96f);

            _locStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _locStyle.normal.textColor = new Color(0.98f, 0.95f, 0.86f, 0.98f);

            _bossStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _bossStyle.normal.textColor = new Color(1.0f, 0.94f, 0.84f, 1f);

            _dmgStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        void BuildProceduralGuiTextures()
        {
            _whiteTex = new Texture2D(2, 2);
            _whiteTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            _whiteTex.Apply();

            _circleMaskTex   = BuildCircleTex(128, borderOnly: false);
            _circleBorderTex = BuildCircleTex(128, borderOnly: true);
            _barGradGreen    = BuildHorizontalGrad(new Color(0.18f, 0.78f, 0.44f), new Color(0.46f, 0.96f, 0.52f));
            _barGradBlue     = BuildHorizontalGrad(new Color(0.12f, 0.56f, 0.96f), new Color(0.32f, 0.92f, 1.00f));
            _barGradRed      = BuildHorizontalGrad(new Color(0.76f, 0.14f, 0.16f), new Color(0.98f, 0.36f, 0.24f));

            _portraitCircularTex = MaskTextureToCircle(portraitNaruto, 192);
            _rasenganCircTex     = MaskTextureToCircle(iconRasengan, 128);
            _cloneCircTex        = MaskTextureToCircle(iconShadowClone, 128);
            _kunaiCircTex        = MaskTextureToCircle(iconKunai, 128);
        }

        static Texture2D BuildCircleTex(int sz, bool borderOnly)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = borderOnly
                        ? Mathf.Clamp01((r - 0.87f) * 28f) * Mathf.Clamp01((1.0f - r) * 28f)
                        : Mathf.Clamp01((0.97f - r) * 24f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildHorizontalGrad(Color left, Color right)
        {
            var tex = new Texture2D(64, 4, TextureFormat.RGBA32, false);
            for (int x = 0; x < 64; x++)
            {
                Color c = Color.Lerp(left, right, x / 63f);
                for (int y = 0; y < 4; y++)
                    tex.SetPixel(x, y, y == 3 ? Color.Lerp(c, Color.white, 0.28f) : c);
            }
            tex.Apply();
            return tex;
        }

        static Texture2D MaskTextureToCircle(Texture2D src, int outSize)
        {
            if (src == null) return null;
            // Blit via RenderTexture so non-readable compressed textures work cleanly in Win64 builds!
            var rt = RenderTexture.GetTemporary(outSize, outSize, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var dst = new Texture2D(outSize, outSize, TextureFormat.RGBA32, false);
            dst.ReadPixels(new Rect(0, 0, outSize, outSize), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            float half = outSize * 0.5f;
            var px = dst.GetPixels();
            for (int y = 0; y < outSize; y++)
            {
                for (int x = 0; x < outSize; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((0.95f - r) * 24f);
                    int idx = y * outSize + x;
                    px[idx].a *= a;
                }
            }
            dst.SetPixels(px);
            dst.Apply();
            return dst;
        }

        void DrawSolid(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        void DrawBorder(Rect r, float t, Color c)
        {
            DrawSolid(new Rect(r.x, r.y, r.width, t), c);
            DrawSolid(new Rect(r.x, r.yMax - t, r.width, t), c);
            DrawSolid(new Rect(r.x, r.y, t, r.height), c);
            DrawSolid(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void DrawShadowText(Rect r, string txt, GUIStyle st)
        {
            Color orig = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), txt, st);
            st.normal.textColor = orig;
            GUI.Label(r, txt, st);
        }
    }
}
