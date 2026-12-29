using System;
using System.Collections.Generic;
using System.IO;
using NarutoGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.World
{
    [Serializable]
    public sealed class ChunkManifestEntry
    {
        public string file;
        public string category;
        public string groupId;
        public int lod;
        public int tris;
        public int bytes;
        public int submeshes;
        public float cx, cy, cz;
        public float radius;
    }

    [Serializable]
    public sealed class ChunkManifestFile
    {
        public List<ChunkManifestEntry> entries;
    }

    [Serializable]
    public sealed class UnityColliderEntry
    {
        public string col;
        public string name;
        public float x, y, z, sx, sy, sz, rotY;
    }

    [Serializable]
    public sealed class UnityColliderFile
    {
        public List<UnityColliderEntry> colliders;
    }

    [Serializable]
    public sealed class UnityPoiEntry
    {
        public string name;
        public string type;
        public string village;
        public float x, y, z, radius;
        public string weather;
    }

    [Serializable]
    public sealed class UnityPoiFile
    {
        public List<UnityPoiEntry> pois;
    }

    /// <summary>
    /// Streaming open-world manager for the 4000x4000m 13-village Naruto world.
    /// Dynamically streams 250x250m Terrain/Foliage chunks, LOD0/LOD1 Villages, Roads,
    /// Water, POI landmarks, and simplified village box colliders around the active focus target.
    /// Never loads the entire 10.6M-tri world at once — keeps Intel UHD smooth & VRAM low!
    /// </summary>
    public sealed class WorldChunkStreamer : MonoBehaviour
    {
        public static WorldChunkStreamer Instance { get; private set; }

        [Header("Serialized Materials (Never Stripped)")]
        public Material worldOpaqueMaterial;
        public Material worldFoliageMaterial;
        public Material worldWaterMaterial;
        public Material landmarkGlowMaterial;

        [Header("Streaming Distances (Meters)")]
        public float terrainLoadDist  = 660f;
        public float foliageLoadDist  = 410f;
        public float villageLod0Dist  = 540f;
        public float villageLod1Dist  = 1450f;
        public float roadLoadDist     = 860f;
        public float waterLoadDist    = 1700f;
        public float poiLoadDist      = 820f;
        public int   maxLoadsPerFrame = 4;

        [Header("Focus Target")]
        public Transform focusTarget;

        public int LoadedChunkCount => _loaded.Count;
        public int LoadedTriangles { get; private set; }
        public WorldRegionInfo CurrentRegion { get; private set; }
        public IReadOnlyList<UnityPoiEntry> AllPois => _pois;

        string _chunksRoot;
        string _dataRoot;
        readonly List<ChunkManifestEntry> _manifest = new List<ChunkManifestEntry>();
        readonly Dictionary<string, ChunkManifestEntry> _villageLod1Lookup = new Dictionary<string, ChunkManifestEntry>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, LoadedChunkHandle> _loaded = new Dictionary<string, LoadedChunkHandle>();
        readonly List<UnityPoiEntry> _pois = new List<UnityPoiEntry>();

        Transform _chunksParent;
        Transform _collidersParent;
        Transform _landmarksParent;
        Vector3 _lastStreamPos = new Vector3(99999f, 0f, 99999f);
        float _streamCooldown;
        bool _initialized;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeIfNeeded();
        }

        bool _largeShadows = true;

        void SetChunkQuality(GraphicsQualityTier tier)
        {
            _largeShadows = tier != GraphicsQualityTier.Low;
            foreach (var chunk in _loaded.Values) chunk.SetLargeShadows(_largeShadows);
        }

        void OnDestroy()
        {
            if (GraphicsQualityManager.Instance != null)
                GraphicsQualityManager.Instance.OnQualityTierChanged -= SetChunkQuality;
        }

        public void InitializeIfNeeded()
        {
            if (_initialized) return;
            _initialized = true;
            var graphics = GraphicsQualityManager.Instance;
            if (graphics != null)
            {
                graphics.OnQualityTierChanged += SetChunkQuality;
                SetChunkQuality(graphics.CurrentTier);
            }

            _chunksRoot = Path.Combine(Application.streamingAssetsPath, "WorldChunks");
            _dataRoot   = Path.Combine(Application.streamingAssetsPath, "WorldData");

            _chunksParent    = new GameObject("StreamedChunks").transform;
            _chunksParent.SetParent(transform, false);
            _collidersParent = new GameObject("VillageBoxColliders").transform;
            _collidersParent.SetParent(transform, false);
            _landmarksParent = new GameObject("WorldLandmarks").transform;
            _landmarksParent.SetParent(transform, false);

            // Load manifest
            string manifestPath = Path.Combine(_chunksRoot, "world_manifest.json");
            if (File.Exists(manifestPath))
            {
                var parsed = JsonUtility.FromJson<ChunkManifestFile>(File.ReadAllText(manifestPath));
                if (parsed?.entries != null)
                {
                    _manifest.AddRange(parsed.entries);
                    foreach (var e in _manifest)
                    {
                        if (e.category == "Villages" && e.lod == 1)
                            _villageLod1Lookup[e.groupId] = e;
                    }
                }
            }

            // Load POIs
            string poiPath = Path.Combine(_dataRoot, "poi_unity.json");
            if (File.Exists(poiPath))
            {
                var parsedPoi = JsonUtility.FromJson<UnityPoiFile>(File.ReadAllText(poiPath));
                if (parsedPoi?.pois != null) _pois.AddRange(parsedPoi.pois);
            }

            // Spawn lightweight invisible static BoxColliders for all 1,159 village structures (tiny physics cost!)
            LoadVillageBoxColliders();

            // Spawn iconic visual shrines for all 15 Regions' FastTravel & Observation Viewpoints
            SpawnRegionShrinesAndViewpoints();

            // Stream starting area immediately so player never spawns in empty air
            Vector3 startPos = focusTarget != null ? focusTarget.position : new Vector3(0f, 2f, -145f);
            ForceStreamImmediate(startPos);
        }

        void Update()
        {
            if (focusTarget == null)
            {
                var cam = Camera.main;
                if (cam != null) focusTarget = cam.transform;
                else return;
            }

            _streamCooldown -= Time.unscaledDeltaTime;
            Vector3 p = focusTarget.position;
            if (_streamCooldown <= 0f || (p - _lastStreamPos).sqrMagnitude > 225f)
            {
                _streamCooldown = 0.25f;
                _lastStreamPos = p;
                UpdateStreaming(p, maxLoadsPerFrame);
                CurrentRegion = WorldRegionCatalog.FindNearestRegion(p);
            }
        }

        public void ForceStreamImmediate(Vector3 pos)
        {
            InitializeIfNeeded();
            _lastStreamPos = pos;
            UpdateStreaming(pos, 9999);
            CurrentRegion = WorldRegionCatalog.FindNearestRegion(pos);
            Physics.SyncTransforms();
        }

        static readonly RaycastHit[] _groundHits = new RaycastHit[32];

        public float SampleGroundHeight(Vector3 worldPos, float fallbackY = 0f)
        {
            // Raycast from modest height above reference (or sky fallback) and skip characters/overhead arches!
            float startY = Mathf.Max(worldPos.y + 80f, 220f);
            Vector3 origin = new Vector3(worldPos.x, startY, worldPos.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, startY + 120f, ~0, QueryTriggerInteraction.Ignore);
            if (count <= 0) return fallbackY;

            float bestY = fallbackY;
            float bestScore = float.MaxValue;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                var h = _groundHits[i];
                if (h.collider == null) continue;
                // NEVER snap ground onto characters, companions, NPCs, or enemies!
                if (h.collider is CharacterController) continue;
                if (h.collider.GetComponentInParent<NarutoGame.Characters.NarutoHeroController>() != null) continue;
                if (h.collider.GetComponentInParent<NarutoGame.Enemies.EnemyAIController>() != null) continue;
                if (h.collider.GetComponentInParent<NarutoGame.NPC.VillageNPCController>() != null) continue;
                if (h.normal.y < 0.45f) continue;

                // Prefer Terrain/Road surfaces closest to fallbackY (avoids snapping onto overhead gates/conduits!)
                string goName = h.collider.gameObject.name;
                bool isTerrainOrRoad = goName.StartsWith("Terrain_") || goName.StartsWith("Roads_") || goName.Contains("Avenue") || goName.Contains("Land");
                float distToRef = Mathf.Abs(h.point.y - fallbackY);
                float score = distToRef + (isTerrainOrRoad ? 0f : 12f);

                if (!found || score < bestScore)
                {
                    bestScore = score;
                    bestY = h.point.y;
                    found = true;
                }
            }
            return found ? bestY : fallbackY;
        }

        void UpdateStreaming(Vector3 focus, int loadBudget)
        {
            var desired = new HashSet<string>();

            for (int i = 0; i < _manifest.Count; i++)
            {
                var e = _manifest[i];
                float dx = focus.x - e.cx;
                float dz = focus.z - e.cz;
                float dist = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - e.radius * 0.55f);

                bool want = false;
                if (e.category == "Terrain")
                {
                    want = (e.groupId == "Stitch" ? dist < 1100f : dist < terrainLoadDist);
                }
                else if (e.category == "Foliage")
                {
                    want = dist < foliageLoadDist;
                }
                else if (e.category == "Villages")
                {
                    bool hasLod1 = _villageLod1Lookup.ContainsKey(e.groupId);
                    if (e.lod == 0)
                        want = dist < villageLod0Dist || (!hasLod1 && dist < villageLod1Dist);
                    else
                        want = dist >= villageLod0Dist && dist < villageLod1Dist;
                }
                else if (e.category == "Roads")
                {
                    want = dist < roadLoadDist;
                }
                else if (e.category == "Water")
                {
                    want = dist < waterLoadDist;
                }
                else if (e.category == "POI")
                {
                    want = dist < poiLoadDist;
                }

                if (want) desired.Add(e.file);
            }

            // 1. Unload chunks outside distance immediately (frees VRAM!)
            var toRemove = new List<string>();
            foreach (var kv in _loaded)
            {
                if (!desired.Contains(kv.Key))
                    toRemove.Add(kv.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                var handle = _loaded[toRemove[i]];
                LoadedTriangles -= handle.triangleCount;
                handle.Dispose();
                _loaded.Remove(toRemove[i]);
            }

            // 2. Load missing desired chunks within per-frame budget (closest first)
            int loadedThisStep = 0;
            for (int i = 0; i < _manifest.Count && loadedThisStep < loadBudget; i++)
            {
                var e = _manifest[i];
                if (!desired.Contains(e.file) || _loaded.ContainsKey(e.file))
                    continue;

                bool needCollider = (e.lod == 0) && (e.category == "Terrain" || e.category == "Roads" || e.category == "Villages" || e.category == "POI");
                string fullPath = Path.Combine(_chunksRoot, e.file.Replace('/', Path.DirectorySeparatorChar));
                var handle = WorldChunkLoader.LoadChunk(
                    fullPath,
                    $"{e.category}_{e.groupId}_L{e.lod}",
                    _chunksParent,
                    worldOpaqueMaterial,
                    worldFoliageMaterial,
                    worldWaterMaterial,
                    needCollider);

                if (handle != null)
                {
                    _loaded[e.file] = handle;
                    handle.SetLargeShadows(_largeShadows);
                    LoadedTriangles += handle.triangleCount;
                    loadedThisStep++;
                }
            }
        }

        void LoadVillageBoxColliders()
        {
            string path = Path.Combine(_dataRoot, "colliders_unity.json");
            if (!File.Exists(path)) return;
            var file = JsonUtility.FromJson<UnityColliderFile>(File.ReadAllText(path));
            if (file?.colliders == null) return;

            for (int i = 0; i < file.colliders.Count; i++)
            {
                var c = file.colliders[i];
                var go = new GameObject($"COL_{c.name}");
                go.transform.SetParent(_collidersParent, false);
                go.transform.position = new Vector3(c.x, c.y, c.z);
                go.transform.rotation = Quaternion.Euler(0f, c.rotY, 0f);
                var bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(Mathf.Max(0.5f, c.sx), Mathf.Max(0.5f, c.sy), Mathf.Max(0.5f, c.sz));
                // The original house proxy covered the customer side of the ramen bar.
                if (c.name == "House_Hero_Ichiraku")
                {
                    bc.center = Vector3.forward * .86f;
                    bc.size -= Vector3.forward * 1.72f;
                }
            }
        }

        void SpawnRegionShrinesAndViewpoints()
        {
            var regions = WorldRegionCatalog.AllRegions;
            for (int i = 0; i < regions.Count; i++)
            {
                var r = regions[i];
                // Fast-Travel Shrine pillar (vermilion shinobi torii beacon)
                var shrine = new GameObject($"FastTravelShrine_{r.regionId}");
                shrine.transform.SetParent(_landmarksParent, false);
                shrine.transform.position = r.fastTravelPos;

                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = "BeaconCrystal";
                var beaconCollider = pillar.GetComponent<Collider>();
                beaconCollider.enabled = false;
                Destroy(beaconCollider);
                pillar.transform.SetParent(shrine.transform, false);
                // Keep the glowing marker beside the arrival point, clear of the player and camera.
                pillar.transform.localPosition = new Vector3(-3.2f, 2.2f, 0f);
                pillar.transform.localScale = new Vector3(0.55f, 2.2f, 0.55f);
                var mr = pillar.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                if (landmarkGlowMaterial != null) mr.sharedMaterial = landmarkGlowMaterial;
            }
        }
    }
}
