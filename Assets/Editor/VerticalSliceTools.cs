using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NarutoGame.EditorTools
{
    public static class VerticalSliceTools
    {
        public static void BuildDiagnosisBeforeWin64()
        {
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();
            string outPath = "Builds/VS_Diagnosis_Before/Naruto_VSDiag_Before.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Gate3OpenWorldBuilder.OpenWorldScenePath },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            if (rep.summary.result != BuildResult.Succeeded)
                throw new Exception($"Diagnosis Before build failed: {rep.summary.result}");
            Debug.Log($"[VS_DIAG_BUILD] Succeeded: {outPath} ({rep.summary.totalTime.TotalSeconds:F1}s)");
        }
    }
}
