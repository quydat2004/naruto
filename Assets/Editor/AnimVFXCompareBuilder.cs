using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NarutoGame.EditorTools
{
    public static class AnimVFXCompareBuilder
    {
        public static void BuildBeforeBaselineWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();
            string outPath = "Builds/AnimVFX_Before_Dev/Naruto_AnimVFX_Before.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Gate3OpenWorldBuilder.OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"BEFORE baseline build failed: {rep.summary.result}");
            Debug.Log($"[ANIMVFX_BEFORE_BUILD] Succeeded: {outPath} ({rep.summary.totalTime.TotalSeconds:F1}s)");
        }
    }
}
