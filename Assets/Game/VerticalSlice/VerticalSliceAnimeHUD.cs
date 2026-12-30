using System;
using System.Collections.Generic;
using NarutoGame.Audio;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.NPC;
using NarutoGame.Progression;
using NarutoGame.Save;
using NarutoGame.Party;
using NarutoGame.Player;
using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    /// <summary>
    /// AAA Anime-RPG UI Suite for Naruto Open Konoha (Zero Tutorial Clutter Edition):
    ///   - Cinematic Live Konoha Main Menu with seamless gradient veil & Konoha Crest emblem
    ///   - Sleek Lacquer-Gold Pause Menu (ESC)
    ///   - Settings for display, audio, camera and combat keys
    ///   - Procedurally Illustrated 6-Village Shinobi Continent Atlas ([M]) with Kanji medallions & 1-Click Fast Travel
    ///   - Refined Minimalist Gameplay HUD (Faded Location Banner, Clean Circular Radar, Storm-4 Boss Bar, Hero Portrait Card, Clean Jutsu Orbs)
    ///   - Crisp Vietnamese Typography via dynamic OS Segoe UI font; ZERO tutorial bars / keybind guides; TODO_SUBTITLE strictly OFF!
    /// </summary>
    public sealed partial class VerticalSliceAnimeHUD : MonoBehaviour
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

        const string PrefPrefix = "NarutoVS_";
        const string PrefSkillVol = PrefPrefix + "SkillVol";
        const string PrefSfxVol = PrefPrefix + "SfxVol";
        const string PrefMouseSens = PrefPrefix + "MouseSens";
        const string PrefInvertY = PrefPrefix + "InvertY";
        const string PrefReduceShake = PrefPrefix + "ReduceShake";

        public enum MenuPanel { None, MainMenu, PauseMenu, Settings, WorldMap, Defeat, Sparring, Trials, Upgrades }
        MenuPanel _activeMenu = MenuPanel.None;
        MenuPanel _returnMenu = MenuPanel.MainMenu;
        int _settingsTab;
        internal readonly CombatBindings Bindings = new CombatBindings();
        internal static bool UsingMapCursor => Instance && !Instance.IsMenuActive && Input.GetKey(KeyCode.LeftAlt);
        internal CombatAction? ListeningFor { get; private set; }
        string _keyNotice;
        static readonly string[] ActionNames = { "Đánh thường", "Đá / Phản kích", "Ném kunai", "Rasengan", "Ảnh Phân Thân", "Phòng thủ", "Lướt né" };
        string _selectedMapVillageId = "Konoha";
        bool _mapFromPause;
        Vector2? _waypoint;
        InteractiveDoor _pinnedDoor;
        internal Vector2? Waypoint => _waypoint;
        internal string PinnedDoorId => _pinnedDoor ? _pinnedDoor.record?.id : "";
        JourneySave _checkpoint;
        string _journeyFile, _saveNotice;
        bool _playing, _recovered;
        internal int Stamps { get; set; }
        // Save identifiers remain stable even if the map order changes.
        static int StampBit(string village) => village switch
        {
            "Konoha"=>1, "Suna"=>2, "Kiri"=>4, "Kumo"=>8, "Iwa"=>16, "Ame"=>32, _=>0
        };
        int StampCount
        {
            get
            {
                int count=0;
                for(int i=Stamps;i>0;i&=i-1)count++;
                return count;
            }
        }

        internal bool VisitLandmark(InteractiveDoor door)
        {
            if (!_playing || !door) return false;
            var village = ShinobiWorldRegionManager.Instance?.ActiveVillage;
            if (village == null || door.record.id != village.kageDoorId) return false;
            int bit = StampBit(village.id);
            var wallet = PlayerProgressionAndEconomy.Instance;
            if (!wallet || bit == 0 || (Stamps & bit) != 0) return false;
            Stamps |= bit;
            int reward = Stamps == 63 ? 500 : 100;
            wallet.ryo += reward;
            GameAudioManager.Instance?.PlaySfx("stamp_chime", 0.03f);
            GameAudioManager.Instance?.PlaySfx("coin_ryo", 0.04f);
            Notice(Stamps == 63 ? "Đủ sáu ấn làng • +500 Ryo" : $"Ấn {village.nameVi.Split('•')[0].Trim()} • {StampCount}/6 • +100 Ryo");
            return true;
        }
        float _nextSave, _noticeUntil;
        static readonly Dictionary<string, string[]> Landmarks = new Dictionary<string, string[]>
        {
            ["Konoha"] = new[] { "Hokage_Building_Main", "House_Hero_Ichiraku", "Konoha_Ninja_Academy", "Konoha_Training_Dojo", "Narutos_Apartment", "Konoha_Weapon_Shop" },
            ["Suna"] = new[] { "Suna_Kazekage_Mansion", "Suna_Puppet_Workshop", "Suna_Wind_Academy", "Suna_Oasis_Inn", "Suna_Sand_Armory", "Suna_Bazaar_West" },
            ["Kiri"] = new[] { "Kiri_Mizukage_Mansion", "Kiri_SevenSwords_Armory", "Kiri_Mist_Academy", "Kiri_Harbor_Inn", "Kiri_Boat_Guild", "Kiri_Shinobi_Clinic" },
            ["Kumo"] = new[] { "Kumo_Raikage_Mansion", "Kumo_Lightning_Arena", "Kumo_Cloud_Library", "Kumo_KillerBee_Dojo", "Kumo_Thunder_Armory", "Kumo_Summit_Inn" },
            ["Iwa"] = new[] { "Iwa_Tsuchikage_Mansion", "Iwa_Blacksmith_Forge", "Iwa_Earth_Academy", "Iwa_Explosion_Corps", "Iwa_Stone_Armory", "Iwa_Canyon_Tavern" },
            ["Ame"] = new[] { "Ame_Pain_Tower", "Ame_Intel_Tower", "Ame_Rain_Barracks", "Ame_Steel_Depot", "Ame_Command_Post" }
        };
        readonly List<Rect> _placedLabels = new List<Rect>(8);
        static readonly Color WaypointColor = new Color(0.30f, 0.98f, 0.94f);

        // Exported road bends in X,Z. Each inter-village leg can be run independently by the QA player.
        internal static readonly string[] RouteNames =
        {
            "South", "Suna", "Kiri", "Ame", "Iwa", "Kumo", "WestBypass", "EastBypass", "WestRim", "EastRim",
            "KonohaAvenue", "KonohaMarket", "KonohaSouth", "KonohaGate",
            "SunaCenter", "KiriCenter", "AmeCenter", "IwaCenter", "KumoCenter"
        };
        internal static readonly Vector2[][] Routes =
        {
            new[] { new Vector2(0, -142), new Vector2(0, -225) },
            new[] { new Vector2(0, -225), new Vector2(-115, -295), new Vector2(-228, -365), new Vector2(-264, -365) },
            new[] { new Vector2(0, -225), new Vector2(115, -295), new Vector2(228, -365), new Vector2(264, -365) },
            new[] { new Vector2(-215, -32), new Vector2(-298, -32), new Vector2(-322, -32) },
            new[] { new Vector2(-215, -32), new Vector2(-225, 130), new Vector2(-218, 290), new Vector2(-252, 290), new Vector2(-282, 290) },
            new[] { new Vector2(218, -32), new Vector2(225, 130), new Vector2(218, 290), new Vector2(252, 290), new Vector2(282, 290) },
            new[] { new Vector2(0, -195), new Vector2(-165, -182), new Vector2(-215, -32) },
            new[] { new Vector2(0, -195), new Vector2(165, -182), new Vector2(218, -32) },
            new[] { new Vector2(-132, -32), new Vector2(-215, -32) },
            new[] { new Vector2(120, -32), new Vector2(218, -32) },
            new[] { new Vector2(0, 19), new Vector2(0, -142) },
            new[] { new Vector2(-23, -94), new Vector2(23, -94) },
            new[] { new Vector2(-16, -124), new Vector2(16, -124) },
            // The guardhouse doors are at x = +/-7.9. End on their outer porches.
            new[] { new Vector2(-6.4f, -146), new Vector2(6.4f, -146) },
            new[] { new Vector2(-264, -365), new Vector2(-310, -365), new Vector2(-310, -328) },
            new[] { new Vector2(264, -365), new Vector2(310, -365), new Vector2(310, -330) },
            new[] { new Vector2(-322, -32), new Vector2(-370, -32), new Vector2(-370, 0) },
            new[] { new Vector2(-282, 290), new Vector2(-330, 290), new Vector2(-330, 326) },
            new[] { new Vector2(282, 290), new Vector2(330, 290), new Vector2(330, 326) }
        };

        // Procedural High-Craft UI Textures
        Texture2D _whiteTex;
        Texture2D _roundedFillTex;
        Texture2D _roundedBorderTex;
        Texture2D _horizFadeLeftTex;
        Texture2D _horizFadeCenterTex;
        Texture2D _vertGradPrimaryTex;
        Texture2D _vertGradCardTex;
        Texture2D _circleMaskTex;
        Texture2D _circleBorderTex;
        Texture2D _cooldownAtlas;
        Texture2D _circleGlowTex;
        Texture2D _minimapBgTex;
        Texture2D _arrowTex;
        Texture2D _konohaCrestTex;
        Texture2D _continentMapTex;
        Texture2D _portraitCircularTex;
        Texture2D _rasenganCircTex;
        Texture2D _cloneCircTex;
        Texture2D _kunaiCircTex;
        Texture2D _taijutsuCircTex;
        Texture2D _heavyCircTex;
        Texture2D _barGradGreen;
        Texture2D _barGradBlue;
        Texture2D _barGradRed;
        Texture2D _barGradGold;

        // Crisp Vietnamese-safe OS Fonts & GUIStyles
        Font _fontBold;
        Font _fontRegular;
        GUIStyle _titleStyle;
        GUIStyle _subStyle;
        GUIStyle _keyStyle;
        GUIStyle _numStyle;
        GUIStyle _dmgStyle;
        GUIStyle _locStyle;
        GUIStyle _bossStyle;
        GUIStyle _menuTitleStyle;
        GUIStyle _menuSubStyle;
        GUIStyle _btnStyle;
        GUIStyle _bodyStyle;
        GUIStyle _mapLabelStyle;
        GUIStyle _kanjiStyle;

        // Palette Constants (Lacquer Obsidian + Brushed Konoha Gold + Hokage Vermilion)
        static readonly Color ColObsidianDeep   = new Color(0.045f, 0.065f, 0.105f, 0.94f);
        static readonly Color ColObsidianCard   = new Color(0.068f, 0.095f, 0.150f, 0.92f);
        static readonly Color ColSurfaceRaised  = new Color(0.110f, 0.148f, 0.225f, 0.90f);
        static readonly Color ColGold           = new Color(0.960f, 0.775f, 0.360f, 1.00f);
        static readonly Color ColGoldSoft       = new Color(0.950f, 0.785f, 0.420f, 0.52f);
        static readonly Color ColGoldHairline   = new Color(0.950f, 0.800f, 0.460f, 0.28f);
        static readonly Color ColVermilion      = new Color(0.930f, 0.430f, 0.140f, 1.00f);
        static readonly Color ColIvory          = new Color(0.985f, 0.972f, 0.935f, 1.00f);
        static readonly Color ColMuted          = new Color(0.700f, 0.755f, 0.840f, 0.94f);

        // Smooth Runtime State
        float _hpDisplay = 1f;
        float _hpLag = 1f;
        float _chakraDisplay = 1f;
        float _staminaDisplay = 1f;
        float _bossHpDisplay = 1f;
        float _bossHpLag = 1f;
        float _fpsSmooth = 60f;
        int _activeSliderId = -1;

        string _currentLandmark = "CỔNG NAM LÀNG LÁ";

        struct FloatingDmg
        {
            public Vector3 worldPos;
            public string text;
            public Color color;
            public float age;
            public bool isCrit;
        }
        readonly List<FloatingDmg> _dmgs = new List<FloatingDmg>(24);

        public bool IsMenuActive => _activeMenu != MenuPanel.None;
        public MenuPanel ActiveMenu => _activeMenu;
        public int ActiveSettingsTab => _settingsTab;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (!HasAutomatedCliFlag()) Bindings.Load();
            BuildFonts();
            BuildProceduralGuiTextures();
        }

        void Start()
        {
            if (CombatController.Instance != null)
            {
                CombatController.Instance.OnHitLanded -= HandleHitLanded;
                CombatController.Instance.OnHitLanded += HandleHitLanded;
            }

            RestoreAudioAndCameraPrefs();

            bool automatedCli = HasAutomatedCliFlag();
            if (!automatedCli && !Application.isBatchMode && !Application.isEditor)
                SelectJourney(System.IO.Path.Combine(Application.persistentDataPath, "Saves"));
            if (!automatedCli)
                OpenMainMenu();
            else
                CloseAllMenus();
        }

        internal void SelectJourney(string directory)
        {
            _playing = false;
            Stamps = 0;
            Trials = 0;
            UpgHp = UpgChakra = UpgAtk = UpgDef = 0;
            EndVillageTrial();
            ApplyShinobiUpgrades(healDelta: false);
            _journeyFile = System.IO.Path.Combine(directory, JourneySave.FileName);
            _checkpoint = JourneySave.Read(_journeyFile, out _recovered);
        }

        internal bool BeginJourney()
        {
            if (!_playing && _checkpoint != null)
            {
                if (!_checkpoint.Restore(this)) return false;
                Notice(_recovered ? "Đã khôi phục bản lưu dự phòng" :
                    _checkpoint.atGate ? "Đã trở về cổng làng an toàn" : "Đã tiếp tục hành trình");
            }
            _playing = true;
            _nextSave = Time.time + 60f;
            CloseAllMenus();
            return true;
        }

        void Notice(string text)
        {
            _saveNotice = text;
            _noticeUntil = Time.unscaledTime + 3f;
        }

        internal bool SaveJourney(bool manual = false)
        {
            if (!_playing || _journeyFile == null) return false;
            _nextSave = Time.time + 60f;
            var snapshot = JourneySave.Capture(this);
            if (snapshot == null) return false;
            try
            {
                snapshot.Write(_journeyFile);
                _checkpoint = snapshot;
                _recovered = false;
                if (manual) Notice(snapshot.atGate ? "Đã lưu • Tiếp tục ở cổng làng" : "Đã lưu hành trình");
                return true;
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Notice("Không thể lưu • Kiểm tra ổ đĩa");
                Debug.LogWarning("Journey save failed: " + ex.Message);
                return false;
            }
        }

        void OnApplicationQuit()
        {
            if (_activeMenu != MenuPanel.MainMenu) SaveJourney();
        }

        internal void RestoreWaypoint(Vector2? point, string id)
        {
            ClearWaypoint();
            if (!point.HasValue) return;
            var door = string.IsNullOrEmpty(id) ? null : KonohaDoorManager.Instance?.FindDoorById(id);
            if (door) PinDoor(door);
            else _waypoint = point;
        }

        void OnDestroy()
        {
            if (_cooldownAtlas) Destroy(_cooldownAtlas);
            if (CombatController.Instance != null)
                CombatController.Instance.OnHitLanded -= HandleHitLanded;
            Time.timeScale = 1f;
        }

        void RestoreAudioAndCameraPrefs()
        {
            if (HasAutomatedCliFlag()) return;
            var am = GameAudioManager.Instance;
            if (am != null)
            {
                float m = PlayerPrefs.GetFloat(PrefSkillVol, am.skillVolume);
                float s = PlayerPrefs.GetFloat(PrefSfxVol, am.sfxVolume);
                am.SetVolumes(Mathf.Clamp01(m), Mathf.Clamp01(s));
            }
            var cam = NinjaThirdPersonCamera.Instance;
            if (cam != null)
            {
                cam.mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefMouseSens, cam.mouseSensitivity), 0.6f, 5.0f);
                cam.invertY = PlayerPrefs.GetInt(PrefInvertY, 0) != 0;
                cam.reduceCameraShake = PlayerPrefs.GetInt(PrefReduceShake, 0) != 0;
            }
        }

        static bool HasAutomatedCliFlag()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "-vsshowcase", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-skillqa", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsstills", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsarchitecture", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsatmosphere", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsloco", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsmovetest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vscollisiontest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsdoortest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsworldtest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsuitest", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "-vsbench", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public void OpenMainMenu()
        {
            _activeMenu = MenuPanel.MainMenu;
            _returnMenu = MenuPanel.MainMenu;
            _activeSliderId = -1;
            Time.timeScale = _playing ? 0f : 1f;
            if (NinjaPlayerController.Instance != null) NinjaPlayerController.Instance.inputLocked = true;
            if (NinjaThirdPersonCamera.Instance != null)
            {
                NinjaThirdPersonCamera.Instance.menuPanoramaMode = true;
                NinjaThirdPersonCamera.Instance.isPauseMenuOpen = false;
            }
            NinjaThirdPersonCamera.SetCursorLocked(false);
        }

        public void OpenPauseMenu()
        {
            _activeMenu = MenuPanel.PauseMenu;
            _returnMenu = MenuPanel.PauseMenu;
            _activeSliderId = -1;
            Time.timeScale = 0f;
            if (NinjaPlayerController.Instance != null) NinjaPlayerController.Instance.inputLocked = true;
            if (NinjaThirdPersonCamera.Instance != null)
            {
                NinjaThirdPersonCamera.Instance.menuPanoramaMode = false;
                NinjaThirdPersonCamera.Instance.isPauseMenuOpen = true;
            }
            NinjaThirdPersonCamera.SetCursorLocked(false);
        }

        public void OpenSettings(int tabIndex = 0, MenuPanel returnTo = MenuPanel.PauseMenu)
        {
            _settingsTab = Mathf.Clamp(tabIndex, 0, 2);
            ListeningFor = null;
            _keyNotice = null;
            _returnMenu = returnTo;
            _activeMenu = MenuPanel.Settings;
            _activeSliderId = -1;
            if (returnTo == MenuPanel.PauseMenu) Time.timeScale = 0f;
            if (NinjaPlayerController.Instance != null) NinjaPlayerController.Instance.inputLocked = true;
            if (NinjaThirdPersonCamera.Instance != null)
            {
                NinjaThirdPersonCamera.Instance.menuPanoramaMode = (returnTo == MenuPanel.MainMenu);
                NinjaThirdPersonCamera.Instance.isPauseMenuOpen = (returnTo != MenuPanel.MainMenu);
            }
            NinjaThirdPersonCamera.SetCursorLocked(false);
        }

        internal void ToggleMap()
        {
            if (_activeMenu == MenuPanel.None || _activeMenu == MenuPanel.PauseMenu)
                SetWorldMapOpen(true);
            else if (_activeMenu == MenuPanel.WorldMap)
                SetWorldMapOpen(false);
        }

        public void SetWorldMapOpen(bool open, string selectVillageId = null)
        {
            if (open)
            {
                if (_activeMenu != MenuPanel.WorldMap) _mapFromPause = _activeMenu == MenuPanel.PauseMenu;
                _activeMenu = MenuPanel.WorldMap;
                _activeSliderId = -1;
                _selectedMapVillageId = !string.IsNullOrEmpty(selectVillageId)
                    ? selectVillageId
                    : (ShinobiWorldRegionManager.Instance != null ? ShinobiWorldRegionManager.Instance.ActiveVillageId : "Konoha");
                Time.timeScale = 0f;
                if (NinjaPlayerController.Instance != null) NinjaPlayerController.Instance.inputLocked = true;
                if (NinjaThirdPersonCamera.Instance != null)
                {
                    NinjaThirdPersonCamera.Instance.menuPanoramaMode = false;
                    NinjaThirdPersonCamera.Instance.isPauseMenuOpen = true;
                }
                NinjaThirdPersonCamera.SetCursorLocked(false);
            }
            else if (_activeMenu == MenuPanel.WorldMap)
            {
                if (_mapFromPause) OpenPauseMenu();
                else CloseAllMenus();
            }
        }

        public void CloseAllMenus()
        {
            bool wasMainMenu = _activeMenu == MenuPanel.MainMenu || (_activeMenu == MenuPanel.Settings && _returnMenu == MenuPanel.MainMenu);
            _activeMenu = MenuPanel.None;
            _activeSliderId = -1;
            Time.timeScale = 1f;
            if (NinjaPlayerController.Instance != null) NinjaPlayerController.Instance.inputLocked = false;
            if (NinjaThirdPersonCamera.Instance != null)
            {
                NinjaThirdPersonCamera.Instance.menuPanoramaMode = false;
                NinjaThirdPersonCamera.Instance.isPauseMenuOpen = false;
                if (wasMainMenu) NinjaThirdPersonCamera.Instance.SnapBehindTarget();
            }
            if (!HasAutomatedCliFlag())
                NinjaThirdPersonCamera.SetCursorLocked(true);
        }

        void HandleHitLanded(string reaction, Vector3 pos, float dmg, bool isCrit)
        {
            _dmgs.Add(new FloatingDmg
            {
                worldPos = pos + new Vector3(UnityEngine.Random.Range(-0.35f, 0.35f), UnityEngine.Random.Range(0f, 0.25f), 0f),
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

        float _foodMessageUntil;
        string _foodMessage;
        internal bool HandleRamen(bool buy)
        {
            var economy = PlayerProgressionAndEconomy.Instance;
            var hero = PartyManager.Instance?.ActiveMember;
            if (!economy || hero == null || !hero.IsAlive || _activeMenu != MenuPanel.None) return false;
            if (buy && !VillageLife.AtRamenCounter) return false;
            var item = economy.FindItem("ichiraku_ramen");
            if (item == null) return false;
            bool ok;
            if (buy)
            {
                ok = economy.BuyShopItem(item.itemId);
                if (ok) GameAudioManager.Instance?.PlaySfx("coin_ryo", 0.04f);
                _foodMessage = ok ? $"Đã mua mì  •  Còn {economy.ryo} Ryo  •  [H] Ăn mì" : "Không đủ Ryo";
            }
            else
            {
                float hp = hero.currentHp;
                ok = hp < hero.maxHp && economy.UseConsumable(item.itemId);
                _foodMessage = ok ? $"Hồi {hero.currentHp - hp:0} HP  •  Còn {item.count} phần mì" :
                    hp >= hero.maxHp ? "Đã đầy HP" : "Đã hết mì";
            }
            _foodMessageUntil = Time.time + 2f;
            return ok;
        }

        void Update()
        {
            var party = PartyManager.Instance;
            if (_activeMenu == MenuPanel.None && party?.ActiveMember != null && party.IsWholePartyDefeated())
            {
                OpenPauseMenu();
                _activeMenu = MenuPanel.Defeat;
            }
            if (_activeMenu == MenuPanel.Defeat)
            {
                if (Input.GetKeyDown(KeyCode.Return)) Respawn();
                return;
            }

            var actor = party?.ActiveMember?.actorObject;
            if (_sparring && (!_sparring.IsAlive || !actor || !_playing ||
                (actor.transform.position - _sparring.transform.position).sqrMagnitude > 36f * 36f))
                EndSparring();
            UpdateVillageTrial();
            if (_playing && !hideHudForPortraitShot && Input.GetKeyDown(KeyCode.F6))
            {
                if (_activeMenu == MenuPanel.Sparring) CloseAllMenus();
                else if (_activeMenu == MenuPanel.PauseMenu || _activeMenu == MenuPanel.None) OpenSparring();
            }
            if (_playing && !hideHudForPortraitShot && Input.GetKeyDown(KeyCode.F7))
            {
                if (_activeMenu == MenuPanel.Trials) CloseAllMenus();
                else if (_activeMenu == MenuPanel.PauseMenu || _activeMenu == MenuPanel.None) OpenTrials();
            }
            if (_playing && !hideHudForPortraitShot && Input.GetKeyDown(KeyCode.F8))
            {
                if (_activeMenu == MenuPanel.Upgrades) CloseAllMenus();
                else if (_activeMenu == MenuPanel.PauseMenu || _activeMenu == MenuPanel.None) OpenUpgrades();
            }
            if (_playing && (_activeMenu == MenuPanel.None || _activeMenu == MenuPanel.PauseMenu))
            {
                if (_activeMenu == MenuPanel.None && VisitLandmark(KonohaDoorManager.Instance?.NearestInteractableDoor))
                    SaveJourney();
                if (Input.GetKeyDown(KeyCode.F5)) SaveJourney(true);
                else if (_activeMenu == MenuPanel.None && Time.time >= _nextSave &&
                    NinjaPlayerController.Instance?.mode == NinjaLocomotionMode.Grounded &&
                    CombatController.Instance?.IsInCombat != true) SaveJourney();
            }
            if (_activeMenu == MenuPanel.None && !hideHudForPortraitShot && NinjaPlayerController.Instance && !NinjaPlayerController.Instance.inputLocked)
            {
                if (Input.GetKeyDown(KeyCode.G))
                {
                    if (!HandleRamen(true) && IsNearForgeOrArmory())
                        OpenUpgrades();
                }
                else if (Input.GetKeyDown(KeyCode.H)) HandleRamen(false);
            }
            if (_activeMenu == MenuPanel.None && _waypoint.HasValue && actor != null)
            {
                var p = actor.transform.position;
                bool arrived = _pinnedDoor != null
                    ? KonohaDoorManager.Instance?.NearestInteractableDoor == _pinnedDoor
                    : (new Vector2(p.x, p.z) - _waypoint.Value).sqrMagnitude <= 16f;
                if (arrived) ClearWaypoint();
            }
            if (_activeMenu == MenuPanel.WorldMap && Input.GetKeyDown(KeyCode.Delete)) ClearWaypoint();
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.05f);
            _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / dt, dt * 4f);

            if (Input.GetKeyDown(KeyCode.Escape) && !hideHudForPortraitShot)
            {
                if (_activeMenu == MenuPanel.None)
                    OpenPauseMenu();
                else if (_activeMenu == MenuPanel.WorldMap)
                    SetWorldMapOpen(false);
                else if (_activeMenu == MenuPanel.PauseMenu || _activeMenu == MenuPanel.Sparring || _activeMenu == MenuPanel.Trials || _activeMenu == MenuPanel.Upgrades)
                    CloseAllMenus();
                else if (_activeMenu == MenuPanel.Settings)
                {
                    if (ListeningFor.HasValue) CaptureBinding(KeyCode.Escape);
                    else _activeMenu = _returnMenu;
                }
            }

            else if (!hideHudForPortraitShot && Input.GetKeyDown(KeyCode.M))
                ToggleMap();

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

            var currentRival = ActiveRival;
            if (currentRival != null && currentRival.IsAlive)
            {
                float bHp = Mathf.Clamp01(currentRival.CurrentHp / Mathf.Max(1f, currentRival.MaxHp));
                _bossHpDisplay = Mathf.Lerp(_bossHpDisplay, bHp, dt * 10f);
                _bossHpLag = _bossHpLag > _bossHpDisplay ? Mathf.MoveTowards(_bossHpLag, _bossHpDisplay, dt * 0.22f) : _bossHpDisplay;
            }

            for (int i = _dmgs.Count - 1; i >= 0; i--)
            {
                var d = _dmgs[i];
                d.age += dt;
                d.worldPos += Vector3.up * (1.25f * dt);
                if (d.age > 0.95f) _dmgs.RemoveAt(i);
                else _dmgs[i] = d;
            }
        }

        public void Respawn()
        {
            if (_activeMenu != MenuPanel.Defeat) return;
            PartyManager.Instance.ReviveAndRestoreAll();
            var world = ShinobiWorldRegionManager.Instance;
            if (world != null) world.FastTravelToVillage(world.ActiveVillageId);
            else NinjaPlayerController.Instance?.TeleportTo(ShinobiWorldRegionManager.Villages[0].fastTravelPos);
            _dmgs.Clear();
            CloseAllMenus();
        }

        void UpdateLandmark(Vector3 pos)
        {
            var dm = KonohaDoorManager.Instance;
            if (dm != null && !string.IsNullOrEmpty(dm.CurrentInteriorNameVi))
            {
                _currentLandmark = dm.CurrentInteriorNameVi.ToUpperInvariant();
                return;
            }

            var wm = ShinobiWorldRegionManager.Instance;
            if (wm != null && wm.ActiveVillage != null)
            {
                if (wm.IsOnHighway)
                {
                    _currentLandmark = $"ĐẠI LỘ LIÊN LÀNG  •  {wm.ActiveVillage.nameVi.ToUpperInvariant()}";
                    return;
                }
                if (wm.ActiveVillageId != "Konoha")
                {
                    _currentLandmark = $"{wm.ActiveVillage.nameVi.ToUpperInvariant()}  •  {wm.ActiveVillage.nationVi.ToUpperInvariant()}";
                    return;
                }
            }

            string next;
            if (pos.x < -58f)
                next = pos.z < -36f && pos.z > -59f ? "CẦU TÂY SÔNG KONOHA" : "KHU PHÍA TÂY • KONOHA";
            else if (pos.x > 58f)
                next = pos.z < -36f && pos.z > -59f ? "CẦU ĐÔNG SÔNG KONOHA" : "KHU PHÍA ĐÔNG • KONOHA";
            else if (pos.z < -134f)
                next = "CỔNG NAM LÀNG LÁ";
            else if (pos.z < -108f && pos.x < -10f)
                next = "CĂN HỘ UZUMAKI NARUTO";
            else if (pos.z < -108f && pos.x > 10f)
                next = "CỬA HÀNG NHẪN CỤ KONOHA";
            else if (pos.z < -76f && pos.x < -12f)
                next = "VÕ ĐƯỜNG LÀNG LÁ";
            else if (pos.z < -76f && pos.x > 12f)
                next = "HỌC VIỆN NINJA KONOHA";
            else if (pos.z < -56f)
                next = "ĐẠI LỘ NAM KONOHA";
            else if (pos.z < -39.5f)
                next = "CẦU ĐỎ SÔNG KONOHA";
            else if (pos.z < -22f && pos.x > 3.0f)
                next = "ICHIRAKU RAMEN";
            else if (pos.z < -6f)
                next = "PHỐ CHÍNH LÀNG LÁ";
            else if (pos.z < 26f)
                next = "QUẢNG TRƯỜNG DINH HOKAGE";
            else
                next = "VÁCH TƯỢNG HOKAGE";

            _currentLandmark = next;
        }

        static bool IsNearForgeOrArmory()
        {
            var door = KonohaDoorManager.Instance?.NearestInteractableDoor;
            if (door?.record == null) return false;
            string id = door.record.id ?? "";
            return id.Contains("Weapon_Shop") || id.Contains("Armory") || id.Contains("Forge");
        }

        void OnGUI()
        {
            if (hideHudForPortraitShot) return;
            EnsureStyles();

            float s = Mathf.Clamp(Screen.height / 1080f, 0.55f, 1.35f);
            float w = Screen.width;
            float h = Screen.height;
            if (_activeMenu == MenuPanel.Sparring) { DrawSparring(w,h,s); return; }
            if (_activeMenu == MenuPanel.Trials)   { DrawTrialModal(w,h,s); return; }
            if (_activeMenu == MenuPanel.Upgrades) { DrawUpgradesModal(w,h,s); return; }
            if (_activeMenu == MenuPanel.None) DrawCounterNotices(w,h,s);
            if (Time.unscaledTime < _noticeUntil && _activeMenu == MenuPanel.None)
            {
                var banner = new Rect(w*.5f - 185f*s, h*.84f, 370f*s, 42f*s);
                DrawRoundedCard(banner, ColObsidianDeep, ColGoldSoft, .6f, s);
                _titleStyle.fontSize = Mathf.RoundToInt(16f*s);
                _titleStyle.alignment = TextAnchor.MiddleCenter;
                _titleStyle.normal.textColor = ColGold;
                GUI.Label(banner, _saveNotice, _titleStyle);
            }

            if (_activeMenu == MenuPanel.Defeat)
            {
                DrawSolid(new Rect(0, 0, w, h), new Color(0.02f, 0.03f, 0.06f, 0.76f));
                Rect box = new Rect(w * 0.5f - 210f * s, h * 0.5f - 88f * s, 420f * s, 176f * s);
                DrawRoundedCard(box, ColObsidianDeep, ColGoldSoft, 0.6f, s);
                _menuTitleStyle.fontSize = Mathf.RoundToInt(26 * s);
                _menuTitleStyle.alignment = TextAnchor.MiddleCenter;
                _menuTitleStyle.normal.textColor = ColIvory;
                GUI.Label(new Rect(box.x, box.y + 20f * s, box.width, 48f * s), "BẠN ĐÃ GỤC NGÃ", _menuTitleStyle);
                if (DrawAnimeButton(new Rect(box.x + 36f * s, box.y + 90f * s, 348f * s, 52f * s),
                    "HỒI SINH TẠI LÀNG  [ENTER]", true, s)) Respawn();
                return;
            }
            if (_activeMenu == MenuPanel.MainMenu)
            {
                DrawMainMenuOverlay(w, h, s);
                return;
            }
            if (_activeMenu == MenuPanel.PauseMenu)
            {
                DrawPauseMenuOverlay(w, h, s);
                return;
            }
            if (_activeMenu == MenuPanel.Settings)
            {
                DrawSettingsOverlay(w, h, s);
                return;
            }
            if (_activeMenu == MenuPanel.WorldMap)
            {
                DrawShinobiWorldMapOverlay(w, h, s);
                return;
            }

            // Clean, Refined Gameplay HUD (ZERO tutorial strips or control hints!)
            DrawLockOnReticle(s);
            DrawTopLocationPill(s);
            DrawCircularMinimap(w, s);
            DrawBossBar(w, s);
            DrawVillageArrivalBanner(w, h, s);
            DrawBottomLeftHeroCard(h, s);
            DrawBottomRightJutsuCluster(w, h, s);
            DrawGuardStateBadge(w, h, s);
            DrawDoorInteractionPrompt(w, h, s);
            var economy = PlayerProgressionAndEconomy.Instance;
            if (economy && Time.time < _foodMessageUntil && !string.IsNullOrEmpty(_foodMessage))
            {
                var card = new Rect(w*.5f - 210f*s, h*.63f, 420f*s, 40f*s);
                DrawRoundedCard(card, ColObsidianDeep, ColGoldSoft, .42f, s);
                _titleStyle.fontSize = Mathf.RoundToInt(15.5f*s);
                _titleStyle.alignment = TextAnchor.MiddleCenter;
                _titleStyle.normal.textColor = ColIvory;
                GUI.Label(card, _foodMessage, _titleStyle);
            }
            DrawFloatingDamageNumbers(s);
        }

        // =====================================================================
        // 1. CINEMATIC LIVE KONOHA MAIN MENU (ZERO TUTORIALS / KEYBIND CLUTTER)
        // =====================================================================
        void DrawMainMenuOverlay(float w, float h, float s)
        {
            // Seamless obsidian-indigo left gradient veil that melts smoothly into sunlit Konoha!
            GUI.color = new Color(0.035f, 0.052f, 0.095f, 0.90f);
            GUI.DrawTexture(new Rect(0f, 0f, w * 0.54f, h), _horizFadeLeftTex);
            GUI.color = Color.white;

            // Subtle vertical brushed-gold accent ribbon near left margin
            DrawSolid(new Rect(52f * s, h * 0.16f, 2f * s, h * 0.66f), new Color(0.96f, 0.78f, 0.36f, 0.24f));

            float px = 82f * s;
            float pw = Mathf.Min(390f * s, w * 0.34f);
            float py = h * 0.22f;

            // Konoha Leaf Crest Emblem + Brand Kicker
            float crestSz = 44f * s;
            GUI.color = ColGold;
            GUI.DrawTexture(new Rect(px, py - 4f * s, crestSz, crestSz), _konohaCrestTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            _menuSubStyle.fontSize = Mathf.RoundToInt(14 * s);
            _menuSubStyle.alignment = TextAnchor.MiddleLeft;
            _menuSubStyle.normal.textColor = ColGold;
            DrawShadowText(new Rect(px + crestSz + 14f * s, py + 4f * s, pw, 26f * s), "NARUTO  •  NHẪN GIỚI MỞ", _menuSubStyle);

            // Hero Game Title
            _menuTitleStyle.fontSize = Mathf.RoundToInt(54 * s);
            _menuTitleStyle.alignment = TextAnchor.MiddleLeft;
            _menuTitleStyle.normal.textColor = ColIvory;
            DrawShadowText(new Rect(px, py + 46f * s, pw + 220f * s, 72f * s), "LÀNG LÁ KONOHA", _menuTitleStyle);

            // Tapered Gold Accent Rule
            GUI.color = ColGold;
            GUI.DrawTexture(new Rect(px, py + 124f * s, 260f * s, 3f * s), _horizFadeLeftTex);
            GUI.color = Color.white;

            // Atmospheric 1-line subtitle (pure worldbuilding, zero instructions)
            _bodyStyle.fontSize = Mathf.RoundToInt(16 * s);
            _bodyStyle.alignment = TextAnchor.MiddleLeft;
            _bodyStyle.normal.textColor = new Color(0.84f, 0.88f, 0.94f, 0.88f);
            string subtitle = _checkpoint == null ? "Hành trình lục đại nhẫn thôn" :
                $"{ShinobiWorldRegionManager.FindVillage(_checkpoint.village).nameVi}   •   {_checkpoint.savedAt}";
            GUI.Label(new Rect(px, py + 138f * s, pw + 120f * s, 28f * s), subtitle, _bodyStyle);

            // Sleek Vertical Action Menu (3 Clean Buttons)
            float by = py + 210f * s;
            float bh = 54f * s;
            float gap = 14f * s;

            if (DrawAnimeButton(new Rect(px, by, pw, bh), _playing || _checkpoint != null ? "TIẾP TỤC" : "BẮT ĐẦU", primary: true, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                BeginJourney();
            }
            if (DrawAnimeButton(new Rect(px, by + (bh + gap), pw, bh), "CÀI ĐẶT", primary: false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                OpenSettings(0, MenuPanel.MainMenu);
            }
            if (DrawAnimeButton(new Rect(px, by + 2f * (bh + gap), pw, bh), "THOÁT", primary: false, s))
            {
                Application.Quit();
            }

            // Minimal quiet build stamp at bottom-left
            _bodyStyle.fontSize = Mathf.RoundToInt(12 * s);
            _bodyStyle.normal.textColor = new Color(0.68f, 0.74f, 0.82f, 0.55f);
            GUI.Label(new Rect(px, h - 42f * s, 360f * s, 22f * s), "SÁU LÀNG  •  " + Application.version, _bodyStyle);
        }

        // =====================================================================
        // 2. SLEEK LACQUER PAUSE MENU (ZERO TUTORIAL HINTS)
        // =====================================================================
        void DrawPauseMenuOverlay(float w, float h, float s)
        {
            DrawSolid(new Rect(0f, 0f, w, h), new Color(0.025f, 0.040f, 0.075f, 0.68f));

            float pw = 438f * s;
            float ph = Mathf.Min(642f * s, h - 24f * s);
            float px = (w - pw) * 0.5f;
            float py = (h - ph) * 0.5f;
            Rect card = new Rect(px, py, pw, ph);

            DrawRoundedCard(card, ColObsidianDeep, ColGoldSoft, 0.55f, s);

            // Top Konoha Crest + Centered Title
            float crestSz = 34f * s;
            GUI.color = ColGold;
            GUI.DrawTexture(new Rect(px + (pw - crestSz) * 0.5f, py + 16f * s, crestSz, crestSz), _konohaCrestTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            _menuTitleStyle.fontSize = Mathf.RoundToInt(25 * s);
            _menuTitleStyle.alignment = TextAnchor.MiddleCenter;
            _menuTitleStyle.normal.textColor = ColIvory;
            DrawShadowText(new Rect(px, py + 52f * s, pw, 34f * s), "TẠM DỪNG", _menuTitleStyle);

            // Centered Gold Tapered Divider
            GUI.color = ColGoldSoft;
            GUI.DrawTexture(new Rect(px + 48f * s, py + 92f * s, pw - 96f * s, 2f * s), _horizFadeCenterTex);
            GUI.color = Color.white;

            float bx = px + 34f * s;
            float bw = pw - 68f * s;
            float bh = 46f * s;
            float by = py + 106f * s;
            float gap = 10f * s;
            float halfW = (bw - 10f * s) * 0.5f;

            if (DrawAnimeButton(new Rect(bx, by, bw, bh), "TIẾP TỤC", primary: true, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                CloseAllMenus();
            }
            if (DrawAnimeButton(new Rect(bx, by + (bh + gap), bw, bh), "BẢN ĐỒ THẾ GIỚI   [M]", primary: false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                SetWorldMapOpen(true);
            }
            if (DrawAnimeButton(new Rect(bx, by + 2f * (bh + gap), halfW, bh), "ĐẤU TẬP  [F6]", primary: false, s))
                OpenSparring();
            if (DrawAnimeButton(new Rect(bx + halfW + 10f * s, by + 2f * (bh + gap), halfW, bh), $"THỬ THÁCH ({TrialCount}/6)", primary: false, s))
                OpenTrials();
            if (DrawAnimeButton(new Rect(bx, by + 3f * (bh + gap), bw, bh), "LÒ RÈN & NÂNG CẤP   [F8]", primary: false, s))
                OpenUpgrades();
            if (DrawAnimeButton(new Rect(bx, by + 4f * (bh + gap), bw, bh), "CÀI ĐẶT", primary: false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                OpenSettings(0, MenuPanel.PauseMenu);
            }
            if (DrawAnimeButton(new Rect(bx, by + 5f * (bh + gap), bw, bh), "LƯU HÀNH TRÌNH   [F5]", primary: false, s))
                SaveJourney(true);
            if (DrawAnimeButton(new Rect(bx, by + 6f * (bh + gap), bw, bh), "VỀ CỔNG LÀNG", primary: false, s))
            {
                var world = ShinobiWorldRegionManager.Instance;
                if (world) world.FastTravelToVillage(world.ActiveVillageId);
                CloseAllMenus();
                SaveJourney();
            }
            if (DrawAnimeButton(new Rect(bx, by + 7f * (bh + gap), halfW, bh), "MÀN HÌNH CHÍNH", primary: false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                SaveJourney();
                OpenMainMenu();
            }
            if (DrawAnimeButton(new Rect(bx + halfW + 10f * s, by + 7f * (bh + gap), halfW, bh), "THOÁT GAME", primary: false, s))
            {
                Application.Quit();
            }
            var wallet = PlayerProgressionAndEconomy.Instance;
            if (wallet)
            {
                string line = Time.unscaledTime < _noticeUntil ? _saveNotice :
                    $"{wallet.ryo} Ryo   •   Ấn {StampCount}/6   •   Thử thách {TrialCount}/6   •   {wallet.FindItem("ichiraku_ramen")?.count ?? 0} mì";
                _bodyStyle.fontSize = Mathf.RoundToInt(14.5f*s);
                _bodyStyle.normal.textColor = ColGold;
                _bodyStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(px + 12f*s, py + ph - 50f*s, pw - 24f*s, 32f*s), line, _bodyStyle);
            }
        }

        // =====================================================================
        // 3. PROFESSIONAL 2-TAB SETTINGS MODAL (FULLSCREEN / WINDOWED + GRAPHICS + AUDIO)
        // =====================================================================
        void DrawSettingsOverlay(float w, float h, float s)
        {
            var evt = Event.current;
            if (ListeningFor.HasValue && evt.type == EventType.KeyDown && evt.keyCode != KeyCode.None)
            {
                CaptureBinding(evt.keyCode);
                evt.Use();
            }
            DrawSolid(new Rect(0f, 0f, w, h), new Color(0.020f, 0.035f, 0.068f, 0.74f));

            float pw = Mathf.Min(780f * s, w - 56f * s);
            float ph = Mathf.Min(634f * s, h - 44f * s);
            float px = (w - pw) * 0.5f;
            float py = (h - ph) * 0.5f;
            Rect card = new Rect(px, py, pw, ph);

            DrawRoundedCard(card, ColObsidianDeep, ColGoldSoft, 0.60f, s);

            // Header Row: Konoha Crest + Title + Active Resolution/FPS Pill
            float padX = 36f * s;
            float crestSz = 30f * s;
            GUI.color = ColGold;
            GUI.DrawTexture(new Rect(px + padX, py + 24f * s, crestSz, crestSz), _konohaCrestTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            _menuTitleStyle.fontSize = Mathf.Max(18, Mathf.RoundToInt(26 * s));
            _menuTitleStyle.alignment = TextAnchor.MiddleLeft;
            _menuTitleStyle.normal.textColor = ColIvory;
            DrawShadowText(new Rect(px + padX + crestSz + 12f * s, py + 19f * s, 260f * s, 40f * s), "CÀI ĐẶT", _menuTitleStyle);

            var gqm = GraphicsQualityManager.Instance;
            bool isFs = gqm != null ? gqm.IsFullscreen : (Screen.fullScreenMode != FullScreenMode.Windowed);
            string modeStatus = $"{Screen.width}×{Screen.height}  •  {(isFs ? "Toàn màn hình" : "Cửa sổ")}  •  {Mathf.RoundToInt(_fpsSmooth)} FPS";
            Rect statusPill = new Rect(card.xMax - padX - 328f * s, py + 24f * s, 328f * s, 30f * s);
            DrawRoundedCard(statusPill, new Color(0.09f, 0.13f, 0.21f, 0.92f), ColGoldHairline, 0f, s);
            _bodyStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(12.5f * s));
            _bodyStyle.alignment = TextAnchor.MiddleCenter;
            _bodyStyle.normal.textColor = new Color(0.84f, 0.88f, 0.95f, 0.96f);
            GUI.Label(statusPill, modeStatus, _bodyStyle);

            // Top Segmented Tab Switcher
            float tabY = py + 72f * s;
            float tabH = 42f * s;
            int nextTab = DrawSegmentedControl(
                new Rect(px + padX, tabY, pw - padX * 2f, tabH),
                new[] { "HIỂN THỊ & ĐỒ HỌA", "ÂM THANH & CAMERA", "PHÍM KỸ NĂNG" },
                _settingsTab, s);
            if (nextTab != _settingsTab)
            {
                _settingsTab = nextTab;
                ListeningFor = null;
                _keyNotice = null;
                _activeSliderId = -1;
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
            }

            // Subtle divider below tabs
            GUI.color = ColGoldHairline;
            GUI.DrawTexture(new Rect(px + padX, tabY + tabH + 14f * s, pw - padX * 2f, 1.5f * s), _horizFadeCenterTex);
            GUI.color = Color.white;

            // Body Content Area (Spacious 2-column label/control rows with ZERO descender clipping!)
            float contentX = px + padX;
            float contentW = pw - padX * 2f;
            float labelW = contentW * 0.42f;
            float ctrlX = contentX + labelW + 16f * s;
            float ctrlW = contentW - labelW - 16f * s;
            float rowY = tabY + tabH + 28f * s;
            float rowStep = 68f * s;

            if (_settingsTab == 0)
            {
                // Row 1: Display Mode (Toàn màn hình / Cửa sổ)
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Chế độ màn hình", "Chuyển đổi tức thì", s);
                int curDispIdx = isFs ? 0 : 1;
                int nextDispIdx = DrawSegmentedControl(new Rect(ctrlX, rowY, ctrlW, 40f * s), new[] { "TOÀN MÀN HÌNH", "CỬA SỔ" }, curDispIdx, s);
                if (nextDispIdx != curDispIdx)
                {
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                    bool wantFs = (nextDispIdx == 0);
                    if (gqm != null) gqm.SetDisplayMode(wantFs);
                    else Screen.SetResolution(wantFs ? Display.main.systemWidth : 1600, wantFs ? Display.main.systemHeight : 900, wantFs ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
                }
                rowY += rowStep;

                // Row 2: Resolution (Windowed size presets or Native Fullscreen indicator)
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Độ phân giải cửa sổ", isFs ? "Tự động theo màn hình gốc khi toàn màn hình" : "Áp dụng ngay cho chế độ cửa sổ", s);
                int curWinW = gqm != null ? gqm.WindowedWidth : Screen.width;
                int curResIdx = 1;
                if (curWinW <= 1366) curResIdx = 0;
                else if (curWinW >= 1800) curResIdx = 2;
                int nextResIdx = DrawSegmentedControl(new Rect(ctrlX, rowY, ctrlW, 40f * s), new[] { "1280×720", "1600×900", "1920×1080" }, curResIdx, s);
                if (nextResIdx != curResIdx)
                {
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                    var preset = GraphicsQualityManager.ResolutionPresets[nextResIdx];
                    if (gqm != null) gqm.SetWindowedResolution(preset.x, preset.y);
                    else if (!isFs) Screen.SetResolution(preset.x, preset.y, FullScreenMode.Windowed);
                }
                rowY += rowStep;

                // Row 3: Graphics Quality Tier
                int curTier = gqm != null ? (int)gqm.CurrentTier : 1;
                string tierHint = curTier == 0 ? "Ưu tiên tốc độ khung hình cao nhất" : (curTier == 1 ? "Cân bằng sắc nét HD + SMAA mượt mà" : "MSAA 4x • Bóng 4K • Tối đa 150%");
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Chất lượng đồ họa", tierHint, s);
                int nextTier = DrawSegmentedControl(new Rect(ctrlX, rowY, ctrlW, 40f * s), new[] { "THẤP", "TRUNG BÌNH", "CAO" }, curTier, s);
                if (nextTier != curTier)
                {
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                    gqm?.ApplyTier((GraphicsQualityTier)nextTier, applyExpensiveChanges: true, savePref: true);
                }
                rowY += rowStep;

                // Row 4: Render Scale (Custom AAA Slider!)
                float curScale = gqm != null ? gqm.CurrentRenderScale : 0.86f;
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Tỉ lệ kết xuất", "Điều chỉnh độ sắc nét nội bộ", s);
                float nextScale = DrawAnimeSlider(101, new Rect(ctrlX, rowY + 4f * s, ctrlW, 32f * s), curScale, 0.65f, curTier == 2 ? 1.5f : 1f, $"{Mathf.RoundToInt(curScale * 100f)}%", s);
                if (Mathf.Abs(nextScale - curScale) > 0.005f)
                    gqm?.SetRenderScale(nextScale, savePref: true);
                rowY += rowStep;

                // Row 5: VSync
                bool vsync = gqm != null ? gqm.VSyncEnabled : (QualitySettings.vSyncCount > 0);
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Đồng bộ khung hình (VSync)", "Giảm hiện tượng xé hình", s);
                int nextVs = DrawSegmentedControl(new Rect(ctrlX, rowY, ctrlW, 40f * s), new[] { "TẮT", "BẬT" }, vsync ? 1 : 0, s);
                if ((nextVs == 1) != vsync)
                {
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                    gqm?.SetVSync(nextVs == 1, savePref: true);
                }
            }
            else if (_settingsTab == 1)
            {
                var am = GameAudioManager.Instance;
                var camCtrl = NinjaThirdPersonCamera.Instance;

                // Row 1: Skill Volume
                float skillVol = am != null ? am.skillVolume : GameAudioManager.DefaultSkillVolume;
                float sVol = am != null ? am.sfxVolume : 0.75f;
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Âm thanh chiêu thức", "Tụ lực, ra chiêu và phản đòn", s);
                float newSkill = DrawAnimeSlider(201, new Rect(ctrlX, rowY + 4f * s, ctrlW, 32f * s), skillVol, 0f, 1f, $"{Mathf.RoundToInt(skillVol * 100f)}%", s);
                if (am != null && Mathf.Abs(newSkill - skillVol) > 0.004f)
                {
                    am.SetVolumes(newSkill, sVol);
                    if (!HasAutomatedCliFlag()) { PlayerPrefs.SetFloat(PrefSkillVol, newSkill); PlayerPrefs.Save(); }
                }
                rowY += rowStep;

                // Row 2: SFX Volume
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Hiệu ứng khác", "Bước chân, đòn đánh & môi trường", s);
                float nsVol = DrawAnimeSlider(202, new Rect(ctrlX, rowY + 4f * s, ctrlW, 32f * s), sVol, 0f, 1f, $"{Mathf.RoundToInt(sVol * 100f)}%", s);
                if (am != null && Mathf.Abs(nsVol - sVol) > 0.004f)
                {
                    am.SetVolumes(newSkill, nsVol);
                    if (!HasAutomatedCliFlag()) { PlayerPrefs.SetFloat(PrefSfxVol, nsVol); PlayerPrefs.Save(); }
                }
                rowY += rowStep;

                // Row 3: Mouse Sensitivity
                float sens = camCtrl != null ? camCtrl.mouseSensitivity : 2.2f;
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Độ nhạy chuột", "Tốc độ xoay góc nhìn", s);
                float nSens = DrawAnimeSlider(203, new Rect(ctrlX, rowY + 4f * s, ctrlW, 32f * s), sens, 0.6f, 5.0f, $"{sens:F1}", s);
                if (camCtrl != null && Mathf.Abs(nSens - sens) > 0.01f)
                {
                    camCtrl.mouseSensitivity = nSens;
                    if (!HasAutomatedCliFlag()) { PlayerPrefs.SetFloat(PrefMouseSens, nSens); PlayerPrefs.Save(); }
                }
                rowY += rowStep;

                // Row 4: Invert Y
                bool invY = camCtrl != null && camCtrl.invertY;
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Đảo ngược trục dọc", "Đảo chiều nhìn lên / xuống", s);
                int nextInv = DrawSegmentedControl(new Rect(ctrlX, rowY, ctrlW, 40f * s), new[] { "TẮT", "BẬT" }, invY ? 1 : 0, s);
                if (camCtrl != null && (nextInv == 1) != invY)
                {
                    camCtrl.invertY = (nextInv == 1);
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                    if (!HasAutomatedCliFlag()) { PlayerPrefs.SetInt(PrefInvertY, camCtrl.invertY ? 1 : 0); PlayerPrefs.Save(); }
                }
                rowY += rowStep;

                // Row 5: Reduce Camera Shake
                bool redShake = camCtrl != null && camCtrl.reduceCameraShake;
                DrawSettingRowLabel(contentX, rowY, labelW, 40f * s, "Giảm rung màn hình", "Dịu nhẹ hơn khi tung tuyệt kỹ", s);
                int nextShake = DrawSegmentedControl(new Rect(ctrlX, rowY, ctrlW, 40f * s), new[] { "TẮT", "BẬT" }, redShake ? 1 : 0, s);
                if (camCtrl != null && (nextShake == 1) != redShake)
                {
                    camCtrl.reduceCameraShake = (nextShake == 1);
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                    if (!HasAutomatedCliFlag()) { PlayerPrefs.SetInt(PrefReduceShake, camCtrl.reduceCameraShake ? 1 : 0); PlayerPrefs.Save(); }
                }
            }

            else DrawKeySettings(contentX, rowY, contentW, s);

            // Bottom Footer Bar: Reset Defaults + Done
            float footY = card.yMax - 72f * s;
            GUI.color = ColGoldHairline;
            GUI.DrawTexture(new Rect(contentX, footY - 14f * s, contentW, 1.5f * s), _horizFadeCenterTex);
            GUI.color = Color.white;

            if (_settingsTab == 2)
            {
                if (DrawAnimeButton(new Rect(contentX, footY, 210f*s, 46f*s), "ĐẶT LẠI PHÍM", false, s))
                    ResetBindings();
            }
            else if (DrawAnimeButton(new Rect(contentX, footY, 190f * s, 46f * s), "KHÔI PHỤC MẶC ĐỊNH", primary: false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                gqm?.ApplyTier(GraphicsQualityTier.Medium, applyExpensiveChanges: true, savePref: true);
                gqm?.SetDisplayMode(true, 1600, 900, savePref: true);
                GameAudioManager.Instance?.SetVolumes(GameAudioManager.DefaultSkillVolume, 0.75f);
                if (!HasAutomatedCliFlag())
                {
                    PlayerPrefs.DeleteKey(PrefSkillVol);
                    PlayerPrefs.DeleteKey(PrefSfxVol);
                    PlayerPrefs.Save();
                }
                if (NinjaThirdPersonCamera.Instance != null)
                {
                    NinjaThirdPersonCamera.Instance.mouseSensitivity = 2.2f;
                    NinjaThirdPersonCamera.Instance.invertY = false;
                    NinjaThirdPersonCamera.Instance.reduceCameraShake = false;
                }
            }

            if (DrawAnimeButton(new Rect(card.xMax - padX - 210f * s, footY, 210f * s, 46f * s), "HOÀN TẤT", primary: true, s))
            {
                ListeningFor = null;
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                _activeMenu = _returnMenu;
            }
        }

        internal void ListenFor(CombatAction action)
        {
            if (_activeMenu != MenuPanel.Settings || _settingsTab != 2) return;
            ListeningFor = ListeningFor == action ? null : action;
            _keyNotice = null;
        }

        internal void CaptureBinding(KeyCode key)
        {
            if (_activeMenu != MenuPanel.Settings || _settingsTab != 2 || !ListeningFor.HasValue) return;
            CombatAction action = ListeningFor.Value;
            if (key == KeyCode.Escape)
            {
                ListeningFor = null;
                _keyNotice = null;
                return;
            }
            if (!Bindings.Assign(action, key, out var other))
            {
                _keyNotice = key == KeyCode.M ? "M dành cho bản đồ. Chọn phím khác hoặc nhấn Esc để hủy."
                    : "Phím này không khả dụng. Chọn chữ cái hoặc số khác, nhấn Esc để hủy.";
                return;
            }
            ListeningFor = null;
            if (!HasAutomatedCliFlag()) Bindings.Save();
            string name = ActionNames[(int)action];
            _keyNotice = other.HasValue
                ? $"Đã đổi phím giữa {name} và {ActionNames[(int)other.Value]}."
                : $"Đã lưu  •  {name}   [{Bindings.Label(action)}]";
        }

        internal void ResetBindings()
        {
            ListeningFor = null;
            Bindings.Reset();
            if (!HasAutomatedCliFlag()) Bindings.Save();
            _keyNotice = "Đã khôi phục các phím kỹ năng mặc định.";
        }

        void DrawKeySettings(float x, float y, float width, float s)
        {
            float gap = 14*s, col = (width-gap)*.5f;
            _bodyStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(15*s));
            _bodyStyle.normal.textColor = ColMuted;
            _bodyStyle.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(x,y,width,26*s), "Chọn ô phím rồi nhấn chữ cái hoặc số. Hai kỹ năng sẽ đổi phím nếu trùng nhau.", _bodyStyle);

            void Row(int slot, CombatAction? action, Texture2D icon, string description)
            {
                var r = new Rect(x+(slot%2)*(col+gap), y+(38+slot/2*76)*s, col, 66*s);
                bool waiting = action.HasValue && action == ListeningFor;
                string name = action.HasValue ? ActionNames[(int)action.Value] : "Bản đồ thế giới";
                DrawRoundedCard(r, new Color(.075f,.109f,.174f,.95f), waiting ? ColGold : ColGoldHairline, 0, s);
                var emblem = new Rect(r.x+12*s, r.y+12*s, 42*s, 42*s);
                GUI.DrawTexture(emblem, icon, ScaleMode.ScaleToFit);
                GUI.color = ColGoldSoft;
                GUI.DrawTexture(emblem, _circleBorderTex);
                GUI.color = Color.white;
                DrawSettingRowLabel(r.x+66*s, r.y+12*s, col-160*s, 42*s, name, description, s);
                var button = new Rect(r.xMax-84*s,r.y+13*s,72*s,40*s);
                if (!action.HasValue)
                {
                    _keyStyle.fontSize = Mathf.RoundToInt(16*s);
                    _keyStyle.normal.textColor = ColGold;
                    GUI.Label(button, "M", _keyStyle);
                    _keyStyle.normal.textColor = Color.white;
                }
                else if (DrawAnimeButton(button, waiting ? "..." : Bindings.Label(action.Value), waiting, s))
                    ListenFor(action.Value);
            }

            Row(0, CombatAction.Skill, _rasenganCircTex, "40 chakra");
            Row(1, CombatAction.Ultimate, _cloneCircTex, "85 chakra");
            Row(2, CombatAction.Light, _taijutsuCircTex, "Hoặc chuột trái");
            Row(3, CombatAction.Heavy, _heavyCircTex, "20 thể lực");
            Row(4, CombatAction.Kunai, _kunaiCircTex, "Tấn công tầm xa");
            Row(5, CombatAction.Guard, _konohaCrestTex, "Giữ phím hoặc Ctrl trái");
            Row(6, CombatAction.Dodge, _arrowTex, "Né theo hướng di chuyển");
            Row(7, null, _minimapBgTex, "Phím cố định");

            _bodyStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(15*s));
            _bodyStyle.alignment = TextAnchor.MiddleCenter;
            _bodyStyle.normal.textColor = ListeningFor.HasValue ? ColGold : ColIvory;
            string hint = ListeningFor.HasValue ? $"Nhấn phím mới cho {ActionNames[(int)ListeningFor.Value]}    •    Esc để hủy"
                : "Tự động lưu   •   Giữ Alt trái để bấm nút M trên bản đồ nhỏ.";
            GUI.Label(new Rect(x,y+350*s,width,36*s), _keyNotice ?? hint, _bodyStyle);
        }

        void DrawSettingRowLabel(float x, float y, float w, float h, string title, string subtitle, float s)
        {
            _titleStyle.fontSize = Mathf.Max(13, Mathf.RoundToInt(16 * s));
            _titleStyle.alignment = TextAnchor.MiddleLeft;
            _titleStyle.normal.textColor = ColIvory;
            GUI.Label(new Rect(x, y - 2f * s, w, 24f * s), title, _titleStyle);

            _bodyStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(12 * s));
            _bodyStyle.alignment = TextAnchor.MiddleLeft;
            _bodyStyle.normal.textColor = ColMuted;
            GUI.Label(new Rect(x, y + 22f * s, w, 20f * s), subtitle, _bodyStyle);
        }

        static string GetVillageElementKanji(string id)
        {
            if (string.IsNullOrEmpty(id)) return "火";
            switch (id.ToLowerInvariant())
            {
                case "konoha": return "火";
                case "suna":   return "風";
                case "kiri":   return "水";
                case "kumo":   return "雷";
                case "iwa":    return "土";
                case "ame":    return "雨";
                default:       return "忍";
            }
        }

        // =====================================================================
        // 4. ILLUSTRATED SHINOBI CONTINENT ATLAS ([M]) + 1-CLICK FAST TRAVEL
        // =====================================================================
        void DrawShinobiWorldMapOverlay(float w, float h, float s)
        {
            DrawSolid(new Rect(0f, 0f, w, h), new Color(0.020f, 0.035f, 0.068f, 0.84f));

            float pad = 40f * s;
            Rect frame = new Rect(pad, pad, w - pad * 2f, h - pad * 2f);
            DrawRoundedCard(frame, ColObsidianDeep, ColGoldSoft, 0.65f, s);

            // Header Row
            float headX = frame.x + 28f * s;
            float headY = frame.y + 18f * s;
            float crestSz = 30f * s;
            GUI.color = ColGold;
            GUI.DrawTexture(new Rect(headX, headY + 4f * s, crestSz, crestSz), _konohaCrestTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            _menuTitleStyle.fontSize = Mathf.RoundToInt(25 * s);
            _menuTitleStyle.alignment = TextAnchor.MiddleLeft;
            _menuTitleStyle.normal.textColor = ColIvory;
            DrawShadowText(new Rect(headX + crestSz + 12f * s, headY, frame.width * 0.65f, 38f * s),
                "BẢN ĐỒ THẾ GIỚI NHẪN GIẢ", _menuTitleStyle);

            if (DrawAnimeButton(new Rect(frame.xMax - 156f * s, headY, 128f * s, 38f * s), "ĐÓNG   [M]", primary: false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                SetWorldMapOpen(false);
                return;
            }

            // Left Interactive Continent Atlas (65%) & Right Village Detail Card (33%)
            float mapX = frame.x + 28f * s;
            float mapY = frame.y + 72f * s;
            float mapW = frame.width * 0.64f;
            float mapH = frame.height - 100f * s;
            Rect mapRect = new Rect(mapX, mapY, mapW, mapH);

            // Procedurally Painted Stylized Continent Cartography!
            GUI.DrawTexture(mapRect, _continentMapTex, ScaleMode.StretchToFill, true);
            DrawBorder(mapRect, 1.8f * s, new Color(0.96f, 0.78f, 0.36f, 0.55f));

            // Subtle Inner Frame Hairline
            DrawBorder(new Rect(mapRect.x + 6f * s, mapRect.y + 6f * s, mapRect.width - 12f * s, mapRect.height - 12f * s),
                1f * s, new Color(0.96f, 0.78f, 0.36f, 0.22f));

            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 1 && mapRect.Contains(e.mousePosition))
            {
                SetWaypoint(mapRect, e.mousePosition);
                e.Use();
            }
            _menuSubStyle.fontSize = Mathf.RoundToInt(14 * s);
            _menuSubStyle.alignment = TextAnchor.MiddleRight;
            _menuSubStyle.normal.textColor = WaypointColor;
            GUI.Label(new Rect(frame.xMax - 590f * s, headY, 410f * s, 38f * s),
                _waypoint.HasValue ? "Chuột phải để đổi mốc   •   Delete để xóa" : "Chuột phải để đặt mốc", _menuSubStyle);

            Vector2 WorldToMap(Vector2 wxz) => AtlasPoint(mapRect, wxz);

            // Dotted Golden Chakra Trade Highways
            void DrawRoute(Vector2 a, Vector2 b)
            {
                Vector2 pa = WorldToMap(a), pb = WorldToMap(b);
                int steps = Mathf.Max(2, Mathf.RoundToInt(Vector2.Distance(pa, pb) / (10f * s)));
                for (int i = 1; i < steps; i++)
                {
                    Vector2 pt = Vector2.Lerp(pa, pb, i / (float)steps);
                    DrawSolid(new Rect(pt.x - 2f * s, pt.y - 2f * s, 4f * s, 4f * s), new Color(0.98f, 0.86f, 0.52f, 0.62f));
                }
            }
            foreach (var route in Routes)
                for (int i = 1; i < route.Length; i++) DrawRoute(route[i - 1], route[i]);

            // Interactive Kanji Village Medallions
            var villages = ShinobiWorldRegionManager.Villages;
            ShinobiVillageDef selectedDef = ShinobiWorldRegionManager.FindVillage(_selectedMapVillageId);
            var activeObj = PartyManager.Instance?.ActiveMember?.actorObject;
            Vector3 ap = activeObj != null ? activeObj.transform.position : Vector3.zero;
            Vector2 ppt = WorldToMap(new Vector2(ap.x, ap.z));
            Vector2 pinPoint = _waypoint.HasValue ? WorldToMap(_waypoint.Value) : Vector2.zero;
            bool CoversMarker(Rect bounds)
            {
                float clearance = 15 * s;
                bounds = Rect.MinMaxRect(bounds.xMin - clearance, bounds.yMin - clearance,
                                         bounds.xMax + clearance, bounds.yMax + clearance);
                return bounds.Contains(ppt) || (_waypoint.HasValue && bounds.Contains(pinPoint));
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);

            for (int i = 0; i < villages.Length; i++)
            {
                var v = villages[i];
                Vector2 pt = WorldToMap(v.centerXZ);
                bool isSel = v.id == selectedDef.id;
                var world = ShinobiWorldRegionManager.Instance;
                bool isCur = world != null && !world.IsOnHighway && world.ActiveVillageId == v.id;
                float nodeR = (isSel ? 24f : 19f) * s;
                Rect hitR = new Rect(pt.x - nodeR, pt.y - nodeR, nodeR * 2f, nodeR * 2f);

                if (isSel)
                {
                    float glowR = nodeR * (1.42f + 0.14f * pulse);
                    GUI.color = new Color(v.accentColor.r, v.accentColor.g, v.accentColor.b, 0.52f);
                    GUI.DrawTexture(new Rect(pt.x - glowR, pt.y - glowR, glowR * 2f, glowR * 2f), _circleGlowTex, ScaleMode.ScaleToFit, true);
                }

                // Obsidian Disc + Colored Bezel + Kanji Character
                GUI.color = isSel ? Color.Lerp(ColObsidianDeep, v.accentColor, 0.28f) : ColObsidianDeep;
                GUI.DrawTexture(hitR, _circleMaskTex, ScaleMode.ScaleToFit, true);
                GUI.color = isSel ? ColGold : (isCur ? ColIvory : v.accentColor);
                GUI.DrawTexture(hitR, _circleBorderTex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;

                _kanjiStyle.fontSize = Mathf.RoundToInt((isSel ? 21 : 17) * s);
                _kanjiStyle.normal.textColor = isSel ? ColIvory : v.accentColor;
                GUI.Label(hitR, GetVillageElementKanji(v.id), _kanjiStyle);

                if (GUI.Button(hitR, "", GUIStyle.none))
                {
                    _selectedMapVillageId = v.id;
                    selectedDef = v;
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                }

                // Crisp Rounded Name Pill
                string shortName = v.nameVi.Split('•')[0].Trim();
                float lw = Mathf.Clamp((shortName.Length * 9.5f + 26f) * s, 108f * s, 178f * s);
                Rect lblR = new Rect(pt.x - lw * 0.5f, pt.y + nodeR + 5f * s, lw, 22f * s);
                if (CoversMarker(lblR))
                {
                    lblR.y = pt.y - nodeR - 27f * s;
                    if (CoversMarker(lblR))
                    {
                        lblR.x = pt.x < mapRect.center.x ? pt.x + nodeR + 15 * s : pt.x - nodeR - lw - 15 * s;
                        lblR.center = new Vector2(lblR.center.x, pt.y);
                    }
                }
                DrawRoundedCard(lblR, new Color(0.04f, 0.06f, 0.10f, 0.88f), isSel ? v.accentColor : ColGoldHairline, 0f, s);
                _keyStyle.fontSize = Mathf.RoundToInt(11 * s);
                _keyStyle.normal.textColor = isSel ? ColIvory : new Color(0.88f, 0.91f, 0.96f, 0.94f);
                GUI.Label(lblR, shortName, _keyStyle);
                _keyStyle.normal.textColor = Color.white;
            }

            // Live Naruto Position Marker
            if (activeObj != null)
            {
                float sz = 25f * s;
                var prevMatrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(activeObj.transform.eulerAngles.y, ppt);
                GUI.color = new Color(1.0f, 0.88f, 0.25f, 1f);
                GUI.DrawTexture(new Rect(ppt.x - sz * 0.5f, ppt.y - sz * 0.5f, sz, sz), _arrowTex);
                GUI.color = Color.white;
                GUI.matrix = prevMatrix;
            }
            if (_waypoint.HasValue)
            {
                DrawWaypoint(pinPoint, 18f * s);
            }

            // Right Side: Elevated Village Info & Fast-Travel Card
            float rx = mapRect.xMax + 22f * s;
            float rw = frame.xMax - rx - 28f * s;
            Rect infoBox = new Rect(rx, mapY, rw, mapH);
            DrawRoundedCard(infoBox, ColObsidianCard, new Color(selectedDef.accentColor.r, selectedDef.accentColor.g, selectedDef.accentColor.b, 0.55f), 0.35f, s);

            // Accent Top Strip
            DrawSolid(new Rect(rx + 12f * s, mapY + 2f * s, rw - 24f * s, 3f * s), selectedDef.accentColor);

            float iy = mapY + 22f * s;
            float ix = rx + 22f * s;
            float iw = rw - 44f * s;

            // Nation Kicker + Full Japanese Village Name + Single-Element Kanji Emblem Badge
            _menuSubStyle.fontSize = Mathf.RoundToInt(13 * s);
            _menuSubStyle.alignment = TextAnchor.MiddleLeft;
            _menuSubStyle.normal.textColor = selectedDef.accentColor;
            GUI.Label(new Rect(ix, iy, iw - 52f * s, 24f * s), $"{selectedDef.nationVi.ToUpperInvariant()}  •  {selectedDef.kanji}", _menuSubStyle);

            Rect kBadge = new Rect(rx + rw - 64f * s, iy - 2f * s, 42f * s, 42f * s);
            GUI.color = new Color(selectedDef.accentColor.r, selectedDef.accentColor.g, selectedDef.accentColor.b, 0.20f);
            GUI.DrawTexture(kBadge, _circleMaskTex, ScaleMode.ScaleToFit, true);
            GUI.color = selectedDef.accentColor;
            GUI.DrawTexture(kBadge, _circleBorderTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
            _kanjiStyle.fontSize = Mathf.RoundToInt(22 * s);
            _kanjiStyle.normal.textColor = selectedDef.accentColor;
            GUI.Label(kBadge, GetVillageElementKanji(selectedDef.id), _kanjiStyle);

            iy += 24f * s;
            _menuTitleStyle.fontSize = Mathf.RoundToInt(24 * s);
            _menuTitleStyle.alignment = TextAnchor.MiddleLeft;
            _menuTitleStyle.normal.textColor = ColIvory;
            DrawShadowText(new Rect(ix, iy, iw - 48f * s, 34f * s), selectedDef.nameVi.Split('•')[0].Trim(), _menuTitleStyle);

            iy += 44f * s;
            _bodyStyle.fontSize = Mathf.RoundToInt(14 * s);
            _bodyStyle.alignment = TextAnchor.UpperLeft;
            _bodyStyle.wordWrap = true;
            _bodyStyle.normal.textColor = ColMuted;
            GUI.Label(new Rect(ix, iy, iw, 74f * s), selectedDef.descVi, _bodyStyle);
            _bodyStyle.wordWrap = false;

            iy += 82f * s;
            float travelW = iw * 0.56f;
            float trialW = iw - travelW - 10f * s;
            if (DrawAnimeButton(new Rect(ix, iy, travelW, 48f * s), "DỊCH CHUYỂN NHANH", primary: true, s))
            {
                ShinobiWorldRegionManager.Instance?.FastTravelToVillage(selectedDef.id, triggerBanner: true);
                CloseAllMenus();
                SaveJourney();
                return;
            }
            var trialDef = FindVillageTrial(selectedDef.id);
            bool trialDone = trialDef != null && (Trials & trialDef.bit) != 0;
            if (DrawAnimeButton(new Rect(ix + travelW + 10f * s, iy, trialW, 48f * s),
                trialDone ? "TÁI ĐẤU THỦ LĨNH" : "THỬ THÁCH LÀNG", primary: false, s))
            {
                StartVillageTrial(selectedDef.id, allowTeleport: true);
                return;
            }

            // Clean 6-Village Selector List
            iy += 66f * s;
            GUI.color = ColGoldHairline;
            GUI.DrawTexture(new Rect(ix, iy - 8f * s, iw, 1.5f * s), _horizFadeCenterTex);
            GUI.color = Color.white;

            _menuSubStyle.fontSize = Mathf.RoundToInt(12 * s);
            _menuSubStyle.normal.textColor = ColMuted;
            GUI.Label(new Rect(ix, iy, iw, 20f * s), $"HÀNH TRÌNH SÁU LÀNG   •   ẤN {StampCount}/6   •   THỬ THÁCH {TrialCount}/6", _menuSubStyle);
            iy += 26f * s;

            float listAvail = Mathf.Max(180f * s, infoBox.yMax - iy - 18f * s);
            float itemGap = 7f * s;
            float itemH = Mathf.Min(42f * s, (listAvail - itemGap * 5f) / 6f);
            for (int i = 0; i < villages.Length; i++)
            {
                var v = villages[i];
                bool isSel = v.id == selectedDef.id;
                Rect br = new Rect(ix, iy + i * (itemH + itemGap), iw, itemH);
                if (DrawVillageListButton(br, v, isSel, s))
                {
                    _selectedMapVillageId = v.id;
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                }
            }

            float top = iy + 6 * (itemH + itemGap) + 16 * s;
            DrawLandmarkPicker(new Rect(ix, top, iw, infoBox.yMax - top - 16 * s), selectedDef, s);
        }

        void DrawLandmarkPicker(Rect area, ShinobiVillageDef village, float s)
        {
            var dm = KonohaDoorManager.Instance;
            if (dm == null || area.height < 116 * s || !Landmarks.TryGetValue(village.id, out var ids)) return;
            _menuSubStyle.alignment = TextAnchor.MiddleLeft;
            _menuSubStyle.normal.textColor = WaypointColor;
            bool claimed = (Stamps & StampBit(village.id)) != 0;
            string title = claimed ? "ĐÃ NHẬN ẤN   •   GHIM LỐI VÀO" :
                $"GHIM VÀ ĐẾN Ô VÀNG   •   +{(StampCount==5?500:100)} RYO";
            GUI.Label(new Rect(area.x, area.y, area.width, 22 * s), title, _menuSubStyle);
            float gap = 8 * s;
            float width = (area.width - gap) * 0.5f;
            float height = Mathf.Min(42 * s, (area.height - 30 * s - 2 * gap) / 3);
            for (int i = 0; i < ids.Length; i++)
            {
                var door = dm.FindDoorById(ids[i]);
                if (door == null) continue;
                var r = new Rect(area.x + i % 2 * (width + gap), area.y + 30 * s + i / 2 * (height + gap), width, height);
                bool pinned = _pinnedDoor == door;
                bool target = !claimed && ids[i] == village.kageDoorId;
                Color border = pinned ? WaypointColor : r.Contains(Event.current.mousePosition) ? ColGold : ColGoldHairline;
                if (target) border = ColGold;
                DrawRoundedCard(r, pinned ? new Color(0.055f, 0.25f, 0.28f) : ColObsidianDeep, border, 0f, s);
                _keyStyle.normal.textColor = target ? ColGold : pinned ? WaypointColor : ColIvory;
                _keyStyle.fontSize = Mathf.RoundToInt(13 * s);
                if (GUI.Button(r, door.ShortName, _keyStyle))
                {
                    if (pinned) ClearWaypoint();
                    else PinDoor(door);
                    GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                }
            }
            _keyStyle.normal.textColor = Color.white;
        }

        void ClearWaypoint()
        {
            _pinnedDoor = null;
            _waypoint = null;
        }

        internal void PinDoor(InteractiveDoor door)
        {
            _pinnedDoor = door;
            Vector3 entrance = door.transform.position + door.transform.forward * 1.5f;
            _waypoint = new Vector2(entrance.x, entrance.z);
        }

        bool DrawVillageListButton(Rect r, ShinobiVillageDef v, bool selected, float s)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Color bg = selected
                ? new Color(0.16f, 0.21f, 0.31f, 0.95f)
                : (hover ? new Color(0.11f, 0.15f, 0.23f, 0.90f) : new Color(0.07f, 0.10f, 0.16f, 0.78f));
            Color border = selected ? v.accentColor : (hover ? ColGoldSoft : ColGoldHairline);
            DrawRoundedCard(r, bg, border, 0f, s);

            if (selected)
                DrawSolid(new Rect(r.x + 2f * s, r.y + 7f * s, 4f * s, r.height - 14f * s), v.accentColor);

            _titleStyle.fontSize = Mathf.RoundToInt(14 * s);
            _titleStyle.alignment = TextAnchor.MiddleLeft;
            _titleStyle.normal.textColor = selected ? ColIvory : new Color(0.86f, 0.89f, 0.95f, 0.92f);
            string label = v.nameVi.Split('•')[0].Trim();
            if ((Stamps & StampBit(v.id)) != 0) label += "  •  Đã nhận";
            GUI.Label(new Rect(r.x + 16f * s, r.y, r.width - 108f * s, r.height), label, _titleStyle);

            _bodyStyle.fontSize = Mathf.RoundToInt(12 * s);
            _bodyStyle.alignment = TextAnchor.MiddleRight;
            _bodyStyle.normal.textColor = selected ? v.accentColor : ColMuted;
            GUI.Label(new Rect(r.x + r.width - 108f * s, r.y, 94f * s, r.height), v.nationVi, _bodyStyle);

            return GUI.Button(r, "", GUIStyle.none);
        }

        // =====================================================================
        // 5. REFINED GAMEPLAY HUD (MINIMALIST, CRISP, ZERO GUIDE BARS!)
        // =====================================================================
        void DrawVillageArrivalBanner(float w, float h, float s)
        {
            var wm = ShinobiWorldRegionManager.Instance;
            if (wm == null || wm.ArrivalBannerTimer <= 0.01f) return;

            float t = wm.ArrivalBannerTimer;
            float alpha = t > 3.92f ? Mathf.InverseLerp(4.2f, 3.92f, t) : Mathf.Clamp01(t / 0.85f);
            float bw = 560f * s;
            float bh = 78f * s;
            float bx = (w - bw) * 0.5f;
            float by = h * 0.15f;

            GUI.color = new Color(0.04f, 0.06f, 0.11f, 0.82f * alpha);
            GUI.DrawTexture(new Rect(bx, by, bw, bh), _horizFadeCenterTex);
            Color ac = wm.ArrivalBannerColor; ac.a = 0.85f * alpha;
            GUI.color = ac;
            GUI.DrawTexture(new Rect(bx + 36f * s, by, bw - 72f * s, 2f * s), _horizFadeCenterTex);
            GUI.DrawTexture(new Rect(bx + 36f * s, by + bh - 2f * s, bw - 72f * s, 2f * s), _horizFadeCenterTex);
            GUI.color = Color.white;

            _menuTitleStyle.fontSize = Mathf.RoundToInt(27 * s);
            _menuTitleStyle.alignment = TextAnchor.MiddleCenter;
            _menuTitleStyle.normal.textColor = new Color(1f, 0.98f, 0.92f, alpha);
            GUI.Label(new Rect(bx, by + 8f * s, bw, 38f * s), wm.ArrivalBannerTitle, _menuTitleStyle);
            _menuTitleStyle.normal.textColor = ColIvory;

            _menuSubStyle.fontSize = Mathf.RoundToInt(13 * s);
            _menuSubStyle.alignment = TextAnchor.MiddleCenter;
            _menuSubStyle.normal.textColor = ac;
            GUI.Label(new Rect(bx, by + 44f * s, bw, 24f * s), wm.ArrivalBannerSub, _menuSubStyle);
            _menuSubStyle.normal.textColor = ColGold;
        }

        void DrawTopLocationPill(float s)
        {
            float px = 26f * s;
            float py = 22f * s;
            float pw = 390f * s;
            float ph = 38f * s;

            // Sleek horizontal fading lacquer banner (no boxy hard right edge!)
            GUI.color = new Color(0.045f, 0.068f, 0.115f, 0.78f);
            GUI.DrawTexture(new Rect(px, py, pw, ph), _horizFadeLeftTex);
            GUI.color = Color.white;

            DrawSolid(new Rect(px, py + 4f * s, 3.5f * s, ph - 8f * s), ColGold);
            GUI.color = new Color(0.96f, 0.78f, 0.36f, 0.42f);
            GUI.DrawTexture(new Rect(px, py + ph - 1.5f * s, pw * 0.78f, 1.5f * s), _horizFadeLeftTex);
            GUI.color = Color.white;

            _locStyle.fontSize = Mathf.RoundToInt(15 * s);
            DrawShadowText(new Rect(px + 14f * s, py, pw - 20f * s, ph), _currentLandmark, _locStyle);
        }

        // World north (+Z) points up in both views. Unity GUI Y increases downward.
        static readonly Rect AtlasBounds = Rect.MinMaxRect(-475f, -465f, 455f, 415f);
        internal static Vector2 AtlasPoint(Rect map, Vector2 world)
        {
            var uv = Rect.PointToNormalized(AtlasBounds, world);
            return Rect.NormalizedToPoint(map, new Vector2(uv.x, 1f - uv.y));
        }

        internal Vector2 SetWaypoint(Rect map, Vector2 point)
        {
            _pinnedDoor = null;
            var uv = Rect.PointToNormalized(map, point);
            _waypoint = Rect.NormalizedToPoint(AtlasBounds, new Vector2(uv.x, 1f - uv.y));
            return _waypoint.Value;
        }

        void DrawWaypoint(Vector2 center, float size)
        {
            var prev = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, center);
            var r = new Rect(center.x - size / 2f, center.y - size / 2f, size, size);
            DrawSolid(r, ColObsidianDeep);
            DrawBorder(r, size * 0.22f, WaypointColor);
            GUI.matrix = prev;
        }

        void DrawLocalRoads(Vector2 origin, Vector2 center, float radius, float scale, float s)
        {
            if (Event.current.type != EventType.Repaint) return;
            var prev = GUI.matrix;
            foreach (var route in Routes)
            for (int i = 1; i < route.Length; i++)
            {
                Vector2 a = route[i - 1] - origin;
                Vector2 segment = route[i] - route[i - 1];
                Vector2 dir = segment.normalized;
                // Clip each road to the circular view using its closest point on the line.
                float mid = -Vector2.Dot(a, dir);
                float spanSq = radius * radius - (a + dir * mid).sqrMagnitude;
                if (spanSq <= 0f) continue;
                float span = Mathf.Sqrt(spanSq);
                float lo = Mathf.Max(0f, mid - span), hi = Mathf.Min(segment.magnitude, mid + span);
                if (hi <= lo) continue;
                Vector2 start = a + dir * lo;
                start = center + new Vector2(start.x, -start.y) * scale;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg, start);
                DrawSolid(new Rect(start.x, start.y - 2f * s, (hi - lo) * scale, 4f * s), new Color(0.96f, 0.78f, 0.46f, 0.38f));
                GUI.matrix = prev;
            }
        }

        void DrawCircularMinimap(float w, float s)
        {
            float size = 166f * s;
            float mx = w - size - 24f * s;
            float my = 22f * s;
            Rect mRect = new Rect(mx, my, size, size);

            // Subtle drop shadow ring
            GUI.color = new Color(0f, 0f, 0f, 0.36f);
            GUI.DrawTexture(new Rect(mx - 3f * s, my + 3f * s, size + 6f * s, size + 6f * s), _circleMaskTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            GUI.DrawTexture(mRect, _minimapBgTex, ScaleMode.ScaleToFit, true);
            GUI.color = new Color(0.95f, 0.78f, 0.38f, 0.86f);
            GUI.DrawTexture(mRect, _circleBorderTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            // Crisp Minimal North Emblem
            Rect nBadge = new Rect(mx + size * 0.5f - 10f * s, my - 7f * s, 20f * s, 18f * s);
            DrawRoundedCard(nBadge, ColObsidianDeep, ColGoldSoft, 0f, s);
            _keyStyle.fontSize = Mathf.RoundToInt(10 * s);
            _keyStyle.normal.textColor = ColGold;
            GUI.Label(nBadge, "B", _keyStyle);
            _keyStyle.normal.textColor = Color.white;

            var active = PartyManager.Instance?.ActiveMember?.actorObject;
            Vector3 pPos = active != null ? active.transform.position : new Vector3(0f, 0f, -142f);
            float pYaw = active != null ? active.transform.eulerAngles.y : 0f;
            const float worldRadius = 96f;
            Vector2 center = new Vector2(mx + size * 0.5f, my + size * 0.5f);
            float mapRadius = size * 0.42f;

            // Screen-space collision list ensures ZERO overlapping or clipped labels inside the compact circular minimap!
            Vector2 origin = new Vector2(pPos.x, pPos.z);
            DrawLocalRoads(origin, center, worldRadius, mapRadius / worldRadius, s);
            var placedLabels = _placedLabels;
            placedLabels.Clear();
            // Reserve center player chevron zone so landmark text never collides with Naruto's arrow
            placedLabels.Add(new Rect(center.x - 18f * s, center.y - 16f * s, 36f * s, 32f * s));

            void DrawPin(Vector3 wPos, Color col, float dotPx, string lbl)
            {
                Vector2 rel = new Vector2(wPos.x - pPos.x, -(wPos.z - pPos.z)) / worldRadius;
                float mag = rel.magnitude;
                if (mag > 0.96f) return;
                Vector2 pt = center + rel * mapRadius;

                GUI.color = col;
                GUI.DrawTexture(new Rect(pt.x - dotPx * 0.5f, pt.y - dotPx * 0.5f, dotPx, dotPx), _circleMaskTex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;

                if (!string.IsNullOrEmpty(lbl) && mag < 0.58f && placedLabels.Count < 4)
                {
                    float lw = Mathf.Clamp((lbl.Length * 5.8f + 10f) * s, 44f * s, 82f * s);
                    float lh = 16f * s;
                    Rect lr = new Rect(pt.x - lw * 0.5f, pt.y + dotPx * 0.5f + 2f * s, lw, lh);
                    // Ensure fully inside circular minimap & non-overlapping with existing labels
                    bool fitsCircle = Vector2.Distance(lr.center, center) < mapRadius * 0.86f;
                    bool overlaps = false;
                    for (int k = 0; k < placedLabels.Count; k++)
                    {
                        if (placedLabels[k].Overlaps(lr)) { overlaps = true; break; }
                    }
                    if (fitsCircle && !overlaps)
                    {
                        placedLabels.Add(lr);
                        _mapLabelStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(10 * s));
                        _mapLabelStyle.normal.textColor = new Color(0.95f, 0.96f, 0.99f, 0.92f);
                        DrawShadowText(lr, lbl, _mapLabelStyle);
                    }
                }
            }

            string curV = ShinobiWorldRegionManager.Instance != null ? ShinobiWorldRegionManager.Instance.ActiveVillageId : "Konoha";
            if (curV == "Konoha")
            {
                DrawPin(new Vector3(0f, 0f, -150f),   new Color(0.68f, 0.88f, 0.54f), 6f * s, "Cổng Nam");
                DrawPin(new Vector3(-21f, 0f, -124f), new Color(1.00f, 0.64f, 0.24f), 6f * s, "Nhà Naruto");
                DrawPin(new Vector3(21f, 0f, -124f),  new Color(0.74f, 0.84f, 0.96f), 6f * s, "Nhẫn Cụ");
                DrawPin(new Vector3(-31f, 0f, -94f),  new Color(0.56f, 0.92f, 0.58f), 6f * s, "Võ Đường");
                DrawPin(new Vector3(31f, 0f, -94f),   new Color(0.98f, 0.48f, 0.36f), 7f * s, "Học Viện");
                DrawPin(new Vector3(0f, 0f, -47f),    new Color(0.95f, 0.42f, 0.32f), 6f * s, "Cầu Đỏ");
                DrawPin(new Vector3(11f, 0f, -33f),   new Color(1.00f, 0.82f, 0.34f), 7f * s, "Ichiraku");
                DrawPin(new Vector3(0f, 0f, 24f),     new Color(0.98f, 0.32f, 0.24f), 8f * s, "Dinh Hokage");
                DrawPin(new Vector3(0f, 0f, 58f),     new Color(0.92f, 0.72f, 0.44f), 7f * s, "Tượng Hokage");
            }
            else if (curV == "Suna")
            {
                DrawPin(new Vector3(-310f, 0f, -317f), new Color(1.00f, 0.58f, 0.20f), 8f * s, "Dinh 風");
                DrawPin(new Vector3(-336f, 0f, -387f), new Color(0.22f, 0.86f, 0.94f), 7f * s, "Ốc Đảo");
                DrawPin(new Vector3(-232f, 0f, -365f), new Color(0.92f, 0.72f, 0.42f), 6f * s, "Cổng Cát");
            }
            else if (curV == "Kiri")
            {
                DrawPin(new Vector3(310f, 0f, -319f), new Color(0.28f, 0.84f, 0.96f), 8f * s, "Dinh 水");
                DrawPin(new Vector3(310f, 0f, -389f), new Color(0.20f, 0.72f, 0.88f), 6f * s, "Kênh Cảng");
                DrawPin(new Vector3(232f, 0f, -365f), new Color(0.68f, 0.88f, 0.94f), 6f * s, "Cổng Sương");
            }
            else if (curV == "Kumo")
            {
                DrawPin(new Vector3(330f, 0f, 336f), new Color(1.00f, 0.88f, 0.30f), 8f * s, "Dinh 雷");
                DrawPin(new Vector3(254f, 0f, 290f), new Color(0.90f, 0.94f, 1.00f), 6f * s, "Cổng Mây");
            }
            else if (curV == "Iwa")
            {
                DrawPin(new Vector3(-330f, 0f, 336f), new Color(0.96f, 0.44f, 0.24f), 8f * s, "Dinh 土");
                DrawPin(new Vector3(-254f, 0f, 290f), new Color(0.88f, 0.56f, 0.36f), 6f * s, "Cổng Đá");
            }
            else if (curV == "Ame")
            {
                DrawPin(new Vector3(-370f, 0f, 12f),  new Color(0.42f, 0.82f, 1.00f), 8f * s, "Tháp Pain");
                DrawPin(new Vector3(-298f, 0f, -32f), new Color(0.56f, 0.84f, 0.96f), 6f * s, "Cầu Mưa");
            }

            if (ActiveRival != null && ActiveRival.IsAlive)
                DrawPin(ActiveRival.transform.position, new Color(1.0f, 0.22f, 0.22f), 9f * s, "");

            if (_waypoint.HasValue)
            {
                Vector2 delta = _waypoint.Value - origin;
                Vector2 offset = Vector2.ClampMagnitude(new Vector2(delta.x, -delta.y) / worldRadius, 1f);
                DrawWaypoint(center + offset * mapRadius, 12f * s);
                float badgeWidth = (_pinnedDoor != null ? 208f : 96f) * s;
                Rect badge = new Rect(Mathf.Min(center.x - badgeWidth / 2, w - badgeWidth - 10 * s), my + size + 4f * s, badgeWidth, 25f * s);
                DrawRoundedCard(badge, ColObsidianDeep, WaypointColor, 0f, s);
                _keyStyle.normal.textColor = WaypointColor;
                _keyStyle.fontSize = Mathf.RoundToInt(13 * s);
                string meters = $"{Mathf.RoundToInt(delta.magnitude)} m";
                GUI.Label(badge, _pinnedDoor != null ? $"{_pinnedDoor.ShortName} · {meters}" : meters, _keyStyle);
                _keyStyle.normal.textColor = Color.white;
            }
            // Golden Player Direction Chevron
            float arrowSz = 18f * s;
            Matrix4x4 prevM = GUI.matrix;
            GUIUtility.RotateAroundPivot(pYaw, center);
            GUI.color = new Color(1.0f, 0.88f, 0.28f, 1f);
            GUI.DrawTexture(new Rect(center.x - arrowSz * 0.5f, center.y - arrowSz * 0.5f, arrowSz, arrowSz), _arrowTex);
            GUI.color = Color.white;
            GUI.matrix = prevM;

            // Clicking directly on the circular minimap opens the Shinobi World Map (no protruding "M" hint button!)
            if (GUI.Button(mRect, GUIContent.none, GUIStyle.none))
                ToggleMap();
        }

        void DrawBossBar(float w, float s)
        {
            var currentRival = ActiveRival;
            if (currentRival == null || !currentRival.IsAlive) return;
            var pc = NinjaPlayerController.Instance;
            if (pc != null && pc.ActiveActor != null && Vector3.Distance(pc.ActiveActor.position, currentRival.transform.position) > 36f)
                return;

            float bw = 540f * s;
            float bx = (w - bw) * 0.5f;
            float by = 20f * s;

            // Subtle faded dark header band behind boss title
            GUI.color = new Color(0.04f, 0.05f, 0.09f, 0.58f);
            GUI.DrawTexture(new Rect(bx - 40f * s, by - 2f * s, bw + 80f * s, 28f * s), _horizFadeCenterTex);
            GUI.color = Color.white;

            _bossStyle.fontSize = Mathf.RoundToInt(17 * s);
            _bossStyle.wordWrap = false;
            DrawShadowText(new Rect(bx - 80f * s, by, bw + 160f * s, 24f * s), currentRival.DisplayName.ToUpperInvariant(), _bossStyle);

            float barY = by + 30f * s;
            float barH = 12f * s;
            DrawRoundedCard(new Rect(bx - 4f * s, barY - 4f * s, bw + 8f * s, barH + 8f * s), new Color(0.05f, 0.05f, 0.08f, 0.88f), ColGoldSoft, 0.35f, s);
            DrawSolid(new Rect(bx, barY, bw, barH), new Color(0.16f, 0.08f, 0.10f, 0.94f));
            DrawSolid(new Rect(bx, barY, bw * _bossHpLag, barH), new Color(1.0f, 0.82f, 0.34f, 0.88f));
            GUI.DrawTexture(new Rect(bx, barY, bw * _bossHpDisplay, barH), _barGradRed);
            if (_sparring) DrawPracticeStatus(new Rect(w*.5f-143*s, barY+24*s, 286*s, 32*s), s);
        }

        void DrawBottomLeftHeroCard(float h, float s)
        {
            var active = PartyManager.Instance != null ? PartyManager.Instance.ActiveMember : null;
            float cardX = 26f * s;
            float portSize = 96f * s;
            float cardY = h - portSize - 24f * s;

            // Sleek horizontal-fade glass wing plate (extended right tail keeps Lv.28 & bars crisp over bright cobblestones!)
            float plateX = cardX + portSize * 0.52f;
            float plateW = 408f * s;
            float plateH = 82f * s;
            float plateY = cardY + 8f * s;

            GUI.color = new Color(0.045f, 0.068f, 0.115f, 0.88f);
            GUI.DrawTexture(new Rect(plateX, plateY, plateW, plateH), _horizFadeLeftTex);
            GUI.color = new Color(0.96f, 0.78f, 0.36f, 0.68f);
            GUI.DrawTexture(new Rect(plateX, plateY, plateW * 0.86f, 1.8f * s), _horizFadeLeftTex);
            GUI.color = new Color(0.96f, 0.78f, 0.36f, 0.28f);
            GUI.DrawTexture(new Rect(plateX, plateY + plateH - 1.5f * s, plateW * 0.74f, 1.5f * s), _horizFadeLeftTex);
            GUI.color = Color.white;

            float bx = cardX + portSize + 10f * s;
            float bw = 266f * s;

            _titleStyle.fontSize = Mathf.RoundToInt(17 * s);
            _titleStyle.alignment = TextAnchor.MiddleLeft;
            _titleStyle.normal.textColor = ColIvory;
            DrawShadowText(new Rect(bx, plateY + 6f * s, bw, 22f * s), "UZUMAKI NARUTO", _titleStyle);

            _subStyle.fontSize = Mathf.RoundToInt(13 * s);
            _subStyle.alignment = TextAnchor.MiddleRight;
            _subStyle.normal.textColor = ColGold;
            DrawShadowText(new Rect(bx, plateY + 7f * s, bw, 20f * s), $"Lv.{28 + TotalUpgradeLevel}", _subStyle);

            // HP Bar
            float hpY = plateY + 33f * s;
            float hpH = 14f * s;
            DrawSolid(new Rect(bx, hpY, bw, hpH), new Color(0.06f, 0.09f, 0.12f, 0.94f));
            DrawSolid(new Rect(bx, hpY, bw * _hpLag, hpH), new Color(1.0f, 0.84f, 0.34f, 0.90f));
            GUI.DrawTexture(new Rect(bx, hpY, bw * _hpDisplay, hpH), _barGradGreen);
            DrawBorder(new Rect(bx, hpY, bw, hpH), 1f * s, new Color(0.95f, 0.98f, 0.92f, 0.36f));

            // Chakra Bar
            float ckY = hpY + hpH + 6f * s;
            float ckH = 9f * s;
            DrawSolid(new Rect(bx, ckY, bw, ckH), new Color(0.06f, 0.09f, 0.14f, 0.94f));
            GUI.DrawTexture(new Rect(bx, ckY, bw * _chakraDisplay, ckH), _barGradBlue);
            DrawBorder(new Rect(bx, ckY, bw, ckH), 1f * s, new Color(0.62f, 0.92f, 1.0f, 0.36f));

            // Stamina Bar
            float stY = ckY + ckH + 5f * s;
            float stH = 4.5f * s;
            DrawSolid(new Rect(bx, stY, bw * 0.72f, stH), new Color(0.08f, 0.08f, 0.11f, 0.86f));
            GUI.DrawTexture(new Rect(bx, stY, bw * 0.72f * _staminaDisplay, stH), _barGradGold);

            if (active != null)
            {
                _numStyle.fontSize = Mathf.RoundToInt(11 * s);
                _numStyle.normal.textColor = new Color(0.98f, 1.0f, 0.98f, 0.96f);
                GUI.Label(new Rect(bx + 6f * s, hpY - 1f * s, bw - 10f * s, hpH + 2f * s),
                    $"{Mathf.CeilToInt(active.currentHp)} / {Mathf.CeilToInt(active.maxHp)}", _numStyle);
            }

            // Portrait Medallion + Drop Shadow + Brushed Gold Double Ring
            Rect pRect = new Rect(cardX, cardY, portSize, portSize);
            GUI.color = new Color(0f, 0f, 0f, 0.42f);
            GUI.DrawTexture(new Rect(cardX - 2f * s, cardY + 4f * s, portSize + 4f * s, portSize + 4f * s), _circleMaskTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            if (_portraitCircularTex != null)
                GUI.DrawTexture(pRect, _portraitCircularTex, ScaleMode.ScaleToFit, true);
            GUI.color = ColGold;
            GUI.DrawTexture(pRect, _circleBorderTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
        }

        void DrawBottomRightJutsuCluster(float w, float h, float s)
        {
            var active = PartyManager.Instance != null ? PartyManager.Instance.ActiveMember : null;
            float skCd = active != null ? active.skillCooldown : 0f;
            float ultCd = active != null ? active.ultimateCooldown : 0f;
            var combat = CombatController.Instance;
            bool counter = combat && combat.CounterRemaining > 0;
            float kunai = combat ? combat.KunaiCooldown : 0;

            float baseY = h - 108f * s;
            float rX = w - 104f * s;

            // Clean minimalist keycaps (single token — zero cramped "1/G" overflow!)
            DrawJutsuOrb(new Rect(rX - 332f * s, baseY + 18f * s, 58f * s, 58f * s), _taijutsuCircTex, CombatAction.Light, 0f, new Color(0.98f, 0.80f, 0.42f, 1f), s);
            DrawJutsuOrb(new Rect(rX - 262f*s, baseY + 18f*s, 58f*s,58f*s), _heavyCircTex,CombatAction.Heavy,0,
                counter ? ColGold : new Color(.98f,.48f,.24f),s,available:counter || active == null || active.currentStamina>=20,pulse:counter);
            DrawJutsuOrb(new Rect(rX - 188f*s, baseY + 14f*s,64f*s,64f*s), _kunaiCircTex,CombatAction.Kunai,kunai,
                new Color(.84f,.91f,.98f),s,CombatController.KunaiDelay);
            DrawJutsuOrb(new Rect(rX - 104f*s, baseY + 4f*s,74f*s,74f*s), _rasenganCircTex,CombatAction.Skill,skCd,
                new Color(.24f,.86f,1f),s,CombatController.SkillDelay,active == null || active.currentChakra>=40);
            DrawJutsuOrb(new Rect(rX - 8f*s, baseY - 8f*s,86f*s,86f*s), _cloneCircTex,CombatAction.Ultimate,ultCd,
                new Color(1f,.70f,.24f),s,CombatController.UltimateDelay,active == null || active.currentChakra>=85);
        }

        void DrawJutsuOrb(Rect rect, Texture2D iconTex, CombatAction action, float cd, Color rimCol, float s,
            float duration=1, bool available=true, bool pulse=false)
        {
            bool dim = cd>0 || !available;
            if (pulse)
            {
                float pad = (5+2*Mathf.Sin(Time.time*18))*s;
                GUI.color = ColGold;
                GUI.DrawTexture(new Rect(rect.x-pad,rect.y-pad,rect.width+2*pad,rect.height+2*pad),_circleBorderTex);
            }
            // Soft drop shadow
            GUI.color = new Color(0f, 0f, 0f, 0.42f);
            GUI.DrawTexture(new Rect(rect.x - 1f * s, rect.y + 3f * s, rect.width + 2f * s, rect.height + 2f * s), _circleMaskTex, ScaleMode.ScaleToFit, true);

            GUI.color = new Color(0.05f, 0.08f, 0.14f, 0.92f);
            GUI.DrawTexture(rect, _circleMaskTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            Rect inner = new Rect(rect.x + 4f * s, rect.y + 4f * s, rect.width - 8f * s, rect.height - 8f * s);
            if (iconTex != null)
            {
                GUI.color = dim ? new Color(0.40f, 0.44f, 0.52f, 0.90f) : Color.white;
                GUI.DrawTexture(inner, iconTex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }

            GUI.color = dim ? new Color(0.42f, 0.46f, 0.55f, 0.68f) : rimCol;
            GUI.DrawTexture(rect, _circleBorderTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            if (cd > 0)
            {
                int step = Mathf.Clamp(Mathf.RoundToInt((1-cd/duration)*63),0,63);
                GUI.color = rimCol;
                GUI.DrawTextureWithTexCoords(rect,_cooldownAtlas,new Rect((step%8)/8f,(step/8)/8f,.125f,.125f));
                GUI.color = Color.white;
                _titleStyle.fontSize = Mathf.RoundToInt(20 * s);
                _titleStyle.alignment = TextAnchor.MiddleCenter;
                _titleStyle.normal.textColor = ColIvory;
                DrawShadowText(rect, $"{Mathf.Ceil(cd*10)*.1f:F1}", _titleStyle);
            }
            else if (!available)
            {
                _keyStyle.fontSize = Mathf.RoundToInt(12*s);
                _keyStyle.normal.textColor = ColIvory;
                DrawShadowText(rect,action==CombatAction.Heavy ? "20 TL" : action==CombatAction.Skill ? "40 CK" : "85 CK",_keyStyle);
            }

            // Icon-only Genshin-style Jutsu orb (no on-screen keybind hint badges cluttering the HUD!)
        }

        void DrawLockOnReticle(float s)
        {
            var cc = CombatController.Instance;
            var cam = Camera.main;
            if (cc == null || cc.LockedTarget == null || !cc.LockedTarget.IsAlive || cc.LockedTarget.TargetTransform == null || cam == null)
                return;

            Vector3 worldPt = cc.LockedTarget.TargetTransform.position + Vector3.up * 1.18f;
            Vector3 sp = cam.WorldToScreenPoint(worldPt);
            if (sp.z < 0.25f) return;

            Vector2 center = new Vector2(sp.x, Screen.height - sp.y);
            float pulse = 1f + .06f*Mathf.Sin(Time.time*6);
            float sz = 39f*s*pulse;
            Matrix4x4 prevM = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, center);
            Rect r = new Rect(center.x - sz * 0.5f, center.y - sz * 0.5f, sz, sz);
            for (int i=0;i<4;i++)
            {
                GUIUtility.RotateAroundPivot(90f,center);
                DrawSolid(new Rect(r.x-s,r.y-s,13*s,5*s),ColObsidianDeep);
                DrawSolid(new Rect(r.x-s,r.y-s,5*s,13*s),ColObsidianDeep);
                DrawSolid(new Rect(r.x,r.y,11*s,3*s),ColGold);
                DrawSolid(new Rect(r.x,r.y,3*s,11*s),ColGold);
            }
            GUI.matrix = prevM;
        }

        void DrawGuardStateBadge(float w, float h, float s)
        {
            var pc = NinjaPlayerController.Instance;
            var combat = CombatController.Instance;
            float remaining = combat ? combat.CounterRemaining : 0;
            if (pc == null || (!pc.IsGuarding && remaining<=0)) return;
            bool counter = remaining > 0;
            float bw = (counter ? 278f : 156f) * s;
            float bh = 30f * s;
            Rect r = new Rect((w - bw) * 0.5f, h - 56f * s, bw, bh);
            Color rim = counter ? ColGold : new Color(0.32f, 0.86f, 1.0f, 0.92f);
            DrawRoundedCard(r, ColObsidianDeep, rim, 0.35f, s);
            _keyStyle.fontSize = Mathf.RoundToInt(12 * s);
            _keyStyle.normal.textColor = rim;
            string defense = counter && combat.Parried ? "ĐỠ CHUẨN" : "NÉ CHUẨN";
            GUI.Label(r, counter ? $"{defense}   ·   PHẢN KÍCH" : "PHÒNG THỦ", _keyStyle);
            if (counter)
            {
                float length = (r.width-24*s)*remaining/CombatController.CounterWindow;
                DrawSolid(new Rect(r.center.x-length*.5f,r.yMax-4*s,length,2*s),rim);
            }
            _keyStyle.normal.textColor = Color.white;
        }

        void DrawDoorInteractionPrompt(float w, float h, float s)
        {
            var dm = KonohaDoorManager.Instance;
            var door = dm != null ? dm.NearestInteractableDoor : null;
            if (door == null || door.record == null) return;

            string action = door.isOpen ? "Đóng cửa" : "Mở cửa";
            string text = $"{action}  •  {door.record.nameVi}";
            float pw = Mathf.Clamp((text.Length * 10.0f + 44f) * s, 230f * s, 490f * s);
            float ph = 38f * s;
            float px = (w - pw) * 0.5f;
            float py = h * 0.72f;

            DrawRoundedCard(new Rect(px, py, pw, ph), ColObsidianDeep, ColGoldSoft, 0.42f, s);

            _titleStyle.fontSize = Mathf.RoundToInt(15 * s);
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.normal.textColor = ColIvory;
            GUI.Label(new Rect(px + 12f * s, py, pw - 24f * s, ph), text, _titleStyle);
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

        // =====================================================================
        // 6. AAA CUSTOM INTERACTIVE WIDGETS (BUTTONS, SEGMENTED CONTROLS, SLIDERS)
        // =====================================================================
        bool DrawAnimeButton(Rect r, string label, bool primary, float s)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            if (primary)
            {
                float rad = 8f * s;
                // Soft warm glow shadow behind primary CTA
                GUI.DrawTexture(new Rect(r.x - 2f * s, r.y + 3f * s, r.width + 4f * s, r.height + 4f * s), _whiteTex,
                    ScaleMode.StretchToFill, true, 0f, new Color(0.95f, 0.55f, 0.14f, hover ? 0.34f : 0.18f), 0f, rad + 2f * s);

                GUI.DrawTexture(r, _vertGradPrimaryTex, ScaleMode.StretchToFill, true, 0f,
                    hover ? new Color(1.06f, 1.04f, 1.00f, 1f) : Color.white, 0f, rad);
                GUI.DrawTexture(r, _whiteTex, ScaleMode.StretchToFill, true, 0f,
                    new Color(1.0f, 0.93f, 0.70f, hover ? 0.96f : 0.72f), 1.4f * s, rad);
            }
            else
            {
                float rad = 8f * s;
                Color bg = hover ? new Color(0.14f, 0.19f, 0.29f, 0.94f) : new Color(0.08f, 0.11f, 0.18f, 0.86f);
                Color border = hover ? ColGold : ColGoldHairline;
                DrawRoundedCard(r, bg, border, 0.22f, s, rad);
                if (hover)
                    GUI.DrawTexture(new Rect(r.x + 3f * s, r.y + 9f * s, 3.5f * s, r.height - 18f * s), _whiteTex,
                        ScaleMode.StretchToFill, true, 0f, ColGold, 0f, 2f * s);
            }

            _btnStyle.fontSize = Mathf.RoundToInt(15.5f * s);
            _btnStyle.normal.textColor = primary ? new Color(0.10f, 0.06f, 0.02f, 1f) : (hover ? ColIvory : new Color(0.92f, 0.94f, 0.98f, 0.95f));
            return GUI.Button(r, label, _btnStyle);
        }

        int DrawSegmentedControl(Rect r, string[] options, int activeIdx, float s)
        {
            DrawRoundedCard(r, new Color(0.045f, 0.068f, 0.112f, 0.94f), ColGoldHairline, 0f, s);
            int count = options.Length;
            float pad = 4f * s;
            float segW = (r.width - pad * 2f) / count;
            float segH = r.height - pad * 2f;
            int selected = activeIdx;

            for (int i = 0; i < count; i++)
            {
                Rect sr = new Rect(r.x + pad + i * segW, r.y + pad, segW, segH);
                bool isSel = (i == activeIdx);
                bool hover = sr.Contains(Event.current.mousePosition);

                if (isSel)
                {
                    float sRad = 6f * s;
                    GUI.DrawTexture(sr, _vertGradPrimaryTex, ScaleMode.StretchToFill, true, 0f, Color.white, 0f, sRad);
                    GUI.DrawTexture(sr, _whiteTex, ScaleMode.StretchToFill, true, 0f, new Color(1.0f, 0.93f, 0.70f, 0.85f), 1.2f * s, sRad);
                }
                else if (hover)
                {
                    DrawRoundedCard(sr, new Color(0.14f, 0.19f, 0.29f, 0.85f), ColGoldHairline, 0f, s, 6f * s);
                }

                _btnStyle.fontSize = Mathf.RoundToInt((count >= 3 ? 13 : 13.5f) * s);
                _btnStyle.normal.textColor = isSel ? new Color(0.09f, 0.05f, 0.02f, 1f) : (hover ? ColIvory : ColMuted);
                if (GUI.Button(sr, options[i], _btnStyle))
                    selected = i;
            }
            return selected;
        }

        float DrawAnimeSlider(int id, Rect r, float value, float min, float max, string valueText, float s)
        {
            float valW = 58f * s;
            Rect trackArea = new Rect(r.x, r.y, r.width - valW - 12f * s, r.height);
            Rect valPill = new Rect(trackArea.xMax + 12f * s, r.y + 3f * s, valW, r.height - 6f * s);

            float t = Mathf.Clamp01((value - min) / Mathf.Max(0.0001f, max - min));
            float trackH = 8f * s;
            float trackY = trackArea.y + (trackArea.height - trackH) * 0.5f;
            Rect trackRect = new Rect(trackArea.x + 8f * s, trackY, trackArea.width - 16f * s, trackH);

            // Handle mouse drag cleanly
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && trackArea.Contains(ev.mousePosition))
            {
                _activeSliderId = id;
                t = Mathf.Clamp01((ev.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                ev.Use();
            }
            else if (ev.type == EventType.MouseDrag && _activeSliderId == id)
            {
                t = Mathf.Clamp01((ev.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                ev.Use();
            }
            else if (ev.type == EventType.MouseUp && _activeSliderId == id)
            {
                _activeSliderId = -1;
            }

            // Recessed groove
            float trRad = trackH * 0.5f;
            DrawRoundedCard(trackRect, new Color(0.04f, 0.06f, 0.10f, 0.96f), ColGoldHairline, 0f, s, trRad);

            // Filled glowing gold progress track
            float fillW = Mathf.Max(trackH, trackRect.width * t);
            if (t > 0.005f)
                GUI.DrawTexture(new Rect(trackRect.x, trackRect.y, fillW, trackH), _barGradGold, ScaleMode.StretchToFill, true, 0f, Color.white, 0f, trRad);

            // Smooth circular glowing thumb
            float thumbSz = ((_activeSliderId == id || trackArea.Contains(ev.mousePosition)) ? 20f : 17f) * s;
            float thumbX = trackRect.x + trackRect.width * t - thumbSz * 0.5f;
            float thumbY = trackY + trackH * 0.5f - thumbSz * 0.5f;

            if (_activeSliderId == id || trackArea.Contains(ev.mousePosition))
            {
                GUI.color = new Color(1.0f, 0.80f, 0.34f, 0.45f);
                GUI.DrawTexture(new Rect(thumbX - 4f * s, thumbY - 4f * s, thumbSz + 8f * s, thumbSz + 8f * s), _circleGlowTex, ScaleMode.ScaleToFit, true);
            }
            GUI.color = ColIvory;
            GUI.DrawTexture(new Rect(thumbX, thumbY, thumbSz, thumbSz), _circleMaskTex, ScaleMode.ScaleToFit, true);
            GUI.color = ColGold;
            GUI.DrawTexture(new Rect(thumbX, thumbY, thumbSz, thumbSz), _circleBorderTex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;

            // Numeric readout pill
            DrawRoundedCard(valPill, ColSurfaceRaised, ColGoldHairline, 0f, s);
            _keyStyle.fontSize = Mathf.RoundToInt(12 * s);
            _keyStyle.normal.textColor = ColIvory;
            GUI.Label(valPill, valueText, _keyStyle);

            return Mathf.Lerp(min, max, t);
        }

        void DrawRoundedCard(Rect r, Color fill, Color border, float shadowAlpha, float s, float customRadius = -1f)
        {
            float rad = customRadius >= 0f ? customRadius : Mathf.Min(10f * s, Mathf.Min(r.width, r.height) * 0.35f);
            if (shadowAlpha > 0.01f)
            {
                GUI.DrawTexture(new Rect(r.x - 3f * s, r.y + 5f * s, r.width + 6f * s, r.height + 6f * s), _whiteTex,
                    ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, shadowAlpha), 0f, rad + 2f * s);
            }
            GUI.DrawTexture(r, _whiteTex, ScaleMode.StretchToFill, true, 0f, fill, 0f, rad);
            if (border.a > 0.01f)
            {
                GUI.DrawTexture(r, _whiteTex, ScaleMode.StretchToFill, true, 0f, border, Mathf.Max(1.2f, 1.4f * s), rad);
            }
        }

        // =====================================================================
        // 7. FONTS, STYLES & HIGH-CRAFT PROCEDURAL TEXTURE GENERATORS
        // =====================================================================
        void BuildFonts()
        {
            try
            {
                _fontBold = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI Bold", "Segoe UI", "Tahoma", "Arial" }, 24);
                _fontRegular = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Tahoma", "Arial" }, 20);
            }
            catch
            {
                _fontBold = null;
                _fontRegular = null;
            }
        }

        void EnsureStyles()
        {
            if (_titleStyle != null) return;
            Font bf = _fontBold != null ? _fontBold : GUI.skin.font;
            Font rf = _fontRegular != null ? _fontRegular : GUI.skin.font;

            _titleStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _titleStyle.normal.textColor = ColIvory;

            _subStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, clipping = TextClipping.Overflow };
            _subStyle.normal.textColor = ColGold;

            _keyStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            _keyStyle.normal.textColor = ColIvory;

            _numStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _numStyle.normal.textColor = ColIvory;

            _locStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _locStyle.normal.textColor = ColIvory;

            _bossStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            _bossStyle.normal.textColor = ColIvory;

            _dmgStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };

            _menuTitleStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _menuTitleStyle.normal.textColor = ColIvory;

            _menuSubStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _menuSubStyle.normal.textColor = ColGold;

            _btnStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };

            _bodyStyle = new GUIStyle(GUI.skin.label) { font = rf, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            _bodyStyle.normal.textColor = ColMuted;

            _mapLabelStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, clipping = TextClipping.Overflow };

            _kanjiStyle = new GUIStyle(GUI.skin.label) { font = bf, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            _kanjiStyle.normal.textColor = ColIvory;
        }

        void BuildProceduralGuiTextures()
        {
            _whiteTex = new Texture2D(2, 2);
            _whiteTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            _whiteTex.Apply();

            _roundedFillTex      = BuildRoundedRectTex(96, 12f, borderOnly: false);
            _roundedBorderTex    = BuildRoundedRectTex(96, 12f, borderOnly: true);
            _horizFadeLeftTex    = BuildHorizontalFadeTex(128, symmetric: false);
            _horizFadeCenterTex  = BuildHorizontalFadeTex(128, symmetric: true);
            _vertGradPrimaryTex  = BuildVerticalButtonTex(64, new Color(0.99f, 0.72f, 0.24f), new Color(0.86f, 0.42f, 0.10f));
            _vertGradCardTex     = BuildVerticalButtonTex(64, new Color(0.11f, 0.15f, 0.23f), new Color(0.05f, 0.08f, 0.13f));
            _circleMaskTex       = BuildCircleTex(128, borderOnly: false);
            _circleBorderTex     = BuildCircleTex(128, borderOnly: true);
            _cooldownAtlas       = BuildCooldownAtlas();
            _circleGlowTex       = BuildRadialGlowTex(96);
            _minimapBgTex        = BuildMinimapBgTex(192);
            _arrowTex            = BuildArrowTex(32);
            _konohaCrestTex      = BuildKonohaCrestTex(128);
            _continentMapTex     = BuildContinentMapTex(640, 420);

            _barGradGreen        = BuildHorizontalGrad(new Color(0.16f, 0.74f, 0.42f), new Color(0.42f, 0.95f, 0.52f));
            _barGradBlue         = BuildHorizontalGrad(new Color(0.12f, 0.56f, 0.96f), new Color(0.30f, 0.92f, 1.00f));
            _barGradRed          = BuildHorizontalGrad(new Color(0.74f, 0.14f, 0.16f), new Color(0.98f, 0.34f, 0.24f));
            _barGradGold         = BuildHorizontalGrad(new Color(0.92f, 0.58f, 0.16f), new Color(1.00f, 0.86f, 0.36f));

            _portraitCircularTex = MaskTextureToCircle(portraitNaruto, 192);
            _rasenganCircTex     = MaskTextureToCircle(iconRasengan, 128);
            _cloneCircTex        = MaskTextureToCircle(iconShadowClone, 128);
            _kunaiCircTex        = MaskTextureToCircle(iconKunai, 128);
            _taijutsuCircTex     = BuildEmblemIconTex(128, new Color(0.95f, 0.65f, 0.18f), isHeavy: false);
            _heavyCircTex        = BuildEmblemIconTex(128, new Color(0.92f, 0.30f, 0.18f), isHeavy: true);
        }

        static Texture2D BuildRoundedRectTex(int sz, float radiusPx, bool borderOnly)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = sz * 0.5f;
            float innerHalf = half - radiusPx - 1f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - half) - innerHalf);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radiusPx;
                    float a;
                    if (borderOnly)
                        a = Mathf.Clamp01(1f - Mathf.Abs(d + 1.0f) * 0.72f);
                    else
                        a = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildHorizontalFadeTex(int w, bool symmetric)
        {
            var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float a;
                if (symmetric)
                {
                    float d = Mathf.Abs(u * 2f - 1f);
                    a = Mathf.Pow(1f - d, 1.45f);
                }
                else
                {
                    // Solid rich left 52%, then silky exponential melt to 0 at right edge
                    a = u < 0.48f ? 1f : Mathf.Pow(1f - (u - 0.48f) / 0.52f, 1.75f);
                }
                for (int y = 0; y < 4; y++)
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildVerticalButtonTex(int h, Color topCol, Color botCol)
        {
            var tex = new Texture2D(8, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float u = y / (float)(h - 1); // 0 bottom, 1 top
                Color c = Color.Lerp(botCol, topCol, u);
                if (u > 0.88f) c = Color.Lerp(c, Color.white, (u - 0.88f) * 1.4f);
                for (int x = 0; x < 8; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildRadialGlowTex(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildKonohaCrestTex(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    // Outer medallion ring
                    float outerRing = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) * 16f);

                    // Iconic Archimedean Konoha spiral inside
                    float bestSpiral = 0f;
                    for (int k = 0; k < 2; k++)
                    {
                        float theta = (ang < 0f ? ang + Mathf.PI * 2f : ang) + k * Mathf.PI * 2f;
                        float rTarget = 0.08f + theta * 0.056f;
                        if (theta <= 8.4f)
                            bestSpiral = Mathf.Max(bestSpiral, Mathf.Clamp01(1f - Mathf.Abs(r - rTarget) * 18f));
                    }

                    // Leaf stem sweeping right & subtle pointed tip left
                    float stem = (nx > -0.10f && nx < 0.62f)
                        ? Mathf.Clamp01(1f - Mathf.Abs(ny - (-0.42f + (nx + 0.10f) * 0.25f)) * 18f) * Mathf.Clamp01((0.62f - nx) * 8f)
                        : 0f;
                    float tip = (nx < -0.32f && nx > -0.68f && ny > -0.16f && ny < 0.26f)
                        ? Mathf.Clamp01(1f - Mathf.Abs(ny - (0.04f - (nx + 0.48f) * 0.72f)) * 14f)
                        : 0f;

                    float a = Mathf.Clamp01(Mathf.Max(outerRing * 0.85f, Mathf.Max(bestSpiral, Mathf.Max(stem, tip))));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildContinentMapTex(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color seaDeep    = new Color(0.065f, 0.115f, 0.185f, 1f);
            Color seaShallow = new Color(0.105f, 0.195f, 0.275f, 1f);
            Color landFire   = new Color(0.185f, 0.265f, 0.175f, 1f); // Konoha forest heartland
            Color landWind   = new Color(0.420f, 0.315f, 0.190f, 1f); // Suna desert (SW)
            Color landEarth  = new Color(0.340f, 0.220f, 0.165f, 1f); // Iwa crags (NW)
            Color landCloud  = new Color(0.245f, 0.285f, 0.355f, 1f); // Kumo peaks (NE)
            Color landRain   = new Color(0.145f, 0.205f, 0.255f, 1f); // Ame valley (W)
            Color landMist   = new Color(0.130f, 0.255f, 0.300f, 1f); // Kiri islands (SE)
            Color coastRim   = new Color(0.740f, 0.650f, 0.440f, 1f);

            float HashNoise(float x, float y)
            {
                float n1 = Mathf.Sin(x * 3.7f + y * 2.9f) * Mathf.Cos(x * 2.1f - y * 4.3f);
                float n2 = Mathf.Sin(x * 8.3f - y * 7.1f) * 0.45f;
                float n3 = Mathf.Cos(x * 16.7f + y * 14.2f) * 0.20f;
                return (n1 + n2 + n3) * 0.42f;
            }

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 bottom (South), 1 top (North)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1); // 0 left (West), 1 right (East)
                    float n = HashNoise(u * 3.2f, v * 2.6f);

                    // Organic continent with dedicated peninsulas so ALL 6 Great Villages sit squarely on painted landmasses!
                    float dx = (u - 0.47f) / 0.43f;
                    float dy = (v - 0.51f) / 0.43f;
                    float mainDist = Mathf.Sqrt(dx * dx + dy * dy) + n * 0.16f;

                    // SW Sunagakure Desert Peninsula + NW Iwagakure Crags + NE Kumogakure Peaks + SE Kirigakure Island
                    float sunaDist = Mathf.Sqrt(Mathf.Pow((u - 0.19f) / 0.17f, 2f) + Mathf.Pow((v - 0.14f) / 0.16f, 2f)) + n * 0.18f;
                    float iwaDist  = Mathf.Sqrt(Mathf.Pow((u - 0.16f) / 0.16f, 2f) + Mathf.Pow((v - 0.85f) / 0.15f, 2f)) + n * 0.18f;
                    float kumoDist = Mathf.Sqrt(Mathf.Pow((u - 0.85f) / 0.16f, 2f) + Mathf.Pow((v - 0.85f) / 0.15f, 2f)) + n * 0.18f;
                    float kiriIsland = Mathf.Sqrt(Mathf.Pow((u - 0.83f) / 0.15f, 2f) + Mathf.Pow((v - 0.15f) / 0.15f, 2f)) + n * 0.18f;

                    float landSigned = Mathf.Min(mainDist - 0.94f, Mathf.Min(sunaDist - 0.92f, Mathf.Min(iwaDist - 0.92f, Mathf.Min(kumoDist - 0.92f, kiriIsland - 0.90f))));
                    Color col;

                    if (landSigned > 0f)
                    {
                        // Stylized cartographic ocean with concentric coastal wave contours!
                        float shore = Mathf.Exp(-landSigned * 9.5f);
                        col = Color.Lerp(seaDeep, seaShallow, shore);
                        float wave = Mathf.Sin(landSigned * 58f) * 0.5f + 0.5f;
                        if (landSigned < 0.16f && wave > 0.86f)
                            col = Color.Lerp(col, new Color(0.32f, 0.54f, 0.68f, 1f), (1f - landSigned / 0.16f) * 0.28f);
                    }
                    else
                    {
                        // Smooth biome blending across the 6 Shinobi Nations
                        float wWind  = Mathf.Exp(-((u - 0.18f) * (u - 0.18f) + (v - 0.14f) * (v - 0.14f)) * 8.5f);
                        float wEarth = Mathf.Exp(-((u - 0.16f) * (u - 0.16f) + (v - 0.84f) * (v - 0.84f)) * 8.0f);
                        float wCloud = Mathf.Exp(-((u - 0.84f) * (u - 0.84f) + (v - 0.84f) * (v - 0.84f)) * 8.0f);
                        float wRain  = Mathf.Exp(-((u - 0.12f) * (u - 0.12f) + (v - 0.48f) * (v - 0.48f)) * 12.0f);
                        float wMist  = Mathf.Exp(-((u - 0.82f) * (u - 0.82f) + (v - 0.17f) * (v - 0.17f)) * 12.0f);
                        float wFire  = 0.42f;
                        float sum = wWind + wEarth + wCloud + wRain + wMist + wFire;

                        col = (landWind * wWind + landEarth * wEarth + landCloud * wCloud + landRain * wRain + landMist * wMist + landFire * wFire) / sum;

                        // Subtle topographic elevation shading
                        float relief = Mathf.Clamp01(0.5f + n * 0.55f);
                        col *= Mathf.Lerp(0.88f, 1.12f, relief);

                        // Warm gold-parchment coastline edge
                        float coastLine = Mathf.Exp(landSigned * 36f);
                        col = Color.Lerp(col, coastRim, coastLine * 0.45f);
                    }

                    // Faint antique cartography grid lines
                    bool grid = (Mathf.Abs((u * 8f) - Mathf.Round(u * 8f)) < 0.012f) || (Mathf.Abs((v * 6f) - Mathf.Round(v * 6f)) < 0.012f);
                    if (grid) col = Color.Lerp(col, new Color(0.95f, 0.84f, 0.56f, 1f), 0.055f);

                    // Subtle corner vignette for depth
                    float vig = Mathf.Clamp01(1f - ((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 0.45f);
                    col *= Mathf.Lerp(0.82f, 1.0f, vig);
                    col.a = 1f;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildMinimapBgTex(int sz)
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
                    float mask = Mathf.Clamp01((0.97f - r) * 24f);
                    Color bg = Color.Lerp(new Color(0.05f, 0.08f, 0.14f, 0.86f), new Color(0.08f, 0.14f, 0.21f, 0.86f), 1f - r);
                    if (Mathf.Abs(r - 0.36f) < 0.010f || Mathf.Abs(r - 0.68f) < 0.010f)
                        bg = Color.Lerp(bg, new Color(0.75f, 0.82f, 0.92f, 0.85f), 0.20f);
                    if (Mathf.Abs(dx) < 0.010f || Mathf.Abs(dy) < 0.010f)
                        bg = Color.Lerp(bg, new Color(0.75f, 0.82f, 0.92f, 0.85f), 0.14f);
                    bg.a *= mask;
                    tex.SetPixel(x, y, bg);
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildArrowTex(int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = Mathf.Abs((x / (float)(sz - 1)) * 2f - 1f);
                    bool inside = ny > -0.65f && nx < (1f - (ny + 0.65f) / 1.65f) * 0.72f && !(ny < -0.25f && nx < (-ny - 0.25f) * 0.9f);
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildEmblemIconTex(int sz, Color tint, bool isHeavy)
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
                    float ang = Mathf.Atan2(dy, dx);
                    float mask = Mathf.Clamp01((0.95f - r) * 24f);
                    Color bg = Color.Lerp(new Color(0.11f, 0.12f, 0.18f, 1f), tint * 0.72f, Mathf.Clamp01(1.1f - r * 1.05f));
                    float emblem = 0f;
                    if (!isHeavy)
                    {
                        bool palm = (dx > -0.26f && dx < 0.24f && dy > -0.22f && dy < 0.16f);
                        bool knuckles = (dx > -0.28f && dx < 0.26f && dy >= 0.12f && dy < 0.30f && Mathf.Abs(Mathf.Sin((dx + 0.28f) * 24f)) > 0.22f);
                        bool thumb = (dx > -0.36f && dx < -0.14f && dy > -0.06f && dy < 0.14f);
                        float shock = Mathf.Exp(-Mathf.Pow((r - 0.58f) * 14f, 2f)) * Mathf.Clamp01(Mathf.Cos(ang * 2f - 0.7f));
                        emblem = (palm || knuckles || thumb) ? 0.96f : shock * 0.85f;
                    }
                    else
                    {
                        float ring1 = Mathf.Exp(-Mathf.Pow((r - 0.48f) * 11f, 2f)) * Mathf.Clamp01(Mathf.Sin(ang * 1.5f + 0.5f) + 0.45f);
                        float ring2 = Mathf.Exp(-Mathf.Pow((r - 0.28f) * 12f, 2f)) * Mathf.Clamp01(Mathf.Cos(ang * 2.0f - 0.4f) + 0.35f);
                        float star = Mathf.Exp(-Mathf.Pow(Mathf.Abs(dx + dy * 0.4f) * 9f, 2f)) * Mathf.Clamp01(1f - r * 1.4f);
                        emblem = Mathf.Clamp01(ring1 + ring2 * 0.85f + star * 0.75f);
                    }
                    Color col = Color.Lerp(bg, new Color(1.0f, 0.96f, 0.82f, 1f), emblem);
                    col.a = mask;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        // Bake once. Each orb selects one clockwise arc without per-frame pixel writes.
        static Texture2D BuildCooldownAtlas()
        {
            const int size=80, side=size*8;
            var tex = new Texture2D(side,side,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp };
            var pixels = new Color32[side*side];
            for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                Vector2 p = new Vector2(x+.5f-size*.5f,y+.5f-size*.5f);
                float a = Mathf.Clamp01(2.15f-Mathf.Abs(p.magnitude-37));
                if (a<=0) continue;
                int start = Mathf.CeilToInt(63*Mathf.Repeat(Mathf.Atan2(p.x,p.y)/(2*Mathf.PI),1));
                for (int i=start;i<64;i++)
                    pixels[(y+(i/8)*size)*side+x+(i%8)*size] = new Color32(255,255,255,(byte)(255*a));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            return tex;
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
                        ? Mathf.Clamp01((r - 0.88f) * 30f) * Mathf.Clamp01((1.0f - r) * 30f)
                        : Mathf.Clamp01((0.97f - r) * 24f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D BuildHorizontalGrad(Color left, Color right)
        {
            var tex = new Texture2D(64, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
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
            var prev = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(outSize, outSize, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt);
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
            st.normal.textColor = new Color(0f, 0f, 0f, 0.78f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), txt, st);
            st.normal.textColor = orig;
            GUI.Label(r, txt, st);
        }
    }
}
