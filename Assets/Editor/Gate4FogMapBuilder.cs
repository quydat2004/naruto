using System;
using System.IO;
using NarutoGame.Map;
using NarutoGame.Party;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Gate 4 Fog-of-War & World Map Builder:
    ///   - Imports Assets/Game/Resources/WorldMap_Base.png cleanly (BC7 2048px)
    ///   - Creates serialized FogOfWarMapUI.mat
    ///   - Adds FogOfWarSystem & WorldMapAndMinimapUI into OpenWorld_Shinobi.unity
    ///   - Builds standalone Win64 Gate 4 verification executable
    /// </summary>
    public static class Gate4FogMapBuilder
    {
        const string MapTexPath = "Assets/Game/Resources/WorldMap_Base.png";
        const string MapMatPath = "Assets/Game/Map/Materials/FogOfWarMapUI.mat";

        [MenuItem("Tools/Naruto/Gate 4 - Wire Fog of War, World Map & Build Win64 Verify")]
        public static void WireAndBuildGate4Win64()
        {
            WireFogAndWorldMapIntoOpenWorld();
            BuildGate4VerifyWin64();
        }

        [MenuItem("Tools/Naruto/Gate 4 - Wire Fog of War into OpenWorld_Shinobi")]
        public static void WireFogAndWorldMapIntoOpenWorld()
        {
            Debug.Log("[GATE4] === Wiring 2048x2048 Fog-of-War & Interactive World Map into OpenWorld_Shinobi ===");
            AssetDatabase.Refresh();
            Directory.CreateDirectory("Assets/Game/Map/Materials");

            // 1. Configure WorldMap_Base.png import settings cleanly
            var ti = AssetImporter.GetAtPath(MapTexPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                var win = ti.GetPlatformTextureSettings("Standalone");
                win.overridden = true;
                win.maxTextureSize = 2048;
                win.format = TextureImporterFormat.BC7;
                win.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(win);
                ti.SaveAndReimport();
            }

            // 2. Create serialized FogOfWarMapUI material
            var sh = Shader.Find("Naruto/FogOfWarMapUI");
            if (sh == null) throw new InvalidOperationException("Missing shader Naruto/FogOfWarMapUI");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MapMatPath);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, MapMatPath);
            }
            else mat.shader = sh;
            EditorUtility.SetDirty(mat);

            // 3. Open OpenWorld_Shinobi.unity and add/update FogOfWarSystem + WorldMapAndMinimapUI
            var scene = EditorSceneManager.OpenScene(Gate3OpenWorldBuilder.OpenWorldScenePath, OpenSceneMode.Single);

            var existingFog = UnityEngine.Object.FindObjectOfType<FogOfWarSystem>();
            GameObject fogGo = existingFog != null ? existingFog.gameObject : new GameObject("FogOfWarSystem");
            var fog = existingFog ?? fogGo.AddComponent<FogOfWarSystem>();

            var party = UnityEngine.Object.FindObjectOfType<PartyManager>();
            if (party != null && party.members.Count > 0 && party.members[0].actorObject != null)
                fog.trackedPlayer = party.members[0].actorObject.transform;

            var existingUi = UnityEngine.Object.FindObjectOfType<WorldMapAndMinimapUI>();
            GameObject uiGo = existingUi != null ? existingUi.gameObject : new GameObject("WorldMapAndMinimapUI");
            var mapUi = existingUi ?? uiGo.AddComponent<WorldMapAndMinimapUI>();
            mapUi.worldMapBaseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(MapTexPath);
            mapUi.fogMapMaterialTemplate = mat;

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[GATE4] OpenWorld_Shinobi wired cleanly with FogOfWarSystem & WorldMapAndMinimapUI!");
        }

        public static void BuildGate4VerifyWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();

            string outPath = "Builds/Gate4_FogVerify_Dev/Naruto_Gate4_Verify.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Gate3OpenWorldBuilder.OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log($"[GATE4_BUILD] Building {outPath}...");
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Gate 4 Verify build failed: {rep.summary.result}, errors={rep.summary.totalErrors}");
            Debug.Log($"[GATE4_BUILD] Succeeded: {outPath} ({rep.summary.totalSize / (1024f * 1024f):F1} MB in {rep.summary.totalTime.TotalSeconds:F1}s)");
        }
    }
}
