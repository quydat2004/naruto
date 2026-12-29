using System;
using System.Collections.Generic;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NarutoGame.Map
{
    /// <summary>
    /// Gate 4 Minimap + Compass HUD & Fullscreen Interactive World Map (Key M):
    ///   - Corner circular Minimap showing live Fog-of-War masked terrain + player marker + compass
    ///   - Fullscreen World Map (M) with mouse-wheel Zoom, drag Pan, per-region exploration % list,
    ///     strict undiscovered-icon hiding, active quest marker support, and click-to-Fast-Travel
    ///     ONLY to activated Shrines!
    ///   - Genshin-style Discovery Announcement Banner when entering new villages or activating Viewpoints.
    /// </summary>
    public sealed class WorldMapAndMinimapUI : MonoBehaviour
    {
        public static WorldMapAndMinimapUI Instance { get; private set; }

        [Header("Serialized Assets (Never Stripped)")]
        public Texture2D worldMapBaseTexture;
        public Material fogMapMaterialTemplate;

        public bool IsWorldMapOpen { get; private set; }
        public Vector3? ActiveQuestWaypoint { get; set; }
        public string ActiveQuestTitle { get; set; }

        public event Action<string> OnFastTraveledToRegion;

        Canvas _canvas;
        Font _uiFont;

        // Minimap widgets
        Material _minimapMat;
        RawImage _minimapImg;
        RectTransform _playerArrowMinimap;
        Text _compassText;
        Text _regionMiniLabel;

        // World map widgets
        GameObject _worldMapPanel;
        RectTransform _mapViewportRect;
        Material _worldMapMat;
        RawImage _worldMapImg;
        RectTransform _markersContainer;
        RectTransform _playerMarkerFull;
        RectTransform _questMarkerFull;
        Text _globalPctText;
        Text _regionListText;
        Text _statusHintText;

        readonly Dictionary<string, Button> _regionButtons = new Dictionary<string, Button>();
        readonly Dictionary<string, Text> _regionButtonLabels = new Dictionary<string, Text>();

        // Pan & Zoom state (UV space)
        float _zoom = 1.0f;
        Vector2 _centerUV = new Vector2(0.5f, 0.5f);
        bool _dragging;
        Vector2 _lastMousePos;

        // Discovery banner
        GameObject _bannerGo;
        Text _bannerTitle;
        Text _bannerSub;
        float _bannerTimer;

        static readonly int PropFogTex       = Shader.PropertyToID("_FogTex");
        static readonly int PropUVRect       = Shader.PropertyToID("_UVRect");
        static readonly int PropCircularMask = Shader.PropertyToID("_CircularMask");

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
            if (worldMapBaseTexture == null)
                worldMapBaseTexture = Resources.Load<Texture2D>("WorldMap_Base");

            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            BuildUI();

            if (FogOfWarSystem.Instance != null)
            {
                FogOfWarSystem.Instance.OnDiscoveryAnnouncement += ShowBanner;
                FogOfWarSystem.Instance.OnFogUpdated += RefreshWorldMapMarkersAndStats;
            }
        }

        void OnDestroy()
        {
            if (FogOfWarSystem.Instance != null)
            {
                FogOfWarSystem.Instance.OnDiscoveryAnnouncement -= ShowBanner;
                FogOfWarSystem.Instance.OnFogUpdated -= RefreshWorldMapMarkersAndStats;
            }
            if (_minimapMat != null) Destroy(_minimapMat);
            if (_worldMapMat != null) Destroy(_worldMapMat);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
                SetWorldMapOpen(!IsWorldMapOpen);
            else if (IsWorldMapOpen && Input.GetKeyDown(KeyCode.Escape))
                SetWorldMapOpen(false);

            UpdateMinimapAndCompass();

            if (IsWorldMapOpen)
                HandleWorldMapPanZoom();

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f && _bannerGo != null)
                    _bannerGo.SetActive(false);
            }
        }

        public void SetWorldMapOpen(bool open)
        {
            IsWorldMapOpen = open;
            if (_worldMapPanel != null) _worldMapPanel.SetActive(open);
            if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (_statusHintText != null)
                    _statusHintText.text = "Cuộn chuột để Zoom • Kéo để Di chuyển • Nhấn vào biểu tượng ★ vàng để Dịch Chuyển Nhanh • [M / Esc] Đóng";
                Transform p = GetPlayerTransform();
                if (p != null) _centerUV = WorldRegionCatalog.WorldToMapUV(p.position);
                RefreshWorldMapMarkersAndStats();
            }
        }

        public int GetVisibleRegionIconCount()
        {
            int count = 0;
            foreach (var kv in _regionButtons)
                if (kv.Value != null && kv.Value.gameObject.activeSelf)
                    count++;
            return count;
        }

        public void ShowBanner(string title, string subtitle)
        {
            if (_bannerGo == null) return;
            _bannerTitle.text = title;
            _bannerSub.text = subtitle;
            _bannerGo.SetActive(true);
            _bannerTimer = 4.2f;
        }

        public bool TryFastTravel(string regionId)
        {
            var fog = FogOfWarSystem.Instance;
            if (fog == null || !fog.CanFastTravelTo(regionId))
            {
                if (_statusHintText != null)
                    _statusHintText.text = "Điểm Dịch Chuyển chưa được kích hoạt! Hãy khám phá tới đền mốc trước.";
                return false;
            }

            var region = WorldRegionCatalog.FindById(regionId);
            if (region == null) return false;

            var streamer = WorldChunkStreamer.Instance;
            Vector3 dest = region.fastTravelPos;
            var player = NinjaPlayerController.Instance;
            if (player != null && player.ActiveActor != null)
            {
                player.TeleportTo(dest);
                dest = player.ActiveActor.position;
            }
            else if (streamer != null)
            {
                streamer.ForceStreamImmediate(dest);
                dest.y = streamer.SampleGroundHeight(dest, dest.y) + 0.15f;
            }

            var party = PartyManager.Instance ?? FindObjectOfType<PartyManager>();
            if (party != null && party.members.Count > 0)
            {
                int follower = 0;
                for (int i = 0; i < party.members.Count; i++)
                {
                    var go = party.members[i].actorObject;
                    if (go == null) continue;
                    if (player != null && go.transform == player.ActiveActor) continue;
                    Vector3 position = dest;
                    if (i != party.activeIndex)
                    {
                        position += new Vector3((follower % 3 - 1) * 1.4f, 0f, -(1 + follower / 3) * 1.6f);
                        follower++;
                        if (streamer != null)
                            position.y = streamer.SampleGroundHeight(position, dest.y) + 0.04f;
                    }
                    var cc = go.GetComponent<CharacterController>();
                    bool enabledBefore = cc != null && cc.enabled;
                    if (enabledBefore) cc.enabled = false;
                    go.transform.position = position;
                    if (enabledBefore) cc.enabled = true;
                    go.GetComponent<NarutoGame.Animation.ShinobiAnimationRigController>()?.ResetAfterTeleport();
                }
            }

            fog.RevealAtPosition(dest, FogOfWarSystem.DefaultRevealRadiusMeters, immediateUpload: true);
            WeatherAndDayNightManager.Instance?.ApplyLightingAndWeather(force: true);
            SetWorldMapOpen(false);
            ShowBanner($"Dịch Chuyển: {region.displayNameVi}", region.subtitleVi);
            OnFastTraveledToRegion?.Invoke(regionId);
            return true;
        }

        void UpdateMinimapAndCompass()
        {
            Transform p = GetPlayerTransform();
            var fog = FogOfWarSystem.Instance;
            if (p == null || fog == null || _minimapMat == null) return;

            Vector2 uv = WorldRegionCatalog.WorldToMapUV(p.position);
            float viewSpan = 0.14f; // ~560m window across corner minimap
            _minimapMat.SetTexture(PropFogTex, fog.FogTexture);
            _minimapMat.SetVector(PropUVRect, new Vector4(uv.x - viewSpan * 0.5f, uv.y - viewSpan * 0.5f, viewSpan, viewSpan));

            if (_playerArrowMinimap != null)
                _playerArrowMinimap.localRotation = Quaternion.Euler(0f, 0f, -p.eulerAngles.y);

            if (_compassText != null)
            {
                float yaw = Mathf.Repeat(p.eulerAngles.y, 360f);
                string card = yaw < 22.5f || yaw >= 337.5f ? "BẮC (+Z)"
                            : yaw < 67.5f  ? "ĐÔNG BẮC"
                            : yaw < 112.5f ? "ĐÔNG (+X)"
                            : yaw < 157.5f ? "ĐÔNG NAM"
                            : yaw < 202.5f ? "NAM (-Z)"
                            : yaw < 247.5f ? "TÂY NAM"
                            : yaw < 292.5f ? "TÂY (-X)" : "TÂY BẮC";
                string questSuffix = ActiveQuestWaypoint.HasValue
                    ? $"  |  Mục tiêu: {Vector3.Distance(p.position, ActiveQuestWaypoint.Value):F0}m"
                    : "";
                _compassText.text = $"[ {card} • {yaw:F0}° ]{questSuffix}";
            }

            if (_regionMiniLabel != null)
            {
                var reg = WorldRegionCatalog.FindNearestRegion(p.position);
                string weatherStr = WeatherAndDayNightManager.Instance != null ? WeatherAndDayNightManager.Instance.ActiveWeatherNameVi : "";
                _regionMiniLabel.text = $"{reg.displayNameVi}\n{weatherStr} • [M] Bản đồ";
            }
        }

        void HandleWorldMapPanZoom()
        {
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                _zoom = Mathf.Clamp(_zoom + scroll * 0.35f, 1.0f, 6.0f);
                ClampCenterUV();
                RefreshWorldMapMarkersAndStats();
            }

            if (Input.GetMouseButtonDown(0) && _mapViewportRect != null &&
                RectTransformUtility.RectangleContainsScreenPoint(_mapViewportRect, Input.mousePosition))
            {
                _dragging = true;
                _lastMousePos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                _dragging = false;
            }

            if (_dragging)
            {
                Vector2 delta = (Vector2)Input.mousePosition - _lastMousePos;
                _lastMousePos = Input.mousePosition;
                if (delta.sqrMagnitude > 0.1f && _mapViewportRect != null)
                {
                    float span = 1f / _zoom;
                    _centerUV.x -= (delta.x / Mathf.Max(1f, _mapViewportRect.rect.width)) * span;
                    _centerUV.y -= (delta.y / Mathf.Max(1f, _mapViewportRect.rect.height)) * span;
                    ClampCenterUV();
                    RefreshWorldMapMarkersAndStats();
                }
            }
        }

        void ClampCenterUV()
        {
            float half = 0.5f / _zoom;
            _centerUV.x = Mathf.Clamp(_centerUV.x, half, 1f - half);
            _centerUV.y = Mathf.Clamp(_centerUV.y, half, 1f - half);
        }

        public void RefreshWorldMapMarkersAndStats()
        {
            var fog = FogOfWarSystem.Instance;
            if (fog == null || _worldMapMat == null || _markersContainer == null) return;

            float span = 1f / _zoom;
            float minU = _centerUV.x - span * 0.5f;
            float minV = _centerUV.y - span * 0.5f;

            _worldMapMat.SetTexture(PropFogTex, fog.FogTexture);
            _worldMapMat.SetVector(PropUVRect, new Vector4(minU, minV, span, span));

            Rect vp = _markersContainer.rect;
            Vector2 UvToLocal(Vector2 uv)
            {
                float nx = (uv.x - minU) / span;
                float ny = (uv.y - minV) / span;
                return new Vector2((nx - 0.5f) * vp.width, (ny - 0.5f) * vp.height);
            }

            // Update player marker on World Map
            Transform p = GetPlayerTransform();
            if (p != null && _playerMarkerFull != null)
            {
                Vector2 puv = WorldRegionCatalog.WorldToMapUV(p.position);
                _playerMarkerFull.anchoredPosition = UvToLocal(puv);
                _playerMarkerFull.localRotation = Quaternion.Euler(0f, 0f, -p.eulerAngles.y);
            }

            // Active quest waypoint marker (always visible when quest is active!)
            if (_questMarkerFull != null)
            {
                _questMarkerFull.gameObject.SetActive(ActiveQuestWaypoint.HasValue);
                if (ActiveQuestWaypoint.HasValue)
                {
                    Vector2 quv = WorldRegionCatalog.WorldToMapUV(ActiveQuestWaypoint.Value);
                    _questMarkerFull.anchoredPosition = UvToLocal(quv);
                }
            }

            // Update 15 Region Icons — STRICTLY HIDDEN if undiscovered!
            var regions = WorldRegionCatalog.AllRegions;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                bool visible = fog.IsRegionIconVisible(r.regionId);
                bool canFt   = fog.CanFastTravelTo(r.regionId);
                float pct    = fog.GetRegionExplorationPercent(r.regionId);

                if (_regionButtons.TryGetValue(r.regionId, out var btn))
                {
                    Vector2 uv = WorldRegionCatalog.WorldToMapUV(r.unityCenter);
                    bool inView = uv.x >= minU && uv.x <= minU + span && uv.y >= minV && uv.y <= minV + span;
                    btn.gameObject.SetActive(visible && inView);
                    if (visible && inView)
                    {
                        btn.GetComponent<RectTransform>().anchoredPosition = UvToLocal(uv);
                        btn.GetComponent<Image>().color = canFt ? new Color(0.98f, 0.72f, 0.20f, 0.96f) : new Color(0.70f, 0.76f, 0.86f, 0.85f);
                        if (_regionButtonLabels.TryGetValue(r.regionId, out var lbl))
                            lbl.text = canFt ? $"★ {r.regionId}" : r.regionId;
                    }
                }

                string nameDisplay = visible ? r.displayNameVi : "??? (Chưa khám phá)";
                string ftBadge = canFt ? " [FT]" : "";
                sb.AppendLine($"• {nameDisplay}: {pct:F0}%{ftBadge}");
            }

            if (_globalPctText != null)
                _globalPctText.text = $"KHÁM PHÁ NHẪN GIỚI: {fog.GetGlobalExplorationPercent():F1}%  |  Điểm FT: {fog.ActivatedShrines.Count}/{regions.Count}";
            if (_regionListText != null)
                _regionListText.text = sb.ToString();
        }

        Transform GetPlayerTransform()
        {
            if (FogOfWarSystem.Instance != null && FogOfWarSystem.Instance.trackedPlayer != null)
                return FogOfWarSystem.Instance.trackedPlayer;
            var party = PartyManager.Instance;
            if (party != null && party.ActiveMember != null && party.ActiveMember.actorObject != null)
                return party.ActiveMember.actorObject.transform;
            return Camera.main != null ? Camera.main.transform : null;
        }

        void BuildUI()
        {
            // Ensure EventSystem exists for button clicks & dragging
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var cgo = new GameObject("WorldMapCanvas");
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 25;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            cgo.AddComponent<GraphicRaycaster>();

            // Create runtime shader material instances from serialized template
            Shader sh = fogMapMaterialTemplate != null ? fogMapMaterialTemplate.shader : Shader.Find("Naruto/FogOfWarMapUI");
            _minimapMat = new Material(sh);
            _minimapMat.SetFloat(PropCircularMask, 1f);
            _worldMapMat = new Material(sh);
            _worldMapMat.SetFloat(PropCircularMask, 0f);

            // 1. TOP-LEFT CIRCULAR MINIMAP
            var miniRoot = CreatePanel(cgo.transform, "MinimapFrame", new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -130), new Vector2(216, 216), new Color(0.08f, 0.10f, 0.15f, 0.85f));
            var miniImgGo = new GameObject("MinimapFogView");
            miniImgGo.transform.SetParent(miniRoot.transform, false);
            var miniRt = miniImgGo.AddComponent<RectTransform>();
            miniRt.anchorMin = Vector2.zero; miniRt.anchorMax = Vector2.one;
            miniRt.offsetMin = new Vector2(6, 6); miniRt.offsetMax = new Vector2(-6, -6);
            _minimapImg = miniImgGo.AddComponent<RawImage>();
            _minimapImg.texture = worldMapBaseTexture;
            _minimapImg.material = _minimapMat;

            var arrowGo = CreatePanel(miniRoot.transform, "PlayerArrow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 16), new Color(1f, 0.88f, 0.22f, 1f));
            _playerArrowMinimap = arrowGo.GetComponent<RectTransform>();

            _regionMiniLabel = CreateText(cgo.transform, "MinimapRegionLabel", new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -264), new Vector2(260, 46), 15, TextAnchor.UpperCenter, Color.white);

            // 2. TOP-CENTER COMPASS BAR
            var compBg = CreatePanel(cgo.transform, "CompassBar", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(460, 34), new Color(0.06f, 0.08f, 0.13f, 0.76f));
            _compassText = CreateText(compBg.transform, "CompassText", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 30), 16, TextAnchor.MiddleCenter, new Color(0.98f, 0.92f, 0.72f));

            // 3. DISCOVERY BANNER (Top-Center below compass)
            _bannerGo = CreatePanel(cgo.transform, "DiscoveryBanner", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(640, 82), new Color(0.10f, 0.08f, 0.06f, 0.88f));
            _bannerTitle = CreateText(_bannerGo.transform, "BannerTitle", new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(600, 36), 24, TextAnchor.MiddleCenter, new Color(1.0f, 0.86f, 0.36f));
            _bannerSub   = CreateText(_bannerGo.transform, "BannerSub",   new Vector2(0.5f, 0.28f), new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(600, 26), 16, TextAnchor.MiddleCenter, new Color(0.92f, 0.94f, 0.98f));
            _bannerGo.SetActive(false);

            // 4. FULLSCREEN WORLD MAP PANEL (M Key)
            _worldMapPanel = CreatePanel(cgo.transform, "WorldMapOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.05f, 0.09f, 0.94f));
            var wmRt = _worldMapPanel.GetComponent<RectTransform>();
            wmRt.offsetMin = Vector2.zero; wmRt.offsetMax = Vector2.zero;

            // Header bar
            _globalPctText = CreateText(_worldMapPanel.transform, "GlobalPct", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-180, -34), new Vector2(960, 40), 24, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.42f));
            _statusHintText = CreateText(_worldMapPanel.transform, "Hint", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-180, 28), new Vector2(980, 32), 16, TextAnchor.MiddleLeft, new Color(0.82f, 0.88f, 0.96f));
            _statusHintText.text = "Cuộn chuột để Zoom • Kéo để Di chuyển • Nhấn vào biểu tượng ★ vàng để Dịch Chuyển Nhanh • [M / Esc] Đóng";

            // Square 900x900 Fogged World Map Viewport
            var vpGo = CreatePanel(_worldMapPanel.transform, "MapViewport", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-210, 0), new Vector2(880, 880), Color.black);
            vpGo.AddComponent<RectMask2D>();
            _mapViewportRect = vpGo.GetComponent<RectTransform>();

            var mapImgGo = new GameObject("MapFogImage");
            mapImgGo.transform.SetParent(vpGo.transform, false);
            var mapRt = mapImgGo.AddComponent<RectTransform>();
            mapRt.anchorMin = Vector2.zero; mapRt.anchorMax = Vector2.one;
            mapRt.offsetMin = Vector2.zero; mapRt.offsetMax = Vector2.zero;
            _worldMapImg = mapImgGo.AddComponent<RawImage>();
            _worldMapImg.texture = worldMapBaseTexture;
            _worldMapImg.material = _worldMapMat;

            var markersGo = new GameObject("Markers");
            markersGo.transform.SetParent(vpGo.transform, false);
            _markersContainer = markersGo.AddComponent<RectTransform>();
            _markersContainer.anchorMin = Vector2.zero; _markersContainer.anchorMax = Vector2.one;
            _markersContainer.offsetMin = Vector2.zero; _markersContainer.offsetMax = Vector2.zero;

            // Create interactive Region Fast-Travel markers (all start hidden unless revealed!)
            var regions = WorldRegionCatalog.AllRegions;
            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                var bGo = CreatePanel(_markersContainer, $"Marker_{r.regionId}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 28), new Color(0.98f, 0.72f, 0.20f, 0.95f));
                var btn = bGo.AddComponent<Button>();
                string rid = r.regionId;
                btn.onClick.AddListener(() => TryFastTravel(rid));
                var lbl = CreateText(bGo.transform, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 14, TextAnchor.MiddleCenter, Color.black);
                lbl.GetComponent<RectTransform>().offsetMin = Vector2.zero;
                lbl.GetComponent<RectTransform>().offsetMax = Vector2.zero;
                lbl.text = r.regionId;
                bGo.SetActive(false);
                _regionButtons[r.regionId] = btn;
                _regionButtonLabels[r.regionId] = lbl;
            }

            // Quest Marker
            var qGo = CreatePanel(_markersContainer, "QuestMarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22), new Color(0.20f, 0.95f, 0.52f, 1f));
            _questMarkerFull = qGo.GetComponent<RectTransform>();
            qGo.SetActive(false);

            // Player Marker
            var pGo = CreatePanel(_markersContainer, "PlayerMarkerFull", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 22), new Color(1f, 0.25f, 0.18f, 1f));
            _playerMarkerFull = pGo.GetComponent<RectTransform>();

            // Right Sidebar: Per-Region Exploration % + Zoom/Close controls
            var side = CreatePanel(_worldMapPanel.transform, "RegionSidebar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(520, 0), new Vector2(510, 880), new Color(0.08f, 0.10f, 0.16f, 0.92f));
            var sideTitle = CreateText(side.transform, "SideTitle", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -32), new Vector2(470, 36), 20, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.42f));
            sideTitle.text = "TIẾN ĐỘ KHÁM PHÁ 15 VÙNG";

            _regionListText = CreateText(side.transform, "RegionList", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(470, 720), 17, TextAnchor.UpperLeft, new Color(0.92f, 0.94f, 0.98f));

            // Close / Zoom buttons
            var closeBtn = CreateButton(side.transform, "CloseBtn", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-85, 36), new Vector2(140, 42), "Đóng [M]", new Color(0.75f, 0.24f, 0.22f));
            closeBtn.onClick.AddListener(() => SetWorldMapOpen(false));

            var zinBtn = CreateButton(side.transform, "ZoomIn", new Vector2(0, 0), new Vector2(0, 0), new Vector2(75, 36), new Vector2(110, 42), "Zoom +", new Color(0.22f, 0.42f, 0.68f));
            zinBtn.onClick.AddListener(() => { _zoom = Mathf.Clamp(_zoom + 0.6f, 1f, 6f); ClampCenterUV(); RefreshWorldMapMarkersAndStats(); });

            var zoutBtn = CreateButton(side.transform, "ZoomOut", new Vector2(0, 0), new Vector2(0, 0), new Vector2(200, 36), new Vector2(110, 42), "Zoom -", new Color(0.22f, 0.42f, 0.68f));
            zoutBtn.onClick.AddListener(() => { _zoom = Mathf.Clamp(_zoom - 0.6f, 1f, 6f); ClampCenterUV(); RefreshWorldMapMarkersAndStats(); });

            _worldMapPanel.SetActive(false);
        }

        GameObject CreatePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        Text CreateText(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = _uiFont;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        Button CreateButton(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, string label, Color bg)
        {
            var go = CreatePanel(parent, name, aMin, aMax, pos, size, bg);
            var btn = go.AddComponent<Button>();
            var t = CreateText(go.transform, "Text", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 16, TextAnchor.MiddleCenter, Color.white);
            t.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            t.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            t.text = label;
            return btn;
        }
    }
}
