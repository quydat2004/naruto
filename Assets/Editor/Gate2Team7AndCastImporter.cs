using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarutoGame.Characters;
using NarutoGame.Party;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Gate 2 Automated Unity Importer & Build Pipeline:
    ///  - Imports upgraded sculpted anime Hero rigs for Sasuke (168cm), Sakura (161cm), Kakashi (181cm)
    ///  - Upgrades NarutoHero.prefab with HeroSignatureVFX & PartyMemberAI
    ///  - Configures all 49 characters in Resources/CharacterRosterDatabase.asset (Waves 1..4)
    ///  - Builds Gate2_Team7Showcase.unity with 4-member PartyManager & Companion AI
    ///  - Builds standalone Win64 verification binary (Builds/Gate2_Team7Verify_Dev/Naruto_Gate2_Verify.exe)
    /// </summary>
    public static class Gate2Team7AndCastImporter
    {
        const string ShowcaseScenePath = "Assets/Game/Scenes/Gate2_Team7Showcase.unity";
        const string RosterAssetPath   = "Assets/Game/Resources/CharacterRosterDatabase.asset";

        static readonly HashSet<string> LoopClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Run", "Fall", "Climb", "Swim"
        };

        struct HeroSpec
        {
            public string key;         // "Sasuke", "Sakura", "Kakashi"
            public string heroId;
            public string displayName;
            public float heightMeters;
            public HeroSignatureType sigType;
            public Color hairShadow;
            public Color hairDeepShadow;
            public Color hairOutline;
            public Color clothShadow;
            public Color clothDeepShadow;
            public Color clothOutline;
            public bool clothTwoSidedShadow;
            public Color vfx1Core;
            public Color vfx1Rim;
            public Color vfx2Core;
            public Color vfx2Rim;
        }

        static readonly HeroSpec[] Team7NewHeroes =
        {
            new HeroSpec
            {
                key = "Sasuke",
                heroId = "sasuke_shippuden",
                displayName = "Uchiha Sasuke (Shippuden 168cm)",
                heightMeters = 1.68f,
                sigType = HeroSignatureType.SasukeChidori,
                hairShadow = new Color(0.55f, 0.58f, 0.72f, 1f),
                hairDeepShadow = new Color(0.36f, 0.39f, 0.54f, 1f),
                hairOutline = new Color(0.10f, 0.12f, 0.22f, 1f),
                clothShadow = new Color(0.68f, 0.66f, 0.78f, 1f),
                clothDeepShadow = new Color(0.46f, 0.44f, 0.58f, 1f),
                clothOutline = new Color(0.16f, 0.14f, 0.24f, 1f),
                clothTwoSidedShadow = true, // Waist cloak & flared hem
                vfx1Core = new Color(0.88f, 0.99f, 1.0f, 1f),
                vfx1Rim  = new Color(0.12f, 0.78f, 1.0f, 1f),
                vfx2Core = new Color(0.80f, 0.96f, 1.0f, 1f),
                vfx2Rim  = new Color(0.28f, 0.55f, 1.0f, 1f),
            },
            new HeroSpec
            {
                key = "Sakura",
                heroId = "sakura_shippuden",
                displayName = "Haruno Sakura (Shippuden 161cm)",
                heightMeters = 1.61f,
                sigType = HeroSignatureType.SakuraCherryBlossomHeal,
                hairShadow = new Color(0.86f, 0.60f, 0.70f, 1f),
                hairDeepShadow = new Color(0.70f, 0.42f, 0.54f, 1f),
                hairOutline = new Color(0.42f, 0.16f, 0.26f, 1f),
                clothShadow = new Color(0.80f, 0.58f, 0.68f, 1f),
                clothDeepShadow = new Color(0.60f, 0.38f, 0.48f, 1f),
                clothOutline = new Color(0.32f, 0.12f, 0.18f, 1f),
                clothTwoSidedShadow = true, // Skirt
                vfx1Core = new Color(1.00f, 0.85f, 0.93f, 1f),
                vfx1Rim  = new Color(0.98f, 0.32f, 0.58f, 1f),
                vfx2Core = new Color(0.80f, 1.00f, 0.88f, 1f),
                vfx2Rim  = new Color(0.16f, 0.90f, 0.46f, 1f),
            },
            new HeroSpec
            {
                key = "Kakashi",
                heroId = "kakashi_shippuden",
                displayName = "Hatake Kakashi (Shippuden 181cm)",
                heightMeters = 1.81f,
                sigType = HeroSignatureType.KakashiRaikiriKamui,
                hairShadow = new Color(0.70f, 0.74f, 0.82f, 1f),
                hairDeepShadow = new Color(0.52f, 0.56f, 0.66f, 1f),
                hairOutline = new Color(0.24f, 0.26f, 0.34f, 1f),
                clothShadow = new Color(0.56f, 0.62f, 0.58f, 1f),
                clothDeepShadow = new Color(0.38f, 0.44f, 0.42f, 1f),
                clothOutline = new Color(0.14f, 0.18f, 0.18f, 1f),
                clothTwoSidedShadow = false, // Solid Jonin vest
                vfx1Core = new Color(0.92f, 0.99f, 1.0f, 1f),
                vfx1Rim  = new Color(0.18f, 0.72f, 1.0f, 1f),
                vfx2Core = new Color(0.95f, 0.22f, 0.35f, 1f),
                vfx2Rim  = new Color(0.30f, 0.10f, 0.55f, 1f),
            }
        };

        [MenuItem("Tools/Naruto/Gate 2 - Import Team 7, Build 49 Roster & Win64 Verify Build")]
        public static void ImportAllAndBuildGate2Win64()
        {
            ImportTeam7AndBuildRoster();
            BuildGate2VerifyWin64();
        }

        [MenuItem("Tools/Naruto/Gate 2 - Import Team 7 & Build 49 Roster")]
        public static void ImportTeam7AndBuildRoster()
        {
            Debug.Log("[GATE2] === Importing Team 7 Heroes (Sasuke 168cm, Sakura 161cm, Kakashi 181cm) + 49 Roster ===");
            AssetDatabase.Refresh();

            var prefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

            // 1. Upgrade existing NarutoHero.prefab with HeroSignatureVFX & PartyMemberAI
            prefabs["Naruto"] = UpgradeNarutoHeroPrefab();

            // 2. Import Sasuke, Sakura, Kakashi
            foreach (var spec in Team7NewHeroes)
            {
                prefabs[spec.key] = ImportSingleHero(spec);
            }

            // 3. Build complete 49-character Cast Registry in Resources/
            var roster = Build49CharacterRoster(prefabs);

            // 4. Create Gate 2 Team 7 Showcase Scene with PartyManager + Companion AI
            CreateGate2ShowcaseScene(prefabs);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[GATE2] Complete! Team 7 heroes ready & {roster.entries.Count}/49 characters registered.");
        }

        static GameObject UpgradeNarutoHeroPrefab()
        {
            const string narutoPath = "Assets/Game/Characters/NarutoHero/NarutoHero.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(narutoPath);
            if (prefab == null)
                throw new InvalidOperationException($"Missing Gate 1 NarutoHero prefab at {narutoPath}");

            using (var scope = new PrefabUtility.EditPrefabContentsScope(narutoPath))
            {
                var root = scope.prefabContentsRoot;
                var sig = root.GetComponent<HeroSignatureVFX>() ?? root.AddComponent<HeroSignatureVFX>();
                sig.signatureType = HeroSignatureType.NarutoRasenganClone;
                sig.primaryVfxMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Characters/NarutoHero/Materials/NarutoHero_RasenganVFX.mat");
                sig.secondaryVfxMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Characters/NarutoHero/Materials/NarutoHero_SmokeVFX.mat");

                var ai = root.GetComponent<PartyMemberAI>() ?? root.AddComponent<PartyMemberAI>();
                ai.enabled = false;
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(narutoPath);
        }

        static GameObject ImportSingleHero(HeroSpec spec)
        {
            string heroDir = $"Assets/Game/Characters/{spec.key}Hero";
            string fbxPath = $"{heroDir}/{spec.key}_Hero.fbx";
            string texDir  = $"{heroDir}/Textures";
            string matDir  = $"{heroDir}/Materials";
            string prefabPath = $"{heroDir}/{spec.key}Hero.prefab";
            string ctrlPath   = $"{heroDir}/{spec.key}Hero.controller";

            Directory.CreateDirectory(matDir);

            // 1. BC7 Textures
            var texFiles = Directory.GetFiles(texDir, "*.png");
            foreach (var full in texFiles)
            {
                string assetPath = full.Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null) continue;
                bool isLinear = assetPath.EndsWith("_ILM.png", StringComparison.OrdinalIgnoreCase)
                             || assetPath.EndsWith("_SDF.png", StringComparison.OrdinalIgnoreCase);
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !isLinear;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.anisoLevel = 4;

                var win = ti.GetPlatformTextureSettings("Standalone");
                win.overridden = true;
                win.maxTextureSize = assetPath.Contains("SDF") ? 512 : (assetPath.Contains("Hair") ? 1024 : 2048);
                win.format = TextureImporterFormat.BC7;
                win.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(win);
                ti.SaveAndReimport();
            }

            // 2. Humanoid FBX + 18 Animation Clips
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null)
                throw new InvalidOperationException($"Hero FBX not found at {fbxPath}");

            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importBlendShapes = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.keepQuads = false;
            mi.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            mi.importVisibility = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;

            var defaultClips = mi.defaultClipAnimations;
            if (defaultClips != null && defaultClips.Length > 0)
            {
                var configured = new List<ModelImporterClipAnimation>();
                foreach (var src in defaultClips)
                {
                    string cleanName = src.name;
                    int bar = cleanName.LastIndexOf('|');
                    if (bar >= 0) cleanName = cleanName.Substring(bar + 1);
                    if (string.IsNullOrWhiteSpace(cleanName)) continue;

                    src.name = cleanName;
                    bool shouldLoop = LoopClips.Contains(cleanName);
                    src.loopTime = shouldLoop;
                    src.loopPose = shouldLoop;
                    src.lockRootRotation = true;
                    src.lockRootHeightY = true;
                    src.lockRootPositionXZ = true;
                    src.keepOriginalOrientation = true;
                    src.keepOriginalPositionY = true;
                    src.keepOriginalPositionXZ = true;
                    configured.Add(src);
                }
                mi.clipAnimations = configured.ToArray();
            }
            mi.SaveAndReimport();

            // 3. Materials (Naruto/AnimeCel Face SDF, Hair Sheen, Cloth + 2 serialized VFX materials)
            var matFace = CreateOrUpdateMaterial($"{matDir}/{spec.key}Hero_Face.mat", "Naruto/AnimeCel");
            matFace.SetTexture("_BaseMap",    AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{spec.key}_Face_BaseColor.png"));
            matFace.SetTexture("_ILMMap",     AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{spec.key}_Face_ILM.png"));
            matFace.SetTexture("_FaceSDFMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{spec.key}_Face_SDF.png"));
            matFace.SetColor("_BaseColor", Color.white);
            matFace.SetColor("_ShadowColor", new Color(0.84f, 0.69f, 0.68f, 1f));
            matFace.SetColor("_DeepShadowColor", new Color(0.72f, 0.56f, 0.58f, 1f));
            matFace.SetFloat("_IsFace", 1f);
            matFace.EnableKeyword("_FACE_SDF_ON");
            matFace.DisableKeyword("_HAIR_SHEEN_ON");
            matFace.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matFace.SetFloat("_UseBakedNormals", 1f);
            matFace.SetFloat("_FaceSDFSmooth", 0.045f);
            matFace.SetFloat("_OutlineWidth", 1.35f);
            matFace.SetColor("_OutlineColor", new Color(0.30f, 0.18f, 0.18f, 1f));
            matFace.SetFloat("_RimIntensity", 0.18f);
            matFace.SetFloat("_SpecIntensity", 0.25f);
            matFace.SetFloat("_Cull", 2f);
            matFace.SetFloat("_ShadowCull", 2f);
            EditorUtility.SetDirty(matFace);

            var matHair = CreateOrUpdateMaterial($"{matDir}/{spec.key}Hero_Hair.mat", "Naruto/AnimeCel");
            matHair.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{spec.key}_Hair_BaseColor.png"));
            matHair.SetTexture("_ILMMap",  AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{spec.key}_Hair_ILM.png"));
            matHair.SetColor("_BaseColor", Color.white);
            matHair.SetColor("_ShadowColor", spec.hairShadow);
            matHair.SetColor("_DeepShadowColor", spec.hairDeepShadow);
            matHair.SetFloat("_IsHair", 1f);
            matHair.EnableKeyword("_HAIR_SHEEN_ON");
            matHair.DisableKeyword("_FACE_SDF_ON");
            matHair.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matHair.SetFloat("_UseBakedNormals", 1f);
            matHair.SetFloat("_HairSheenIntensity", 0.48f);
            matHair.SetFloat("_OutlineWidth", 1.65f);
            matHair.SetColor("_OutlineColor", spec.hairOutline);
            matHair.SetFloat("_RimIntensity", 0.34f);
            matHair.SetFloat("_Cull", 0f);
            matHair.SetFloat("_ShadowCull", 0f);
            EditorUtility.SetDirty(matHair);

            var matCloth = CreateOrUpdateMaterial($"{matDir}/{spec.key}Hero_Cloth.mat", "Naruto/AnimeCel");
            matCloth.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{spec.key}_Cloth_BaseColor.png"));
            matCloth.SetTexture("_ILMMap",  AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{spec.key}_Cloth_ILM.png"));
            matCloth.SetColor("_BaseColor", Color.white);
            matCloth.SetColor("_ShadowColor", spec.clothShadow);
            matCloth.SetColor("_DeepShadowColor", spec.clothDeepShadow);
            matCloth.DisableKeyword("_FACE_SDF_ON");
            matCloth.DisableKeyword("_HAIR_SHEEN_ON");
            matCloth.EnableKeyword("_USE_BAKED_OUTLINE_NORMALS");
            matCloth.SetFloat("_UseBakedNormals", 1f);
            matCloth.SetFloat("_OutlineWidth", 1.60f);
            matCloth.SetColor("_OutlineColor", spec.clothOutline);
            matCloth.SetFloat("_SpecIntensity", 0.68f);
            matCloth.SetFloat("_RimIntensity", 0.28f);
            matCloth.SetFloat("_Cull", 0f);
            matCloth.SetFloat("_ShadowCull", spec.clothTwoSidedShadow ? 0f : 2f);
            EditorUtility.SetDirty(matCloth);

            var matVfx1 = CreateOrUpdateMaterial($"{matDir}/{spec.key}Hero_PrimaryVFX.mat", "Naruto/ChakraVFX");
            matVfx1.SetColor("_CoreColor", spec.vfx1Core);
            matVfx1.SetColor("_RimColor", spec.vfx1Rim);
            matVfx1.SetFloat("_SwirlFreq", 16f);
            matVfx1.SetFloat("_SwirlSpeed", 14f);
            matVfx1.SetFloat("_Alpha", 0.94f);
            EditorUtility.SetDirty(matVfx1);

            var matVfx2 = CreateOrUpdateMaterial($"{matDir}/{spec.key}Hero_SecondaryVFX.mat", "Naruto/ChakraVFX");
            matVfx2.SetColor("_CoreColor", spec.vfx2Core);
            matVfx2.SetColor("_RimColor", spec.vfx2Rim);
            matVfx2.SetFloat("_SwirlFreq", 12f);
            matVfx2.SetFloat("_SwirlSpeed", 9f);
            matVfx2.SetFloat("_Alpha", 0.88f);
            EditorUtility.SetDirty(matVfx2);

            // 4. Animator Controller
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = controller.layers[0].stateMachine;
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.name)
                .ToList();

            AnimatorState idleState = null;
            for (int i = 0; i < clips.Count; i++)
            {
                var st = sm.AddState(clips[i].name, new Vector3(260 + (i % 4) * 210, 40 + (i / 4) * 65, 0));
                st.motion = clips[i];
                if (string.Equals(clips[i].name, "Idle", StringComparison.OrdinalIgnoreCase))
                    idleState = st;
            }
            if (idleState != null) sm.defaultState = idleState;
            EditorUtility.SetDirty(controller);

            // 5. Build Hero Prefab
            var fbxModel = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxModel);
            instance.name = $"{spec.key}Hero";
            try
            {
                var lod0 = new List<Renderer>();
                var lod1 = new List<Renderer>();
                var lod2 = new List<Renderer>();
                var faceSmrs = new List<SkinnedMeshRenderer>();

                foreach (var smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = false;
                    if (smr.name.StartsWith("Face", StringComparison.OrdinalIgnoreCase))
                    {
                        smr.sharedMaterial = matFace;
                        smr.shadowCastingMode = ShadowCastingMode.On;
                        faceSmrs.Add(smr);
                    }
                    else if (smr.name.StartsWith("Hair", StringComparison.OrdinalIgnoreCase))
                    {
                        smr.sharedMaterial = matHair;
                        smr.shadowCastingMode = ShadowCastingMode.TwoSided;
                    }
                    else
                    {
                        smr.sharedMaterial = matCloth;
                        smr.shadowCastingMode = spec.clothTwoSidedShadow ? ShadowCastingMode.TwoSided : ShadowCastingMode.On;
                    }

                    if (smr.name.EndsWith("_LOD0", StringComparison.OrdinalIgnoreCase)) lod0.Add(smr);
                    else if (smr.name.EndsWith("_LOD1", StringComparison.OrdinalIgnoreCase)) lod1.Add(smr);
                    else if (smr.name.EndsWith("_LOD2", StringComparison.OrdinalIgnoreCase)) lod2.Add(smr);
                }

                var lodGroup = instance.GetComponent<LODGroup>() ?? instance.AddComponent<LODGroup>();
                lodGroup.SetLODs(new[]
                {
                    new LOD(0.36f, lod0.ToArray()),
                    new LOD(0.14f, lod1.ToArray()),
                    new LOD(0.02f, lod2.ToArray()),
                });
                lodGroup.RecalculateBounds();

                var anim = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                var ctrl = instance.AddComponent<NarutoHeroController>();
                ctrl.heroId = spec.heroId;
                ctrl.displayName = spec.displayName;
                ctrl.heightMeters = spec.heightMeters;
                ctrl.faceRenderers = faceSmrs.ToArray();
                ctrl.headBone = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;

                var sig = instance.AddComponent<HeroSignatureVFX>();
                sig.signatureType = spec.sigType;
                sig.primaryVfxMaterial = matVfx1;
                sig.secondaryVfxMaterial = matVfx2;

                var ai = instance.AddComponent<PartyMemberAI>();
                ai.enabled = false;

                var prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Debug.Log($"[GATE2] Imported {spec.key}Hero ({spec.heightMeters:F2}m, clips={clips.Count}, LOD0={lod0.Count})");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        static CharacterRosterDatabase Build49CharacterRoster(Dictionary<string, GameObject> heroPrefabs)
        {
            Directory.CreateDirectory("Assets/Game/Resources");
            var db = AssetDatabase.LoadAssetAtPath<CharacterRosterDatabase>(RosterAssetPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<CharacterRosterDatabase>();
                AssetDatabase.CreateAsset(db, RosterAssetPath);
            }
            db.entries = new List<CharacterRosterEntry>(49);

            void Add(string id, string nameVi, int wave, float cm, string village, CharacterRole role,
                     ChakraElement elem, string skillId, string skillVi, string ultVi,
                     int hp, int chakra, int atk, int def)
            {
                bool isHero = heroPrefabs.ContainsKey(id);
                string path = isHero
                    ? $"Assets/Game/Characters/{id}Hero/{id}Hero.prefab"
                    : $"Assets/Characters/{id}/{id}.prefab";
                GameObject pf = isHero ? heroPrefabs[id] : AssetDatabase.LoadAssetAtPath<GameObject>(path);

                db.entries.Add(new CharacterRosterEntry
                {
                    characterId = id,
                    displayNameVi = nameVi,
                    wave = wave,
                    heightCm = cm,
                    villageId = village,
                    role = role,
                    element = elem,
                    signatureSkillId = skillId,
                    signatureSkillNameVi = skillVi,
                    ultimateSkillNameVi = ultVi,
                    prefabPath = path,
                    prefab = pf,
                    isUpgradedHeroModel = isHero,
                    baseMaxHp = hp,
                    baseMaxChakra = chakra,
                    baseAttack = atk,
                    baseDefense = def,
                    dialogueGroupId = $"DLG_{id.ToUpperInvariant()}" // TODO_SUBTITLE
                });
            }

            // === WAVE 1: Đội 7 (Upgraded Sculpted Anime Hero Rigs — Shippuden heights) ===
            Add("Naruto",   "Uzumaki Naruto",  1, 166, "Konoha", CharacterRole.PlayableHero, ChakraElement.Wind,      "rasengan",        "Loa Toàn Hoàn (Rasengan)",       "Ảnh Phân Thân Đại Chiến",      1200, 300, 125, 65);
            Add("Sasuke",   "Uchiha Sasuke",   1, 168, "Konoha", CharacterRole.PlayableHero, ChakraElement.Lightning, "chidori",         "Thiên Điểu (Chidori)",           "Lôi Độn: Thiên Điểu Lưu",      1100, 260, 140, 58);
            Add("Sakura",   "Haruno Sakura",   1, 161, "Konoha", CharacterRole.PlayableHero, ChakraElement.Medical,   "cherry_impact",   "Anh Hoa Xung Kích",              "Chưởng Tiên Thuật Hồi Phục",   1150, 280, 118, 72);
            Add("Kakashi",  "Hatake Kakashi",  1, 181, "Konoha", CharacterRole.PlayableHero, ChakraElement.Lightning, "raikiri",         "Lôi Thiết (Raikiri)",            "Thần Uy (Kamui Giới Hạn)",     1250, 250, 138, 70);

            // === WAVE 2: Konoha 11 & Thầy Cô (15 nhân vật) ===
            Add("Hinata",   "Hyuga Hinata",    2, 160, "Konoha", CharacterRole.PlayableCore, ChakraElement.Taijutsu,  "twin_lion",       "Song Sư Quyền",                  "Bát Quái Không Chưởng",        1020, 220, 110, 62);
            Add("Shikamaru","Nara Shikamaru",  2, 170, "Konoha", CharacterRole.PlayableCore, ChakraElement.Shadow,    "shadow_bind",     "Ảnh Mô Phỏng Thuật",             "Ảnh Phùng Thuật",               980, 240, 102, 60);
            Add("RockLee",  "Rock Lee",        2, 172, "Konoha", CharacterRole.PlayableCore, ChakraElement.Taijutsu,  "leaf_hurricane",  "Mộc Diệp Toàn Phong",            "Bát Môn: Liên Hoa",            1180, 140, 142, 66);
            Add("Neji",     "Hyuga Neji",      2, 172, "Konoha", CharacterRole.PlayableCore, ChakraElement.Taijutsu,  "rotation",        "Hồi Thiên",                      "Bát Quái Lục Thập Tứ Chưởng",  1080, 230, 128, 68);
            Add("Choji",    "Akimichi Choji",  2, 172, "Konoha", CharacterRole.PartyAlly,    ChakraElement.Earth,     "human_boulder",   "Nhục Đạn Chiến Xa",              "Bội Hóa Thuật",                1350, 200, 116, 82);
            Add("Ino",      "Yamanaka Ino",    2, 162, "Konoha", CharacterRole.PartyAlly,    ChakraElement.Medical,   "mind_transfer",   "Tâm Chuyển Thân Thuật",          "Y Thuật Trị Liệu",              960, 250,  94, 58);
            Add("Kiba",     "Inuzuka Kiba",    2, 169, "Konoha", CharacterRole.PartyAlly,    ChakraElement.Wind,      "fang_over_fang",  "Nha Thông Nha",                  "Song Đầu Lang",                1080, 190, 122, 56);
            Add("Shino",    "Aburame Shino",   2, 175, "Konoha", CharacterRole.PartyAlly,    ChakraElement.Shadow,    "insect_sphere",   "Ký Hoại Trùng Cầu",              "Bí Thuật Trùng Ngọc",          1040, 240, 108, 64);
            Add("Tenten",   "Tenten",          2, 164, "Konoha", CharacterRole.PartyAlly,    ChakraElement.Taijutsu,  "twin_dragons",    "Song Thăng Long",                "Mưa Nhẫn Cụ",                   990, 200, 115, 58);
            Add("Sai",      "Sai",             2, 172, "Konoha", CharacterRole.PartyAlly,    ChakraElement.Shadow,    "super_beast",     "Siêu Thú Ngụy Họa",              "Hổ Thị Đạn",                   1020, 230, 112, 60);
            Add("Iruka",    "Umino Iruka",     2, 178, "Konoha", CharacterRole.QuestNPC,     ChakraElement.Fire,      "barrier_seal",    "Kết Giới Học Viện",              "Hỏa Độn Hộ Thân",               950, 200,  88, 65);
            Add("Asuma",    "Sarutobi Asuma",  2, 190, "Konoha", CharacterRole.QuestNPC,     ChakraElement.Wind,      "flying_swallow",  "Phi Yến Phong Nhận",             "Hỏa Độn: Hôi Tích Thiêu",      1220, 220, 130, 70);
            Add("Kurenai",  "Yuhi Kurenai",    2, 169, "Konoha", CharacterRole.QuestNPC,     ChakraElement.Genjutsu,  "tree_bind",       "Ma Huyễn: Thụ Phược Sát",        "Huyễn Hoa Lạc",                 980, 260, 100, 60);
            Add("MightGuy", "Might Guy",       2, 184, "Konoha", CharacterRole.QuestNPC,     ChakraElement.Taijutsu,  "morning_peacock", "Triêu Khổng Tước",               "Trú Hổ",                       1400, 180, 155, 76);
            Add("Yamato",   "Yamato",          2, 178, "Konoha", CharacterRole.QuestNPC,     ChakraElement.Earth,     "wood_prison",     "Mộc Độn: Tứ Trụ Lao",            "Mộc Độn: Đại Thụ Lâm",         1240, 260, 118, 80);

            // === WAVE 3: Sannin, Hokage & Ngũ Đại Kage / Làng khác (14 nhân vật) ===
            Add("Tsunade",  "Tsunade (Hokage V)", 3, 163, "Konoha",  CharacterRole.QuestNPC,     ChakraElement.Medical,   "heaven_kick",     "Thiên Thủ Cước",                 "Bách Hào Chi Thuật",           1450, 320, 148, 84);
            Add("Jiraiya",  "Jiraiya",            3, 191, "Yu",      CharacterRole.QuestNPC,     ChakraElement.Fire,      "giant_rasengan",  "Đại Ngọc Loa Toàn Hoàn",         "Tiên Thuật: Ngũ Hữu Vệ Môn",   1420, 310, 145, 78);
            Add("Hiruzen",  "Sarutobi Hiruzen",   3, 163, "Konoha",  CharacterRole.QuestNPC,     ChakraElement.Fire,      "dragon_flame",    "Hỏa Long Viêm Đạn",              "Ngũ Độn Đại Liên Đạn",         1280, 280, 136, 75);
            Add("Minato",   "Namikaze Minato",    3, 179, "Konoha",  CharacterRole.QuestNPC,     ChakraElement.Wind,      "flying_raijin",   "Phi Lôi Thần Thuật",             "Thiểm Quang Loa Toàn Hoàn",    1360, 300, 156, 72);
            Add("Kushina",  "Uzumaki Kushina",    3, 165, "Uzushio", CharacterRole.QuestNPC,     ChakraElement.Wind,      "adamantine_chain","Kim Cương Phong Tỏa",            "Kết Giới Uzushio",             1260, 320, 124, 74);
            Add("Hashirama","Senju Hashirama",    3, 185, "Valley",  CharacterRole.QuestNPC,     ChakraElement.Earth,     "deep_forest",     "Mộc Độn: Thụ Giới Giáng Đản",    "Chân Số Thiên Thủ",            1650, 380, 165, 92);
            Add("Tobirama", "Senju Tobirama",     3, 182, "Konoha",  CharacterRole.QuestNPC,     ChakraElement.Water,     "water_sever",     "Thủy Độn: Thủy Đoạn Ba",         "Phi Lôi Thần Trảm",            1420, 300, 146, 80);
            Add("Gaara",    "Gaara (Kazekage V)", 3, 166, "Suna",    CharacterRole.PlayableCore, ChakraElement.Earth,     "sand_coffin",     "Sa Bộc Tống Táng",               "Sa Bộc Đại Táng",              1320, 320, 134, 88);
            Add("Temari",   "Temari",             3, 165, "Suna",    CharacterRole.PartyAlly,    ChakraElement.Wind,      "wind_scythe",     "Đại Liêm Dứu Thuật",             "Phong Độn: Quải Võng",         1060, 230, 122, 62);
            Add("Kankuro",  "Kankuro",            3, 175, "Suna",    CharacterRole.QuestNPC,     ChakraElement.Earth,     "puppet_trap",     "Khôi Lỗi: Ô Nha",                "Hắc Bí Kỹ: Cơ Cơ Nhất Phát",   1100, 220, 118, 66);
            Add("Onoki",    "Onoki (Tsuchikage)", 3, 130, "Iwa",     CharacterRole.QuestNPC,     ChakraElement.Earth,     "particle_style",  "Trần Độn: Nguyên Giới Bác Ly",   "Thổ Độn: Gia Trọng Nham",      1200, 310, 152, 74);
            Add("A",        "A (Raikage IV)",     3, 198, "Kumo",    CharacterRole.QuestNPC,     ChakraElement.Lightning, "lariat",          "Lôi Lê Nhiệt Đao",               "Lôi Độn Hộ Khải",              1550, 280, 158, 86);
            Add("KillerBee","Killer Bee",         3, 192, "Kumo",    CharacterRole.PartyAlly,    ChakraElement.Lightning, "acrobat_blades",  "Thất Kiếm Hoang Vũ",             "Bát Vĩ Lôi Lê",                1480, 340, 148, 80);
            Add("Mei",      "Mei Terumi (Mizukage)", 3, 174, "Kiri", CharacterRole.QuestNPC,     ChakraElement.Water,     "lava_burst",      "Dung Độn: Dung Quái Chi Thuật",  "Thủy Long Đạn",                1280, 300, 140, 74);

            // === WAVE 4: Akatsuki, Phản Diện & Thế Hệ Mới (16 nhân vật) ===
            Add("Itachi",     "Uchiha Itachi",     4, 178, "Konoha", CharacterRole.PlayableCore, ChakraElement.Fire,      "amaterasu",       "Thiên Chiếu (Amaterasu)",        "Nguyệt Độc (Tsukuyomi)",       1260, 310, 156, 74);
            Add("Orochimaru", "Orochimaru",        4, 172, "Oto",    CharacterRole.Boss,         ChakraElement.Earth,     "shadow_snakes",   "Tiềm Ảnh Đa Xà Thủ",             "Thảo Thế Kiếm",                2600, 360, 145, 78);
            Add("Kabuto",     "Yakushi Kabuto",    4, 177, "Oto",    CharacterRole.Boss,         ChakraElement.Medical,   "chakra_scalpel",  "Chakra Đao Giải Phẫu",           "Tiên Thuật Bạch Kích",         2200, 340, 132, 74);
            Add("Kisame",     "Hoshigaki Kisame",  4, 195, "Kiri",   CharacterRole.Boss,         ChakraElement.Water,     "shark_bomb",      "Thủy Độn: Đại Giao Đạn",         "Đại Bộc Thủy Xung Ba",         3000, 420, 154, 86);
            Add("Deidara",    "Deidara",           4, 166, "Suna",   CharacterRole.Boss,         ChakraElement.Earth,     "c2_clay",         "Khởi Bộc Niên Thổ C2",           "C3 Nghệ Thuật Bùng Nổ",        2400, 340, 152, 68);
            Add("Sasori",     "Sasori",            4, 164, "Suna",   CharacterRole.Boss,         ChakraElement.Earth,     "iron_sand",       "Sa Thiết Thời Vũ",               "Xích Bí Kỹ: Bách Cơ Thao Diễn",2550, 340, 146, 80);
            Add("Hidan",      "Hidan",             4, 177, "Yu",     CharacterRole.Boss,         ChakraElement.Taijutsu,  "crimson_scythe",  "Tam Nhận Liêm Trảm",             "Chú Thuật Tử Tư Bằng Huyết",   2800, 220, 142, 82);
            Add("Kakuzu",     "Kakuzu",            4, 185, "Taki",   CharacterRole.Boss,         ChakraElement.Fire,      "searing_migraine","Hỏa Độn: Đầu Khắc Khổ",          "Địa Oán Ngu Ngũ Tâm",          2950, 380, 150, 88);
            Add("Pain",       "Pain (Thiên Đạo)",  4, 176, "Ame",    CharacterRole.Boss,         ChakraElement.Wind,      "almighty_push",   "Thần La Thiên Chinh",            "Địa Bộc Thiên Tinh",           3600, 480, 168, 92);
            Add("Konan",      "Konan",             4, 169, "Ame",    CharacterRole.Boss,         ChakraElement.Wind,      "paper_shuriken",  "Thức Chỉ Chi Vũ",                "Thần Chi Chỉ Giả",             2450, 350, 138, 74);
            Add("Obito",      "Uchiha Obito",      4, 175, "Iron",   CharacterRole.Boss,         ChakraElement.Fire,      "blast_wave",      "Hỏa Độn: Bộc Phong Loạn Vũ",     "Thần Uy Toàn Khung",           3800, 460, 172, 90);
            Add("Madara",     "Uchiha Madara",     4, 179, "Valley", CharacterRole.Boss,         ChakraElement.Fire,      "majestic_flame",  "Hỏa Độn: Hào Hỏa Diệt Khước",    "Thiên Ngại Chấn Tinh",         4500, 560, 188, 98);
            Add("Konohamaru", "Sarutobi Konohamaru",4,141, "Konoha", CharacterRole.QuestNPC,     ChakraElement.Wind,      "mini_rasengan",   "Tiểu Loa Toàn Hoàn",             "Hỏa Độn: Hôi Tích Thiêu",       920, 210, 102, 55);
            Add("Boruto",     "Uzumaki Boruto",    4, 145, "Konoha", CharacterRole.TownNPC,      ChakraElement.Lightning, "vanishing_orb",   "Loa Toàn Hoàn Ẩn Hình",          "Lôi Tiễn",                      900, 200,  98, 52);
            Add("Sarada",     "Uchiha Sarada",     4, 147, "Konoha", CharacterRole.TownNPC,      ChakraElement.Fire,      "fireball",        "Hào Hỏa Cầu",                    "Quái Lực Trảm",                 900, 210, 100, 54);
            Add("Mitsuki",    "Mitsuki",           4, 149, "Konoha", CharacterRole.TownNPC,      ChakraElement.Wind,      "wind_break",      "Phong Độn: Đột Phá",             "Lôi Xà",                        940, 230, 104, 56);

            int missingPrefabs = db.entries.Count(e => e.prefab == null);
            EditorUtility.SetDirty(db);
            Debug.Log($"[GATE2] Populated CharacterRosterDatabase: {db.entries.Count} characters (missingPrefabs={missingPrefabs}).");
            return db;
        }

        static void CreateGate2ShowcaseScene(Dictionary<string, GameObject> heroPrefabs)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.80f, 0.88f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.53f, 0.56f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.32f, 1f);

            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.91f);
            sun.intensity = 1.18f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(38f, 145f, 0f);
            RenderSettings.sun = sun;

            var streetFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Shared/KonohaStreet.fbx");
            var streetMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Shared/StreetPaint.mat");
            if (streetFbx != null)
            {
                var street = (GameObject)PrefabUtility.InstantiatePrefab(streetFbx);
                street.name = "KonohaStreet";
                foreach (var mr in street.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (streetMat != null) mr.sharedMaterial = streetMat;
                    bool flatGround = mr.name == "Land" || mr.name == "Avenue" || mr.name == "Canal";
                    mr.shadowCastingMode = flatGround ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    if (flatGround && mr.GetComponent<MeshCollider>() == null)
                        mr.gameObject.AddComponent<MeshCollider>();
                }
            }

            // Instantiate Team 7 side-by-side showing Shippuden relative heights:
            // Naruto (166cm) | Sasuke (168cm) | Sakura (161cm) | Kakashi (181cm)
            var partyGo = new GameObject("Team7PartyManager");
            var party = partyGo.AddComponent<PartyManager>();
            var placements = new (string key, string disp, float x, float hp, float chakra, float atk, float def, bool healer)[]
            {
                ("Naruto",  "Uzumaki Naruto", -1.65f, 1200f, 300f, 125f, 65f, false),
                ("Sasuke",  "Uchiha Sasuke",  -0.55f, 1100f, 260f, 140f, 58f, false),
                ("Sakura",  "Haruno Sakura",   0.55f, 1150f, 280f, 118f, 72f, true),
                ("Kakashi", "Hatake Kakashi",  1.65f, 1250f, 250f, 138f, 70f, false),
            };

            foreach (var p in placements)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefabs[p.key]);
                inst.name = $"{p.key}Hero";
                inst.transform.position = new Vector3(p.x, 0.145f, 26.0f);
                inst.transform.rotation = Quaternion.identity;

                party.members.Add(new PartyMemberState
                {
                    characterId = p.key,
                    displayName = p.disp,
                    actorObject = inst,
                    heroController = inst.GetComponent<NarutoHeroController>(),
                    signatureVfx = inst.GetComponent<HeroSignatureVFX>(),
                    companionAi = inst.GetComponent<PartyMemberAI>(),
                    maxHp = p.hp,
                    currentHp = p.hp,
                    maxChakra = p.chakra,
                    currentChakra = p.chakra,
                    maxStamina = 100f,
                    currentStamina = 100f,
                    attackPower = p.atk,
                    defense = p.def,
                    isHealer = p.healer
                });
            }

            // Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.68f, 0.83f, 0.95f, 1f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 240f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.transform.position = new Vector3(0.0f, 1.18f, 30.8f);
            camGo.transform.LookAt(new Vector3(0.0f, 0.96f, 26.0f));

            EditorSceneManager.SaveScene(scene, ShowcaseScenePath);
            var buildScenes = EditorBuildSettings.scenes.ToList();
            if (!buildScenes.Any(s => s.path == ShowcaseScenePath))
            {
                buildScenes.Add(new EditorBuildSettingsScene(ShowcaseScenePath, true));
                EditorBuildSettings.scenes = buildScenes.ToArray();
            }
            Debug.Log($"[GATE2] Saved Showcase Scene: {ShowcaseScenePath}");
        }

        public static void BuildGate2VerifyWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();

            string outPath = "Builds/Gate2_Team7Verify_Dev/Naruto_Gate2_Verify.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ShowcaseScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log($"[GATE2_BUILD] Building {outPath}...");
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Gate 2 Verify build failed: {rep.summary.result}, errors={rep.summary.totalErrors}");
            Debug.Log($"[GATE2_BUILD] Succeeded: {outPath} ({rep.summary.totalSize / (1024f * 1024f):F1} MB in {rep.summary.totalTime.TotalSeconds:F1}s, warnings={rep.summary.totalWarnings})");
        }

        static Material CreateOrUpdateMaterial(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
                throw new InvalidOperationException($"Shader not found: {shaderName}");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            return mat;
        }
    }
}
