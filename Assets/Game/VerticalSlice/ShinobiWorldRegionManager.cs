using System;
using System.Collections.Generic;
using NarutoGame.Audio;
using NarutoGame.Player;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    [Serializable]
    public sealed class ShinobiVillageDef
    {
        public string id;
        public string nameVi;
        public string kanji;
        public string nationVi;
        public string descVi;
        public Vector2 centerXZ;
        public float radius;
        public Vector3 fastTravelPos;
        public float fastTravelYaw;
        public float waterY;
        public Color accentColor;
        public Color sunColor;
        public Vector2 sunAngles; // (pitch, yaw)
        public float sunIntensity;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;
        public Color fogColor;
        public float fogStart;
        public float fogEnd;
        public RegionWeatherType weather;
        public string kageDoorId;
    }

    /// <summary>
    /// Seamless 6-Village Shinobi Continent Controller:
    ///   - Manages Konohagakure, Sunagakure, Kirigakure, Kumogakure, Iwagakure, and Amegakure
    ///   - Distance-streams village GameObject roots (~480m cutoff) so Intel UHD keeps 45-60 FPS!
    ///   - Smoothly transitions Sunlight, Ambient Trilight, Fog & Weather as Naruto crosses borders
    ///   - Powers 1-Click Fast Travel from the Fullscreen Shinobi World Map [M] + Genshin Arrival Banner!
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class ShinobiWorldRegionManager : MonoBehaviour
    {
        public static ShinobiWorldRegionManager Instance { get; private set; }

        public static readonly ShinobiVillageDef[] Villages = new[]
        {
            new ShinobiVillageDef
            {
                id = "Konoha", nameVi = "Làng Lá • Konohagakure", kanji = "木ノ葉隠れの里", nationVi = "Hỏa Quốc",
                descVi = "Quê hương Naruto với 245 ngôi nhà mở cửa, Dinh Hokage 2 tầng, Quán Mì Ichiraku và Vách Đá 7 Đời Hokage.",
                centerXZ = new Vector2(0f, -45f), radius = 165f,
                fastTravelPos = new Vector3(0f, 1.85f, -142f), fastTravelYaw = 0f, waterY = -2.80f,
                accentColor = new Color(0.46f, 0.88f, 0.42f, 1f),
                sunColor = new Color(1.00f, 0.955f, 0.886f, 1f), sunAngles = new Vector2(37f, 54f), sunIntensity = 1.48f,
                ambientSky = new Color(0.64f, 0.80f, 0.98f, 1f), ambientEquator = new Color(0.92f, 0.86f, 0.78f, 1f), ambientGround = new Color(0.50f, 0.45f, 0.40f, 1f),
                fogColor = new Color(0.78f, 0.86f, 0.95f, 1f), fogStart = 140f, fogEnd = 560f,
                weather = RegionWeatherType.Sun, kageDoorId = "Hokage_Building_Main"
            },
            new ShinobiVillageDef
            {
                id = "Suna", nameVi = "Làng Cát • Sunagakure", kanji = "砂隠れの里", nationVi = "Phong Quốc",
                descVi = "Ốc đảo giữa hẻm núi đá sa thạch đỏ rực với Dinh Kazekage mái vòm, Xưởng Rối Kankuro và khu nhà vòm sa mạc.",
                centerXZ = new Vector2(-310f, -365f), radius = 128f,
                fastTravelPos = new Vector3(-264f, 2.65f, -365f), fastTravelYaw = -90f, waterY = -12f,
                accentColor = new Color(0.96f, 0.70f, 0.28f, 1f),
                sunColor = new Color(1.00f, 0.91f, 0.75f, 1f), sunAngles = new Vector2(35f, 25f), sunIntensity = 1.57f,
                ambientSky = new Color(0.94f, 0.78f, 0.56f, 1f), ambientEquator = new Color(0.96f, 0.80f, 0.58f, 1f), ambientGround = new Color(0.62f, 0.44f, 0.28f, 1f),
                fogColor = new Color(0.92f, 0.76f, 0.54f, 1f), fogStart = 110f, fogEnd = 420f,
                weather = RegionWeatherType.Sand, kageDoorId = "Suna_Kazekage_Mansion"
            },
            new ShinobiVillageDef
            {
                id = "Kiri", nameVi = "Làng Sương Mù • Kirigakure", kanji = "霧隠れの里", nationVi = "Thủy Quốc",
                descVi = "Hải cảng sương mù mờ ảo với Dinh Mizukage tháp mái xanh ngọc, Kho Thất Kiếm và hệ thống kênh cầu gỗ.",
                centerXZ = new Vector2(310f, -365f), radius = 128f,
                fastTravelPos = new Vector3(264f, 1.55f, -365f), fastTravelYaw = 90f, waterY = -0.15f,
                accentColor = new Color(0.32f, 0.84f, 0.90f, 1f),
                sunColor = new Color(0.82f, 0.94f, 0.98f, 1f), sunAngles = new Vector2(34f, 24f), sunIntensity = 1.24f,
                ambientSky = new Color(0.58f, 0.76f, 0.84f, 1f), ambientEquator = new Color(0.76f, 0.86f, 0.90f, 1f), ambientGround = new Color(0.38f, 0.48f, 0.54f, 1f),
                fogColor = new Color(0.68f, 0.82f, 0.86f, 1f), fogStart = 65f, fogEnd = 295f,
                weather = RegionWeatherType.DenseFog, kageDoorId = "Kiri_Mizukage_Mansion"
            },
            new ShinobiVillageDef
            {
                id = "Kumo", nameVi = "Làng Mây • Kumogakure", kanji = "雲隠れの里", nationVi = "Lôi Quốc",
                descVi = "Thành trì trên đỉnh núi tuyết xuyên tầng mây với Dinh Raikage tháp đôi, Đấu Trường Lôi Quốc và Võ Đường Bát Vĩ.",
                centerXZ = new Vector2(330f, 290f), radius = 128f,
                fastTravelPos = new Vector3(282f, 14.15f, 290f), fastTravelYaw = 90f, waterY = -12f,
                accentColor = new Color(0.98f, 0.86f, 0.34f, 1f),
                sunColor = new Color(0.98f, 0.98f, 1.00f, 1f), sunAngles = new Vector2(38f, 34f), sunIntensity = 1.66f,
                ambientSky = new Color(0.66f, 0.82f, 1.00f, 1f), ambientEquator = new Color(0.88f, 0.92f, 0.98f, 1f), ambientGround = new Color(0.52f, 0.56f, 0.64f, 1f),
                fogColor = new Color(0.84f, 0.90f, 0.98f, 1f), fogStart = 120f, fogEnd = 480f,
                weather = RegionWeatherType.Sun, kageDoorId = "Kumo_Raikage_Mansion"
            },
            new ShinobiVillageDef
            {
                id = "Iwa", nameVi = "Làng Đá • Iwagakure", kanji = "岩隠れの里", nationVi = "Thổ Quốc",
                descVi = "Pháo đài vách đá đỏ sừng sững giữa hẻm núi cao nguyên với Dinh Tsuchikage xếp tầng và Lò Rèn Thổ Quốc.",
                centerXZ = new Vector2(-330f, 290f), radius = 128f,
                fastTravelPos = new Vector3(-282f, 8.15f, 290f), fastTravelYaw = -90f, waterY = -12f,
                accentColor = new Color(0.88f, 0.46f, 0.28f, 1f),
                sunColor = new Color(1.00f, 0.86f, 0.70f, 1f), sunAngles = new Vector2(35f, 48f), sunIntensity = 1.58f,
                ambientSky = new Color(0.76f, 0.72f, 0.74f, 1f), ambientEquator = new Color(0.88f, 0.74f, 0.62f, 1f), ambientGround = new Color(0.48f, 0.36f, 0.30f, 1f),
                fogColor = new Color(0.80f, 0.68f, 0.60f, 1f), fogStart = 115f, fogEnd = 440f,
                weather = RegionWeatherType.Sun, kageDoorId = "Iwa_Tsuchikage_Mansion"
            },
            new ShinobiVillageDef
            {
                id = "Ame", nameVi = "Làng Mưa • Amegakure", kanji = "雨隠れの里", nationVi = "Vũ Quốc",
                descVi = "Đô thị thép công nghiệp chìm trong màn mưa bất tận với Tháp Pain cao 42m, đường ống khổng lồ và hồ nước tối.",
                centerXZ = new Vector2(-370f, -32f), radius = 122f,
                fastTravelPos = new Vector3(-322f, 2.15f, -32f), fastTravelYaw = -90f, waterY = 0.15f,
                accentColor = new Color(0.42f, 0.78f, 1.00f, 1f),
                sunColor = new Color(0.64f, 0.74f, 0.88f, 1f), sunAngles = new Vector2(44f, 18f), sunIntensity = 0.96f,
                ambientSky = new Color(0.36f, 0.46f, 0.62f, 1f), ambientEquator = new Color(0.48f, 0.56f, 0.68f, 1f), ambientGround = new Color(0.24f, 0.28f, 0.36f, 1f),
                fogColor = new Color(0.34f, 0.42f, 0.52f, 1f), fogStart = 60f, fogEnd = 275f,
                weather = RegionWeatherType.Rain, kageDoorId = "Ame_Pain_Tower"
            }
        };

        public ShinobiVillageDef ActiveVillage { get; private set; }
        public string ActiveVillageId => ActiveVillage != null ? ActiveVillage.id : "Konoha";
        public bool IsOnHighway { get; private set; }

        // Village Arrival Banner state (read by VerticalSliceAnimeHUD)
        public string ArrivalBannerTitle { get; private set; } = "";
        public string ArrivalBannerSub { get; private set; } = "";
        public Color ArrivalBannerColor { get; private set; } = Color.white;
        public float ArrivalBannerTimer { get; private set; }

        readonly Dictionary<string, GameObject> _villageRoots = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, List<GameObject>> _villageAttachments = new Dictionary<string, List<GameObject>>(StringComparer.OrdinalIgnoreCase);
        readonly List<MeshRenderer> _interiorFurnRenderers = new List<MeshRenderer>(16);
        bool _interiorFurnVisible = true;
        Light _sunLight;
        Camera _camera;
        float _streamCheckTimer;
        Texture2D _noise;
        Vector4 _weather;
        Vector4 _roadTint = new Vector4(1f, 1f, 1f, 0f);
        Vector4 _roadCrevice = new Vector4(0.5f, 0.5f, 0.5f, 0f);
        Vector4 _wallTint = new Vector4(1f, 1f, 1f, 0f);
        static readonly int WeatherId = Shader.PropertyToID("_VillageWeather");
        static readonly int RoadTintId = Shader.PropertyToID("_VillageRoadTint");
        static readonly int RoadCreviceId = Shader.PropertyToID("_VillageRoadCrevice");
        static readonly int WallTintId = Shader.PropertyToID("_VillageWallTint");
        static readonly int NoiseId = Shader.PropertyToID("_VillageNoise");

        public void RegisterVillageAttachment(string villageId, GameObject attachment)
        {
            if (string.IsNullOrEmpty(villageId) || attachment == null) return;
            if (!_villageAttachments.TryGetValue(villageId, out var list))
            {
                list = new List<GameObject>(4);
                _villageAttachments[villageId] = list;
            }
            if (!list.Contains(attachment)) list.Add(attachment);
            bool active = ActiveVillage == null || string.Equals(ActiveVillage.id, villageId, StringComparison.OrdinalIgnoreCase);
            if (!active && _villageRoots.TryGetValue(villageId, out var root) && root != null)
                active = root.activeSelf;
            attachment.SetActive(active);
        }

        // A small periodic field shared by the cloud projection, stone wash and water.
        static Texture2D CreateNoise()
        {
            const int size = 128;
            var texture = new Texture2D(size,size,TextureFormat.R8,true,true)
            {
                name = "Village cloud field", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            var samples = new float[size * size];
            var random = new System.Random(117);
            float weight = .54f;
            for (int n = 4; n <= 64; n *= 2)
            {
                var grid = new float[n * n];
                for (int j = 0; j < grid.Length; j++) grid[j] = (float)random.NextDouble();
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x * n / (float)size, v = y * n / (float)size;
                    int a = (int)u, b = (a + 1) % n;
                    int r = (int)v * n, s = (r + n) % grid.Length;
                    float tx = Mathf.SmoothStep(0,1,u - a), ty = Mathf.SmoothStep(0,1,v - (int)v);
                    samples[y * size + x] += weight * Mathf.Lerp(
                        Mathf.Lerp(grid[r+a],grid[r+b],tx), Mathf.Lerp(grid[s+a],grid[s+b],tx),ty);
                }
                weight *= .47f;
            }
            var bytes = new byte[samples.Length];
            for (int i = 0; i < samples.Length; i++) bytes[i] = (byte)(255 * Mathf.Clamp01(samples[i]));
            texture.SetPixelData(bytes,0);
            texture.Apply(true,true);
            return texture;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            ActiveVillage = Villages[0];
            _noise = CreateNoise();
            Shader.SetGlobalTexture(NoiseId, _noise);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Shader.SetGlobalVector(WeatherId, Vector4.zero);
            Shader.SetGlobalVector(RoadTintId, new Vector4(1f, 1f, 1f, 0f));
            Shader.SetGlobalVector(RoadCreviceId, Vector4.zero);
            Shader.SetGlobalVector(WallTintId, new Vector4(1f, 1f, 1f, 0f));
            Shader.SetGlobalTexture(NoiseId, null);
            Destroy(_noise);
            Instance = null;
        }

        void Start()
        {
            _sunLight = RenderSettings.sun;
            _camera = Camera.main;
            BlendAtmosphere(ActiveVillage, 1f);
            CacheVillageRoots();
            // A fully skinned opponent is expensive even when only a few pixels tall.
            // Keep AI, sockets and hit volumes alive independently of camera visibility.
            var rival = GameObject.Find("Rival_SoundJonin_Captain");
            if (rival && rival.TryGetComponent<LODGroup>(out var lod))
            {
                var levels = lod.GetLODs();
                if (levels.Length == 3 && levels[1].screenRelativeTransitionHeight > .034f)
                {
                    levels[2].screenRelativeTransitionHeight = .034f;
                    lod.SetLODs(levels);
                }
            }
            UpdateDistanceStreaming(ActiveVillage.fastTravelPos);
        }

        void CacheVillageRoots()
        {
            string[] ids = { "Suna", "Kiri", "Kumo", "Iwa", "Ame" };
            var worldRoot = GameObject.Find("Konoha_VerticalSlice_World");
            if (worldRoot == null) return;
            for (int i = 0; i < worldRoot.transform.childCount; i++)
            {
                var child = worldRoot.transform.GetChild(i).gameObject;
                if (child.name.StartsWith("VS_Konoha_", StringComparison.OrdinalIgnoreCase))
                {
                    RegisterVillageAttachment("Konoha", child);
                    foreach (var mr in child.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr.name.StartsWith("VS_Konoha_IntFurn", StringComparison.OrdinalIgnoreCase) ||
                            mr.name.StartsWith("VS_Konoha_LandmarkFurniture", StringComparison.OrdinalIgnoreCase))
                            _interiorFurnRenderers.Add(mr);
                    }
                    continue;
                }
                for (int k = 0; k < ids.Length; k++)
                {
                    if (child.name.IndexOf($"VS_Village_{ids[k]}", StringComparison.OrdinalIgnoreCase) >= 0)
                        _villageRoots[ids[k]] = child;
                }
            }
            UpdateInteriorFurnitureVisibility(ActiveVillage != null ? ActiveVillage.fastTravelPos : Vector3.zero, force: true);
            Debug.Log($"[SHINOBI_WORLD] Cached {_villageRoots.Count} distant village roots & {_interiorFurnRenderers.Count} interior furniture renderers.");
        }

        void UpdateInteriorFurnitureVisibility(Vector3 playerPos, bool force = false)
        {
            if (_interiorFurnRenderers.Count == 0) return;
            var dm = KonohaDoorManager.Instance;
            bool needInterior = dm != null && (!string.IsNullOrEmpty(dm.CurrentInteriorNameVi) || dm.HasOpenDoorNear(playerPos, 24f));
            if (!force && needInterior == _interiorFurnVisible) return;
            _interiorFurnVisible = needInterior;
            for (int i = 0; i < _interiorFurnRenderers.Count; i++)
            {
                var mr = _interiorFurnRenderers[i];
                if (mr != null) mr.enabled = needInterior;
            }
        }

        public static ShinobiVillageDef FindVillage(string id)
        {
            for (int i = 0; i < Villages.Length; i++)
                if (string.Equals(Villages[i].id, id, StringComparison.OrdinalIgnoreCase))
                    return Villages[i];
            return Villages[0];
        }

        public void FastTravelToVillage(string villageId, bool triggerBanner = true)
        {
            var v = FindVillage(villageId);
            if (v == null) return;

            // 1. Ensure destination village mesh/colliders & attachments are ACTIVE before floor raycast!
            if (_villageRoots.TryGetValue(v.id, out var vRoot) && vRoot != null && !vRoot.activeSelf)
                vRoot.SetActive(true);
            if (_villageAttachments.TryGetValue(v.id, out var attList))
                for (int i = 0; i < attList.Count; i++)
                    if (attList[i] != null && !attList[i].activeSelf) attList[i].SetActive(true);
            Physics.SyncTransforms();

            var pc = NinjaPlayerController.Instance;
            Transform actor = pc != null ? pc.ActiveActor : null;
            if (actor != null)
            {
                actor.rotation = Quaternion.Euler(0f, v.fastTravelYaw, 0f);
                pc.TeleportTo(v.fastTravelPos);
            }

            if (!triggerBanner)
                ArrivalBannerTimer = 0f;
            SetActiveRegion(v, onHighway: false, instantLighting: true, showBanner: triggerBanner);
            UpdateDistanceStreaming(v.fastTravelPos);
            GameAudioManager.Instance?.SnapAmbienceImmediate();
            GameAudioManager.Instance?.PlaySfx("ui_click", 0.04f);
            Debug.Log($"[SHINOBI_WORLD] Fast-traveled to {v.id} ({v.nameVi}) at {v.fastTravelPos}.");
        }

        void Update()
        {
            if (ArrivalBannerTimer > 0f)
                ArrivalBannerTimer = Mathf.Max(0f, ArrivalBannerTimer - Time.deltaTime);

            var pc = NinjaPlayerController.Instance;
            Transform actor = pc != null ? pc.ActiveActor : null;
            if (actor == null) return;
            Vector3 p = actor.position;

            // 1. Detect closest village / highway transition
            ShinobiVillageDef nearest = Villages[0];
            float bestDist = float.MaxValue;
            for (int i = 0; i < Villages.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(p.x, p.z), Villages[i].centerXZ);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearest = Villages[i];
                }
            }

            bool insideVillage = bestDist <= nearest.radius;
            IsOnHighway = !insideVillage;

            if (insideVillage && ActiveVillage != nearest)
                SetActiveRegion(nearest, onHighway: false, instantLighting: false, showBanner: true);
            else if (ActiveVillage != null && pc != null)
                pc.waterSurfaceY = insideVillage ? ActiveVillage.waterY : -2.80f;

            // 2. Smoothly blend regional atmosphere (Sun, Ambient, Fog) & toggle indoor furniture cleanly
            if (ActiveVillage != null)
                BlendAtmosphere(ActiveVillage, Time.deltaTime * 2.2f);
            UpdateInteriorFurnitureVisibility(p);

            // 3. Periodically stream distant village roots for 50-60 FPS on Intel UHD!
            _streamCheckTimer -= Time.unscaledDeltaTime;
            if (_streamCheckTimer <= 0f)
            {
                _streamCheckTimer = 0.5f;
                Camera cam = Camera.main;
                UpdateDistanceStreaming(cam != null ? cam.transform.position : p);
            }
        }

        void SetActiveRegion(ShinobiVillageDef v, bool onHighway, bool instantLighting, bool showBanner)
        {
            ActiveVillage = v;
            IsOnHighway = onHighway;

            if (NinjaPlayerController.Instance != null)
                NinjaPlayerController.Instance.waterSurfaceY = v.waterY;

            if (WeatherAndDayNightManager.Instance != null)
                WeatherAndDayNightManager.Instance.SetRegionWeather(v.weather);

            if (instantLighting)
                BlendAtmosphere(v, 1f);

            if (showBanner)
            {
                ArrivalBannerTitle = v.nameVi.ToUpperInvariant();
                ArrivalBannerSub   = $"{v.nationVi.ToUpperInvariant()}  •  {v.kanji}";
                ArrivalBannerColor = v.accentColor;
                ArrivalBannerTimer = 4.2f;
            }
        }

        void BlendAtmosphere(ShinobiVillageDef v, float t)
        {
            t = Mathf.Clamp01(t);
            Vector4 weather = v.id switch
            {
                "Kiri" => new Vector4(.46f,.38f,.95f,0),
                "Ame"  => new Vector4(.64f,1,.83f,0),
                "Suna" => new Vector4(.39f,0,.22f,1),
                "Iwa"  => new Vector4(.53f,0,.12f,.68f),
                "Kumo" => new Vector4(.60f,0,.48f,0),
                _      => new Vector4(.62f,0,0,0)
            };
            _weather = Vector4.Lerp(_weather, weather, t);
            Shader.SetGlobalVector(WeatherId, _weather);
            Vector4 roadTint = v.id switch
            {
                "Suna" => new Vector4(1.22f, 0.96f, 0.64f, 0.88f), // Sun-baked desert sandstone flagstones
                "Kiri" => new Vector4(0.74f, 0.90f, 0.94f, 0.84f), // Cool damp coastal slate stone
                "Ame"  => new Vector4(0.56f, 0.64f, 0.74f, 0.92f), // Dark rain-soaked basalt & steel-grey slate
                "Iwa"  => new Vector4(1.14f, 0.82f, 0.64f, 0.86f), // Rugged terracotta canyon slabs
                "Kumo" => new Vector4(1.04f, 1.08f, 1.16f, 0.80f), // Crisp pale mountain granite
                _      => new Vector4(1.00f, 1.00f, 1.00f, 0.00f)  // Konoha classic warm limestone cobblestone
            };
            Vector4 roadCrevice = v.id switch
            {
                "Suna" => new Vector4(1.02f, 0.76f, 0.42f, 0.06f), // Wind-drifted golden desert sand in joints
                "Kiri" => new Vector4(0.24f, 0.46f, 0.42f, 0.46f), // Mossy teal crevices + damp harbor sheen
                "Ame"  => new Vector4(0.16f, 0.22f, 0.32f, 0.88f), // Wet dark iron-slate grit + puddle specular
                "Iwa"  => new Vector4(0.72f, 0.40f, 0.26f, 0.04f), // Warm highland clay dust
                "Kumo" => new Vector4(0.92f, 0.96f, 1.04f, 0.56f), // Frosted alpine snow seams + crisp glint
                _      => new Vector4(0.50f, 0.50f, 0.50f, 0.00f)
            };
            Vector4 wallTint = v.id switch
            {
                "Suna" => new Vector4(1.08f, 0.95f, 0.80f, 0.36f),
                "Kiri" => new Vector4(0.86f, 0.96f, 0.98f, 0.34f),
                "Ame"  => new Vector4(0.76f, 0.84f, 0.94f, 0.44f),
                "Iwa"  => new Vector4(1.06f, 0.90f, 0.80f, 0.34f),
                "Kumo" => new Vector4(0.96f, 0.99f, 1.06f, 0.30f),
                _      => new Vector4(1.00f, 1.00f, 1.00f, 0.00f)
            };
            _roadTint    = Vector4.Lerp(_roadTint, roadTint, t);
            _roadCrevice = Vector4.Lerp(_roadCrevice, roadCrevice, t);
            _wallTint    = Vector4.Lerp(_wallTint, wallTint, t);
            Shader.SetGlobalVector(RoadTintId, _roadTint);
            Shader.SetGlobalVector(RoadCreviceId, _roadCrevice);
            Shader.SetGlobalVector(WallTintId, _wallTint);
            if (_sunLight != null)
            {
                _sunLight.color = Color.Lerp(_sunLight.color, v.sunColor, t);
                _sunLight.intensity = Mathf.Lerp(_sunLight.intensity, v.sunIntensity, t);
                _sunLight.transform.rotation = Quaternion.Slerp(_sunLight.transform.rotation, Quaternion.Euler(v.sunAngles.x, v.sunAngles.y, 0f), t);
            }
            RenderSettings.ambientSkyColor     = Color.Lerp(RenderSettings.ambientSkyColor, v.ambientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, v.ambientEquator, t);
            RenderSettings.ambientGroundColor  = Color.Lerp(RenderSettings.ambientGroundColor, v.ambientGround, t);
            RenderSettings.fogColor            = Color.Lerp(RenderSettings.fogColor, v.fogColor, t);
            RenderSettings.fogStartDistance    = Mathf.Lerp(RenderSettings.fogStartDistance, v.fogStart, t);
            float end = _camera ? Mathf.Min(v.fogEnd, _camera.farClipPlane - 10f) : v.fogEnd;
            RenderSettings.fogEndDistance = Mathf.Lerp(RenderSettings.fogEndDistance, end, t);
        }

        void UpdateDistanceStreaming(Vector3 refPos)
        {
            Vector2 refXZ = new Vector2(refPos.x, refPos.z);
            for (int vi = 0; vi < Villages.Length; vi++)
            {
                var v = Villages[vi];
                float dist = Vector2.Distance(refXZ, v.centerXZ);
                float maxDist = v.id == "Konoha" ? 405f : 440f;
                float limit = Mathf.Min(maxDist, RenderSettings.fogEndDistance + v.radius);
                bool shouldBeActive = dist < limit || (ActiveVillage != null && ActiveVillage.id == v.id);

                if (_villageRoots.TryGetValue(v.id, out var root) && root != null && root.activeSelf != shouldBeActive)
                    root.SetActive(shouldBeActive);

                if (_villageAttachments.TryGetValue(v.id, out var attList))
                {
                    for (int i = 0; i < attList.Count; i++)
                        if (attList[i] != null && attList[i].activeSelf != shouldBeActive)
                            attList[i].SetActive(shouldBeActive);
                }
            }
        }
    }
}
