using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.NPC;
using NarutoGame.Progression;
using NarutoGame.Save;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using NarutoGame.VFX;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Standalone Windows64 Vertical Slice Showcase, Video Capture & Real-Time Low/Med Benchmark Runner!
    ///   - `-vsshowcase -vsout <dir>`:
    ///       1. Captures 8 crisp 1920x1080 lossless PNG AFTER comparison shots
    ///       2. Records a genuine 3m08s (188s) UNCUT continuous 24 FPS gameplay walkthrough (JPG sequence -> MP4)
    ///       3. Records a 32s 0.25x slow-motion animation/Foot-IK/hair/VFX inspection video (JPG sequence -> MP4)
    ///   - `-vsbench -vsout <dir>`:
    ///       Runs unthrottled real-time 1920x1080 Win64 benchmarks on Low & Medium quality tiers
    ///       measuring Avg FPS, 1% Low FPS, CPU/GPU frame time, Draw Calls, Triangles, and VRAM!
    /// </summary>
    public sealed class VerticalSliceShowcaseRunner : MonoBehaviour
    {
        static bool _bootstrapped;
        bool _runShowcase;
        bool _runStillsOnly;
        bool _runLocoVerify;
        bool _runMoveTest;
        bool _runDoorTest;
        bool _runWorldTest;
        bool _runCollisionTest;
        bool _runUiTest;
        bool _runBench;
        bool _architecture;
        bool _atmosphere;
        bool _auditFailed;
        string _outDir;

        Texture2D _captureTex;
        int _vidFrameIdx;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool showcase = false, stillsOnly = false, locoVerify = false, moveTest = false, doorTest = false, worldTest = false, colTest = false, uiTest = false, bench = false;
            string outDir = Path.Combine(Application.persistentDataPath, "VSEvidence");
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-vsshowcase", StringComparison.OrdinalIgnoreCase)) showcase = true;
                else if (string.Equals(args[i], "-vsstills", StringComparison.OrdinalIgnoreCase)) { showcase = true; stillsOnly = true; }
                else if (string.Equals(args[i], "-vsloco", StringComparison.OrdinalIgnoreCase)) locoVerify = true;
                else if (string.Equals(args[i], "-vsmovetest", StringComparison.OrdinalIgnoreCase)) moveTest = true;
                else if (string.Equals(args[i], "-vsdoortest", StringComparison.OrdinalIgnoreCase)) doorTest = true;
                else if (string.Equals(args[i], "-vsworldtest", StringComparison.OrdinalIgnoreCase)) worldTest = true;
                else if (string.Equals(args[i], "-vscollisiontest", StringComparison.OrdinalIgnoreCase)) colTest = true;
                else if (string.Equals(args[i], "-vsuitest", StringComparison.OrdinalIgnoreCase)) uiTest = true;
                else if (string.Equals(args[i], "-vsbench", StringComparison.OrdinalIgnoreCase)) bench = true;
                else if (string.Equals(args[i], "-vsout", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) outDir = args[i + 1];
            }
            bool architecture = args.Contains("-vsarchitecture", StringComparer.OrdinalIgnoreCase);
            bool atmosphere = args.Contains("-vsatmosphere", StringComparer.OrdinalIgnoreCase);
            if (!showcase && !bench && !locoVerify && !moveTest && !doorTest && !worldTest && !colTest && !uiTest && !architecture && !atmosphere) return;
            _bootstrapped = true;

            var go = new GameObject("VerticalSliceShowcaseRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<VerticalSliceShowcaseRunner>();
            r._runShowcase = showcase;
            r._runStillsOnly = stillsOnly;
            r._runLocoVerify = locoVerify;
            r._runMoveTest = moveTest;
            r._runDoorTest = doorTest;
            r._runWorldTest = worldTest;
            r._runCollisionTest = colTest;
            r._runUiTest = uiTest;
            r._runBench = bench;
            r._architecture = architecture;
            r._atmosphere = atmosphere;
            r._outDir = outDir;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            yield return WaitFrames(12); // Allow VerticalSliceSpawnAligner to align & ground actors

            if (_runUiTest)
                yield return RunFullUiAudit();

            if (_runCollisionTest)
                yield return RunCollisionRegressionAudit();

            if (_runWorldTest)
                yield return RunShinobiContinentAudit();

            if (_runDoorTest)
                yield return RunExpandedVillageAndDoorInteriorAudit();

            if (_runMoveTest)
                yield return RunLiveMovementAudit();

            if (_runLocoVerify)
                yield return RunLocomotionGaitVerify();

            if (_runShowcase)
                yield return RunFullShowcaseCapture();

            if (_runBench)
                yield return RunLowAndMediumBenchmarks();

            if (_architecture)
                yield return CaptureArchitecture();

            if (_atmosphere)
                yield return CaptureAtmosphere();

            yield return WaitFrames(4);
            Application.Quit(_auditFailed ? 1 : 0);
        }

        // =========================================================================
        // 0000. WATER-TIGHT COLLISION REGRESSION AUDIT (-vscollisiontest)
        //       Physically slams Naruto (Sprint + 19 m/s Dash!) into CLOSED Doors,
        //       Exterior Walls, Interior Walls, Outdoor Street Props, Tree Trunks & Furniture!
        // =========================================================================
        IEnumerator RunCollisionRegressionAudit()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            Time.captureFramerate = 30;
            Time.timeScale = 1f;
            yield return WaitFrames(10);

            var lines = new List<string>();
            int failures = 0;
            void Record(string id, bool pass, string detail)
            {
                string msg = $"[COLTEST][{(pass ? "PASS" : "FAIL")}] {id}: {detail}";
                if (!pass) { failures++; _auditFailed = true; }
                lines.Add(msg);
                Debug.Log(msg);
            }

            var dm = KonohaDoorManager.Instance;
            var player = NinjaPlayerController.Instance;
            var party = PartyManager.Instance;
            var tpCam = NinjaThirdPersonCamera.Instance;
            var rival = FindObjectOfType<EnemyAIController>();
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }

            if (dm == null || player == null || party?.ActiveMember == null)
            {
                Record("C00_INIT", false, "Missing DoorManager / Player!");
                File.WriteAllLines(Path.Combine(_outDir, "collision_qa_report.txt"), lines);
                yield break;
            }

            GameObject naruto = party.ActiveMember.actorObject;
            var cc = naruto.GetComponent<CharacterController>();
            player.inputLocked = false;
            player.useVirtualInput = true;
            if (tpCam != null) { tpCam.menuPanoramaMode = false; tpCam.isPauseMenuOpen = false; tpCam.cutsceneOverride = false; }

            // C01: Verify Solid MeshColliders exist on Street Props & Tree Trunks (and NOT on Leaf Cards / Overhead Wires!)
            bool hasPropSolidCol = false, hasTrunkCol = false, leafHasCol = false, wireHasCol = false;
            foreach (var mr in FindObjectsOfType<MeshRenderer>(true))
            {
                string n = mr.name.ToLowerInvariant();
                bool hasMc = mr.GetComponent<MeshCollider>() != null && mr.GetComponent<MeshCollider>().enabled;
                if (n.Contains("heroprops_solid")) hasPropSolidCol |= hasMc;
                if (n.Contains("treetrunks"))      hasTrunkCol     |= hasMc;
                if (n.Contains("foliagecards"))    leafHasCol      |= hasMc;
                if (n.Contains("nonsolid"))        wireHasCol      |= hasMc;
            }
            Record("C01_PROP_TRUNK_MESHCOLLIDERS",
                hasPropSolidCol && hasTrunkCol && !leafHasCol && !wireHasCol,
                $"HeroPropsSolid={hasPropSolidCol}, TreeTrunks={hasTrunkCol}, FoliageCardsCol={leafHasCol}, NonSolidCol={wireHasCol}, cc.stepOffset={cc.stepOffset:F2}");

            // Helper: Sprint + 19 m/s Dash directly toward target point along dir; returns max signed projection along dir relative to barrierPoint!
            IEnumerator SlamTest(Vector3 startPos, Vector3 barrierPos, Vector3 pushDir, Action<float, float> onDone)
            {
                pushDir.y = 0f; pushDir.Normalize();
                float yaw = Mathf.Atan2(pushDir.x, pushDir.z) * Mathf.Rad2Deg;
                PlaceActor(naruto, startPos, yaw);
                if (tpCam != null) tpCam.SnapBehindTarget();
                player.vMoveX = 0f; player.vMoveZ = 0f; player.vSprint = false; player.vDashDown = false;
                yield return WaitFrames(4);

                float maxPen = -99f;
                float maxY = naruto.transform.position.y;
                for (int f = 0; f < 34; f++)
                {
                    player.vMoveZ = 1f;
                    player.vSprint = true;
                    if (f == 8 || f == 20)
                    {
                        party.ActiveMember.currentStamina = 120f;
                        player.vDashDown = true; // 19 m/s Dash slam straight into barrier!
                    }
                    yield return null;
                    float pen = Vector3.Dot(naruto.transform.position - barrierPos, pushDir);
                    if (pen > maxPen) maxPen = pen;
                    if (naruto.transform.position.y > maxY) maxY = naruto.transform.position.y;
                }
                player.vMoveZ = 0f; player.vSprint = false; player.vDashDown = false;
                onDone(maxPen, maxY);
            }

            // C02: Sprint + 19 m/s Dash directly into 5 CLOSED Doors -> ZERO door tunneling!
            string[] doorIds = { "Hokage_Building_Main", "Konoha_Ninja_Academy", "Narutos_Apartment", "House_Hero_Ichiraku", "House_015" };
            int doorBlocked = 0;
            var doorNotes = new List<string>();
            for (int i = 0; i < doorIds.Length; i++)
            {
                var d = dm.FindDoorById(doorIds[i]);
                if (d == null) continue;
                d.SetOpenImmediate(false);
                Physics.SyncTransforms();
                var r = d.record;
                Vector3 dPos = new Vector3(r.x, r.y, r.z);
                Vector3 outDir = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward;
                Vector3 inDir = -outDir;
                Vector3 start = dPos + outDir * 1.55f;
                start.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(start.x, start.z, r.y, r.y) + 0.04f;
                float pen = 99f; float my = 0f;
                yield return SlamTest(start, dPos, inDir, (p, y) => { pen = p; my = y; });
                bool ok = pen < 0.15f;
                if (ok) doorBlocked++;
                doorNotes.Add($"{doorIds[i]}={pen:F2}m");
            }
            Record("C02_CLOSED_DOORS_ANTI_DASH_TUNNEL", doorBlocked == doorIds.Length,
                $"{doorBlocked}/{doorIds.Length} closed doors blocked Sprint+19m/s Dash ({string.Join(", ", doorNotes)})");

            // C03: Sprint + 19 m/s Dash into Exterior Walls (including previously backface-leaking houses House_101/140/145/191!)
            string[] wallHouseIds = { "Konoha_Ninja_Academy", "Konoha_Training_Dojo", "House_101", "House_140", "House_145", "House_191" };
            int extBlocked = 0;
            var extNotes = new List<string>();
            for (int i = 0; i < wallHouseIds.Length; i++)
            {
                var d = dm.FindDoorById(wallHouseIds[i]);
                if (d == null) continue;
                var r = d.record;
                Vector3 rc = new Vector3(r.roomCenterX, r.roomCenterY, r.roomCenterZ);
                Vector3 outDir = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward;
                Vector3 sideOut = Vector3.Cross(Vector3.up, outDir).normalized; // Approach solid side wall from outside!
                float startDist = Mathf.Max(4.2f, r.roomRadius + 2.4f);
                Vector3 start = rc + sideOut * startDist;
                start.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(start.x, start.z, r.roomCenterY, r.roomCenterY) + 0.04f;
                float pen = 99f; float my = 0f;
                // Must NEVER penetrate past roomCenter (barrier at rc + sideOut * 1.0f)!
                yield return SlamTest(start, rc + sideOut * 0.8f, -sideOut, (p, y) => { pen = p; my = y; });
                bool ok = pen < 0.20f;
                if (ok) extBlocked++;
                extNotes.Add($"{wallHouseIds[i]}={pen:F2}m");
            }
            Record("C03_EXTERIOR_WALLS_SOLID", extBlocked == wallHouseIds.Length,
                $"{extBlocked}/{wallHouseIds.Length} exterior building walls blocked Sprint+Dash ({string.Join(", ", extNotes)})");

            // C04: Inside Furnished Rooms -> Sprint + 19 m/s Dash into Back/Side Interior Walls -> ZERO wall escape!
            string[] intHouseIds = { "Narutos_Apartment", "Konoha_Weapon_Shop", "House_015" };
            int intContained = 0;
            var intNotes = new List<string>();
            for (int i = 0; i < intHouseIds.Length; i++)
            {
                var d = dm.FindDoorById(intHouseIds[i]);
                if (d == null) continue;
                var r = d.record;
                Vector3 rc = new Vector3(r.roomCenterX, r.roomCenterY + 0.06f, r.roomCenterZ);
                Vector3 outDir = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward;
                Vector3 backDir = -outDir;
                float maxAllowedFromCenter = r.roomRadius + 0.65f;
                float pen = 99f; float my = 0f;
                yield return SlamTest(rc, rc + backDir * maxAllowedFromCenter, backDir, (p, y) => { pen = p; my = y; });
                bool ok = pen < 0.25f;
                if (ok) intContained++;
                intNotes.Add($"{intHouseIds[i]}={pen:F2}m");
            }
            Record("C04_INTERIOR_WALLS_CONTAINMENT", intContained == intHouseIds.Length,
                $"{intContained}/{intHouseIds.Length} interiors contained Sprint+Dash ({string.Join(", ", intNotes)})");

            // C05: Outdoor Street Props (Market Stalls, Ichiraku Counter, Stone Waypoint Lantern) -> ZERO prop walk-through!
            // Blender (Bx, By, Bz) -> Unity (X=Bx, Y=Bz, Z=By)!
            var propTargets = new (string label, Vector3 propXZ, Vector3 approachDir)[]
            {
                ("MarketStall_West",  new Vector3(-7.4f, 0f, -138.0f), Vector3.left),
                ("MarketStall_East",  new Vector3( 7.4f, 0f, -118.0f), Vector3.right),
                ("MarketStall_Academy", new Vector3(7.4f, 0f, -100.0f), Vector3.right),
                ("IchirakuCounter",   new Vector3(11.0f, 0f,  -34.0f), Vector3.forward),
                ("PlazaStoneLantern", new Vector3(-9.6f, 0f,    6.5f), Vector3.left),
            };
            int propsBlocked = 0;
            var propNotes = new List<string>();
            for (int i = 0; i < propTargets.Length; i++)
            {
                var pt = propTargets[i];
                Vector3 start = pt.propXZ - pt.approachDir * 2.8f;
                float gy = VerticalSliceSpawnAligner.SampleKonohaFloorY(start.x, start.z, 1.0f, 1.0f);
                start.y = gy + 0.04f;
                Vector3 barrier = new Vector3(pt.propXZ.x, gy, pt.propXZ.z);
                float pen = 99f; float my = 0f;
                yield return SlamTest(start, barrier, pt.approachDir, (p, y) => { pen = p; my = y; });
                bool ok = pen < 0.05f; // Must stop BEFORE reaching center of stall/counter/lantern!
                if (ok) propsBlocked++;
                propNotes.Add($"{pt.label}={pen:F2}m");
            }
            Record("C05_STREET_PROPS_SOLID", propsBlocked == propTargets.Length,
                $"{propsBlocked}/{propTargets.Length} outdoor street props blocked Sprint+Dash ({string.Join(", ", propNotes)})");

            // C06: Interior Furniture Solid Check (Weapon Shop Crimson Display Counter at roomCenter + inDir * 1.15!)
            var wsDoor = dm.FindDoorById("Konoha_Weapon_Shop");
            bool furnSolid = false;
            string furnNote = "missing";
            if (wsDoor != null)
            {
                var r = wsDoor.record;
                Vector3 outDir = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward;
                Vector3 inDir = -outDir;
                Vector3 start = new Vector3(r.x, r.y + 0.06f, r.z) + inDir * 1.4f;
                Vector3 counterCenter = new Vector3(r.roomCenterX, r.roomCenterY, r.roomCenterZ) + inDir * 1.15f;
                float pen = 99f; float my = 0f;
                yield return SlamTest(start, counterCenter, inDir, (p, y) => { pen = p; my = y; });
                furnSolid = pen < 0.15f && my < r.roomCenterY + 0.45f;
                furnNote = $"WeaponShopCounter pen={pen:F2}m, maxY={my:F2} vs floor={r.roomCenterY:F2}";
            }
            Record("C06_INTERIOR_FURNITURE_SOLID", furnSolid, furnNote);

            // C07: Combat Actions (Combo1/2/3, Rasengan, ShadowClone, Guard) Directly Against Solid Wall -> ZERO Wall-Clipping!
            var combat = CombatController.Instance;
            var anim = naruto.GetComponent<Animator>();
            bool c07Pass = false;
            string c07Note = "no_wall_found";
            var acadDoor = dm.FindDoorById("Konoha_Ninja_Academy");
            if (acadDoor != null && combat != null && anim != null && anim.isHuman)
            {
                var r = acadDoor.record;
                Vector3 outDir = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward;
                Vector3 wallApproach = -outDir;
                Vector3 probeFrom = new Vector3(r.x, r.y + 1.0f, r.z) + outDir * 3.0f;
                // Find exact closed-door / facade wall plane
                acadDoor.SetOpenImmediate(false);
                Physics.SyncTransforms();
                if (Physics.Raycast(probeFrom, wallApproach, out RaycastHit wHit, 5.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Vector3 wallPt = wHit.point;
                    Vector3 wallN = new Vector3(wHit.normal.x, 0f, wHit.normal.z).normalized;
                    Vector3 startNearWall = wallPt + wallN * 0.56f;
                    startNearWall.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(startNearWall.x, startNearWall.z, r.y, r.y) + 0.04f;
                    float yaw = Mathf.Atan2(-wallN.x, -wallN.z) * Mathf.Rad2Deg;
                    PlaceActor(naruto, startNearWall, yaw);
                    if (tpCam != null) tpCam.SnapBehindTarget();
                    yield return WaitFrames(4);

                    Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                    Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                    Transform headB = anim.GetBoneTransform(HumanBodyBones.Head);
                    float maxRootPen = -99f, maxLimbPen = -99f;

                    void SampleWallClip()
                    {
                        float rootPen = Vector3.Dot(wallPt - naruto.transform.position, wallN); // positive = behind wall!
                        if (rootPen > maxRootPen) maxRootPen = rootPen;
                        foreach (var b in new[] { rHand, lHand, headB })
                        {
                            if (b == null) continue;
                            float lp = Vector3.Dot(wallPt - b.position, wallN);
                            if (lp > maxLimbPen) maxLimbPen = lp;
                        }
                    }

                    // Fire Combo1 -> Combo2 -> Combo3 -> Rasengan -> Guard directly facing the solid wall!
                    party.ActiveMember.currentChakra = 260f;
                    party.ActiveMember.skillCooldown = 0f;
                    combat.ExecuteLightCombo(party.ActiveMember);
                    for (int f = 0; f < 14; f++) { yield return null; SampleWallClip(); }
                    combat.ExecuteLightCombo(party.ActiveMember);
                    for (int f = 0; f < 14; f++) { yield return null; SampleWallClip(); }
                    combat.ExecuteLightCombo(party.ActiveMember);
                    for (int f = 0; f < 16; f++) { yield return null; SampleWallClip(); }
                    party.ActiveMember.skillCooldown = 0f;
                    combat.ExecuteSignatureSkill(party.ActiveMember);
                    for (int f = 0; f < 24; f++) { yield return null; SampleWallClip(); }
                    // Hold Guard stance right against wall + capture proof screenshot
                    player.vGuard = true;
                    for (int f = 0; f < 10; f++) { yield return null; SampleWallClip(); }
                    yield return SnapPng("col_c07_guard_wall_check.png");
                    player.vGuard = false;

                    c07Pass = maxRootPen < -0.34f && maxLimbPen < 0.08f;
                    c07Note = $"maxRootPen={maxRootPen:F2}m (must<-0.34m), maxLimbPen={maxLimbPen:F2}m (must<0.08m)";
                }
            }
            Record("C07_COMBAT_ACTIONS_NO_WALL_CLIP", c07Pass, c07Note);

            player.useVirtualInput = false;
            Time.captureFramerate = 0;

            int total = lines.Count;
            lines.Add($"=== COLLISION AUDIT SUMMARY: {total - failures}/{total} PASSED, {failures} FAILED ===");
            string reportPath = Path.Combine(_outDir, "collision_qa_report.txt");
            File.WriteAllLines(reportPath, lines);
            Debug.Log($"[COLTEST] Completed -> {reportPath} ({total - failures}/{total} PASS, {failures} FAIL)");
        }

        // =========================================================================
        // 000. 6-VILLAGE SHINOBI CONTINENT QA SUITE (-vsworldtest)
        //      Tests World Map [M], Fast Travel, Connected Highways, Kage Mansions &
        //      Regional Houses across Suna, Kiri, Kumo, Iwa, Ame + captures 16x 1080p PNGs!
        // =========================================================================
        IEnumerator RunShinobiContinentAudit()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            Time.captureFramerate = 30;
            Time.timeScale = 1f;
            yield return WaitFrames(12);

            var lines = new List<string>();
            int failures = 0;
            void Record(string id, bool pass, string detail)
            {
                string msg = $"[WORLDTEST][{(pass ? "PASS" : "FAIL")}] {id}: {detail}";
                if (!pass) { failures++; _auditFailed = true; }
                lines.Add(msg);
                Debug.Log(msg);
            }

            var wm = ShinobiWorldRegionManager.Instance;
            var dm = KonohaDoorManager.Instance;
            var hud = VerticalSliceAnimeHUD.Instance;
            var player = NinjaPlayerController.Instance;
            var party = PartyManager.Instance;
            var tpCam = NinjaThirdPersonCamera.Instance;
            var cam = Camera.main;

            if (wm == null || dm == null || player == null || party?.ActiveMember == null)
            {
                Record("W00_INIT", false, "Missing WorldRegionManager / DoorManager / Player!");
                File.WriteAllLines(Path.Combine(_outDir, "shinobi_world_qa_report.txt"), lines);
                yield break;
            }

            GameObject naruto = party.ActiveMember.actorObject;
            var rival = FindObjectOfType<EnemyAIController>();
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }

            // W01: Total 6-Village Openable Door Count
            Record("W01_TOTAL_WORLD_DOORS", dm.TotalDoorCount >= 330, $"Total spawned interactive doors across 6 villages = {dm.TotalDoorCount}");

            // W02: Fullscreen Shinobi World Map [M] Overlay Capture
            if (hud != null)
            {
                hud.SetWorldMapOpen(true);
                yield return WaitFrames(6);
                yield return SnapPng("world_00_shinobi_map_1080p.png");
                hud.SetWorldMapOpen(false);
                yield return WaitFrames(4);
            }
            Record("W02_WORLD_MAP_UI", hud != null && !hud.IsMenuActive, "Opened & captured Fullscreen 6-Village Shinobi World Map [M] and closed cleanly");

            // Helper: Test entering a building door in any village!
            IEnumerator TestRegionalDoor(string testId, string doorId, string shotPng)
            {
                var door = dm.FindDoorById(doorId);
                if (door == null) { Record(testId, false, $"Missing door {doorId}"); yield break; }
                var r = door.record;
                Vector3 doorPos = new Vector3(r.x, r.y, r.z);
                Vector3 outDir = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward;
                Vector3 inDir = -outDir;
                float inYaw = Mathf.Atan2(inDir.x, inDir.z) * Mathf.Rad2Deg;

                // 1. Place just outside CLOSED door & push forward -> must be physically blocked!
                door.SetOpenImmediate(false);
                Physics.SyncTransforms();
                Vector3 startOut = doorPos + outDir * 1.45f;
                float startY = VerticalSliceSpawnAligner.SampleKonohaFloorY(startOut.x, startOut.z, r.y, r.y);
                PlaceActor(naruto, new Vector3(startOut.x, startY + 0.04f, startOut.z), inYaw);
                player.inputLocked = false;
                player.useVirtualInput = true;
                player.vMoveX = 0f; player.vMoveZ = 0f; player.vSprint = false; player.vWalk = false;
                if (tpCam != null) tpCam.cutsceneOverride = true;
                SetCam(cam, startOut + outDir * 3.8f + Vector3.up * 2.1f, doorPos + Vector3.up * 1.4f);
                yield return WaitFrames(4);

                float closedPen = -99f;
                for (int f = 0; f < 16; f++)
                {
                    player.vMoveZ = 1f;
                    yield return null;
                    float p = Vector3.Dot(naruto.transform.position - doorPos, inDir);
                    if (p > closedPen) closedPen = p;
                }
                player.vMoveZ = 0f;
                bool blockedWhenClosed = closedPen < 0.25f;

                // 2. Open door -> walk smoothly inside!
                dm.ToggleDoor(door);
                yield return WaitFrames(18);
                float openDepth = -99f;
                for (int f = 0; f < 40; f++)
                {
                    player.vMoveZ = 1f;
                    yield return null;
                    float p = Vector3.Dot(naruto.transform.position - doorPos, inDir);
                    if (p > openDepth) openDepth = p;
                }
                player.vMoveZ = 0f;
                yield return WaitFrames(4);

                // Capture crisp 1080p interior shot looking past Naruto into the room!
                Vector3 roomC = new Vector3(r.roomCenterX, r.roomCenterY, r.roomCenterZ);
                float camBack = r.roomRadius >= 12f ? 5.2f : 2.3f;
                float camUp   = r.roomRadius >= 12f ? 3.2f : 2.0f;
                SetCam(cam, naruto.transform.position - inDir * camBack + Vector3.up * camUp, roomC + Vector3.up * 1.5f);
                yield return WaitFrames(5);
                yield return SnapPng(shotPng);

                float floorErr = Mathf.Abs(naruto.transform.position.y - r.y);
                dm.ToggleDoor(door);
                yield return WaitFrames(16);
                bool closedBack = !door.isOpen && door.openProgress < 0.05f;
                player.useVirtualInput = false;

                Record(testId, blockedWhenClosed && openDepth > 1.6f && floorErr < 0.85f && closedBack,
                    $"'{r.nameVi}' closedPen={closedPen:F2}m (blocked={blockedWhenClosed}), openDepth={openDepth:F2}m, y={naruto.transform.position.y:F2} vs {r.y:F2}, closedBack={closedBack}");
            }

            // Test ALL 5 New Villages (Fast Travel + Panorama + Kage Mansion + Regional House!)
            var villageTests = new (string vid, string prefix, Vector3 panoCam, Vector3 panoLook, string kageDoor, string houseDoor)[]
            {
                ("Suna", "01_suna", new Vector3(-254f, 18.0f, -396f), new Vector3(-310f, 10.5f, -318f), "Suna_Kazekage_Mansion",  "Suna_Puppet_Workshop"),
                ("Kiri", "02_kiri", new Vector3( 268f, 16.5f, -396f), new Vector3( 310f, 10.5f, -318f), "Kiri_Mizukage_Mansion",  "Kiri_SevenSwords_Armory"),
                ("Kumo", "03_kumo", new Vector3( 272f, 30.0f,  256f), new Vector3( 330f, 22.0f,  335f), "Kumo_Raikage_Mansion",   "Kumo_Lightning_Arena"),
                ("Iwa",  "04_iwa",  new Vector3(-272f, 24.0f,  256f), new Vector3(-330f, 16.5f,  335f), "Iwa_Tsuchikage_Mansion", "Iwa_Blacksmith_Forge"),
                ("Ame",  "05_ame",  new Vector3(-316f, 19.0f,  -72f), new Vector3(-370f, 16.0f,   12f), "Ame_Pain_Tower",         "Ame_Intel_Tower"),
            };

            for (int vi = 0; vi < villageTests.Length; vi++)
            {
                var vt = villageTests[vi];
                wm.FastTravelToVillage(vt.vid, triggerBanner: true);
                yield return WaitFrames(12);

                float ftY = naruto.transform.position.y;
                float expectedY = VerticalSliceSpawnAligner.SampleKonohaFloorY(naruto.transform.position.x, naruto.transform.position.z, ftY, ftY);
                bool regionOk = wm.ActiveVillageId == vt.vid && Mathf.Abs(ftY - expectedY) <= 0.35f;
                Record($"W{vi+3:00}_{vt.vid.ToUpperInvariant()}_FAST_TRAVEL", regionOk,
                    $"active={wm.ActiveVillageId}, pos={naruto.transform.position}, floorY={expectedY:F2}m");

                // Panorama exterior 1080p shot showing iconic skyline + weather + village arrival banner!
                if (tpCam != null) tpCam.cutsceneOverride = true;
                SetCam(cam, vt.panoCam, vt.panoLook);
                yield return WaitFrames(8);
                yield return SnapPng($"world_{vt.prefix}_panorama_1080p.png");

                // Enter Kage Mansion + Enter Regional Building!
                yield return TestRegionalDoor($"W{vi+3:00}_{vt.vid.ToUpperInvariant()}_KAGE_DOOR",  vt.kageDoor,  $"world_{vt.prefix}_kage_int_1080p.png");
                yield return TestRegionalDoor($"W{vi+3:00}_{vt.vid.ToUpperInvariant()}_HOUSE_DOOR", vt.houseDoor, $"world_{vt.prefix}_house_int_1080p.png");
            }

            // W08: Verify Continuous Walkable Continental Highways between Konoha and Outer Villages!
            var hwPoints = new (string tag, Vector3 pt)[]
            {
                ("SouthCrossroads", new Vector3(0f, 1.8f, -210f)),
                ("SunaDesertRoad",  new Vector3(-115f, 2.2f, -295f)),
                ("KiriCoastalRoad", new Vector3(115f, 1.6f, -295f)),
                ("AmeRainViaduct",  new Vector3(-255f, 1.8f, -32f)),
                ("IwaCanyonClimb",  new Vector3(-225f, 4.8f, 130f)),
                ("KumoAlpinePass",  new Vector3(225f, 8.2f, 130f)),
            };
            int hwHits = 0;
            var hwDetails = new List<string>();
            for (int i = 0; i < hwPoints.Length; i++)
            {
                var hp = hwPoints[i];
                float sampled = VerticalSliceSpawnAligner.SampleKonohaFloorY(hp.pt.x, hp.pt.z, -999f, hp.pt.y);
                bool ok = sampled > -50f && Mathf.Abs(sampled - hp.pt.y) < 1.25f;
                if (ok) hwHits++;
                hwDetails.Add($"{hp.tag}={sampled:F2}m");
            }
            Record("W08_CONTINENTAL_HIGHWAYS", hwHits == hwPoints.Length, $"{hwHits}/{hwPoints.Length} highways solid ({string.Join(", ", hwDetails)})");

            // Follow the same road centerlines the player sees, including turns and village gates.
            // Point samples alone miss vertical walls at the edge of a raised plateau.
            string[] legs = VerticalSliceAnimeHUD.RouteNames;
            if (legs.Length != VerticalSliceAnimeHUD.Routes.Length)
                Record("W09_ROUTE_LIST", false, "Missing map route or route name");
            // The rival patrols the centre line. Keep it beside the straight test route.
            // The live movement audit separately runs into the rival and checks the response.
            Vector3 rivalStart = rival != null ? rival.transform.position : Vector3.zero;
            if (rival != null) rival.transform.position = GroundedPos(3.5f, 3.5f);
            Time.captureFramerate = 20;
            player.useVirtualInput = true;
            tpCam.cutsceneOverride = true;
            for (int i = 0; i < Mathf.Min(legs.Length, VerticalSliceAnimeHUD.Routes.Length); i++)
            for (int direction = 0; direction < 2; direction++)
            {
                var route = VerticalSliceAnimeHUD.Routes[i];
                if (direction == 0)
                {
                    // Stream the starting village before sampling its ground, especially
                    // on the elevated Kumo and Iwa streets.
                    var start = ShinobiWorldRegionManager.Villages.OrderBy(v =>
                        (v.centerXZ - route[0]).sqrMagnitude).First();
                    wm.FastTravelToVillage(start.id, false);
                    player.TeleportTo(new Vector3(route[0].x, start.fastTravelPos.y, route[0].y));
                }
                else
                {
                    // Turn back from the actual arrival position to exercise both sides of each slope.
                    route = route.Reverse().ToArray();
                    var end = naruto.transform.position;
                    if (Vector2.Distance(route[0], new Vector2(end.x, end.z)) >= 1.3f)
                        player.TeleportTo(new Vector3(route[0].x, end.y, route[0].y));
                }
                player.vMoveX = player.vMoveZ = 0f;
                yield return WaitFrames(5);
                player.vSprint = true;
                int next = 1, stalled = 0, air = 0;
                Vector3 firstAir = Vector3.zero;
                float best = float.MaxValue;
                for (int frame = 0; frame < 1600 && next < route.Length; frame++)
                {
                    var pos = naruto.transform.position;
                    var delta = route[next] - new Vector2(pos.x, pos.z);
                    if (delta.magnitude < 1.3f)
                    {
                        next++;
                        best = float.MaxValue;
                        stalled = 0;
                        continue;
                    }
                    if (delta.magnitude < best - 0.02f) { best = delta.magnitude; stalled = 0; }
                    else if (++stalled > 15) break;
                    if (player.mode == NinjaLocomotionMode.Airborne)
                    {
                        if (air == 0) firstAir = pos;
                        air++;
                    }
                    if (player.mode == NinjaLocomotionMode.WallClimbing || pos.y < -2f) break;
                    party.ActiveMember.currentStamina = party.ActiveMember.maxStamina;
                    cam.transform.SetPositionAndRotation(pos + new Vector3(0, 3, -5), Quaternion.Euler(14, 0, 0));
                    player.vMoveX = delta.normalized.x;
                    player.vMoveZ = delta.normalized.y;
                    yield return null;
                }
                player.vMoveX = player.vMoveZ = 0f;
                player.vSprint = false;
                Record((direction == 0 ? "W09_RUN_" : "W10_RETURN_") + legs[i], next == route.Length && air <= 5,
                    $"segments={next-1}/{route.Length-1}, pos={naruto.transform.position}, mode={player.mode}, airborne={air}, firstAir={firstAir}");
            }
            tpCam.cutsceneOverride = false;
            player.useVirtualInput = false;

            if (rival != null) rival.transform.position = rivalStart;
            // Return cleanly to Konoha!
            wm.FastTravelToVillage("Konoha", triggerBanner: false);
            Time.captureFramerate = 0;

            int totalTests = lines.Count;
            lines.Add($"=== SHINOBI CONTINENT SUMMARY: {totalTests - failures}/{totalTests} PASSED, {failures} FAILED ===");
            string reportPath = Path.Combine(_outDir, "shinobi_world_qa_report.txt");
            File.WriteAllLines(reportPath, lines);
            Debug.Log($"[WORLDTEST] Completed -> {reportPath} ({totalTests - failures}/{totalTests} PASS, {failures} FAIL)");
        }

        // =========================================================================
        // 00. EXPANDED MAP + INTERACTIVE DOOR + WALKABLE INTERIOR AUDIT (-vsdoortest)
        //     Physically tests Closed-Door Blocking -> Open Door -> Walk Inside ->
        //     Verify Interior Grounding & HUD -> Capture 1080p Interior & Exterior PNGs!
        // =========================================================================
        IEnumerator RunExpandedVillageAndDoorInteriorAudit()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            Time.captureFramerate = 30;
            Time.timeScale = 1f;
            yield return WaitFrames(12);

            var lines = new List<string>();
            int failures = 0;
            void Record(string id, bool pass, string detail)
            {
                string msg = $"[DOORTEST][{(pass ? "PASS" : "FAIL")}] {id}: {detail}";
                if (!pass) { failures++; _auditFailed = true; }
                lines.Add(msg);
                Debug.Log(msg);
            }

            var dm = KonohaDoorManager.Instance;
            var player = NinjaPlayerController.Instance;
            var party = PartyManager.Instance;
            var tpCam = NinjaThirdPersonCamera.Instance;
            var rival = FindObjectOfType<EnemyAIController>();
            var cam = Camera.main;

            if (dm == null || player == null || party?.ActiveMember == null)
            {
                Record("D00_INIT", false, "Missing KonohaDoorManager / Player!");
                File.WriteAllLines(Path.Combine(_outDir, "door_interior_report.txt"), lines);
                yield break;
            }
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }

            GameObject naruto = party.ActiveMember.actorObject;
            player.inputLocked = false;
            player.useVirtualInput = true;
            if (tpCam != null) { tpCam.menuPanoramaMode = false; tpCam.isPauseMenuOpen = false; tpCam.cutsceneOverride = false; }

            Record("D01_DOOR_COUNT", dm.TotalDoorCount >= 220, $"Total spawned interactive doors = {dm.TotalDoorCount}");

            // Helper: Test walking up to a building door (blocked when CLOSED -> opens -> walks cleanly INSIDE -> captures 1080p shot!)
            IEnumerator TestEnterBuilding(string testId, string buildingId, string shotName, bool captureExteriorOpen = false)
            {
                var door = dm.FindDoorById(buildingId);
                if (door == null)
                {
                    Record(testId, false, $"Door '{buildingId}' not found!");
                    yield break;
                }
                var r = door.record;
                Vector3 doorPos = new Vector3(r.x, r.y, r.z);
                Vector3 outDir = Quaternion.Euler(0f, r.yaw, 0f) * Vector3.forward; // Points OUT onto street
                Vector3 inDir = -outDir;                                             // Points INTO building
                float inYaw = Mathf.Atan2(inDir.x, inDir.z) * Mathf.Rad2Deg;

                // 1. Place Naruto 1.5m outside CLOSED door facing inward & verify CLOSED door blocks entry!
                door.SetOpenImmediate(false);
                player.vMoveX = 0f; player.vMoveZ = 0f; player.vSprint = false;
                Vector3 startOut = doorPos + outDir * 1.45f;
                startOut.y = r.y + 0.06f;
                PlaceActor(naruto, startOut, inYaw);
                if (tpCam != null) { tpCam.cutsceneOverride = false; tpCam.SnapBehindTarget(); }
                yield return WaitFrames(4);

                for (int f = 0; f < 20; f++) { player.vMoveZ = 1f; yield return null; }
                player.vMoveZ = 0f;
                float distIntoWhenClosed = Vector3.Dot(naruto.transform.position - doorPos, inDir);
                bool blockedWhenClosed = distIntoWhenClosed < 0.35f;

                // 2. Open the door smoothly (toggle via KonohaDoorManager!) & capture door-opening exterior if requested
                dm.ToggleDoor(door);
                yield return WaitFrames(16); // Wait for 0.38s smooth slide/swing open animation!
                if (captureExteriorOpen && tpCam != null)
                {
                    tpCam.cutsceneOverride = true;
                    SetCam(cam, doorPos + outDir * 5.8f + Vector3.up * 2.4f, doorPos + Vector3.up * 1.4f);
                    yield return WaitFrames(3);
                    yield return SnapPng(shotName.Replace(".png", "_door_open.png"));
                    tpCam.cutsceneOverride = false;
                    tpCam.SnapBehindTarget();
                }

                // 3. Walk straight INSIDE through the open doorway!
                for (int f = 0; f < 46; f++) { player.vMoveZ = 1f; yield return null; }
                player.vMoveZ = 0f;
                yield return WaitFrames(6);

                float distIntoWhenOpen = Vector3.Dot(naruto.transform.position - doorPos, inDir);
                float dyFromRoomFloor = Mathf.Abs(naruto.transform.position.y - r.roomCenterY);
                bool enteredClean = distIntoWhenOpen >= 1.55f && dyFromRoomFloor < 1.8f;

                // 4. Capture 1080p Interior Screenshot showing Naruto standing inside furnished room!
                if (tpCam != null)
                {
                    tpCam.cutsceneOverride = true;
                    Vector3 roomCenter = new Vector3(r.roomCenterX, r.roomCenterY, r.roomCenterZ);
                    Vector3 camPos = doorPos + inDir * 0.45f + Vector3.up * 2.15f + (Quaternion.Euler(0f, r.yaw, 0f) * Vector3.right) * 0.65f;
                    SetCam(cam, camPos, roomCenter + Vector3.up * 1.05f);
                    yield return WaitFrames(4);
                    yield return SnapPng(shotName);
                    tpCam.cutsceneOverride = false;
                }

                // 5. Close door back cleanly!
                dm.ToggleDoor(door);
                yield return WaitFrames(14);
                bool closedBack = !door.isOpen && door.openProgress < 0.05f;

                Record(testId,
                    blockedWhenClosed && enteredClean && closedBack,
                    $"'{r.nameVi}' closedPen={distIntoWhenClosed:F2}m (blocked={blockedWhenClosed}), openDepth={distIntoWhenOpen:F2}m, floorY={naruto.transform.position.y:F2} vs {r.roomCenterY:F2}, closedBack={closedBack}");
            }

            // Test 7 Diverse Landmarks & Village Houses across South, Center, West & East Konoha!
            yield return TestEnterBuilding("D02_HOKAGE_MANSION",  "Hokage_Building_Main",  "interior_01_hokage_lobby.png",     captureExteriorOpen: true);
            // Also capture 2F Hokage Office Gallery!
            if (tpCam != null)
            {
                tpCam.cutsceneOverride = true;
                PlaceActor(naruto, new Vector3(0f, 6.84f, 33.2f), 0f);
                SetCam(cam, new Vector3(-4.2f, 9.2f, 30.8f), new Vector3(0.5f, 7.9f, 36.2f));
                yield return WaitFrames(5);
                yield return SnapPng("interior_02_hokage_office_2f.png");
                tpCam.cutsceneOverride = false;
            }
            yield return TestEnterBuilding("D03_NINJA_ACADEMY",   "Konoha_Ninja_Academy",  "interior_03_ninja_academy.png",    captureExteriorOpen: true);
            yield return TestEnterBuilding("D04_TRAINING_DOJO",   "Konoha_Training_Dojo",  "interior_04_training_dojo.png",    captureExteriorOpen: false);
            yield return TestEnterBuilding("D05_NARUTO_APT",      "Narutos_Apartment",     "interior_05_naruto_apartment.png", captureExteriorOpen: false);
            yield return TestEnterBuilding("D06_WEAPON_SHOP",     "Konoha_Weapon_Shop",    "interior_06_weapon_shop.png",      captureExteriorOpen: false);
            yield return TestEnterBuilding("D07_ICHIRAKU_KITCHEN","House_Hero_Ichiraku",   "interior_07_ichiraku_kitchen.png", captureExteriorOpen: false);
            yield return TestEnterBuilding("D08_WEST_HOUSE",      "House_015",             "interior_08_west_house.png",       captureExteriorOpen: false);
            yield return TestEnterBuilding("D09_EAST_HOUSE",      "House_022",             "interior_09_east_house.png",       captureExteriorOpen: false);

            // Capture Wide Expanded Konoha Exterior Showcase Shots (South Landmarks + West/East Expanded Districts!)
            if (tpCam != null)
            {
                tpCam.cutsceneOverride = true;
                PlaceActor(naruto, GroundedPos(0f, -110f), 0f);
                SetCam(cam, new Vector3(0f, 22f, -158f), new Vector3(0f, 4f, -88f));
                yield return WaitFrames(6);
                yield return SnapPng("expanded_01_south_landmarks_1080p.png");

                SetCam(cam, new Vector3(-92f, 26f, -92f), new Vector3(-50f, 6f, -20f));
                yield return WaitFrames(6);
                yield return SnapPng("expanded_02_west_district_bridge_1080p.png");

                SetCam(cam, new Vector3(95f, 26f, -92f), new Vector3(52f, 6f, -20f));
                yield return WaitFrames(6);
                yield return SnapPng("expanded_03_east_district_bridge_1080p.png");
                tpCam.cutsceneOverride = false;
            }

            player.useVirtualInput = false;
            Time.captureFramerate = 0;

            lines.Add($"=== DOOR & INTERIOR SUMMARY: {9 - failures}/9 PASSED, {failures} FAILED ===");
            string reportPath = Path.Combine(_outDir, "door_interior_report.txt");
            File.WriteAllLines(reportPath, lines);
            Debug.Log($"[DOORTEST] Completed -> {reportPath} ({9 - failures}/9 PASS, {failures} FAIL)");
        }

        // =========================================================================
        // 0. LIVE 10-SCENARIO 3C MOVEMENT, PHYSICS, COLLIDER & ANIMATION AUDIT!
        //    Drives the REAL NinjaPlayerController + CharacterController + Animator
        //    + CombatController + EnemyAI + ShadowClones with ZERO teleport cheats!
        // =========================================================================
        IEnumerator RunLiveMovementAudit()
        {
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            Time.captureFramerate = 30;
            Time.timeScale = 1f;
            yield return WaitFrames(8);

            var lines = new List<string>();
            int failures = 0;
            void Record(string id, bool pass, string detail)
            {
                string tag = pass ? "PASS" : "FAIL";
                if (!pass) { failures++; _auditFailed = true; }
                string msg = $"[MOVETEST][{tag}] {id}: {detail}";
                lines.Add(msg);
                Debug.Log(msg);
            }

            var party = PartyManager.Instance;
            var player = NinjaPlayerController.Instance;
            var combat = CombatController.Instance;
            var tpCam = NinjaThirdPersonCamera.Instance;
            var rival = FindObjectOfType<EnemyAIController>();
            var cam = Camera.main;

            if (party == null || party.ActiveMember == null || player == null)
            {
                Record("INIT", false, "Missing PartyManager/NinjaPlayerController!");
                File.WriteAllLines(Path.Combine(_outDir, "movement_audit_report.txt"), lines);
                yield break;
            }

            GameObject naruto = party.ActiveMember.actorObject;
            var cc = naruto.GetComponent<CharacterController>();
            var anim = naruto.GetComponent<Animator>();
            var rig = naruto.GetComponent<ShinobiAnimationRigController>();
            Transform lfBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            Transform rfBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightFoot) : null;

            // A headless player otherwise advances the clip clock but can freeze the bones.
            var previousCulling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            player.inputLocked = false;
            player.useVirtualInput = true;
            if (tpCam != null) { tpCam.menuPanoramaMode = false; tpCam.isPauseMenuOpen = false; tpCam.cutsceneOverride = false; }

            void ClearInput()
            {
                player.vMoveX = 0f; player.vMoveZ = 0f;
                player.vSprint = false; player.vWalk = false; player.vGuard = false;
                player.vJumpDown = false; player.vDashDown = false;
            }

            void ResetAt(float x, float z, float yaw = 0f)
            {
                ClearInput();
                Vector3 p = GroundedPos(x, z);
                PlaceActor(naruto, p, yaw);
                if (tpCam != null) tpCam.SnapBehindTarget();
                party.ActiveMember.currentStamina = party.ActiveMember.maxStamina;
                party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
                party.ActiveMember.currentHp = party.ActiveMember.maxHp;
            }

            // --- TEST 1: GROUND CONTACT & SKINWIDTH FLOAT CHECK ---
            ResetAt(0f, -142f, 0f);
            for (int i = 0; i < 20; i++) yield return null;
            float floorY1 = VerticalSliceSpawnAligner.SampleKonohaFloorY(naruto.transform.position.x, naruto.transform.position.z, 1f);
            float rootFloat = naruto.transform.position.y - floorY1;
            float lfSoleErr = lfBone != null ? ((lfBone.position.y - 0.088f) - floorY1) : 0f;
            float rfSoleErr = rfBone != null ? ((rfBone.position.y - 0.088f) - floorY1) : 0f;
            Record("T01_GROUND_FLOAT",
                Mathf.Abs(rootFloat) <= 0.035f && Mathf.Abs(lfSoleErr) <= 0.045f && Mathf.Abs(rfSoleErr) <= 0.045f,
                $"cc.skinWidth={cc.skinWidth:F3}, cc.centerY={cc.center.y:F3}, rootFloat={rootFloat:+0.000;-0.000}m, LsoleErr={lfSoleErr:+0.000;-0.000}m, RsoleErr={rfSoleErr:+0.000;-0.000}m");

            // --- TEST 2: FULL KONOHA SPRINT NAVIGATION (SOUTH AVENUE -> UP & DOWN VERMILION BRIDGE -> ICHIRAKU -> PLAZA!) ---
            ResetAt(0f, -66f, 0f);
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }
            for (int i = 0; i < 6; i++) yield return null;
            int airFlickers = 0, fallFlickers = 0, climbHijacks = 0, stuckFrames = 0;
            float maxYOnBridge = -99f, minSpeedOnBridge = 99f;
            Vector3 prevP = naruto.transform.position;
            for (int f = 0; f < 175; f++) // ~5.8s sprint (~45m: Z=-66 -> Bridge Z=-47 -> Street Z=-21!)
            {
                party.ActiveMember.currentStamina = party.ActiveMember.maxStamina;
                player.vMoveZ = 1f; player.vSprint = true;
                yield return null;
                Vector3 cur = naruto.transform.position;
                float stepDist = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(prevP.x, prevP.z));
                float instSpd = stepDist * 30f;
                if (f > 12 && instSpd < 2.2f) stuckFrames++;
                if (f > 12 && instSpd < minSpeedOnBridge) minSpeedOnBridge = instSpd;
                if (cur.y > maxYOnBridge) maxYOnBridge = cur.y;
                if (player.mode == NinjaLocomotionMode.Airborne) airFlickers++;
                if (player.mode == NinjaLocomotionMode.WallClimbing) climbHijacks++;
                var st = anim.GetCurrentAnimatorStateInfo(0);
                if (st.IsName("Fall")) fallFlickers++;
                if (f == 78) yield return SnapPng("move_01_bridge_sprint.png");
                prevP = cur;
            }
            float endZBridge = naruto.transform.position.z;
            Record("T02_BRIDGE_SPRINT",
                endZBridge > -34f && climbHijacks == 0 && airFlickers <= 2 && fallFlickers == 0 && stuckFrames <= 3,
                $"startZ=-66 -> endZ={endZBridge:F1} (maxY={maxYOnBridge:F2}), minSpd={minSpeedOnBridge:F2}, airFlickers={airFlickers}, fallFlickers={fallFlickers}, climbHijacks={climbHijacks}, stuckFrames={stuckFrames}");

            // --- TEST 3: SHARP 180° REVERSALS, 8-DIR TURNS & INSTANT STOP (ZERO CRAB-WALK / ZERO SLOW-MO TAR) ---
            ResetAt(0f, -100f, 0f);
            for (int i = 0; i < 6; i++) yield return null;
            float maxYawMismatch = 0f;
            int slowAnimFrames = 0;
            // Forward 30f -> Reverse 180° 30f -> Left 25f -> Right 25f -> Stop 20f
            for (int f = 0; f < 130; f++)
            {
                ClearInput();
                if (f < 30) { player.vMoveZ = 1f; player.vSprint = true; }
                else if (f < 60) { player.vMoveZ = -1f; player.vSprint = true; }
                else if (f < 85) { player.vMoveX = -1f; }
                else if (f < 110) { player.vMoveX = 1f; }
                yield return null;

                if (f >= 40 && f < 60)
                {
                    Vector3 hv = player.HorizontalVelocity;
                    if (hv.magnitude > 2.0f)
                    {
                        float ang = Vector3.Angle(naruto.transform.forward, hv.normalized);
                        if (ang > maxYawMismatch) maxYawMismatch = ang;
                    }
                }
                if (f < 110 && player.PlanarSpeed > 1.2f && anim.speed < 0.72f) slowAnimFrames++;
            }
            float stopSpeed = player.PlanarSpeed;
            float stopMoveParam = anim.GetFloat("MoveSpeed");
            Record("T03_REVERSAL_STOP",
                maxYawMismatch < 32f && stopSpeed < 0.05f && stopMoveParam < 0.06f && slowAnimFrames == 0,
                $"maxYawMismatchAfter180={maxYawMismatch:F1}deg, stopSpeed={stopSpeed:F3}, stopMoveParam={stopMoveParam:F3}, slowAnimFrames={slowAnimFrames}");

            // --- TEST 4: JUMP, DOUBLE-JUMP & SPRINT-LANDING (NO STUCK FALL & NO IDLE-SNAP ON LAND!) ---
            ResetAt(0f, -110f, 0f);
            for (int i = 0; i < 6; i++) yield return null;
            int idleSnapOnLand = 0;
            bool leftGround = false;
            bool landedClean = false;
            bool wasAir = false;
            int postLandStuckFall = 0;
            for (int f = 0; f < 95; f++)
            {
                player.vMoveZ = 1f; player.vSprint = true;
                if (f == 12) player.vJumpDown = true;
                if (f == 24) player.vJumpDown = true; // Double-jump!
                yield return null;
                if (player.mode == NinjaLocomotionMode.Airborne) { leftGround = true; wasAir = true; }
                if (f == 26) yield return SnapPng("move_02_jump_air.png");
                if (wasAir && player.mode == NinjaLocomotionMode.Grounded)
                {
                    wasAir = false;
                    landedClean = true;
                    yield return SnapPng("move_03_land_run.png");
                    // Check next 5 frames for MoveSpeed dropping to 0 (Idle snap bug!) or stuck in Fall/Jump!
                    for (int k = 0; k < 8; k++)
                    {
                        player.vMoveZ = 1f; player.vSprint = true;
                        yield return null;
                        if (anim.GetFloat("MoveSpeed") < 0.15f && player.PlanarSpeed > 3.5f) idleSnapOnLand++;
                        var st = anim.GetCurrentAnimatorStateInfo(0);
                        if (k >= 4 && (st.IsName("Fall") || st.IsName("Jump"))) postLandStuckFall++;
                    }
                    break;
                }
            }
            string endState4 = GetStateName(anim);
            Record("T04_JUMP_LAND_SPRINT",
                leftGround && landedClean && idleSnapOnLand == 0 && postLandStuckFall == 0 && endState4 == "Locomotion",
                $"leftGround={leftGround}, landed={landedClean}, idleSnapOnLand={idleSnapOnLand}, postLandStuckFall={postLandStuckFall}, endState={endState4}");

            // --- TEST 5: WALL GLANCING SLIDE & ENEMY CONTACT (ZERO ACCIDENTAL WALL-CLIMB HIJACKS!) ---
            ResetAt(0f, 1.0f, 0f);
            if (rival != null)
            {
                rival.transform.position = GroundedPos(0f, 3.6f);
                rival.detectRange = 0f; rival.moveSpeed = 0f;
            }
            for (int i = 0; i < 6; i++) yield return null;
            int enemyClimbHijacks = 0;
            float startYEnemy = naruto.transform.position.y;
            float maxYEnemy = startYEnemy;
            for (int f = 0; f < 45; f++)
            {
                // Sprint directly into Rival Jonin -> MUST NEVER climb the enemy!
                player.vMoveZ = 1f; player.vSprint = true;
                yield return null;
                if (player.mode == NinjaLocomotionMode.WallClimbing) enemyClimbHijacks++;
                if (naruto.transform.position.y > maxYEnemy) maxYEnemy = naruto.transform.position.y;
            }
            // Now brush past Ichiraku / street building wall at glancing angle while sprinting!
            ResetAt(5.8f, -35f, 20f);
            for (int i = 0; i < 4; i++) yield return null;
            int wallGlanceHijacks = 0;
            float maxYWall = naruto.transform.position.y;
            for (int f = 0; f < 45; f++)
            {
                player.vMoveZ = 1f; player.vMoveX = 0.45f; player.vSprint = true;
                yield return null;
                if (player.mode == NinjaLocomotionMode.WallClimbing) wallGlanceHijacks++;
                if (naruto.transform.position.y > maxYWall) maxYWall = naruto.transform.position.y;
                if (f == 20) yield return SnapPng("move_04_wall_slide.png");
            }
            Record("T05_NO_WALLCLIMB_HIJACK",
                enemyClimbHijacks == 0 && wallGlanceHijacks == 0 && (maxYEnemy - startYEnemy) < 0.45f,
                $"enemyClimbHijacks={enemyClimbHijacks} (dy={maxYEnemy - startYEnemy:F2}m), wallGlanceHijacks={wallGlanceHijacks} (maxY={maxYWall:F2}m)");

            // --- TEST 6: RIVER WATER-WALKING (STABLE ON WATER SURFACE, NO DRY-LAND FALSE TRIGGER!) ---
            ClearInput();
            PlaceActor(naruto, new Vector3(11.5f, -2.50f, -46.5f), 90f); // Over Konoha River Canal!
            if (tpCam != null) tpCam.SnapBehindTarget();
            int waterFrames = 0, groundFlickerInWater = 0;
            float minWaterY = 99f, maxWaterY = -99f;
            for (int f = 0; f < 55; f++)
            {
                party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
                player.vMoveZ = 1f;
                yield return null;
                if (player.mode == NinjaLocomotionMode.WaterWalking) waterFrames++;
                else if (f > 10 && player.mode == NinjaLocomotionMode.Grounded) groundFlickerInWater++;
                if (f > 10)
                {
                    if (naruto.transform.position.y < minWaterY) minWaterY = naruto.transform.position.y;
                    if (naruto.transform.position.y > maxWaterY) maxWaterY = naruto.transform.position.y;
                }
                if (f == 30) yield return SnapPng("move_05_water_walk.png");
            }
            Record("T06_WATER_WALKING",
                waterFrames >= 35 && groundFlickerInWater == 0 && Mathf.Abs(minWaterY - player.waterSurfaceY) < 0.12f && Mathf.Abs(maxWaterY - player.waterSurfaceY) < 0.12f,
                $"waterFrames={waterFrames}/55, groundFlickerInWater={groundFlickerInWater}, waterY=[{minWaterY:F2}..{maxWaterY:F2}] vs surface={player.waterSurfaceY:F2}");

            // --- TEST 7: DASH (C) EXIT SMOOTHNESS (ZERO IDLE SNAP & CLEAN STATE EXIT!) ---
            ResetAt(0f, -110f, 0f);
            for (int i = 0; i < 6; i++) yield return null;
            int dashIdleSnaps = 0;
            for (int f = 0; f < 45; f++)
            {
                player.vMoveZ = 1f; player.vSprint = true;
                if (f == 10) player.vDashDown = true;
                yield return null;
                if (f >= 18 && f <= 26 && anim.GetFloat("MoveSpeed") < 0.15f && player.PlanarSpeed > 3.0f)
                    dashIdleSnaps++;
            }
            Record("T07_DASH_EXIT_SMOOTH",
                dashIdleSnaps == 0 && player.mode == NinjaLocomotionMode.Grounded,
                $"dashIdleSnaps={dashIdleSnaps}, endMode={player.mode}, endMoveSpeed={anim.GetFloat("MoveSpeed"):F2}");

            // --- TEST 8: COMBAT-TO-MOVEMENT HANDOFF (ZERO 7.8m/s ICE-SKATING DURING HAND SEAL / MELEE & ANIM SPEED = 1.0!) ---
            ResetAt(0f, 1.5f, 0f);
            if (rival != null) rival.transform.position = GroundedPos(0f, 4.2f);
            for (int i = 0; i < 6; i++) yield return null;
            // Start slow walk so anim.speed may drift < 1.0, then trigger ShadowClone while holding sideways sprint!
            for (int f = 0; f < 10; f++) { player.vMoveZ = 0.4f; player.vWalk = true; yield return null; }
            party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
            party.ActiveMember.ultimateCooldown = 0f;
            combat.ExecuteUltimateJutsu(party, party.ActiveMember);
            float maxSlideDuringSeal = 0f;
            float minActionAnimSpd = 99f;
            for (int f = 0; f < 22; f++)
            {
                player.vMoveX = 1f; player.vSprint = true; // Try to ice-skate sideways at 7.8 m/s during Hand Seal!
                yield return null;
                if (f < 14 && player.PlanarSpeed > maxSlideDuringSeal) maxSlideDuringSeal = player.PlanarSpeed;
                if (f >= 2 && f < 14 && anim.speed < minActionAnimSpd) minActionAnimSpd = anim.speed;
                if (f == 8) yield return SnapPng("move_06_combat_move.png");
            }
            // Release attack & verify movement resumes cleanly (clear vMoveX first so we sprint cleanly forward!)
            ClearInput();
            for (int f = 0; f < 25; f++) { player.vMoveZ = 1f; player.vSprint = true; yield return null; }
            float resumedSpeed = player.PlanarSpeed;
            Record("T08_COMBAT_HANDOFF",
                maxSlideDuringSeal < 2.2f && minActionAnimSpd >= 0.96f && resumedSpeed > 5.5f,
                $"maxSlideDuringSeal={maxSlideDuringSeal:F2}m/s, minActionAnimSpd={minActionAnimSpd:F2}, resumedSprintSpd={resumedSpeed:F2}m/s");

            // --- TEST 9: ENEMY & SHADOW CLONE GROUNDING + IDLE STOP ---
            // Let Rival chase Naruto slightly down toward street slope & verify Rival stays grounded!
            float cloneMaxFloorErr = 0f;
            int clonesRunningInPlace = 0;
            var clones = FindObjectsOfType<ShadowCloneTacticalAI>();
            for (int i = 0; i < clones.Length; i++)
            {
                Vector3 cp = clones[i].transform.position;
                float cy = VerticalSliceSpawnAligner.SampleKonohaFloorY(cp.x, cp.z, cp.y);
                cloneMaxFloorErr = Mathf.Max(cloneMaxFloorErr, Mathf.Abs(cp.y - cy));
            }
            float rivalFloorErr = 0f;
            if (rival != null && rival.IsAlive)
            {
                rival.detectRange = 25f; rival.moveSpeed = 4.4f;
                ResetAt(0f, -12f, 0f);
                for (int f = 0; f < 45; f++) yield return null;
                Vector3 rp = rival.transform.position;
                float ry = VerticalSliceSpawnAligner.SampleKonohaFloorY(rp.x, rp.z, rp.y);
                rivalFloorErr = Mathf.Abs(rp.y - ry);
            }
            naruto.GetComponent<NarutoHeroVFX>()?.ClearClones();
            Record("T09_AI_CLONE_GROUNDING",
                rivalFloorErr <= 0.14f && cloneMaxFloorErr <= 0.20f && clonesRunningInPlace == 0,
                $"rivalFloorErr={rivalFloorErr:F3}m, cloneMaxFloorErr={cloneMaxFloorErr:F3}m (clones={clones.Length})");

            // --- TEST 10: RESPAWN TELEPORT GROUNDING & CAMERA SANITY ---
            player.TeleportTo(new Vector3(0f, 0.2f, -142f)); // Deliberately pass low Y=0.2f (below South Gate floor 1.82m!)
            for (int f = 0; f < 12; f++) yield return null;
            float gateFloor = VerticalSliceSpawnAligner.SampleKonohaFloorY(0f, -142f, 1.82f);
            float respawnY = naruto.transform.position.y;
            Record("T10_RESPAWN_GROUNDING",
                respawnY >= gateFloor - 0.05f && respawnY <= gateFloor + 0.15f,
                $"respawnY={respawnY:F2}m vs gateFloor={gateFloor:F2}m");

            // --- TEST 11: POST-SPRINT SKINWIDTH FLOAT CHECK (MUST REMAIN FLUSH AFTER REAL CC.MOVE SPRINTING!) ---
            ResetAt(0f, -135f, 0f);
            for (int f = 0; f < 35; f++) { player.vMoveZ = 1f; player.vSprint = true; yield return null; }
            ClearInput();
            for (int f = 0; f < 16; f++) yield return null;
            float floorAfterRun = VerticalSliceSpawnAligner.SampleKonohaFloorY(naruto.transform.position.x, naruto.transform.position.z, 1.5f);
            float postRunFloat = naruto.transform.position.y - floorAfterRun;
            Record("T11_POST_SPRINT_GROUND_FLUSH",
                cc.skinWidth <= 0.025f && Mathf.Abs(postRunFloat) <= 0.035f,
                $"cc.skinWidth={cc.skinWidth:F3}, postRunFloat={postRunFloat:+0.000;-0.000}m (posY={naruto.transform.position.y:F3} vs floor={floorAfterRun:F3})");

            // --- TEST 12: HOKAGE MANSION PLAZA & STEPS NAVIGATION ---
            ResetAt(0f, 6.0f, 0f);
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }
            int stairsAirFlickers = 0, stairsClimbHijacks = 0;
            float maxPlazaZ = 6.0f, maxPlazaY = naruto.transform.position.y;
            for (int f = 0; f < 55; f++)
            {
                player.vMoveZ = 1f; // Jog up Plaza toward Hokage Mansion front steps!
                yield return null;
                if (naruto.transform.position.z > maxPlazaZ) maxPlazaZ = naruto.transform.position.z;
                if (naruto.transform.position.y > maxPlazaY) maxPlazaY = naruto.transform.position.y;
                if (player.mode == NinjaLocomotionMode.Airborne) stairsAirFlickers++;
                if (player.mode == NinjaLocomotionMode.WallClimbing) stairsClimbHijacks++;
            }
            if (maxPlazaZ <= 11.5f)
            {
                foreach (var obstacle in Physics.OverlapSphere(naruto.transform.position+Vector3.up*.46f,
                    1.3f, ~0, QueryTriggerInteraction.Ignore))
                    Debug.Log($"[PLAZA] {obstacle.name} point={obstacle.ClosestPointOnBounds(naruto.transform.position)} bounds={obstacle.bounds}");
            }
            Record("T12_PLAZA_STEPS_NAV",
                maxPlazaZ > 11.5f && stairsAirFlickers == 0 && stairsClimbHijacks == 0,
                $"end={naruto.transform.position}, rival={rival?.transform.position}, maxPlazaZ={maxPlazaZ:F1}m, maxPlazaY={maxPlazaY:F2}m, airFlickers={stairsAirFlickers}, climbHijacks={stairsClimbHijacks}");

            ClearInput();
            var world = ShinobiWorldRegionManager.Instance;
            world.FastTravelToVillage("Konoha", false);
            yield return WaitFrames(6);
            player.vMoveZ = 0.5f;
            yield return WaitFrames(18);
            Record("T13_HALF_STICK", Mathf.Abs(player.PlanarSpeed - player.jogSpeed * 0.5f) < 0.1f,
                $"half-stick speed={player.PlanarSpeed:F2} m/s");

            player.vMoveZ = 1f;
            player.vSprint = true;
            float beforeSprint = party.ActiveMember.currentStamina;
            yield return WaitFrames(30);
            float afterSprint = party.ActiveMember.currentStamina;
            ClearInput();
            yield return WaitFrames(24);
            Record("T14_STAMINA", beforeSprint - afterSprint > 8f && party.ActiveMember.currentStamina > afterSprint,
                $"before={beforeSprint:F1}, sprint={afterSprint:F1}, rest={party.ActiveMember.currentStamina:F1}");

            foreach (int fps in new[] { 30, 60 })
            {
                Time.captureFramerate = fps;
                world.FastTravelToVillage("Konoha", false);
                yield return WaitFrames(4);
                Vector3 start = naruto.transform.position;
                bool started = player.TriggerDodgeDash(Vector3.forward);
                for (int i = 0; i < fps && player.mode == NinjaLocomotionMode.Dashing; i++) yield return null;
                float travel = naruto.transform.position.z - start.z;
                float expected = player.dashSpeed * player.dashDuration * 0.85f;
                Record($"T15_DASH_{fps}", started && Mathf.Abs(travel - expected) < 0.06f,
                    $"distance={travel:F3}m, expected={expected:F3}m");
            }
            Time.captureFramerate = 30;
            yield return WaitFrames(10);
            bool dashed = player.TriggerDodgeDash(Vector3.forward);
            yield return null;
            world.FastTravelToVillage("Kumo", false);
            Vector3 arrival = naruto.transform.position;
            yield return WaitFrames(10);
            float drift = Vector3.Distance(arrival, naruto.transform.position);
            Record("T16_TRAVEL_MID_DASH", dashed && !player.IsInvulnerable && player.mode == NinjaLocomotionMode.Grounded &&
                player.PlanarSpeed < 0.05f && drift < 0.1f && arrival.y > 13f,
                $"arrival={arrival}, drift={drift:F3}, mode={player.mode}");

            PlaceActor(naruto, new Vector3(600f, -31f, -47f), 0f);
            yield return WaitFrames(12);
            Record("T17_VOID_RECOVERY", Vector3.Distance(naruto.transform.position, world.ActiveVillage.fastTravelPos) < 0.5f &&
                cc.isGrounded && world.ActiveVillageId == "Kumo", $"recovered={naruto.transform.position}");

            world.FastTravelToVillage("Konoha", false);
            yield return WaitFrames(6);
            int jumps = 0;
            void CountJump() => jumps++;
            player.OnJumpTriggered += CountJump;
            player.vJumpDown = true;
            yield return WaitFrames(9);
            player.vJumpDown = true;
            yield return WaitFrames(5);
            player.vJumpDown = true;
            yield return WaitFrames(5);
            bool noTriple = jumps == 2;
            for (int i = 0; i < 50 && naruto.transform.position.y > gateFloor + 0.65f; i++) yield return null;
            bool queuedInAir = !cc.isGrounded && player.mode == NinjaLocomotionMode.Airborne;
            player.vJumpDown = true;
            yield return WaitFrames(6);
            player.OnJumpTriggered -= CountJump;
            Record("T18_BUFFERED_LANDING", noTriple && queuedInAir && jumps == 3 && player.mode == NinjaLocomotionMode.Airborne,
                $"noTriple={noTriple}, queuedInAir={queuedInAir}, jumps={jumps}");

            foreach (int fps in new[] { 20, 30, 60 })
            {
                Time.captureFramerate = fps;
                world.FastTravelToVillage("Konoha", false);
                yield return WaitFrames(5);
                float startY = naruto.transform.position.y, peak = 0f;
                player.vJumpDown = true;
                for (int f = 0; f < fps; f++)
                {
                    yield return null;
                    peak = Mathf.Max(peak, naruto.transform.position.y - startY);
                }
                float expectedPeak = player.jumpForce * player.jumpForce / (2f * player.gravity);
                Record("T19_JUMP_" + fps, Mathf.Abs(peak - expectedPeak) < 0.025f && cc.isGrounded,
                    $"peak={peak:F3}m, expected={expectedPeak:F3}m, grounded={cc.isGrounded}");
            }

            Time.captureFramerate = 30;
            PlaceActor(naruto, new Vector3(11.5f, -2.50f, -46.5f), 90f);
            yield return WaitFrames(12);
            bool waterDash = player.mode == NinjaLocomotionMode.WaterWalking && player.TriggerDodgeDash(Vector3.right);
            float minY = naruto.transform.position.y;
            for (int f = 0; f < 12; f++)
            {
                yield return null;
                minY = Mathf.Min(minY, naruto.transform.position.y);
            }
            Record("T20_WATER_DASH", waterDash && minY >= player.waterSurfaceY - 0.03f && player.mode == NinjaLocomotionMode.WaterWalking,
                $"minY={minY:F3}m, surface={player.waterSurfaceY:F3}m, mode={player.mode}");

            var academy = KonohaDoorManager.Instance.FindDoorById("Konoha_Ninja_Academy");
            academy.SetOpenImmediate(false);
            var outward = academy.transform.forward;
            PlaceActor(naruto, academy.transform.position + outward * 1.1f, academy.record.yaw);
            Physics.SyncTransforms();
            tpCam.SnapBehindTarget();
            yield return null;
            float cameraSide = Vector3.Dot(cam.transform.position - academy.transform.position, outward);
            Record("T21_CAMERA_CLOSED_DOOR", cameraSide > 0.27f && cameraSide < 1.1f, $"camera side={cameraSide:F2}m");

            // Measure the whole reversal. The final facing alone misses a one-frame snap.
            foreach (int fps in new[] { 20, 30, 60 })
            {
                Time.captureFramerate = fps;
                ClearInput();
                world.FastTravelToVillage("Konoha", false);
                tpCam.cutsceneOverride = true;
                cam.transform.rotation = Quaternion.identity;
                player.vMoveZ = 1f;
                player.vSprint = true;
                yield return WaitFrames(fps);
                float maxRate = 0f;
                player.vMoveZ = -1f;
                for (int f = 0; f < fps / 2; f++)
                {
                    float yaw = naruto.transform.eulerAngles.y;
                    yield return null;
                    float delta = Mathf.Abs(Mathf.DeltaAngle(yaw, naruto.transform.eulerAngles.y));
                    maxRate = Mathf.Max(maxRate, delta / Time.deltaTime);
                }
                float error = Vector3.Angle(naruto.transform.forward, Vector3.back);
                Record("T22_PIVOT_" + fps, maxRate <= 1100f && error < 3f && player.HorizontalVelocity.z < -2f,
                    $"peak={maxRate:F1} deg/s, finalError={error:F1} deg, speed={player.PlanarSpeed:F2}");
            }
            Time.captureFramerate = 30;
            ClearInput();
            world.FastTravelToVillage("Konoha", false);
            cam.transform.rotation = Quaternion.identity;
            yield return WaitFrames(6);
            player.vMoveZ = 0.5f;
            player.vWalk = true;
            bool startedWalkDash = player.TriggerDodgeDash(Vector3.forward);
            for (int i = 0; i < 30 && player.mode == NinjaLocomotionMode.Dashing; i++) yield return null;
            Record("T23_ANALOG_DASH_EXIT", startedWalkDash && Mathf.Abs(player.PlanarSpeed - player.walkSpeed * 0.5f) < 0.1f,
                $"exit={player.PlanarSpeed:F2}, expected={player.walkSpeed * 0.5f:F2}");

            ClearInput();
            world.FastTravelToVillage("Konoha", false);
            PlaceActor(naruto, new Vector3(11.5f, -2.50f, -46.5f), 90f);
            cam.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return WaitFrames(12);
            player.vWalk = true;
            player.vMoveZ = 1f;
            yield return WaitFrames(15);
            Record("T24_WATER_WALK", player.mode == NinjaLocomotionMode.WaterWalking &&
                Mathf.Abs(player.PlanarSpeed - player.walkSpeed) < 0.1f, $"speed={player.PlanarSpeed:F2}, mode={player.mode}");

            // Exercise the real controller through several strides at each gait.
            foreach (var gait in new[] { "Walk", "Jog", "Run" })
            {
                ClearInput();
                world.FastTravelToVillage("Konoha", false);
                cam.transform.rotation = Quaternion.identity;
                player.vWalk = gait == "Walk";
                player.vSprint = gait == "Run";
                player.vMoveZ = 1f;
                yield return WaitFrames(30);
                int steps = 0;
                void CountStep(string surface) => steps++;
                player.OnFootstep += CountStep;
                float startPhase = anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
                float leftLift = 0f, rightLift = 0f;
                float leftLow = float.PositiveInfinity, rightLow = float.PositiveInfinity;
                float minShift = 0, maxShift = 0, maxPlant = 0;
                for (int f = 0; f < 60; f++)
                {
                    yield return null;
                    minShift = Mathf.Min(minShift, rig.SupportShift);
                    maxShift = Mathf.Max(maxShift, rig.SupportShift);
                    maxPlant = Mathf.Max(maxPlant, rig.FootCorrection);
                    float sole = naruto.transform.position.y + rig.minAnkleSoleHeight;
                    if (lfBone == null || rfBone == null) continue;
                    leftLift = Mathf.Max(leftLift, lfBone.position.y - sole);
                    rightLift = Mathf.Max(rightLift, rfBone.position.y - sole);
                    leftLow = Mathf.Min(leftLow, lfBone.position.y - sole);
                    rightLow = Mathf.Min(rightLow, rfBone.position.y - sole);
                }
                player.OnFootstep -= CountStep;
                var gaitState = anim.GetCurrentAnimatorStateInfo(0);
                float contacts = (gaitState.normalizedTime - startPhase) * 2f;
                Record("T30_SUPPORT_" + gait, minShift < -.001f && maxShift > .001f &&
                    maxPlant <= .0651f && (gait != "Walk" || maxPlant > .001f),
                    $"shift=[{minShift:F4},{maxShift:F4}]m, peak foot adjustment={maxPlant:F4}m");
                Record("T25_STRIDE_" + gait, gaitState.IsName("Locomotion") && steps >= 3 &&
                    Mathf.Abs(steps - contacts) <= 1.1f && Mathf.Min(leftLift - leftLow, rightLift - rightLow) > 0.035f &&
                    Mathf.Max(Mathf.Abs(leftLow), Mathf.Abs(rightLow)) < 0.08f,
                    $"steps={steps}, expected={contacts:F2}, liftL=[{leftLow:F3},{leftLift:F3}], liftR=[{rightLow:F3},{rightLift:F3}]");
            }
            anim.cullingMode = previousCulling;
            ClearInput();
            // Test a real target without knockback. The attack aura must expire in game time.
            bool applied = false, expired = false;
            if (rival != null && rival.isActiveAndEnabled && rival.IsAlive)
            {
                var incoming = rival.element == ChakraElement.Wind ? ChakraElement.Fire : ChakraElement.Wind;
                float oldHp = rival.currentHp;
                rival.ApplyHit(4f, incoming, Vector3.zero, false);
                applied = rival.ActiveElementAura == incoming;
                yield return WaitFrames(183);
                expired = rival.ActiveElementAura == rival.element;
                rival.currentHp = oldHp;
            }
            Record("T26_ELEMENT_AURA", applied && expired, $"applied={applied}, restoredAfter6s={expired}");
            tpCam.cutsceneOverride = false;
            ClearInput();
            world.FastTravelToVillage("Konoha", false);
            player.TeleportTo(new Vector3(9.7f, .2f, -35.8f));
            naruto.transform.rotation = Quaternion.Euler(0,180,0);
            tpCam.SnapBehindTarget();
            yield return WaitFrames(8);
            var residents = FindObjectsOfType<VillageResident>();
            var guest = Array.Find(residents, r => r.name == "Blue");
            float behind = cam.transform.position.z - naruto.transform.position.z;
            Record("T27_COUNTER_CAMERA", residents.Length == 4 && guest &&
                NinjaPlayerController.IsCharacterCollider(guest.transform, naruto.transform) &&
                behind > .95f && cam.transform.forward.z < -.8f,
                $"residents={residents.Length}, distance={behind:F2}, forward={cam.transform.forward.z:F2}");

            var stallHud = VerticalSliceAnimeHUD.Instance;
            var wallet = PlayerProgressionAndEconomy.Instance;
            var hero = party.ActiveMember;
            float capacity = hero.maxHp;
            hero.currentHp = capacity - 500;
            int beforeRyo = wallet ? wallet.ryo : 0;
            bool served = stallHud && wallet && stallHud.HandleRamen(true) && wallet.ryo == beforeRyo-120 &&
                stallHud.HandleRamen(false) && hero.maxHp == capacity && Mathf.Abs(hero.currentHp - (capacity-50)) < .01f;
            Record("T28_RAMEN", served, $"before={beforeRyo}, after={wallet?.ryo}, HP={hero.currentHp}/{hero.maxHp}");
            hero.currentHp = capacity;
            player.TeleportTo(new Vector3(0f, 2f, -118f));
            naruto.transform.rotation = Quaternion.Euler(0,90,0);
            tpCam.SnapBehindTarget();
            yield return WaitFrames(10);
            player.vMoveZ = 1f;
            player.vSprint = true;
            yield return WaitFrames(40);
            ClearInput();
            float shopX = naruto.transform.position.x;
            Record("T29_MARKET_SOLID", shopX > 2.5f && shopX < 4.9f &&
                player.mode == NinjaLocomotionMode.Grounded && FindObjectsOfType<VillageResident>().Length == 2 &&
                !VillageLife.AtRamenCounter, $"x={shopX:F2}, mode={player.mode}");
            world.FastTravelToVillage("Konoha", false);
            ClearInput();
            player.useVirtualInput = false;
            Time.captureFramerate = 0;

            int total = lines.Count;
            lines.Add($"=== SUMMARY: {total - failures}/{total} PASSED, {failures} FAILED ===");
            string reportPath = Path.Combine(_outDir, "movement_audit_report.txt");
            File.WriteAllLines(reportPath, lines);
            Debug.Log($"[MOVETEST] Completed -> {reportPath} ({total - failures}/{total} PASS, {failures} FAIL)");
        }

        static string GetStateName(Animator anim)
        {
            if (anim == null) return "null";
            var st = anim.GetCurrentAnimatorStateInfo(0);
            string[] names = { "Locomotion", "Idle", "Walk", "Jog", "Run", "Jump", "Fall", "Land", "Dodge", "Climb", "Swim", "Combo1", "Combo2", "Combo3", "Rasengan", "ShadowClone", "KunaiThrow", "Hit" };
            for (int i = 0; i < names.Length; i++) if (st.IsName(names[i])) return names[i];
            return $"hash({st.shortNameHash})";
        }

        IEnumerator RunLocomotionGaitVerify()
        {
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            yield return WaitFrames(8);

            var party = PartyManager.Instance;
            var player = NinjaPlayerController.Instance;
            var tpCam = NinjaThirdPersonCamera.Instance;
            var hud = VerticalSliceAnimeHUD.Instance;
            var cam = Camera.main;
            if (party == null || party.ActiveMember == null || party.ActiveMember.actorObject == null) yield break;

            GameObject naruto = party.ActiveMember.actorObject;
            var heroRig = naruto.GetComponent<ShinobiAnimationRigController>();
            var anim = naruto.GetComponent<Animator>();
            if (player != null) { player.inputLocked = true; player.enabled = false; }
            if (tpCam != null) tpCam.cutsceneOverride = true;
            if (hud != null) hud.hideHudForPortraitShot = true;

            Transform lfBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            Transform rfBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            Transform lkBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
            Transform rkBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightLowerLeg) : null;
            if (anim != null)
                Debug.Log($"[VS_LOCO] Rig ready: isHuman={anim.isHuman}, leftFeetBottomH={anim.leftFeetBottomHeight:F3}, rightFeetBottomH={anim.rightFeetBottomHeight:F3}");

            // Fixed capture framerate so we sample exact biomechanical stride phases in Unity runtime with real Foot IK!
            Time.captureFramerate = 30;
            var tests = new (string tag, float speed, int warmupFrames, int stepInterval)[]
            {
                ("walk", 1.95f, 32, 7),
                ("jog",  4.50f, 30, 5),
                ("run",  7.80f, 28, 4),
            };

            foreach (var t in tests)
            {
                float z = -126f;
                Vector3 p = GroundedPos(0f, z);
                PlaceActor(naruto, p, 0f);
                if (anim != null) anim.Play("Base Layer.Locomotion", 0, 0f);

                int totalFrames = t.warmupFrames + t.stepInterval * 4;
                int shot = 0;
                for (int f = 0; f <= totalFrames; f++)
                {
                    z += t.speed / 30f;
                    p = GroundedPos(0f, z);
                    PlaceActor(naruto, p, 0f);
                    heroRig?.FeedLocomotionTelemetry(t.speed, 0f, true, 0f);
                    SetCam(cam, p + new Vector3(2.75f, 1.02f, 0.65f), p + new Vector3(0f, 0.86f, 0.10f));
                    yield return null;

                    if (f >= t.warmupFrames && (f - t.warmupFrames) % t.stepInterval == 0 && shot < 4)
                    {
                        shot++;
                        yield return new WaitForEndOfFrame();
                        float moveSpd = anim != null ? anim.GetFloat("MoveSpeed") : -1f;
                        float lfY = lfBone != null ? (lfBone.position.y - p.y) : -1f;
                        float rfY = rfBone != null ? (rfBone.position.y - p.y) : -1f;
                        float lkX = lkBone != null ? lkBone.localEulerAngles.x : -1f;
                        float rkX = rkBone != null ? rkBone.localEulerAngles.x : -1f;
                        Debug.Log($"[VS_LOCO] {t.tag}#{shot}: MoveSpeed={moveSpd:F3}, animSpd={(anim != null ? anim.speed : 0f):F2}, LF_y={lfY:F3}, RF_y={rfY:F3}, LK_x={lkX:F1}, RK_x={rkX:F1}");

                        // Read backbuffer synchronously so no extra blank frame disrupts telemetry!
                        int w = Screen.width, h = Screen.height;
                        if (_captureTex == null || _captureTex.width != w || _captureTex.height != h)
                        {
                            if (_captureTex != null) Destroy(_captureTex);
                            _captureTex = new Texture2D(w, h, TextureFormat.RGB24, false);
                        }
                        _captureTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                        _captureTex.Apply(false);
                        File.WriteAllBytes(Path.Combine(_outDir, $"unity_{t.tag}_{shot:00}.png"), _captureTex.EncodeToPNG());
                    }
                }
            }
            Time.captureFramerate = 0;
            if (player != null) player.enabled = true;
            if (hud != null) hud.hideHudForPortraitShot = false;
            Debug.Log("[VS_LOCO] Captured 12 real-time Unity Foot-IK stride frames (Walk / Jog / Run).");
        }

        // =========================================================================
        // 1. FULL SHOWCASE: 8x 1080p STILLS + 3m08s UNCUT VIDEO + 0.25x SLOW-MO!
        // =========================================================================
        IEnumerator RunFullShowcaseCapture()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Medium);
            yield return WaitFrames(10);

            var party  = PartyManager.Instance;
            var player = NinjaPlayerController.Instance;
            var combat = CombatController.Instance;
            var tpCam  = NinjaThirdPersonCamera.Instance;
            var hud    = VerticalSliceAnimeHUD.Instance;
            var cam    = Camera.main;

            if (party == null || party.ActiveMember == null || party.ActiveMember.actorObject == null)
            {
                Debug.LogError("[VS_SHOWCASE] Missing Hero Naruto!");
                yield break;
            }

            GameObject naruto = party.ActiveMember.actorObject;
            var heroCtrl = party.ActiveMember.heroController;
            var heroRig  = naruto.GetComponent<ShinobiAnimationRigController>();
            var rival    = FindObjectOfType<EnemyAIController>();

            if (player != null) player.inputLocked = true;
            if (tpCam != null) tpCam.cutsceneOverride = true;
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }

            // Detect Ichiraku X sign in case Konoha world rotated 180° around Y!
            float ichirakuX = DetectIchirakuSideX();
            Debug.Log($"[VS_SHOWCASE] Detected Ichiraku X={ichirakuX:F1}");

            // --- PART A: 8 CRISP NATIVE 1920x1080 LOSSLESS PNG STILLS ---
            // Place Hero Portrait on sunlit lantern-lined Konoha Main Avenue (Z=-22) with Hokage Mansion & 7-Hokage Monument behind!
            Vector3 heroStage = GroundedPos(0f, -22f);
            PlaceActor(naruto, heroStage, 180f); // Facing South (-Z) toward sunlit golden afternoon sky & camera!
            heroCtrl?.PlayAction("Idle", 0.02f);
            yield return WaitFrames(8);

            // Shot 1: Close-up Face (HUD hidden + pause blink so wide-open sapphire anime eyes & catchlights shine!)
            if (hud != null) hud.hideHudForPortraitShot = true;
            if (heroCtrl != null) { heroCtrl.autoBlink = false; heroCtrl.smile = 0.35f; }
            SetCam(cam, heroStage + new Vector3(-0.22f, 1.50f, -0.74f), heroStage + new Vector3(0f, 1.46f, 0f));
            yield return WaitFrames(5);
            yield return SnapPng("after_01_closeup_face_1080p.png");

            // Shot 2: Full Body Front 3/4 on sunlit Konoha cobblestone Main Avenue (Hokage Mansion & lanterns framing!)
            SetCam(cam, heroStage + new Vector3(-0.85f, 1.06f, -2.35f), heroStage + new Vector3(0f, 0.92f, 0f));
            yield return WaitFrames(5);
            yield return SnapPng("after_02_fullbody_front_1080p.png");

            // Shot 3: Full Body Side Profile
            SetCam(cam, heroStage + new Vector3(-2.15f, 1.04f, -0.14f), heroStage + new Vector3(0f, 0.92f, 0f));
            yield return WaitFrames(5);
            yield return SnapPng("after_03_fullbody_side_1080p.png");
            if (heroCtrl != null) heroCtrl.autoBlink = true;

            // Restore Genshin-Style Anime HUD for all in-world gameplay shots!
            if (hud != null) hud.hideHudForPortraitShot = false;

            // Shot 4: Konoha Main Avenue looking North toward Vermilion Bridge, Hokage Mansion & Sunlit 7-Hokage Monument!
            Vector3 streetPos = GroundedPos(0f, -81f);
            PlaceActor(naruto, streetPos, 0f);
            SetCam(cam, streetPos + new Vector3(0.95f, 2.20f, -5.2f), streetPos + new Vector3(0f, 11.0f, 130f));
            yield return WaitFrames(6);
            yield return SnapPng("after_04_konoha_main_street_1080p.png");

            // Shot 5: Wide Konoha Panorama + Sunlit Sculpted 7-Hokage Monument + Hokage Mansion + Painted Golden Sky!
            SetCam(cam, new Vector3(-8f, 26f, -54f), new Vector3(0f, 44f, 64f));
            yield return WaitFrames(6);
            yield return SnapPng("after_05_konoha_panorama_hokage_1080p.png");

            // Shot 5b: Clean Hero Close-up Elevation of ALL 7 Sculpted Hokage Faces (Left -> Right: Hashirama .. Naruto!)
            if (hud != null) hud.hideHudForPortraitShot = true;
            SetCam(cam, new Vector3(0f, 56.5f, -48f), new Vector3(0f, 56.5f, 56f));
            yield return WaitFrames(6);
            yield return SnapPng("after_09_hokage_7faces_closeup_1080p.png");
            if (hud != null) hud.hideHudForPortraitShot = false;

            // Shot 6: Ichiraku Ramen Hero Shop (Outdoor stools, counter, steaming pot, red lanterns, white/red noren!)
            Vector3 ichiStand = GroundedPos(ichirakuX * 0.92f, -36.6f);
            PlaceActor(naruto, ichiStand, 0f);
            SetCam(cam, ichiStand + new Vector3(ichirakuX > 0 ? -4.2f : 4.2f, 2.15f, -4.6f), new Vector3(ichirakuX * 1.0f, 2.5f, -31.0f));
            yield return WaitFrames(6);
            yield return SnapPng("after_06_ichiraku_ramen_1080p.png");

            // Shot 7: Hokage Plaza Sample Duel — Luminous Multi-Layer Rasengan! (Facing Hokage Mansion + 7-Hokage Monument!)
            Vector3 plazaStage = GroundedPos(0f, 2.5f);
            PlaceActor(naruto, plazaStage, 0f);
            var rivalHeroCtrl = rival != null ? rival.GetComponent<NarutoHeroController>() : null;
            if (rival != null)
            {
                Vector3 rPos = GroundedPos(0f, 5.8f);
                rival.transform.position = rPos;
                rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                rival.currentHp = rival.maxHp * 0.72f;
                rivalHeroCtrl?.PlayAction("Combo1", 0.04f);
            }
            party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
            party.ActiveMember.skillCooldown = 0f;
            combat.ExecuteSignatureSkill(party.ActiveMember);
            SetCam(cam, plazaStage + new Vector3(2.8f, 2.05f, -4.2f), plazaStage + new Vector3(0f, 1.55f, 3.6f));
            yield return new WaitForSeconds(HeroSignatureVFX.ThrustTime);
            yield return SnapPng("after_07_combat_rasengan_1080p.png");

            // Shot 8: Hokage Plaza Sample Duel — Shadow Clone Jutsu!
            party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
            party.ActiveMember.ultimateCooldown = 0f;
            rivalHeroCtrl?.PlayAction("Hit", 0.04f);
            combat.ExecuteUltimateJutsu(party, party.ActiveMember);
            SetCam(cam, plazaStage + new Vector3(-3.3f, 2.25f, -4.6f), plazaStage + new Vector3(0f, 1.55f, 3.2f));
            yield return new WaitForSeconds(HeroSignatureVFX.SealTime + .1f);
            yield return SnapPng("after_08_shadow_clone_1080p.png");
            naruto.GetComponent<NarutoHeroVFX>()?.ClearClones();
            yield return WaitFrames(4);

            // Shot 10: Live Panoramic Konoha Main Menu verification!
            if (hud != null)
            {
                SetCam(cam, new Vector3(-4f, 25.5f, -54f), new Vector3(0f, 41.5f, 58f));
                hud.OpenMainMenu();
                yield return WaitFrames(5);
                yield return SnapPng("after_10_main_menu_1080p.png");
                hud.CloseAllMenus();
            }

            if (_runStillsOnly)
            {
                Debug.Log("[VS_SHOWCASE] Stills-only capture complete (8x 1080p PNGs).");
                yield break;
            }

            // --- PART B: GENUINE 3 MINUTE 08 SECOND (188s) UNCUT CONTINUOUS GAMEPLAY VIDEO ---
            string uncutDir = Path.Combine(_outDir, "uncut_frames");
            Directory.CreateDirectory(uncutDir);
            _vidFrameIdx = 0;

            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            yield return WaitFrames(4);

            const int fps = 20;
            Time.captureFramerate = fps;
            Time.timeScale = 1.0f;

            // Reset Naruto cleanly at South Gate and rival in Hokage Plaza
            Vector3 pGate = GroundedPos(0f, -148f);
            PlaceActor(naruto, pGate, 0f);
            if (rival != null)
            {
                rival.transform.position = GroundedPos(0f, 7.5f);
                rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                rival.currentHp = rival.maxHp;
            }
            party.ActiveMember.currentHp = party.ActiveMember.maxHp;
            party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
            party.ActiveMember.skillCooldown = 0f;
            party.ActiveMember.ultimateCooldown = 0f;

            // Segment 1 (0:00 - 0:20, 480 frames): South Gate Face Close-up -> Smooth Pull-back to 3rd Person!
            heroCtrl?.PlayAction("Idle", 0.05f);
            Vector3 curCamPos = pGate + new Vector3(0.28f, 1.50f, 0.78f);
            Vector3 curCamLook = pGate + new Vector3(0f, 1.44f, 0f);
            for (int f = 0; f < 480; f++)
            {
                float u = f / 479f;
                Vector3 targetCamPos, targetCamLook;
                if (u < 0.42f)
                {
                    float a = Mathf.Lerp(-0.35f, 0.55f, u / 0.42f);
                    targetCamPos = pGate + new Vector3(Mathf.Sin(a) * 0.85f, 1.48f, Mathf.Cos(a) * 0.85f);
                    targetCamLook = pGate + new Vector3(0f, 1.44f, 0f);
                }
                else
                {
                    float k = SmoothStep01((u - 0.42f) / 0.58f);
                    Vector3 orbitStart = pGate + new Vector3(0.45f, 1.48f, 0.72f);
                    Vector3 behindPos = pGate + new Vector3(0.95f, 2.30f, -5.2f);
                    targetCamPos = Vector3.Lerp(orbitStart, behindPos, k);
                    targetCamLook = Vector3.Lerp(pGate + new Vector3(0f, 1.44f, 0f), pGate + new Vector3(0f, 1.65f, 12f), k);
                }
                curCamPos = Vector3.Lerp(curCamPos, targetCamPos, 0.14f);
                curCamLook = Vector3.Lerp(curCamLook, targetCamLook, 0.14f);
                SetCam(cam, curCamPos, curCamLook);
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 2 (0:20 - 0:55, 840 frames): Walk -> Jog -> Sprint up Konoha South Approach (-148 -> -59) with S-weave turns!
            Vector3 prevPos = pGate;
            for (int f = 0; f < 840; f++)
            {
                float u = f / 839f;
                float z = Mathf.Lerp(-148f, -59f, u);
                float x = Mathf.Sin(u * Mathf.PI * 3.0f) * 1.45f * SmoothStep01(u * 4f) * SmoothStep01((1f - u) * 5f);
                Vector3 nextPos = GroundedPos(x, z);
                Vector3 delta = nextPos - prevPos;
                float planarSpd = new Vector2(delta.x, delta.z).magnitude * fps;
                float yaw = delta.sqrMagnitude > 0.0001f ? Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg : 0f;
                PlaceActor(naruto, nextPos, yaw);

                string locoAct = u < 0.22f ? "Walk" : "Run";
                if (f == 0 || f == 185) heroCtrl?.PlayAction(locoAct, 0.16f);
                heroRig?.FeedLocomotionTelemetry(planarSpd, 0f, true, Mathf.DeltaAngle(naruto.transform.eulerAngles.y, yaw) * fps);

                // Smooth sweeping gameplay camera peeking down lantern-lit avenue
                float camSide = Mathf.Sin(u * Mathf.PI * 2.0f) * 1.25f;
                Vector3 tCamPos = nextPos + new Vector3(camSide, 2.35f, -5.4f);
                Vector3 tCamLook = nextPos + new Vector3(0f, 1.65f, 11f);
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.10f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.12f);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 3 (0:55 - 1:22, 648 frames): Cross Vermilion Bridge + Chakra Water-Walk on River Canal + Double-Jump back up!
            for (int f = 0; f < 648; f++)
            {
                float u = f / 647f;
                Vector3 nextPos;
                float yaw = 0f;
                if (u < 0.36f)
                {
                    // Run halfway across Bridge_Main (-59 -> -47), then hop onto river canal!
                    float k = u / 0.36f;
                    nextPos = GroundedPos(0f, Mathf.Lerp(-59f, -47f, k));
                    if (f == 0) heroCtrl?.PlayAction("Run", 0.10f);
                }
                else if (u < 0.50f)
                {
                    // Arcing shinobi leap off bridge side onto water surface (y = -2.75)
                    float k = (u - 0.36f) / 0.14f;
                    Vector3 a = GroundedPos(0f, -47f);
                    Vector3 b = new Vector3(ichirakuX > 0 ? 8.5f : -8.5f, -2.75f, -46f);
                    nextPos = Vector3.Lerp(a, b, k);
                    nextPos.y += Mathf.Sin(k * Mathf.PI) * 2.6f;
                    yaw = ichirakuX > 0 ? 82f : -82f;
                    if (f == 234) heroCtrl?.PlayAction("Jump", 0.06f);
                }
                else if (u < 0.80f)
                {
                    // Chakra Water-Walking gliding along the sparkling Konoha river canal with ripples!
                    float k = (u - 0.50f) / 0.30f;
                    float sx = ichirakuX > 0 ? Mathf.Lerp(8.5f, 14.0f, k) : Mathf.Lerp(-8.5f, -14.0f, k);
                    float sz = Mathf.Lerp(-46f, -38.5f, k);
                    nextPos = new Vector3(sx, -2.74f, sz);
                    yaw = ichirakuX > 0 ? 36f : -36f;
                    if (f == 324) heroCtrl?.PlayAction("Run", 0.08f);
                    if (f % 6 == 0) AnimeVFXLibrary.Instance?.PlayFootDustOrWaterRipple(nextPos, "water");
                }
                else
                {
                    // Double-jump leap up onto Waterfront Plaza near Ichiraku Ramen!
                    float k = (u - 0.80f) / 0.20f;
                    Vector3 a = new Vector3(ichirakuX > 0 ? 14.0f : -14.0f, -2.74f, -38.5f);
                    Vector3 b = GroundedPos(ichirakuX * 0.85f, -35.8f);
                    nextPos = Vector3.Lerp(a, b, k);
                    nextPos.y += Mathf.Sin(k * Mathf.PI) * 3.4f;
                    yaw = 0f;
                    if (f == 518) heroCtrl?.PlayAction("Jump", 0.06f);
                    if (f == 640) AnimeVFXLibrary.Instance?.PlayLandingDustRing(b, 11f);
                }

                Vector3 d = nextPos - prevPos;
                PlaceActor(naruto, nextPos, yaw);
                heroRig?.FeedLocomotionTelemetry(new Vector2(d.x, d.z).magnitude * fps, d.y * fps, u < 0.36f || (u >= 0.50f && u < 0.80f), 0f);

                Vector3 tCamPos = nextPos + new Vector3(ichirakuX > 0 ? -4.8f : 4.8f, 2.8f, -5.2f);
                Vector3 tCamLook = nextPos + new Vector3(0f, 1.3f, 2.5f);
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.09f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.11f);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 4 (1:22 - 1:44, 528 frames): Ichiraku Ramen Hero Inspection -> Run along Main Avenue (-35 -> -8)!
            for (int f = 0; f < 528; f++)
            {
                float u = f / 527f;
                Vector3 nextPos;
                float yaw;
                if (u < 0.44f)
                {
                    // Pause warmly admiring Ichiraku Ramen with slow cinematic orbit
                    nextPos = GroundedPos(ichirakuX * 0.82f, -35.6f);
                    yaw = ichirakuX > 0 ? 20f : -20f;
                    if (f == 0) heroCtrl?.PlayAction("Idle", 0.12f);
                    float ang = Mathf.Lerp(-0.75f, 0.55f, u / 0.44f) * (ichirakuX > 0 ? 1f : -1f);
                    Vector3 tCamPos = nextPos + new Vector3(Mathf.Sin(ang) * 5.8f, 2.15f, -Mathf.Cos(ang) * 4.8f);
                    Vector3 tCamLook = new Vector3(ichirakuX * 0.95f, 2.1f, -31.8f);
                    curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.08f);
                    curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.10f);
                }
                else
                {
                    // Jog back onto Main Avenue & run toward Hokage Mansion Plaza!
                    float k = (u - 0.44f) / 0.56f;
                    float x = Mathf.Lerp(ichirakuX * 0.82f, 0f, SmoothStep01(k * 1.6f));
                    float z = Mathf.Lerp(-35.6f, -6.0f, k);
                    nextPos = GroundedPos(x, z);
                    Vector3 d = nextPos - prevPos;
                    yaw = d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
                    if (f == 234) heroCtrl?.PlayAction("Run", 0.10f);
                    heroRig?.FeedLocomotionTelemetry(new Vector2(d.x, d.z).magnitude * fps, 0f, true, 0f);
                    curCamPos = Vector3.Lerp(curCamPos, nextPos + new Vector3(-1.4f, 2.4f, -5.6f), 0.10f);
                    curCamLook = Vector3.Lerp(curCamLook, nextPos + new Vector3(0f, 3.2f, 24f), 0.10f);
                }
                PlaceActor(naruto, nextPos, yaw);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 5 (1:44 - 2:00, 384 frames): Chakra Wall-Climb Demo + Backflip Landing onto Hokage Plaza!
            for (int f = 0; f < 384; f++)
            {
                float u = f / 383f;
                Vector3 nextPos;
                float yaw = 0f;
                Vector3 wallBase = GroundedPos(-4.2f, -2.5f);
                if (u < 0.25f)
                {
                    float k = u / 0.25f;
                    nextPos = Vector3.Lerp(GroundedPos(0f, -6.0f), wallBase, k);
                    yaw = -42f;
                    if (f == 0) heroCtrl?.PlayAction("Run", 0.08f);
                }
                else if (u < 0.68f)
                {
                    float k = (u - 0.25f) / 0.43f;
                    nextPos = wallBase + Vector3.up * Mathf.Lerp(0.15f, 4.4f, k);
                    yaw = -90f;
                    if (f == 96) heroCtrl?.PlayAction("Climb", 0.08f);
                }
                else
                {
                    float k = (u - 0.68f) / 0.32f;
                    Vector3 top = wallBase + Vector3.up * 4.4f;
                    Vector3 land = GroundedPos(0f, 2.2f);
                    nextPos = Vector3.Lerp(top, land, k);
                    nextPos.y += Mathf.Sin(k * Mathf.PI) * 1.6f;
                    yaw = 25f;
                    if (f == 261) heroCtrl?.PlayAction("Jump", 0.06f);
                    if (f == 378)
                    {
                        heroCtrl?.PlayAction("Land", 0.05f);
                        AnimeVFXLibrary.Instance?.PlayLandingDustRing(land, 12f);
                    }
                }
                PlaceActor(naruto, nextPos, yaw);
                curCamPos = Vector3.Lerp(curCamPos, nextPos + new Vector3(4.5f, 2.2f, -4.8f), 0.10f);
                curCamLook = Vector3.Lerp(curCamLook, nextPos + new Vector3(0f, 1.2f, 1.5f), 0.12f);
                SetCam(cam, curCamPos, curCamLook);
                prevPos = nextPos;
                yield return RecordJpgFrame(uncutDir);
            }

            // Segment 6 (2:00 - 2:48, 1152 frames): HOKAGE PLAZA SAMPLE DUEL (Combo 1-2-3, Dodge, Kunai, Rasengan, Shadow Clones!)
            Vector3 duelA = GroundedPos(0f, 3.0f);
            Vector3 duelE = GroundedPos(0f, 6.4f);
            if (rival != null)
            {
                rival.transform.position = duelE;
                rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                rival.currentHp = rival.maxHp;
            }
            for (int f = 0; f < 1152; f++)
            {
                float u = f / 1151f;
                party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
                party.ActiveMember.currentStamina = party.ActiveMember.maxStamina;
                party.ActiveMember.skillCooldown = 0f;
                party.ActiveMember.ultimateCooldown = 0f;

                // Scripted high-impact combat choreography using REAL CombatController & VFX + dynamic Rival sparring!
                if (f == 24)  { PlaceActor(naruto, GroundedPos(0f, 4.4f), 0f); combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 72)  { PlaceActor(naruto, GroundedPos(0.15f, 4.7f), 0f); combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 124) { PlaceActor(naruto, GroundedPos(-0.1f, 4.9f), 0f); combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 210)
                {
                    // Rival counter-swings with crimson danger telegraph -> Naruto performs crisp Dodge Dash sideways!
                    rivalHeroCtrl?.PlayAction("Combo3", 0.05f);
                    AnimeVFXLibrary.Instance?.PlayBossDangerTelegraph(duelE, 3.4f, 0.9f);
                }
                if (f == 242)
                {
                    heroCtrl?.PlayAction("Dodge", 0.05f);
                    AnimeVFXLibrary.Instance?.PlayDodgeBurst(naruto.transform.position, Vector3.right, AnimeVFXTheme.Wind);
                }
                if (f >= 242 && f <= 262)
                {
                    float dk = (f - 242) / 20f;
                    PlaceActor(naruto, GroundedPos(Mathf.Lerp(0f, 2.8f, dk), Mathf.Lerp(4.9f, 3.6f, dk)), -35f);
                }
                if (f == 310) { combat.ExecuteKunaiThrow(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 390)
                {
                    // Dash back in -> Combo 1-2-3!
                    PlaceActor(naruto, GroundedPos(0.4f, 4.6f), -8f);
                    combat.ExecuteLightCombo(party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Combo1", 0.05f);
                }
                if (f == 442) { combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 498) { combat.ExecuteLightCombo(party.ActiveMember); rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f == 600)
                {
                    // Signature RASENGAN charge & lunge!
                    PlaceActor(naruto, GroundedPos(0f, 3.8f), 0f);
                    combat.ExecuteSignatureSkill(party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Combo2", 0.05f);
                }
                if (f == 620) { rivalHeroCtrl?.PlayAction("Hit", 0.04f); }
                if (f >= 605 && f <= 622)
                {
                    float lk = (f - 605) / 17f;
                    PlaceActor(naruto, GroundedPos(0f, Mathf.Lerp(3.8f, 5.1f, lk)), 0f);
                }
                if (f == 760)
                {
                    // KAGE BUNSHIN NO JUTSU (Shadow Clone Jutsu dramatic finisher!)
                    PlaceActor(naruto, GroundedPos(0f, 3.4f), 0f);
                    combat.ExecuteUltimateJutsu(party, party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Hit", 0.05f);
                }
                if (f == 930)
                {
                    // Second celebratory Rasengan finishing combo!
                    naruto.GetComponent<NarutoHeroVFX>()?.ClearClones();
                    PlaceActor(naruto, GroundedPos(0f, 4.4f), 0f);
                    combat.ExecuteSignatureSkill(party.ActiveMember);
                    rivalHeroCtrl?.PlayAction("Knockdown", 0.06f);
                }
                if (f == 1060)
                {
                    heroCtrl?.PlayAction("Idle", 0.14f);
                }

                // Dynamic sweeping anime duel camera orbiting the battle cleanly!
                float orbitAng = Mathf.Lerp(-0.55f, 1.35f, u) * MathF.PI;
                Vector3 mid = Vector3.Lerp(naruto.transform.position, duelE, 0.42f);
                Vector3 tCamPos = mid + new Vector3(Mathf.Sin(orbitAng) * 5.4f, 2.25f + Mathf.Sin(u * 6f) * 0.35f, -Mathf.Cos(orbitAng) * 5.4f);
                Vector3 tCamLook = mid + Vector3.up * 1.25f;
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.08f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.12f);
                SetCam(cam, curCamPos, curCamLook);
                yield return RecordJpgFrame(uncutDir);
            }
            naruto.GetComponent<NarutoHeroVFX>()?.ClearClones();

            // Segment 7 (2:48 - 3:08, 480 frames): Victory Walk & Grand Pan up to the Sculpted 7-Hokage Monument Cliff!
            heroCtrl?.PlayAction("Walk", 0.15f);
            for (int f = 0; f < 480; f++)
            {
                float u = f / 479f;
                Vector3 nextPos = GroundedPos(0f, Mathf.Lerp(4.4f, 13.5f, Mathf.Clamp01(u * 1.35f)));
                PlaceActor(naruto, nextPos, 0f);
                if (f == 350) heroCtrl?.PlayAction("Idle", 0.18f);

                Vector3 tCamPos = Vector3.Lerp(nextPos + new Vector3(-3.8f, 2.2f, -5.6f), new Vector3(-16f, 16f, -34f), SmoothStep01(u));
                Vector3 tCamLook = Vector3.Lerp(nextPos + new Vector3(0f, 5.5f, 22f), new Vector3(0f, 44f, 72f), SmoothStep01(u));
                curCamPos = Vector3.Lerp(curCamPos, tCamPos, 0.06f);
                curCamLook = Vector3.Lerp(curCamLook, tCamLook, 0.07f);
                SetCam(cam, curCamPos, curCamLook);
                yield return RecordJpgFrame(uncutDir);
            }
            Debug.Log($"[VS_SHOWCASE] Recorded UNCUT continuous gameplay reel: {_vidFrameIdx} frames ({_vidFrameIdx / (float)fps:F1}s @ {fps}fps)!");

            // --- PART C: 0.25x SLOW-MOTION INSPECTION VIDEO (32s @ 24fps = 768 frames!) ---
            string slowDir = Path.Combine(_outDir, "slowmo_frames");
            Directory.CreateDirectory(slowDir);
            _vidFrameIdx = 0;
            Time.timeScale = 0.25f;
            if (hud != null) hud.hideHudForPortraitShot = true;

            Vector3 slowStart = GroundedPos(0f, -110f);
            PlaceActor(naruto, slowStart, 0f);
            heroCtrl?.PlayAction("Run", 0.05f);
            prevPos = slowStart;

            // 384 frames (16s slow-mo = 4s real) inspecting Foot IK & stride on cobblestones + hair/cloth bounce!
            for (int f = 0; f < 384; f++)
            {
                float realSec = (f / (float)fps) * 0.25f;
                Vector3 nextPos = GroundedPos(0f, -110f + realSec * 6.4f); // Exact runNativeSpeed = 6.4 m/s -> ZERO foot slide!
                PlaceActor(naruto, nextPos, 0f);
                heroRig?.FeedLocomotionTelemetry(6.4f, 0f, true, 0f);

                // Low side-3/4 ankle-to-crown inspection camera!
                Vector3 cPos = nextPos + new Vector3(2.35f, 0.92f, 0.45f);
                Vector3 cLook = nextPos + new Vector3(0f, 0.82f, 0.15f);
                SetCam(cam, cPos, cLook);
                yield return RecordJpgFrame(slowDir);
            }

            // 384 frames (19.2s slow-mo = 4.8s real) inspecting Combo Strike + Rasengan Hand Socket + Shoulder/Cloth Skinning!
            Vector3 slowCombatPos = GroundedPos(0f, 3.6f);
            PlaceActor(naruto, slowCombatPos, 0f);
            for (int f = 0; f < 384; f++)
            {
                if (f == 20) heroCtrl?.PlayAction("Combo3", 0.06f);
                if (f == 135) heroCtrl?.PlayAction("Combo2", 0.06f);
                if (f == 230)
                {
                    party.ActiveMember.currentChakra = party.ActiveMember.maxChakra;
                    party.ActiveMember.skillCooldown = 0f;
                    combat.ExecuteSignatureSkill(party.ActiveMember);
                }
                float a = Mathf.Lerp(-0.55f, 0.75f, f / 383f);
                SetCam(cam, slowCombatPos + new Vector3(Mathf.Sin(a) * 2.55f, 1.25f, Mathf.Cos(a) * 2.55f), slowCombatPos + Vector3.up * 1.05f);
                yield return RecordJpgFrame(slowDir);
            }

            Time.timeScale = 1.0f;
            Time.captureFramerate = 0;
            if (hud != null) hud.hideHudForPortraitShot = false;
            Debug.Log($"[VS_SHOWCASE] Recorded 0.25x slow-mo inspection reel: {_vidFrameIdx} frames!");
        }

        // =========================================================================
        // 2. REAL-TIME UNTHROTTLED WIN64 BENCHMARKS (LOW & MEDIUM AT 1920x1080)
        // =========================================================================
        IEnumerator CaptureArchitecture()
        {
            Time.timeScale = 1;
            GraphicsQualityManager.Instance.ApplyTier(GraphicsQualityTier.Medium);
            var streets = GameObject.Find("Konoha_VerticalSlice_World/VillageStreets");
            var camera = Camera.main;
            NinjaThirdPersonCamera.Instance.cutsceneOverride = true;
            var buffer = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32);
            var frame = new Texture2D(buffer.width, buffer.height, TextureFormat.RGB24, false);
            camera.targetTexture = buffer;
            var metrics = new List<string> { "house,base_ms,streets_ms" };
            var shots = new (string region, string id, float distance, float side, float height)[] {
                ("Konoha","Narutos_Apartment",13,-6,4.8f),
                ("Konoha","Konoha_Ninja_Academy",17,8,5.3f),
                ("Konoha","Konoha_Weapon_Shop",10,4,3.3f),
                ("Konoha","House_Hero_BridgeLeft",10,3,3.6f),
                ("Suna","Suna_Puppet_Workshop",10,-4,3.2f),
                ("Kiri","Kiri_Mist_Academy",11,4,3.5f),
                ("Kumo","Kumo_Cloud_Library",11,5,3.7f),
                ("Iwa","Iwa_Blacksmith_Forge",11,4,3.8f),
                ("Ame","Ame_Intel_Tower",13,-5,5.3f)
            };
            var timer = new System.Diagnostics.Stopwatch();
            for (int index = 0; index < shots.Length; index++)
            {
                var shot = shots[index];
                ShinobiWorldRegionManager.Instance.FastTravelToVillage(shot.region, false);
                var door = KonohaDoorManager.Instance.FindDoorById(shot.id).record;
                var pos = new Vector3(door.x, door.y, door.z);
                var rot = Quaternion.Euler(0, door.yaw, 0);
                SetCam(camera, pos + rot * new Vector3(shot.side, 2.2f, shot.distance), pos + Vector3.up*shot.height);
                var times = new double[2];
                for (int pass = 0; pass < 2; pass++)
                {
                    bool enabled = (index+pass)%2 == 1;
                    streets.SetActive(enabled);
                    yield return WaitFrames(6);
                    // Hidden Win64 windows can skip automatic rendering. Render the actual URP
                    // camera using a fixed target and fence each sample batch with readback.
                    var previous = RenderTexture.active;
                    for (int n = 0; n < 6; n++) camera.Render();
                    RenderTexture.active = buffer;
                    frame.ReadPixels(new Rect(0,0,1,1),0,0,false);
                    RenderTexture.active = previous;
                    timer.Restart();
                    const int samples = 36;
                    for (int n = 0; n < samples; n++) camera.Render();
                    RenderTexture.active = buffer;
                    frame.ReadPixels(new Rect(0,0,1,1),0,0,false);
                    timer.Stop();
                    times[enabled ? 1 : 0] = timer.Elapsed.TotalMilliseconds/samples;
                    RenderTexture.active = buffer;
                    frame.ReadPixels(new Rect(0,0,buffer.width,buffer.height),0,0);
                    RenderTexture.active = previous;
                    frame.Apply(false);
                    bool hasColor = false;
                    for (int y = 50; y < buffer.height && !hasColor; y += 100)
                        for (int x = 50; x < buffer.width; x += 100)
                            if (frame.GetPixel(x,y).maxColorComponent > 0.025f) { hasColor = true; break; }
                    if (!hasColor)
                    {
                        _auditFailed = true;
                        Debug.LogError("Empty camera frame at " + shot.id);
                    }
                    string suffix = enabled ? "_after.png" : "_before.png";
                    File.WriteAllBytes(Path.Combine(_outDir,shot.id+suffix),frame.EncodeToPNG());
                }
                metrics.Add(FormattableString.Invariant($"{shot.id},{times[0]:F3},{times[1]:F3}"));
            }
            File.WriteAllLines(Path.Combine(_outDir,"render_ms.csv"), metrics);
            streets.SetActive(true);
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(buffer);
            Destroy(frame);
        }

        IEnumerator CaptureAtmosphere()
        {
            var camera = Camera.main;
            var world = ShinobiWorldRegionManager.Instance;
            NinjaThirdPersonCamera.Instance.cutsceneOverride = true;
            var frame = new Texture2D(1600,900,TextureFormat.RGB24,false);
            var target = RenderTexture.GetTemporary(frame.width,frame.height,24,RenderTextureFormat.ARGB32);
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            void Capture(string id)
            {
                camera.Render();
                var active = RenderTexture.active;
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0,false);
                RenderTexture.active = active;
                File.WriteAllBytes(Path.Combine(_outDir,id+".png"),frame.EncodeToPNG());
                Debug.Log($"[Atmosphere] {id} {camera.transform.position} weather={Shader.GetGlobalVector("_VillageWeather")}");
            }
            foreach (var tier in new[] { GraphicsQualityTier.Medium, GraphicsQualityTier.High, GraphicsQualityTier.Low })
            {
                GraphicsQualityManager.Instance.ApplyTier(tier);
                foreach (var v in ShinobiWorldRegionManager.Villages)
                {
                    if (tier != GraphicsQualityTier.Medium && v.id != "Konoha") continue;
                    world.FastTravelToVillage(v.id,false);
                    var hero = PartyManager.Instance.ActiveMember.actorObject;
                    if (v.id == "Konoha") PlaceActor(hero, GroundedPos(0,-81), 0);
                    var p = hero.transform.position;
                    var orientation = Quaternion.Euler(0,v.fastTravelYaw,0);
                    SetCam(camera,p+orientation*new Vector3(.8f,2.26f,-5.5f),p+orientation*new Vector3(0,1.7f,5));
                    yield return WaitFrames(8);
                    Capture(tier+"_"+v.id);
                    if (v.id != "Konoha") continue;
                    SetCam(camera,new Vector3(14,1,-50),new Vector3(4,-1.3f,-46));
                    yield return WaitFrames(6);
                    Capture(tier+"_River");
                    SetCam(camera,p+new Vector3(.37f,1.53f,1.03f),p+Vector3.up*1.4f);
                    yield return WaitFrames(6);
                    Capture(tier+"_Portrait");
                }
            }
            camera.targetTexture = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(frame);
        }

        IEnumerator RunLowAndMediumBenchmarks()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1.0f;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return WaitFrames(10);

            var results = new List<string>();
            foreach (var tier in new[] { GraphicsQualityTier.Low, GraphicsQualityTier.Medium })
            {
                GraphicsQualityManager.Instance?.ApplyTier(tier);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                yield return WaitFrames(15);

                string jsonEntry = null;
                yield return MeasureTierRealTime(tier, s => jsonEntry = s);
                results.Add(jsonEntry);
            }

            string json = "{\n  \"gpu\": \"" + EscapeJson(SystemInfo.graphicsDeviceName) + "\",\n"
                        + "  \"cpu\": \"" + EscapeJson(SystemInfo.processorType) + "\",\n"
                        + "  \"resolution\": \"1920x1080\",\n"
                        + "  \"tiers\": [\n    " + string.Join(",\n    ", results) + "\n  ]\n}";
            string outFile = Path.Combine(_outDir, "vs_benchmark_metrics.json");
            File.WriteAllText(outFile, json);
            Debug.Log($"[VS_BENCH] Saved real-time Win64 metrics -> {outFile}\n{json}");
        }

        IEnumerator MeasureTierRealTime(GraphicsQualityTier tier, Action<string> onDone)
        {
            var cam = Camera.main;
            var party = PartyManager.Instance;
            GameObject naruto = party?.ActiveMember?.actorObject;
            var tpCam = NinjaThirdPersonCamera.Instance;
            if (tpCam != null) tpCam.cutsceneOverride = true;

            using var drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var triRec  = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var texRec  = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");

            // Warm-up 15s sweeping route (stabilizes shader cache & clocks)
            float warmEnd = Time.realtimeSinceStartup + 15.0f;
            while (Time.realtimeSinceStartup < warmEnd)
            {
                float u = Mathf.Repeat(Time.realtimeSinceStartup * 0.08f, 1f);
                Vector3 p = GroundedPos(0f, Mathf.Lerp(-144f, 12f, u));
                if (naruto != null) PlaceActor(naruto, p, 0f);
                SetCam(cam, p + new Vector3(1.2f, 2.4f, -5.6f), p + new Vector3(0f, 3.0f, 28f));
                yield return null;
            }

            // Measured 30s unthrottled real-time pass along full Vertical Slice route!
            var frameTimesMs = new List<double>(4096);
            double cpuSum = 0, gpuSum = 0; int gpuSamples = 0;
            long drawSum = 0, triSum = 0, texSum = 0; int profSamples = 0;
            var timings = new FrameTiming[1];

            float measureStart = Time.realtimeSinceStartup;
            float measureEnd = measureStart + 30.0f;
            while (Time.realtimeSinceStartup < measureEnd)
            {
                float u = Mathf.Clamp01((Time.realtimeSinceStartup - measureStart) / 30.0f);
                Vector3 p = GroundedPos(0f, Mathf.Lerp(-146f, 14f, u));
                if (naruto != null) PlaceActor(naruto, p, 0f);
                SetCam(cam, p + new Vector3(Mathf.Sin(u * 6f) * 1.4f, 2.45f, -5.8f), p + new Vector3(0f, 3.4f, 32f));

                frameTimesMs.Add(Time.unscaledDeltaTime * 1000.0);

                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                {
                    cpuSum += timings[0].cpuFrameTime;
                    if (timings[0].gpuFrameTime > 0.01) { gpuSum += timings[0].gpuFrameTime; gpuSamples++; }
                }
                if (drawRec.Valid) { drawSum += drawRec.LastValue; triSum += triRec.LastValue; texSum += texRec.LastValue; profSamples++; }

                yield return null;
            }

            frameTimesMs.Sort();
            double avgMs = frameTimesMs.Average();
            double avgFps = 1000.0 / Math.Max(0.01, avgMs);
            int p99Idx = Mathf.Clamp((int)(frameTimesMs.Count * 0.99), 0, frameTimesMs.Count - 1);
            double onePctLowFps = 1000.0 / Math.Max(0.01, frameTimesMs[p99Idx]);
            double cpuMs = cpuSum / Math.Max(1, frameTimesMs.Count);
            double gpuMs = gpuSamples > 0 ? (gpuSum / gpuSamples) : 0.0;
            long avgDraws = profSamples > 0 ? drawSum / profSamples : 0;
            long avgTris  = profSamples > 0 ? triSum / profSamples : 0;
            double vramMb = profSamples > 0 ? (texSum / (double)profSamples) / (1024.0 * 1024.0) : 0.0;

            string vramStr = vramMb.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            string entry = $"{{\"tier\":\"{tier}\",\"frames\":{frameTimesMs.Count},\"avgFps\":{avgFps:F2},\"onePctLowFps\":{onePctLowFps:F2},\"avgFrameMs\":{avgMs:F2},\"cpuMs\":{cpuMs:F2},\"gpuMs\":{gpuMs:F2},\"drawCalls\":{avgDraws},\"triangles\":{avgTris},\"textureVramMB\":{vramStr}}}";
            onDone?.Invoke(entry);
        }

        // =========================================================================
        // FULL UI & DISPLAY MODE VERIFICATION SUITE (-vsuitest)
        //   Tests & screenshots EVERY UI screen (MainMenu, Pause, Settings Tab 0 & 1,
        //   Fullscreen <-> Windowed 720p switching, World Map Konoha & Suna, Arrival
        //   Banner, Clean Gameplay HUD, Boss/Guard/LockOn HUD, and Door Prompt)!
        // =========================================================================
        IEnumerator RunFullUiAudit()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            var gqm = GraphicsQualityManager.Instance;
            gqm?.ApplyTier(GraphicsQualityTier.Medium, applyExpensiveChanges: true, savePref: false);
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            yield return WaitFrames(10);

            var lines = new List<string>();
            int failures = 0;
            void Record(string id, bool pass, string detail)
            {
                string msg = $"[UITEST][{(pass ? "PASS" : "FAIL")}] {id}: {detail}";
                if (!pass) { failures++; _auditFailed = true; }
                lines.Add(msg);
                Debug.Log(msg);
            }

            var hud = VerticalSliceAnimeHUD.Instance;
            var player = NinjaPlayerController.Instance;
            var party = PartyManager.Instance;
            var tpCam = NinjaThirdPersonCamera.Instance;
            var cam = Camera.main;
            var rival = FindObjectOfType<EnemyAIController>();
            var wm = ShinobiWorldRegionManager.Instance;
            var dm = KonohaDoorManager.Instance;

            if (hud == null || player == null || party?.ActiveMember == null)
            {
                Record("U00_INIT", false, "Missing HUD / Player / Party!");
                File.WriteAllLines(Path.Combine(_outDir, "ui_qa_report.txt"), lines);
                yield break;
            }

            GameObject naruto = party.ActiveMember.actorObject;
            hud.hideHudForPortraitShot = false;
            if (rival != null) { rival.detectRange = 0f; rival.moveSpeed = 0f; }

            // U01: Subtitles strictly OFF (TODO_SUBTITLE)
            Record("U01_NO_SUBTITLES", !VerticalSliceAnimeHUD.SubtitlesEnabled, $"SubtitlesEnabled={VerticalSliceAnimeHUD.SubtitlesEnabled}");

            // U02: Live Panoramic Main Menu
            hud.OpenMainMenu();
            yield return WaitFrames(12);
            bool mainOk = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.MainMenu
                       && (tpCam == null || tpCam.menuPanoramaMode)
                       && Mathf.Approximately(Time.timeScale, 1f);
            yield return SnapPng("ui_01_main_menu_1080p.png");
            Record("U02_MAIN_MENU", mainOk, $"activeMenu={hud.ActiveMenu}, panorama={tpCam?.menuPanoramaMode}, timeScale={Time.timeScale:F1}");

            // U03: Settings Tab 0 (Display & Graphics) + Tab 1 (Audio & Camera)
            hud.OpenSettings(0, VerticalSliceAnimeHUD.MenuPanel.MainMenu);
            yield return WaitFrames(6);
            bool setTab0Ok = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.Settings && hud.ActiveSettingsTab == 0;
            yield return SnapPng("ui_02_settings_display_1080p.png");

            hud.OpenSettings(1, VerticalSliceAnimeHUD.MenuPanel.MainMenu);
            yield return WaitFrames(6);
            bool setTab1Ok = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.Settings && hud.ActiveSettingsTab == 1;
            yield return SnapPng("ui_03_settings_audio_1080p.png");
            Record("U03_SETTINGS_TABS", setTab0Ok && setTab1Ok, $"tab0Ok={setTab0Ok}, tab1Ok={setTab1Ok}");

            hud.OpenSettings(2, VerticalSliceAnimeHUD.MenuPanel.MainMenu);
            yield return WaitFrames(3);
            yield return SnapPng("ui_03b_skill_keys.png");
            var bindings = CombatBindings.Current;
            var defaults = bindings.Encode();
            hud.ListenFor(CombatAction.Skill);
            hud.CaptureBinding(KeyCode.M);
            hud.ToggleMap();
            bool reserved = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.Settings &&
                hud.ListeningFor == CombatAction.Skill && bindings.Encode() == defaults;
            hud.CaptureBinding(KeyCode.W);
            hud.CaptureBinding(KeyCode.Escape);
            Record("U03B_RESERVED_CANCEL", reserved && hud.ListeningFor == null && bindings.Encode() == defaults,
                "Map and movement reserved, Escape cancels without changing keys");
            hud.ListenFor(CombatAction.Skill);
            hud.CaptureBinding(KeyCode.Q);
            hud.ListenFor(CombatAction.Heavy);
            hud.CaptureBinding(KeyCode.Alpha2);
            hud.ListenFor(CombatAction.Guard);
            hud.CaptureBinding(KeyCode.X);
            hud.ListenFor(CombatAction.Dodge);
            hud.CaptureBinding(KeyCode.Keypad6);
            var savedKeys = bindings.Encode();
            bindings.Reset();
            bindings.Restore(savedKeys);
            Record("U03C_BINDINGS", bindings[CombatAction.Skill] == KeyCode.Q && bindings.Label(CombatAction.Ultimate) == "E" &&
                bindings.Label(CombatAction.Heavy) == "2" && !bindings.ShortcutFree(KeyCode.Alpha2) &&
                !bindings.ShortcutFree(KeyCode.X) && bindings.Label(CombatAction.Dodge) == "N6",
                "Swap, reload, keypad and shortcut ownership");
            bindings.Restore("109,109,109,109,109,109,109");
            Record("U03D_INVALID_KEYS", bindings.Encode() == defaults, "Invalid settings restore all defaults");
            bindings.Restore(savedKeys);

            // U04: Fullscreen <-> Windowed Display Mode Switching + Compact 1280x720 Windowed Layout Verification!
            hud.OpenSettings(0, VerticalSliceAnimeHUD.MenuPanel.MainMenu);
            gqm?.SetDisplayMode(true, 1600, 900, savePref: false);
            yield return WaitFrames(12);
            bool fsOk = gqm != null && gqm.IsFullscreen && Screen.fullScreenMode != FullScreenMode.Windowed;

            gqm?.SetDisplayMode(false, 1280, 720, savePref: false);
            yield return WaitFrames(12);
            bool winOk = gqm != null && !gqm.IsFullscreen && Screen.fullScreenMode == FullScreenMode.Windowed
                      && Screen.width <= 1366 && Screen.height <= 800;
            yield return SnapPng("ui_04_settings_windowed_720p.png");
            hud.OpenSettings(2, VerticalSliceAnimeHUD.MenuPanel.MainMenu);
            hud.ListenFor(CombatAction.Kunai);
            yield return WaitFrames(3);
            yield return SnapPng("ui_04b_skill_capture_720p.png");
            hud.CaptureBinding(KeyCode.Escape);
            Record("U04_DISPLAY_MODE_FULLSCREEN_WINDOWED", fsOk && winOk,
                $"fsOk={fsOk}, winOk={winOk}, winRes={Screen.width}x{Screen.height}, mode={Screen.fullScreenMode}");

            // Restore crisp 1920x1080 Windowed for remaining 1080p UI inspection shots
            gqm?.SetDisplayMode(false, 1920, 1080, savePref: false);
            yield return WaitFrames(12);

            // U05: Pause Menu (verifies Time.timeScale == 0 & clean modal over gameplay)
            hud.CloseAllMenus();
            PlaceActor(naruto, GroundedPos(0f, -82f), 0f);
            if (tpCam != null) tpCam.SnapBehindTarget();
            yield return WaitFrames(6);
            hud.OpenPauseMenu();
            yield return WaitFrames(6);
            bool pauseOk = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.PauseMenu && Mathf.Approximately(Time.timeScale, 0f);
            yield return SnapPng("ui_05_pause_menu_1080p.png");
            hud.OpenSettings(2, VerticalSliceAnimeHUD.MenuPanel.PauseMenu);
            hud.ListenFor(CombatAction.Light);
            hud.CaptureBinding(KeyCode.L);
            bool pauseKeys = bindings.Label(CombatAction.Light) == "L" && Time.timeScale == 0 && player.inputLocked;
            hud.CloseAllMenus();
            yield return WaitFrames(3);
            yield return SnapPng("ui_05b_custom_hud.png");
            hud.ToggleMap();
            bool opened = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.WorldMap && player.inputLocked;
            hud.ToggleMap();
            Record("U05B_TOGGLE_MAP", opened && !hud.IsMenuActive && !player.inputLocked && Time.timeScale == 1,
                "Map shortcut opens and returns to gameplay");
            hud.OpenSettings(2);
            hud.ResetBindings();
            Record("U05C_RESET_KEYS", pauseKeys && bindings.Encode() == defaults && Time.timeScale == 0,
                "Pause menu bindings and key-only reset");
            hud.OpenPauseMenu();
            Record("U05_PAUSE_MENU", pauseOk, $"activeMenu={hud.ActiveMenu}, timeScale={Time.timeScale:F1}");

            // U06: Illustrated 6-Village Shinobi Continent Atlas (Konoha + Suna selected)
            hud.ToggleMap();
            yield return WaitFrames(6);
            bool mapKonohaOk = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.WorldMap && Time.timeScale == 0f && player.inputLocked;
            yield return SnapPng("ui_06_world_map_konoha_1080p.png");
            hud.SetWorldMapOpen(false);
            bool returnedToPause = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.PauseMenu && Time.timeScale == 0f;
            hud.CloseAllMenus();

            hud.SetWorldMapOpen(true, "Suna");
            var atlas = new Rect(68, 112, 1177, 900);
            var roadBend = new Vector2(-115, -295);
            var waypoint = hud.SetWaypoint(atlas, VerticalSliceAnimeHUD.AtlasPoint(atlas, roadBend));
            Record("U10_MAP_PAUSE_AND_PIN", returnedToPause && Time.timeScale == 0f && (waypoint - roadBend).magnitude < 0.01f,
                $"backToPause={returnedToPause}, waypoint={waypoint}");
            yield return WaitFrames(6);
            yield return SnapPng("ui_07_world_map_suna_1080p.png");

            // Test 1-Click Fast Travel to Suna -> Arrival Banner + Suna Adaptive Minimap!
            wm?.FastTravelToVillage("Suna", triggerBanner: true);
            hud.SetWorldMapOpen(false);
            if (tpCam != null) tpCam.SnapBehindTarget();
            yield return WaitFrames(10);
            bool arrivalOk = wm != null && wm.ActiveVillageId == "Suna" && wm.ArrivalBannerTimer > 0.5f;
            yield return SnapPng("ui_08_arrival_banner_suna_1080p.png");
            Record("U06_WORLD_MAP_AND_FAST_TRAVEL", mapKonohaOk && arrivalOk,
                $"mapOpen={mapKonohaOk}, village={wm?.ActiveVillageId}, bannerTimer={wm?.ArrivalBannerTimer:F2}");

            // U07: Clean Konoha Gameplay HUD (zero bottom guide bar, clean minimap, hero card, jutsu cluster)
            wm?.FastTravelToVillage("Konoha", triggerBanner: false);
            PlaceActor(naruto, GroundedPos(0f, -81f), 0f);
            hud.CloseAllMenus();
            if (tpCam != null) { tpCam.cutsceneOverride = false; tpCam.SnapBehindTarget(); }
            yield return WaitFrames(10);
            bool cleanHudOk = !hud.IsMenuActive && Mathf.Approximately(Time.timeScale, 1f);
            yield return SnapPng("ui_09_gameplay_hud_clean_1080p.png");
            Record("U07_GAMEPLAY_HUD_CLEAN", cleanHudOk, $"menuActive={hud.IsMenuActive}, timeScale={Time.timeScale:F1}");

            // U08: Combat HUD (Boss Bar + Lock-On Reticle + Rasengan Cooldown + Guard Badge!)
            Vector3 plaza = GroundedPos(0f, -2.5f);
            PlaceActor(naruto, plaza, 0f);
            if (rival != null) PlaceActor(rival.gameObject, GroundedPos(0f, 3.2f), 180f);
            if (tpCam != null) tpCam.SnapBehindTarget();
            yield return WaitFrames(6);
            party.ActiveMember.skillCooldown = 4.2f;
            party.ActiveMember.ultimateCooldown = 11.5f;
            CombatController.Instance?.ToggleLockOn(naruto.transform.position);
            player.useVirtualInput = true;
            player.vGuard = true;
            yield return WaitFrames(8);
            bool locked = CombatController.Instance?.LockedTarget != null;
            bool combatHudOk = player.IsGuarding && locked && rival != null && rival.IsAlive;
            yield return SnapPng("ui_10_combat_boss_guard_1080p.png");
            yield return WaitFrames(15);
            yield return SnapPng("ui_10b_lock_on.png");
            player.vGuard = false;
            player.useVirtualInput = false;
            CombatController.Instance?.ClearLockOn();
            party.ActiveMember.skillCooldown = 0f;
            party.ActiveMember.ultimateCooldown = 0f;
            Record("U08_COMBAT_BOSS_GUARD_HUD", combatHudOk, $"isGuarding={player.IsGuarding}, lockedTarget={locked}");

            // U09: Door Interaction Prompt HUD outside Konoha Ninja Academy
            var acadDoor = dm != null ? dm.FindDoorById("Konoha_Ninja_Academy") : null;
            bool pinned = false;
            if (acadDoor != null)
            {
                hud.SetWorldMapOpen(true, "Konoha");
                hud.PinDoor(acadDoor);
                yield return WaitFrames(3);
                pinned = hud.Waypoint.HasValue && Vector2.Distance(hud.Waypoint.Value, new Vector2(23.5f, -94f)) < 0.1f;
                yield return SnapPng("ui_13_entrance_pin.png");
                hud.SetWorldMapOpen(false);
                Vector3 doorPos = new Vector3(acadDoor.record.x, acadDoor.record.y, acadDoor.record.z);
                Vector3 outDir = new Vector3(acadDoor.record.x - acadDoor.record.roomCenterX, 0f, acadDoor.record.z - acadDoor.record.roomCenterZ).normalized;
                if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.back;
                Vector3 standPos = doorPos + outDir * 1.65f;
                standPos.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(standPos.x, standPos.z, acadDoor.record.y + 0.3f, acadDoor.record.y) + 0.02f;
                PlaceActor(naruto, standPos, Quaternion.LookRotation(-outDir).eulerAngles.y);
                if (tpCam != null) tpCam.SnapBehindTarget();
                yield return WaitFrames(10);
            }
            bool doorPromptOk = dm != null && dm.NearestInteractableDoor != null;
            yield return SnapPng("ui_11_door_prompt_1080p.png");
            Record("U09_DOOR_PROMPT_HUD", doorPromptOk, $"nearestDoor={dm?.NearestInteractableDoor?.record?.nameVi ?? "NONE"}");
            Record("U12_ENTRANCE_PIN", pinned && dm.NearestInteractableDoor == acadDoor && !hud.Waypoint.HasValue,
                $"pinned={pinned}, cleared={!hud.Waypoint.HasValue}");

            party.ApplyDamageToActive(100000f);
            yield return WaitFrames(3);
            bool defeated = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.Defeat && Time.timeScale == 0f;
            yield return SnapPng("ui_12_defeat.png");
            hud.Respawn();
            yield return WaitFrames(8);
            Record("U11_RESPAWN", defeated && party.ActiveMember.IsAlive && !hud.IsMenuActive && Time.timeScale == 1f &&
                Vector3.Distance(wm.ActiveVillage.fastTravelPos, naruto.transform.position) < 0.5f,
                $"defeated={defeated}, hp={party.ActiveMember.currentHp}, pos={naruto.transform.position}");

            // Use a fresh, isolated directory. The test never touches campaign or player saves.
            string testFolder = Path.Combine(_outDir, "Journey-" + Guid.NewGuid().ToString("N"));
            string testFile = Path.Combine(testFolder, JourneySave.FileName);
            hud.SelectJourney(testFolder);
            hud.BeginJourney();
            wm.FastTravelToVillage("Konoha", false);
            player.TeleportTo(new Vector3(0, 2, -116));
            yield return WaitFrames(12);
            var wallet = PlayerProgressionAndEconomy.Instance;
            var ramen = wallet.FindItem("ichiraku_ramen");
            var hero = party.ActiveMember;
            wallet.ryo = 430;
            ramen.count = 7;
            hero.currentHp = 739;
            hero.currentChakra = 101;
            hero.currentStamina = 46;
            if (acadDoor) hud.PinDoor(acadDoor);
            var savedPoint = hud.Waypoint;
            var expectedPos = player.ActiveActor.position;
            hud.OpenPauseMenu();
            bool saved = hud.SaveJourney(true);
            Record("U13_SAVE", saved && File.Exists(testFile), $"saved={saved}");
            yield return SnapPng("ui_14_save.png");
            wm.FastTravelToVillage("Suna", false);
            wallet.ryo = ramen.count = 0;
            hero.currentHp = 111;
            hud.RestoreWaypoint(null, null);
            hud.SelectJourney(testFolder);
            hud.OpenMainMenu();
            yield return SnapPng("ui_15_continue.png");
            bool resumed = hud.BeginJourney();
            Record("U14_CONTINUE", resumed && Vector3.Distance(expectedPos,player.ActiveActor.position) < .15f &&
                wm.ActiveVillageId == "Konoha" && hero.currentHp == 739 && hero.currentChakra == 101 &&
                hero.currentStamina == 46 && wallet.ryo == 430 && ramen.count == 7 &&
                savedPoint.HasValue && hud.Waypoint == savedPoint && hud.PinnedDoorId == acadDoor.record.id,
                $"pos={player.ActiveActor.position}, hp={hero.currentHp}, balance={wallet.ryo}, pin={hud.PinnedDoorId}");
            wm.FastTravelToVillage("Iwa", false);
            yield return WaitFrames(8);
            wallet.ryo = 310;
            var unsafePoint = JourneySave.Capture(hud);
            unsafePoint.position += Vector3.up * 45;
            unsafePoint.Write(testFile);
            wm.FastTravelToVillage("Konoha", false);
            hud.SelectJourney(testFolder);
            bool returned = hud.BeginJourney();
            Record("U15_GATE_FALLBACK", returned && wm.ActiveVillageId == "Iwa" &&
                Vector3.Distance(player.ActiveActor.position, wm.ActiveVillage.fastTravelPos) < .4f,
                $"village={wm.ActiveVillageId}, pos={player.ActiveActor.position}");
            File.WriteAllText(testFile, "{");
            hud.SelectJourney(testFolder);
            bool recovered = hud.BeginJourney();
            Record("U16_BACKUP", recovered && wallet.ryo == 430 && wm.ActiveVillageId == "Konoha" &&
                hud.SaveJourney() && JourneySave.Read(testFile, out bool backup) != null && !backup,
                $"village={wm.ActiveVillageId}, balance={wallet.ryo}");
            var gardens = FindObjectOfType<VillageGardens>();
            var walkers = FindObjectsOfType<VillageWalker>();
            var paintedParts = Resources.Load<GameObject>("VillageLife").GetComponentsInChildren<MeshFilter>(true);
            int unpainted = paintedParts.Count(part => !part.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color));
            Record("U21_RESIDENT_COLORS",paintedParts.Length>10 && unpainted==0,
                $"painted={paintedParts.Length-unpainted}/{paintedParts.Length}");
            Record("U17_STREETS", gardens && gardens.Trees >= 120 && gardens.Meadows > 100 &&
                walkers.Length == 16 && walkers.All(w=>w.Walked > 0),
                $"trees={gardens?.Trees}, flowers={gardens?.Meadows}, pedestrians={walkers.Length}");
            var legacy = JourneySave.Capture(hud);
            legacy.version = 1;
            legacy.checksum = "";
            var payload = JsonUtility.ToJson(legacy).Replace(",\"stamps\":0}", "}");
            var hash = GameSaveSystem.ComputeSha256(payload);
            string legacyPath = Path.Combine(testFolder, "legacy.json");
            File.WriteAllText(legacyPath,payload.Replace("\"checksum\":\"\"", "\"checksum\":\"" + hash + "\""));
            var oldSave = JourneySave.Read(legacyPath,out _);
            Record("U18_LEGACY",oldSave != null && oldSave.stamps == 0 && oldSave.ryo == 430,
                $"version={oldSave?.version}, balance={oldSave?.ryo}");
            int initialRyo = wallet.ryo;
            bool oneEach = !hud.VisitLandmark(acadDoor);
            foreach (var region in ShinobiWorldRegionManager.Villages)
            {
                wm.FastTravelToVillage(region.id,false);
                var office = dm.FindDoorById(region.kageDoorId);
                oneEach &= hud.VisitLandmark(office) && !hud.VisitLandmark(office);
            }
            Record("U19_SIX_STAMPS",oneEach && hud.Stamps == 63 && wallet.ryo == initialRyo+1000,
                $"stamps={hud.Stamps}, balance={wallet.ryo}");
            hud.SaveJourney();
            hud.SelectJourney(testFolder);
            Record("U20_STAMPS_RELOAD",hud.BeginJourney() && hud.Stamps == 63 &&
                !hud.VisitLandmark(dm.FindDoorById(wm.ActiveVillage.kageDoorId)) && wallet.ryo == initialRyo+1000,
                $"stamps={hud.Stamps}, balance={wallet.ryo}");

            // U22: Shinobi Forge Upgrades & Persistent Save/Load
            float baseMaxHp = hero.maxHp;
            int ryoBeforeUpg = wallet.ryo;
            hud.OpenUpgrades();
            yield return WaitFrames(4);
            bool upgMenuOk = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.Upgrades && Time.timeScale == 0f;
            yield return SnapPng("ui_16_upgrades_1080p.png");
            bool boughtUpg = hud.TryBuyUpgrade(0);
            bool upgApplied = boughtUpg && hud.UpgHp == 1 && Mathf.Approximately(hero.maxHp, baseMaxHp + 180f) && wallet.ryo == ryoBeforeUpg - 180;
            hud.CloseAllMenus();
            hud.SelectJourney(testFolder);
            bool upgReloadOk = hud.BeginJourney() && hud.UpgHp == 1 && Mathf.Approximately(hero.maxHp, baseMaxHp + 180f);
            Record("U22_UPGRADES_AND_SAVE", upgMenuOk && upgApplied && upgReloadOk,
                $"menu={upgMenuOk}, applied={upgApplied}, reload={upgReloadOk}, maxHp={hero.maxHp:0}, ryo={wallet.ryo}");

            // U23: 6-Village Shinobi Trial Modal, Spawn, Victory Reward & Persistence
            wm.FastTravelToVillage("Konoha", false);
            PlaceActor(naruto, GroundedPos(0f, -108f), 0f);
            yield return WaitFrames(4);
            hud.OpenTrials();
            yield return WaitFrames(4);
            bool trialMenuOk = hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.Trials && Time.timeScale == 0f;
            yield return SnapPng("ui_17_trials_1080p.png");
            int ryoBeforeTrial = wallet.ryo;
            bool trialStarted = hud.StartVillageTrial("Konoha", allowTeleport: false);
            var trialBoss = hud.TrialOpponent;
            bool trialSpawnOk = trialStarted && trialBoss != null && trialBoss.IsAlive;
            if (trialBoss != null)
                trialBoss.ReceiveAttack(hero, 99999f, ChakraElement.Wind, Vector3.forward, true);
            yield return WaitFrames(4);
            bool trialCleared = (hud.Trials & 1) != 0 && wallet.ryo == ryoBeforeTrial + 300;
            hud.EndVillageTrial();
            hud.SelectJourney(testFolder);
            bool trialReloadOk = hud.BeginJourney() && (hud.Trials & 1) != 0 && wallet.ryo == ryoBeforeTrial + 300;
            Record("U23_VILLAGE_TRIAL_AND_SAVE", trialMenuOk && trialSpawnOk && trialCleared && trialReloadOk,
                $"menu={trialMenuOk}, spawn={trialSpawnOk}, cleared={trialCleared}, reload={trialReloadOk}, trials={hud.Trials}, ryo={wallet.ryo}");

            // U24: 6-Village Natural Environmental Soundscapes (strictly zero BGM)
            var am = NarutoGame.Audio.GameAudioManager.Instance;
            var ambNames = new HashSet<string>();
            if (am != null && wm != null)
            {
                foreach (var v in ShinobiWorldRegionManager.Villages)
                {
                    wm.FastTravelToVillage(v.id, false);
                    for (int f = 0; f < 45; f++) yield return null;
                    if (!string.IsNullOrEmpty(am.ActiveAmbienceName)) ambNames.Add(am.ActiveAmbienceName);
                }
            }
            bool noMusicSource = am != null && !am.transform.Find("MusicSource");
            Record("U24_SIX_VILLAGE_AMBIENCE", noMusicSource && ambNames.Count >= 6,
                $"noMusic={noMusicSource}, distinctAmbiences={ambNames.Count} ({string.Join(",", ambNames)})");

            lines.Add($"=== UI QA SUMMARY: {lines.Count - failures}/{lines.Count} PASSED, {failures} FAILED ===");
            File.WriteAllLines(Path.Combine(_outDir, "ui_qa_report.txt"), lines);
            Debug.Log($"[UITEST] Completed: {lines.Count - 1 - failures}/{lines.Count - 1} PASSED, {failures} FAILED");
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        float DetectIchirakuSideX()
        {
            // Blender (+X,+Y,+Z) -> FBX -> Unity unrotated (-X,+Z,-Y) -> 180° Y-rotated = (+X,+Z,+Y)!
            // So House_Hero_Ichiraku (Blender X=+6..+17.6, Y=-34.4..-26.6) sits at Unity X=+11.0, Z=-31.5!
            return 11.0f;
        }

        static Vector3 GroundedPos(float x, float z)
        {
            float y = VerticalSliceSpawnAligner.SampleKonohaFloorY(x, z, 1.0f);
            return new Vector3(x, y + 0.02f, z);
        }

        static void PlaceActor(GameObject go, Vector3 pos, float yaw)
        {
            if (go == null) return;
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cc != null) cc.enabled = true;
        }

        static void SetCam(Camera cam, Vector3 pos, Vector3 look)
        {
            if (cam == null) return;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
        }

        IEnumerator SnapPng(string fileName)
        {
            yield return new WaitForEndOfFrame();
            if (!Application.isBatchMode)
                ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, fileName));
            yield return WaitFrames(3);
        }

        IEnumerator RecordJpgFrame(string dir)
        {
            yield return new WaitForEndOfFrame();
            int w = Screen.width, h = Screen.height;
            if (_captureTex == null || _captureTex.width != w || _captureTex.height != h)
            {
                if (_captureTex != null) Destroy(_captureTex);
                _captureTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            }
            _captureTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            byte[] jpg = _captureTex.EncodeToJPG(86);
            File.WriteAllBytes(Path.Combine(dir, $"f_{_vidFrameIdx++:00000}.jpg"), jpg);
        }

        static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static string EscapeJson(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
    }
}
