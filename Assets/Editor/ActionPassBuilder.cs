using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace NarutoGame.EditorTools
{
    public static class ActionPassBuilder
    {
        const string Root = "Assets/Game/VerticalSlice/NarutoV2/";
        const string File = Root + "ActionPass.fbx";
        const string Controller = Root + "NarutoHeroV2.controller";
        static readonly Dictionary<string,int> Frames = new Dictionary<string,int>
        {
            {"Combo1",20}, {"Combo2",22}, {"Combo3",32}, {"KunaiThrow",25},
            {"Dash",15}, {"Dodge",15}, {"Jump",30}, {"Fall",48}, {"Land",24},
            {"Guard",72}, {"Hit",26}
        };

        internal static Dictionary<string,AnimationClip> Import()
        {
            var importer = AssetImporter.GetAtPath(File) as ModelImporter;
            if (!importer) throw new InvalidOperationException("Bake ActionPass.fbx from the supplied rig first.");
            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(Root + "Naruto_Hero_V2.fbx");
            if (!avatar || !avatar.isHuman) throw new InvalidOperationException("V2 avatar is missing");
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            var takes = importer.defaultClipAnimations;
            foreach (var take in takes)
            {
                var name = take.name.Split('|').Last().Replace("Motion_", "");
                if (!Frames.ContainsKey(name)) throw new InvalidOperationException("Unexpected take " + name);
                take.name = name;
                take.loopTime = take.loopPose = name == "Fall" || name == "Guard";
                take.lockRootRotation = take.lockRootHeightY = take.lockRootPositionXZ = true;
                take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(File).OfType<AnimationClip>()
                .Where(c => Frames.ContainsKey(c.name)).ToDictionary(c => c.name);
            foreach (var pair in Frames)
            {
                if (!clips.TryGetValue(pair.Key, out var clip) || !clip.humanMotion ||
                    Mathf.Abs(clip.length * 60f - pair.Value) > .1f)
                    throw new InvalidOperationException($"Invalid motion {pair.Key} length={clip?.length} human={clip?.humanMotion}");
                Debug.Log($"[Motion] {pair.Key} {clip.length:F3}s");
            }
            return clips;
        }

        [MenuItem("Tools/Naruto/Animation/Refresh V2 action clips")]
        public static void Refresh()
        {
            var motions = Import();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            var states = controller.layers[0].stateMachine.states.ToDictionary(child => child.state.name, child => child.state);
            foreach (var clip in motions)
            {
                var state = states[clip.Key];
                state.motion = clip.Value;
                EditorUtility.SetDirty(state);
            }
            AssetDatabase.SaveAssets();
        }

        public static void RefreshAndBuild()
        {
            Refresh();
            VerticalSliceSceneBuilder.BuildVerticalSliceWin64();
        }
    }
}
