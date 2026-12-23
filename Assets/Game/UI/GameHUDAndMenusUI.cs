using System;
using System.Collections.Generic;
using NarutoGame.Audio;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.Map;
using NarutoGame.NPC;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Progression;
using NarutoGame.Quests;
using NarutoGame.Save;
using NarutoGame.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NarutoGame.UI
{
    public enum PauseMenuTab
    {
        Quests,
        Inventory,
        ShopCraft,
        SkillTree,
        PartyCast,
        Achievements,
        SaveLoad,
        Settings,
        Controls
    }

    /// <summary>
    /// Gate 6 Complete In-Game HUD & Tabbed Pause/Character System:
    ///   - 4-member Party HUD, Active Skill Bar, Quest Tracker, Ryo/Level Badge, Boss HP Bar
    ///   - First-time contextual tutorial hints, Interaction prompt, Defeat/Respawn at nearest Shrine
    ///   - Full tabbed menu (Esc / I / J / K / P): Quests, Inventory, Shop/Upgrade, Skill Tree,
    ///     Party/49 Cast, Achievements, 3-Slot Save/Load, Graphics/Audio/Difficulty/Accessibility Settings, Controls!
    ///   - STRICTLY NO subtitle UI (TODO_SUBTITLE).
    /// </summary>
    public sealed class GameHUDAndMenusUI : MonoBehaviour
    {
        public static GameHUDAndMenusUI Instance { get; private set; }

        public bool IsPauseMenuOpen { get; private set; }
        public PauseMenuTab ActiveTab { get; private set; } = PauseMenuTab.Quests;

        Canvas _canvas;
        Font _font;

        // HUD elements
        Text _questHudText;
        Text _ryoLevelText;
        Text _tutorialHintText;
        Text _interactPromptText;
        GameObject _bossBarRoot;
        Text _bossNameText;
        Image _bossHpFill;
        Image _bossHpLagFill;
        float _bossHpDisplay = 1f;
        GameObject _defeatOverlay;

        readonly Text[] _partySlotTexts = new Text[4];
        readonly Image[] _partyHpFills = new Image[4];
        readonly Image[] _partyHpLagFills = new Image[4];
        readonly Image[] _partyChkFills = new Image[4];
        readonly Image[] _partyFrames = new Image[4];
        readonly float[] _partyHpSmooth = { 1f, 1f, 1f, 1f };
        readonly float[] _partyHpLag    = { 1f, 1f, 1f, 1f };
        readonly float[] _partyChkSmooth= { 1f, 1f, 1f, 1f };
        Text _skillCooldownText;

        // Pooled 3D-Projected Floating Damage & Elemental Reaction Numbers (zero GC!)
        class FloatingDmgItem
        {
            public Text label;
            public RectTransform rt;
            public Vector3 worldPos;
            public float elapsed;
            public float duration;
            public bool active;
            public Color baseColor;
            public bool isCrit;
        }
        readonly List<FloatingDmgItem> _dmgPool = new List<FloatingDmgItem>(16);

        // Pause Menu elements
        GameObject _pausePanel;
        CanvasGroup _pauseCanvasGroup;
        RectTransform _tabContentRoot;
        Text _tabHeaderText;
        Text _toastStatusText;

        float _tutorialTimer = 18f;
        bool _respawnTriggered;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            GameSaveSystem.LoadOrCreateSettings();
            BuildHUDAndMenus();

            VillageNPCController.OnNpcInteracted += HandleNpcInteract;
            if (CombatController.Instance != null)
            {
                CombatController.Instance.OnHitLanded -= SpawnFloatingDamageNumber;
                CombatController.Instance.OnHitLanded += SpawnFloatingDamageNumber;
            }

            // If launched via Continue / Load Slot from MainMenu, load that slot now!
            if (GameSaveSystem.PendingLoadSlotOnSceneStart >= 0)
            {
                int slot = GameSaveSystem.PendingLoadSlotOnSceneStart;
                GameSaveSystem.PendingLoadSlotOnSceneStart = -1;
                if (GameSaveSystem.LoadGame(slot, out string msg))
                    WorldMapAndMinimapUI.Instance?.ShowBanner("Đã Tải Tiến Trình", msg);
            }
        }

        void OnDestroy()
        {
            VillageNPCController.OnNpcInteracted -= HandleNpcInteract;
            if (CombatController.Instance != null)
                CombatController.Instance.OnHitLanded -= SpawnFloatingDamageNumber;
        }

        void SpawnFloatingDamageNumber(string reactionLabel, Vector3 worldPos, float dmg, bool isCrit)
        {
            FloatingDmgItem slot = null;
            for (int i = 0; i < _dmgPool.Count; i++)
                if (!_dmgPool[i].active) { slot = _dmgPool[i]; break; }
            if (slot == null && _dmgPool.Count > 0) slot = _dmgPool[0];
            if (slot == null) return;

            slot.active = true;
            slot.elapsed = 0f;
            slot.duration = string.IsNullOrEmpty(reactionLabel) ? 0.85f : 1.25f;
            slot.worldPos = worldPos + new Vector3(UnityEngine.Random.Range(-0.35f, 0.35f), UnityEngine.Random.Range(0f, 0.25f), UnityEngine.Random.Range(-0.35f, 0.35f));
            slot.isCrit = isCrit;

            string dmgText = isCrit ? $"{Mathf.RoundToInt(dmg)}!" : $"{Mathf.RoundToInt(dmg)}";
            if (!string.IsNullOrEmpty(reactionLabel))
            {
                slot.label.text = $"{reactionLabel}\n{dmgText}";
                slot.baseColor = new Color(1.0f, 0.72f, 0.22f, 1f);
                slot.label.fontSize = 26;
            }
            else if (isCrit)
            {
                slot.label.text = dmgText;
                slot.baseColor = new Color(1.0f, 0.88f, 0.28f, 1f);
                slot.label.fontSize = 28;
            }
            else
            {
                slot.label.text = dmgText;
                slot.baseColor = new Color(0.96f, 0.98f, 1.0f, 1f);
                slot.label.fontSize = 21;
            }
            slot.label.color = slot.baseColor;
            slot.label.gameObject.SetActive(true);
        }

        void HandleNpcInteract(VillageNPCController npc)
        {
            if (npc == null) return;
            if (npc.npcRole == VillageNPCRole.ShopMerchant)
                OpenMenuTab(PauseMenuTab.ShopCraft);
            else if (npc.npcRole == VillageNPCRole.SkillMentor)
                OpenMenuTab(PauseMenuTab.SkillTree);
        }

        void Update()
        {
            // Quick hotkeys for tabs
            if (WorldMapAndMinimapUI.Instance == null || !WorldMapAndMinimapUI.Instance.IsWorldMapOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) TogglePauseMenu(PauseMenuTab.Quests);
                else if (Input.GetKeyDown(KeyCode.I)) TogglePauseMenu(PauseMenuTab.Inventory);
                else if (Input.GetKeyDown(KeyCode.J)) TogglePauseMenu(PauseMenuTab.Quests);
                else if (Input.GetKeyDown(KeyCode.K)) TogglePauseMenu(PauseMenuTab.SkillTree);
                else if (Input.GetKeyDown(KeyCode.P)) TogglePauseMenu(PauseMenuTab.PartyCast);
                else if (Input.GetKeyDown(KeyCode.B)) TogglePauseMenu(PauseMenuTab.ShopCraft);
            }

            if (_tutorialTimer > 0f)
            {
                _tutorialTimer -= Time.unscaledDeltaTime;
                if (_tutorialTimer <= 0f && _tutorialHintText != null)
                    _tutorialHintText.gameObject.SetActive(false);
            }

            UpdateLiveHUD();
            CheckPartyDefeatState();
        }

        public void TogglePauseMenu(PauseMenuTab tab)
        {
            if (IsPauseMenuOpen && ActiveTab == tab)
                SetPauseMenuOpen(false);
            else
                OpenMenuTab(tab);
        }

        public void OpenMenuTab(PauseMenuTab tab)
        {
            ActiveTab = tab;
            SetPauseMenuOpen(true);
            RebuildTabContent();
        }

        public void SetPauseMenuOpen(bool open)
        {
            IsPauseMenuOpen = open;
            if (_pausePanel != null) _pausePanel.SetActive(open);
            if (_pauseCanvasGroup != null) _pauseCanvasGroup.alpha = open ? 0.05f : 0f;
            if (NinjaPlayerController.Instance != null) NinjaPlayerController.Instance.inputLocked = open;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.None;
            Cursor.visible = true;
            GameAudioManager.Instance?.PlaySfx("ui_click");
        }

        public void RespawnAtNearestVillageShrine()
        {
            var party = PartyManager.Instance;
            party?.ReviveAndRestoreAll();

            Vector3 cur = NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.ActiveActor != null
                ? NinjaPlayerController.Instance.ActiveActor.position
                : new Vector3(0f, 2f, -145f);

            // Pick nearest activated Fast Travel shrine (always at least Konoha!)
            WorldRegionInfo best = WorldRegionCatalog.FindById("Konoha");
            float bestD2 = float.MaxValue;
            var fog = FogOfWarSystem.Instance;
            foreach (var r in WorldRegionCatalog.AllRegions)
            {
                if (fog != null && !fog.CanFastTravelTo(r.regionId)) continue;
                float d2 = (cur - r.fastTravelPos).sqrMagnitude;
                if (d2 < bestD2) { bestD2 = d2; best = r; }
            }

            NinjaPlayerController.Instance?.TeleportTo(best.fastTravelPos);
            if (_defeatOverlay != null) _defeatOverlay.SetActive(false);
            _respawnTriggered = false;
            WorldMapAndMinimapUI.Instance?.ShowBanner($"Hồi Sinh Tại {best.displayNameVi}", "Toàn đội đã phục hồi HP & Chakra đầy đủ!");
        }

        void CheckPartyDefeatState()
        {
            var party = PartyManager.Instance;
            if (party == null || _defeatOverlay == null) return;
            if (party.IsWholePartyDefeated() && !_respawnTriggered)
            {
                _respawnTriggered = true;
                _defeatOverlay.SetActive(true);
            }
        }

        void UpdateLiveHUD()
        {
            var party = PartyManager.Instance;
            if (party != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    bool valid = i < party.members.Count && party.members[i] != null;
                    if (_partyFrames[i] == null) continue;
                    _partyFrames[i].gameObject.SetActive(valid);
                    if (!valid) continue;

                    var m = party.members[i];
                    bool isActive = (i == party.activeIndex);
                    _partyFrames[i].color = isActive ? new Color(0.88f, 0.56f, 0.14f, 0.90f) : new Color(0.08f, 0.10f, 0.16f, 0.76f);
                    _partySlotTexts[i].text = $"[{i + 1}] {m.characterId}  HP {(int)m.currentHp}/{(int)m.maxHp}  CK {(int)m.currentChakra}";
                    float targetHp = Mathf.Clamp01(m.currentHp / Mathf.Max(1f, m.maxHp));
                    float targetCk = Mathf.Clamp01(m.currentChakra / Mathf.Max(1f, m.maxChakra));
                    _partyHpSmooth[i]  = Mathf.Lerp(_partyHpSmooth[i], targetHp, Mathf.Clamp01(Time.unscaledDeltaTime * 14f));
                    _partyHpLag[i]     = targetHp < _partyHpLag[i] ? Mathf.Lerp(_partyHpLag[i], targetHp, Mathf.Clamp01(Time.unscaledDeltaTime * 3.2f)) : _partyHpSmooth[i];
                    _partyChkSmooth[i] = Mathf.Lerp(_partyChkSmooth[i], targetCk, Mathf.Clamp01(Time.unscaledDeltaTime * 12f));
                    _partyHpFills[i].fillAmount = _partyHpSmooth[i];
                    if (_partyHpLagFills[i] != null) _partyHpLagFills[i].fillAmount = _partyHpLag[i];
                    _partyChkFills[i].fillAmount = _partyChkSmooth[i];
                }

                var active = party.ActiveMember;
                if (_skillCooldownText != null && active != null)
                {
                    string eCd = active.skillCooldown > 0.1f ? $"{active.skillCooldown:F1}s" : "Sẵn sàng";
                    string xCd = active.ultimateCooldown > 0.1f ? $"{active.ultimateCooldown:F1}s" : "Sẵn sàng";
                    _skillCooldownText.text = $"[LMB] Combo • [R] Kunai • [E] Kỹ Năng ({eCd}) • [X] Chiêu Cuối ({xCd}) • [F] Đỡ • [C] Né • [Esc] Menu";
                }
            }

            // Ryo & Level badge
            var prog = PlayerProgressionAndEconomy.Instance;
            if (_ryoLevelText != null && prog != null)
                _ryoLevelText.text = $"Cấp {prog.level} (XP {prog.currentXp}/{prog.XpToNextLevel})  |  {prog.ryo} Ryo  |  Điểm KN: {prog.skillPoints}";

            // Active Quest tracker
            var qm = QuestAndStoryManager.Instance;
            if (_questHudText != null && qm != null)
            {
                var q = qm.GetTrackedQuest();
                if (q != null)
                    _questHudText.text = $"NHIỆM VỤ ĐANG THEO DÕI\n★ {q.titleVi}\n{q.objectiveVi} ({q.currentCount}/{q.requiredCount})";
                else
                    _questHudText.text = "HẬU GAME TỰ DO\nKhám phá 13 làng, mở 100% sương bản đồ & thử thách Võ Đài!";
            }

            // Active Boss HP Bar
            EnemyAIController nearestBoss = null;
            Transform pt = NinjaPlayerController.Instance != null ? NinjaPlayerController.Instance.ActiveActor : null;
            if (pt != null)
            {
                var enemies = FindObjectsOfType<EnemyAIController>();
                for (int i = 0; i < enemies.Length; i++)
                {
                    if (enemies[i].IsAlive && enemies[i].tier == EnemyTier.StoryBoss &&
                        Vector3.Distance(pt.position, enemies[i].transform.position) < 42f)
                    {
                        nearestBoss = enemies[i];
                        break;
                    }
                }
            }
            if (_bossBarRoot != null)
            {
                _bossBarRoot.SetActive(nearestBoss != null);
                if (nearestBoss != null)
                {
                    string ph = nearestBoss.IsEnragedPhase2 ? " [GIAI ĐOẠN 2]" : "";
                    _bossNameText.text = $"{nearestBoss.displayNameVi}{ph}  ({(int)nearestBoss.currentHp}/{(int)nearestBoss.maxHp})";
                    float bRatio = Mathf.Clamp01(nearestBoss.currentHp / Mathf.Max(1f, nearestBoss.maxHp));
                    _bossHpFill.fillAmount = bRatio;
                    _bossHpDisplay = bRatio < _bossHpDisplay ? Mathf.Lerp(_bossHpDisplay, bRatio, Mathf.Clamp01(Time.unscaledDeltaTime * 2.8f)) : bRatio;
                    if (_bossHpLagFill != null) _bossHpLagFill.fillAmount = _bossHpDisplay;
                }
            }

            // Smooth pause menu fade-in!
            if (IsPauseMenuOpen && _pauseCanvasGroup != null && _pauseCanvasGroup.alpha < 1f)
                _pauseCanvasGroup.alpha = Mathf.MoveTowards(_pauseCanvasGroup.alpha, 1f, Time.unscaledDeltaTime * 6.5f);

            // Animate pooled 3D-projected floating damage & elemental reaction numbers!
            var cam = Camera.main;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _dmgPool.Count; i++)
            {
                var d = _dmgPool[i];
                if (!d.active) continue;
                d.elapsed += dt;
                if (d.elapsed >= d.duration || cam == null)
                {
                    d.active = false;
                    d.label.gameObject.SetActive(false);
                    continue;
                }
                float u = d.elapsed / d.duration;
                Vector3 pos = d.worldPos + Vector3.up * (u * 1.15f);
                Vector3 scr = cam.WorldToScreenPoint(pos);
                if (scr.z <= 0.1f) { d.label.enabled = false; continue; }
                d.label.enabled = true;
                d.rt.position = new Vector3(scr.x, scr.y, 0f);
                float popScale = u < 0.14f ? Mathf.Lerp(0.55f, d.isCrit ? 1.32f : 1.12f, u / 0.14f) : Mathf.Lerp(d.isCrit ? 1.18f : 1.0f, 0.85f, (u - 0.14f) / 0.86f);
                d.rt.localScale = Vector3.one * popScale;
                float alpha = u > 0.65f ? (1f - (u - 0.65f) / 0.35f) : 1f;
                d.label.color = new Color(d.baseColor.r, d.baseColor.g, d.baseColor.b, alpha);
            }

            // Nearby NPC interaction prompt
            if (_interactPromptText != null && pt != null)
            {
                string prompt = "";
                var npcs = FindObjectsOfType<VillageNPCController>();
                for (int i = 0; i < npcs.Length; i++)
                {
                    if (Vector3.Distance(pt.position, npcs[i].transform.position) <= npcs[i].interactRadius)
                    {
                        prompt = $"[G] Nói chuyện / Tương tác: {npcs[i].displayNameVi}";
                        break;
                    }
                }
                _interactPromptText.gameObject.SetActive(!string.IsNullOrEmpty(prompt));
                if (!string.IsNullOrEmpty(prompt)) _interactPromptText.text = prompt;
            }
        }

        void BuildHUDAndMenus()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var cgo = new GameObject("GameHUDCanvas");
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            cgo.AddComponent<GraphicRaycaster>();

            // 1. TOP-RIGHT: Ryo/Level + Quest Tracker + Tutorial Hint
            var ryoBg = Panel(cgo.transform, "RyoBar", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-235, -30), new Vector2(440, 34), new Color(0.06f, 0.08f, 0.14f, 0.82f));
            _ryoLevelText = Label(ryoBg.transform, "RyoText", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 15, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.42f));

            var qBg = Panel(cgo.transform, "QuestTracker", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-235, -108), new Vector2(440, 106), new Color(0.06f, 0.08f, 0.14f, 0.78f));
            _questHudText = Label(qBg.transform, "QuestText", Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(-18, -12), 15, TextAnchor.UpperLeft, Color.white);

            var tutBg = Panel(cgo.transform, "TutorialHint", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-235, -200), new Vector2(440, 62), new Color(0.14f, 0.22f, 0.32f, 0.84f));
            _tutorialHintText = Label(tutBg.transform, "TutText", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-14, -8), 14, TextAnchor.MiddleLeft, new Color(0.92f, 0.98f, 1f));
            _tutorialHintText.text = "Hướng dẫn nhanh: [WASD] Đi • [Shift] Chạy/Leo tường • [1-4] Đổi Đội 7 • [M] Bản đồ • [B] Cửa hàng • [Esc] Menu";

            // 2. BOTTOM-LEFT: 4-Slot Party HUD
            for (int i = 0; i < 4; i++)
            {
                var frame = Panel(cgo.transform, $"PartySlot_{i}", new Vector2(0, 0), new Vector2(0, 0), new Vector2(165, 220 - i * 52), new Vector2(300, 46), new Color(0.08f, 0.10f, 0.16f, 0.78f));
                _partyFrames[i] = frame.GetComponent<Image>();
                _partySlotTexts[i] = Label(frame.transform, "Txt", new Vector2(0, 0.45f), new Vector2(1, 1), Vector2.zero, new Vector2(-12, 0), 14, TextAnchor.MiddleLeft, Color.white);

                var hpBg = Panel(frame.transform, "HpBg", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(-16, 8), new Color(0.2f, 0.06f, 0.06f, 0.9f));
                var hpLag = Panel(hpBg.transform, "LagFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1.0f, 0.84f, 0.34f, 0.85f));
                var hpLagImg = hpLag.GetComponent<Image>(); hpLagImg.type = Image.Type.Filled; hpLagImg.fillMethod = Image.FillMethod.Horizontal;
                _partyHpLagFills[i] = hpLagImg;
                var hpFill = Panel(hpBg.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.22f, 0.84f, 0.38f, 1f));
                var hpImg = hpFill.GetComponent<Image>(); hpImg.type = Image.Type.Filled; hpImg.fillMethod = Image.FillMethod.Horizontal;
                _partyHpFills[i] = hpImg;

                var ckBg = Panel(frame.transform, "CkBg", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 5), new Vector2(-16, 6), new Color(0.06f, 0.10f, 0.25f, 0.9f));
                var ckFill = Panel(ckBg.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.20f, 0.68f, 0.98f, 1f));
                var ckImg = ckFill.GetComponent<Image>(); ckImg.type = Image.Type.Filled; ckImg.fillMethod = Image.FillMethod.Horizontal;
                _partyChkFills[i] = ckImg;
            }

            // 3. BOTTOM-CENTER: Skill Cooldown Bar & NPC Interaction Prompt
            var skBg = Panel(cgo.transform, "SkillBar", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(110, 26), new Vector2(960, 36), new Color(0.06f, 0.08f, 0.13f, 0.80f));
            _skillCooldownText = Label(skBg.transform, "SkTxt", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 15, TextAnchor.MiddleCenter, new Color(0.95f, 0.95f, 0.98f));

            var prBg = Panel(cgo.transform, "InteractPrompt", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 88), new Vector2(460, 38), new Color(0.14f, 0.11f, 0.06f, 0.90f));
            _interactPromptText = Label(prBg.transform, "PromptTxt", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 17, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.40f));
            prBg.SetActive(false);

            // 4. TOP-CENTER: Boss HP Bar
            _bossBarRoot = Panel(cgo.transform, "BossHpBar", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(680, 44), new Color(0.12f, 0.04f, 0.06f, 0.88f));
            _bossNameText = Label(_bossBarRoot.transform, "BossName", new Vector2(0, 0.45f), new Vector2(1, 1), Vector2.zero, Vector2.zero, 17, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.45f));
            var bBg = Panel(_bossBarRoot.transform, "HpBg", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 10), new Vector2(-24, 12), new Color(0.25f, 0.05f, 0.05f, 1f));
            var bLag = Panel(bBg.transform, "LagFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1.0f, 0.82f, 0.36f, 0.90f));
            _bossHpLagFill = bLag.GetComponent<Image>(); _bossHpLagFill.type = Image.Type.Filled; _bossHpLagFill.fillMethod = Image.FillMethod.Horizontal;
            var bFill = Panel(bBg.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.92f, 0.18f, 0.20f, 1f));
            _bossHpFill = bFill.GetComponent<Image>(); _bossHpFill.type = Image.Type.Filled; _bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            _bossBarRoot.SetActive(false);

            // 4B. POOLED FLOATING DAMAGE NUMBERS LAYER (16 crisp zero-GC UI popups!)
            _dmgPool.Clear();
            for (int i = 0; i < 16; i++)
            {
                var lbl = Label(cgo.transform, $"DmgNum_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 74), 22, TextAnchor.MiddleCenter, Color.white);
                lbl.fontStyle = FontStyle.Bold;
                var outline = lbl.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.05f, 0.06f, 0.10f, 0.92f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
                lbl.raycastTarget = false;
                lbl.gameObject.SetActive(false);
                _dmgPool.Add(new FloatingDmgItem { label = lbl, rt = lbl.GetComponent<RectTransform>(), active = false });
            }

            // 5. DEFEAT / RESPAWN OVERLAY
            _defeatOverlay = Panel(cgo.transform, "DefeatOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.08f, 0.02f, 0.02f, 0.86f));
            var dt = Label(_defeatOverlay.transform, "DefeatTxt", new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(720, 70), 38, TextAnchor.MiddleCenter, new Color(1f, 0.35f, 0.30f));
            dt.text = "TOÀN ĐỘI ĐÃ GỤC NGÃ";
            var respBtn = Btn(_defeatOverlay.transform, "RespawnBtn", new Vector2(0.5f, 0.42f), new Vector2(360, 56), "Hồi Sinh Tại Làng Gần Nhất", new Color(0.84f, 0.48f, 0.14f));
            respBtn.onClick.AddListener(RespawnAtNearestVillageShrine);
            _defeatOverlay.SetActive(false);

            // 6. FULL TABBED PAUSE & CHARACTER MENU (Esc / I / J / K / P / B)
            _pausePanel = Panel(cgo.transform, "PauseMenuOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.10f, 0.94f));
            _pauseCanvasGroup = _pausePanel.AddComponent<CanvasGroup>();

            // Top Tab Bar
            var tabs = new (PauseMenuTab tab, string label)[]
            {
                (PauseMenuTab.Quests,       "Nhiệm Vụ"),
                (PauseMenuTab.Inventory,    "Túi Đồ"),
                (PauseMenuTab.ShopCraft,    "Cửa Hàng / Rèn"),
                (PauseMenuTab.SkillTree,    "Kỹ Năng"),
                (PauseMenuTab.PartyCast,    "Đội Hình (49 NV)"),
                (PauseMenuTab.Achievements, "Thành Tựu"),
                (PauseMenuTab.SaveLoad,     "Lưu / Tải"),
                (PauseMenuTab.Settings,     "Cài Đặt"),
                (PauseMenuTab.Controls,     "Điều Khiển"),
            };
            for (int i = 0; i < tabs.Length; i++)
            {
                var tInfo = tabs[i];
                var tb = Btn(_pausePanel.transform, $"Tab_{tInfo.tab}", new Vector2(0.5f, 1f), new Vector2(174, 44), tInfo.label, new Color(0.16f, 0.24f, 0.38f));
                tb.GetComponent<RectTransform>().anchoredPosition = new Vector2(-720 + i * 180, -48);
                tb.onClick.AddListener(() => OpenMenuTab(tInfo.tab));
            }

            _tabHeaderText = Label(_pausePanel.transform, "TabHeader", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -108), new Vector2(1500, 42), 26, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.36f));

            var contentBox = Panel(_pausePanel.transform, "TabContent", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -24), new Vector2(1540, 740), new Color(0.08f, 0.10f, 0.16f, 0.94f));
            _tabContentRoot = contentBox.GetComponent<RectTransform>();

            _toastStatusText = Label(_pausePanel.transform, "ToastStatus", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-240, 44), new Vector2(1000, 36), 17, TextAnchor.MiddleLeft, new Color(0.45f, 0.96f, 0.62f));

            var resumeBtn = Btn(_pausePanel.transform, "ResumeBtn", new Vector2(0.5f, 0f), new Vector2(200, 44), "Tiếp Tục [Esc]", new Color(0.20f, 0.58f, 0.34f));
            resumeBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(440, 44);
            resumeBtn.onClick.AddListener(() => SetPauseMenuOpen(false));

            var mainMenuBtn = Btn(_pausePanel.transform, "BackMainMenuBtn", new Vector2(0.5f, 0f), new Vector2(210, 44), "Về Menu Chính", new Color(0.68f, 0.22f, 0.22f));
            mainMenuBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(665, 44);
            mainMenuBtn.onClick.AddListener(() => { SetPauseMenuOpen(false); SceneManager.LoadScene("MainMenu"); });

            _pausePanel.SetActive(false);
        }

        void RebuildTabContent()
        {
            if (_tabContentRoot == null) return;
            for (int i = _tabContentRoot.childCount - 1; i >= 0; i--)
                Destroy(_tabContentRoot.GetChild(i).gameObject);

            var prog = PlayerProgressionAndEconomy.Instance;
            var qm   = QuestAndStoryManager.Instance;
            float y = 315f;

            switch (ActiveTab)
            {
                case PauseMenuTab.Quests:
                    _tabHeaderText.text = "NHẬT KÝ NHIỆM VỤ (7 CHƯƠNG CHÍNH + 5 HOẠT ĐỘNG PHỤ)";
                    if (qm != null)
                    {
                        foreach (var q in qm.quests)
                        {
                            string badge = q.status == QuestStatus.Completed ? "[XONG]" : (q.status == QuestStatus.Active ? "[ĐANG LÀM]" : "[KHÓA]");
                            Color col = q.status == QuestStatus.Completed ? new Color(0.45f, 0.92f, 0.55f) : (q.status == QuestStatus.Active ? new Color(1f, 0.90f, 0.42f) : Color.gray);
                            var row = Label(_tabContentRoot, $"Q_{q.questId}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120, y), new Vector2(1240, 46), 17, TextAnchor.MiddleLeft, col);
                            row.text = $"{badge} {q.titleVi} — {q.objectiveVi} ({q.currentCount}/{q.requiredCount}) | Thưởng: {q.rewardRyo} Ryo, {q.rewardXp} XP";
                            if (q.status == QuestStatus.Active)
                            {
                                string qid = q.questId;
                                var trk = Btn(_tabContentRoot, $"Trk_{qid}", new Vector2(0.5f, 0.5f), new Vector2(160, 36), "Theo dõi", new Color(0.22f, 0.44f, 0.72f));
                                trk.GetComponent<RectTransform>().anchoredPosition = new Vector2(630, y);
                                trk.onClick.AddListener(() => { qm.trackedQuestId = qid; qm.SyncTrackedQuestWaypoint(); ShowToast($"Đang theo dõi: {q.titleVi}"); });
                            }
                            y -= 54f;
                        }
                    }
                    break;

                case PauseMenuTab.Inventory:
                    _tabHeaderText.text = $"TÚI ĐỒ & TRANG BỊ  |  Vũ Khí +{prog?.equippedWeaponLevel} • Giáp +{prog?.equippedArmorLevel} • Ryo: {prog?.ryo}";
                    if (prog != null)
                    {
                        foreach (var it in prog.inventory)
                        {
                            var row = Label(_tabContentRoot, $"Inv_{it.itemId}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120, y), new Vector2(1200, 52), 19, TextAnchor.MiddleLeft, Color.white);
                            row.text = $"• {it.nameVi} (x{it.count}) — {it.descVi}";
                            if (it.category == ItemCategory.FoodHeal || it.category == ItemCategory.ChakraPill)
                            {
                                string id = it.itemId;
                                var useB = Btn(_tabContentRoot, $"Use_{id}", new Vector2(0.5f, 0.5f), new Vector2(160, 40), "Sử Dụng", new Color(0.22f, 0.62f, 0.36f));
                                useB.GetComponent<RectTransform>().anchoredPosition = new Vector2(610, y);
                                useB.onClick.AddListener(() => { ShowToast(prog.UseConsumable(id) ? $"Đã dùng {it.nameVi}!" : "Hết vật phẩm!"); RebuildTabContent(); });
                            }
                            y -= 72f;
                        }
                    }
                    break;

                case PauseMenuTab.ShopCraft:
                    _tabHeaderText.text = $"CỬA HÀNG ICHIRAKU & RÈN NÂNG CẤP  |  Số dư: {prog?.ryo} Ryo";
                    if (prog != null)
                    {
                        foreach (var it in prog.inventory)
                        {
                            var row = Label(_tabContentRoot, $"Sh_{it.itemId}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120, y), new Vector2(1180, 48), 18, TextAnchor.MiddleLeft, Color.white);
                            row.text = $"• {it.nameVi} — Giá: {it.buyPriceRyo} Ryo (Đang có: {it.count}) | {it.descVi}";
                            string id = it.itemId;
                            var buyB = Btn(_tabContentRoot, $"Buy_{id}", new Vector2(0.5f, 0.5f), new Vector2(170, 40), $"Mua ({it.buyPriceRyo} R)", new Color(0.82f, 0.52f, 0.16f));
                            buyB.GetComponent<RectTransform>().anchoredPosition = new Vector2(610, y);
                            buyB.onClick.AddListener(() => { ShowToast(prog.BuyShopItem(id) ? $"Đã mua {it.nameVi}!" : "Không đủ Ryo!"); RebuildTabContent(); });
                            y -= 66f;
                        }
                        y -= 28f;
                        int wCost = 200 * prog.equippedWeaponLevel;
                        var upW = Btn(_tabContentRoot, "UpWeapon", new Vector2(0.5f, 0.5f), new Vector2(460, 54), $"Rèn Nâng Vũ Khí +{prog.equippedWeaponLevel} → +{prog.equippedWeaponLevel + 1} ({wCost} Ryo + 1 Thép)", new Color(0.24f, 0.48f, 0.78f));
                        upW.GetComponent<RectTransform>().anchoredPosition = new Vector2(-280, y);
                        upW.onClick.AddListener(() => { ShowToast(prog.UpgradeEquipment(true) ? "Rèn Vũ Khí thành công (+14 Công)!" : "Cần đủ Ryo & Thép Rèn Nhẫn Cụ!"); RebuildTabContent(); });

                        int aCost = 200 * prog.equippedArmorLevel;
                        var upA = Btn(_tabContentRoot, "UpArmor", new Vector2(0.5f, 0.5f), new Vector2(460, 54), $"Rèn Nâng Giáp +{prog.equippedArmorLevel} → +{prog.equippedArmorLevel + 1} ({aCost} Ryo + 1 Thép)", new Color(0.24f, 0.48f, 0.78f));
                        upA.GetComponent<RectTransform>().anchoredPosition = new Vector2(280, y);
                        upA.onClick.AddListener(() => { ShowToast(prog.UpgradeEquipment(false) ? "Rèn Giáp thành công (+10 Thủ)!" : "Cần đủ Ryo & Thép Rèn Nhẫn Cụ!"); RebuildTabContent(); });
                    }
                    break;

                case PauseMenuTab.SkillTree:
                    _tabHeaderText.text = $"CÂY KỸ NĂNG NHẪN THUẬT  |  Điểm Kỹ Năng khả dụng: {prog?.skillPoints}";
                    if (prog != null)
                    {
                        foreach (var sk in prog.skillTree)
                        {
                            var row = Label(_tabContentRoot, $"Sk_{sk.skillId}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120, y), new Vector2(1160, 54), 19, TextAnchor.MiddleLeft, Color.white);
                            row.text = $"★ {sk.nameVi} [Cấp {sk.currentRank}/{sk.maxRank}] — {sk.effectVi}";
                            string id = sk.skillId;
                            var b = Btn(_tabContentRoot, $"Up_{id}", new Vector2(0.5f, 0.5f), new Vector2(180, 42), sk.currentRank >= sk.maxRank ? "Tối Đa" : "Nâng (+1 Điểm)", new Color(0.22f, 0.58f, 0.42f));
                            b.GetComponent<RectTransform>().anchoredPosition = new Vector2(610, y);
                            b.onClick.AddListener(() => { ShowToast(prog.UnlockSkillNode(id) ? $"Đã nâng {sk.nameVi}!" : "Chưa đủ Điểm Kỹ Năng hoặc đã tối đa!"); RebuildTabContent(); });
                            y -= 78f;
                        }
                    }
                    break;

                case PauseMenuTab.PartyCast:
                    _tabHeaderText.text = "ĐỘI HÌNH ĐỘI 7 & DANH SÁCH 49 NHÂN VẬT NHẪN GIỚI";
                    var party = PartyManager.Instance;
                    if (party != null)
                    {
                        for (int i = 0; i < party.members.Count; i++)
                        {
                            var m = party.members[i];
                            var r = Label(_tabContentRoot, $"PM_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120, y), new Vector2(1180, 48), 19, TextAnchor.MiddleLeft, i == party.activeIndex ? new Color(1f, 0.88f, 0.36f) : Color.white);
                            r.text = $"Vị trí [{i + 1}]: {m.displayName}  |  HP: {(int)m.currentHp}/{(int)m.maxHp}  |  Công: {(int)m.attackPower}  |  Thủ: {(int)m.defense}";
                            int idx = i;
                            var sw = Btn(_tabContentRoot, $"Sw_{i}", new Vector2(0.5f, 0.5f), new Vector2(170, 38), "Điều Khiển", new Color(0.24f, 0.46f, 0.74f));
                            sw.GetComponent<RectTransform>().anchoredPosition = new Vector2(610, y);
                            sw.onClick.AddListener(() => { party.SwitchToIndex(idx); ShowToast($"Đang điều khiển: {m.displayName}"); RebuildTabContent(); });
                            y -= 62f;
                        }
                    }
                    var roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");
                    var summary = Label(_tabContentRoot, "CastSum", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y - 90), new Vector2(1460, 220), 17, TextAnchor.UpperLeft, new Color(0.84f, 0.90f, 0.98f));
                    summary.text = $"Nhân vật đã mở khóa đội hình ({prog?.unlockedCharacters.Count}): {string.Join(", ", prog?.unlockedCharacters ?? new List<string>())}\n" +
                                   $"Tổng số nhân vật trong thế giới mở: {(roster != null ? roster.entries.Count : 49)}/49 nhân vật phân bổ đủ 13 vùng làng (Konoha, Suna, Iwa, Kumo, Kiri, Ame, Oto, Kusa, Taki, Yu, Iron, Waves, Uzushio).\n" +
                                   "Ghi chú: Toàn bộ nhân vật giữ đúng mã hội thoại dialogueGroupId (TODO_SUBTITLE — chưa chèn phụ đề ở giai đoạn này).";
                    break;

                case PauseMenuTab.Achievements:
                    _tabHeaderText.text = "THÀNH TỰU NHẪN GIẢ";
                    if (prog != null)
                    {
                        foreach (var a in prog.achievements)
                        {
                            var r = Label(_tabContentRoot, $"Ach_{a.id}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(1420, 52), 19, TextAnchor.MiddleLeft, a.unlocked ? new Color(1f, 0.88f, 0.36f) : Color.gray);
                            r.text = $"{(a.unlocked ? "★ [ĐÃ ĐẠT]" : "○ [CHƯA ĐẠT]")} {a.titleVi} — {a.descVi}";
                            y -= 72f;
                        }
                    }
                    break;

                case PauseMenuTab.SaveLoad:
                    _tabHeaderText.text = $"LƯU / TẢI GAME ĐA Ô (Thư mục: {GameSaveSystem.SavesDirectory})";
                    for (int slot = 1; slot <= 3; slot++)
                    {
                        int s = slot;
                        var sumLbl = Label(_tabContentRoot, $"Slot_{s}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180, y), new Vector2(1060, 56), 19, TextAnchor.MiddleLeft, Color.white);
                        sumLbl.text = GameSaveSystem.GetSlotSummaryVi(s);

                        var sv = Btn(_tabContentRoot, $"Save_{s}", new Vector2(0.5f, 0.5f), new Vector2(150, 44), $"Lưu Ô {s}", new Color(0.22f, 0.58f, 0.36f));
                        sv.GetComponent<RectTransform>().anchoredPosition = new Vector2(460, y);
                        sv.onClick.AddListener(() => { GameSaveSystem.SaveGame(s, out string msg); ShowToast(msg); RebuildTabContent(); });

                        var ld = Btn(_tabContentRoot, $"Load_{s}", new Vector2(0.5f, 0.5f), new Vector2(150, 44), $"Tải Ô {s}", new Color(0.24f, 0.46f, 0.78f));
                        ld.GetComponent<RectTransform>().anchoredPosition = new Vector2(630, y);
                        ld.onClick.AddListener(() => { GameSaveSystem.LoadGame(s, out string msg); ShowToast(msg); RebuildTabContent(); });
                        y -= 92f;
                    }
                    break;

                case PauseMenuTab.Settings:
                    BuildSettingsControls();
                    break;

                case PauseMenuTab.Controls:
                    _tabHeaderText.text = "HƯỚNG DẪN ĐIỀU KHIỂN (BÀN PHÍM + CHUỘT + TAY CẦM)";
                    var help = Label(_tabContentRoot, "ControlsText", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-60, -40), 19, TextAnchor.UpperLeft, Color.white);
                    help.text =
                        "DI CHUYỂN & KHÁM PHÁ:\n" +
                        "  • [W / A / S / D] hoặc Cần Trái Tay Cầm: Di chuyển • Giữ [Shift]: Chạy nhanh Nhẫn giả & Leo tường/vách đá bằng Chakra\n" +
                        "  • [Space] / Nút A: Nhảy & Nhảy kép trên không • Chạy xuống mặt nước khi còn Chakra để Chạy Trên Nước (hết Chakra tự Bơi)\n" +
                        "  • [Chuột Phải giữ] + Kéo chuột: Xoay Camera • Cuộn chuột: Thu phóng Camera\n\n" +
                        "CHIẾN ĐẤU & ĐỘI HÌNH:\n" +
                        "  • [Chuột Trái / J]: Combo 3 đòn thường • [K]: Đòn nặng phá giáp • [R]: Ném Kunai tầm xa\n" +
                        "  • [E]: Kỹ năng đặc trưng (Rasengan / Chidori / Anh Hoa Xung Kích / Raikiri)\n" +
                        "  • [X / V]: Chiêu cuối (Ảnh Phân Thân / Thiên Điểu Lưu / Chưởng Tiên Hồi Máu / Kamui)\n" +
                        "  • [F / Ctrl]: Đỡ & Phản đòn đúng nhịp (Parry) • [C]: Né Dash bất tử (i-frame) • [Q]: Khóa mục tiêu nhẹ\n" +
                        "  • [1 / 2 / 3 / 4] hoặc [Tab]: Đổi tức thì thành viên Đội 7 (Naruto / Sasuke / Sakura / Kakashi)\n\n" +
                        "BẢN ĐỒ, TƯƠNG TÁC & HỆ THỐNG:\n" +
                        "  • [M]: Mở Bản Đồ Thế Giới Fog of War (Zoom, Kéo, Dịch Chuyển Nhanh Fast Travel)\n" +
                        "  • [G]: Nói chuyện / Mở Cửa hàng / Học kỹ năng với NPC gần đó • [Esc / I / J / K / P / B]: Mở các bảng hệ thống";
                    break;
            }
        }

        void BuildSettingsControls()
        {
            var s = GameSaveSystem.LoadOrCreateSettings();
            _tabHeaderText.text = "CÀI ĐẶT ĐỒ HỌA, ÂM THANH, ĐỘ KHÓ & TRỢ NĂNG";
            float y = 260f;

            string[] tierNames = { "Thấp (Intel UHD)", "Trung bình (MSAA 2x)", "Cao (MSAA 4x)" };
            var gBtn = Btn(_tabContentRoot, "SetGfx", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Chất lượng đồ họa: {tierNames[Mathf.Clamp(s.graphicsTier, 0, 2)]}", new Color(0.24f, 0.44f, 0.72f));
            gBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-340, y);
            gBtn.onClick.AddListener(() => { s.graphicsTier = (s.graphicsTier + 1) % 3; GameSaveSystem.ApplySettings(s); ShowToast($"Đã chuyển đồ họa: {tierNames[s.graphicsTier]}"); RebuildTabContent(); });

            string[] diffNames = { "Dễ (0.75x)", "Thường (1.0x)", "Khó (1.45x)" };
            var dBtn = Btn(_tabContentRoot, "SetDiff", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Độ khó chiến đấu: {diffNames[Mathf.Clamp(s.difficulty, 0, 2)]}", new Color(0.68f, 0.36f, 0.22f));
            dBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(340, y);
            dBtn.onClick.AddListener(() => { s.difficulty = (s.difficulty + 1) % 3; GameSaveSystem.ApplySettings(s); ShowToast($"Độ khó: {diffNames[s.difficulty]}"); RebuildTabContent(); });
            y -= 86f;

            var vsBtn = Btn(_tabContentRoot, "SetVsync", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"VSync: {(s.vsync ? "BẬT" : "TẮT")}  |  Giới hạn FPS: {(s.fpsCap == 0 ? "Không giới hạn" : s.fpsCap + " FPS")}", new Color(0.22f, 0.48f, 0.48f));
            vsBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-340, y);
            vsBtn.onClick.AddListener(() =>
            {
                int[] caps = { 0, 30, 60, 120 };
                int nextIdx = (Array.IndexOf(caps, s.fpsCap) + 1) % caps.Length;
                s.fpsCap = caps[nextIdx];
                s.vsync = (s.fpsCap == 60);
                GameSaveSystem.ApplySettings(s);
                RebuildTabContent();
            });

            var shBtn = Btn(_tabContentRoot, "SetShake", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Giảm rung/chớp cho người nhạy cảm: {(s.reduceShakeAndFlash ? "ĐANG BẬT" : "TẮT")}", new Color(0.38f, 0.34f, 0.58f));
            shBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(340, y);
            shBtn.onClick.AddListener(() => { s.reduceShakeAndFlash = !s.reduceShakeAndFlash; GameSaveSystem.ApplySettings(s); RebuildTabContent(); });
            y -= 86f;

            var mBtn = Btn(_tabContentRoot, "SetMus", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Âm lượng Nhạc nền: {Mathf.RoundToInt(s.musicVolume * 100)}%", new Color(0.24f, 0.44f, 0.72f));
            mBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-340, y);
            mBtn.onClick.AddListener(() => { s.musicVolume = s.musicVolume >= 0.95f ? 0f : Mathf.Clamp01(s.musicVolume + 0.25f); GameSaveSystem.ApplySettings(s); RebuildTabContent(); });

            var fxBtn = Btn(_tabContentRoot, "SetSfx", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Âm lượng Hiệu ứng (SFX): {Mathf.RoundToInt(s.sfxVolume * 100)}%", new Color(0.24f, 0.44f, 0.72f));
            fxBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(340, y);
            fxBtn.onClick.AddListener(() => { s.sfxVolume = s.sfxVolume >= 0.95f ? 0f : Mathf.Clamp01(s.sfxVolume + 0.25f); GameSaveSystem.ApplySettings(s); GameAudioManager.Instance?.PlaySfx("ui_click"); RebuildTabContent(); });
            y -= 86f;

            var sensBtn = Btn(_tabContentRoot, "SetSens", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Độ nhạy Camera (Chuột/Tay cầm): {s.cameraSensitivity:F1}", new Color(0.32f, 0.46f, 0.52f));
            sensBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-340, y);
            sensBtn.onClick.AddListener(() => { s.cameraSensitivity = s.cameraSensitivity >= 4.0f ? 1.2f : s.cameraSensitivity + 0.6f; GameSaveSystem.ApplySettings(s); RebuildTabContent(); });

            var fsBtn = Btn(_tabContentRoot, "SetFs", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Chế độ màn hình: {(Screen.fullScreen ? "Toàn màn hình" : "Cửa sổ 1920x1080")}", new Color(0.32f, 0.46f, 0.52f));
            fsBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(340, y);
            fsBtn.onClick.AddListener(() => { s.fullscreen = !s.fullscreen; Screen.SetResolution(s.resolutionWidth, s.resolutionHeight, s.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed); GameSaveSystem.ApplySettings(s); RebuildTabContent(); });
            y -= 86f;

            var rmbBtn = Btn(_tabContentRoot, "SetRumble", new Vector2(0.5f, 0.5f), new Vector2(560, 48), $"Rung tay cầm (Gamepad Rumble): {(s.enableGamepadRumble ? "BẬT" : "TẮT")}", new Color(0.38f, 0.34f, 0.58f));
            rmbBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-340, y);
            rmbBtn.onClick.AddListener(() => { s.enableGamepadRumble = !s.enableGamepadRumble; GameSaveSystem.ApplySettings(s); RebuildTabContent(); });
        }

        void ShowToast(string msg)
        {
            if (_toastStatusText != null) _toastStatusText.text = msg;
            GameAudioManager.Instance?.PlaySfx("ui_click");
        }

        GameObject Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.AddComponent<Image>().color = col;
            return go;
        }

        Text Label(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, int sz, TextAnchor align, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = sz; t.alignment = align; t.color = col;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        Button Btn(Transform parent, string name, Vector2 anchor, Vector2 size, string text, Color bg)
        {
            var go = Panel(parent, name, anchor, anchor, Vector2.zero, size, bg);
            var b = go.AddComponent<Button>();
            var t = Label(go.transform, "Lbl", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 16, TextAnchor.MiddleCenter, Color.white);
            t.text = text;
            return b;
        }
    }
}
