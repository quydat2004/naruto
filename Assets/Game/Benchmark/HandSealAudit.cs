#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using NarutoGame.Characters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    // Unity -batchmode -nographics -executeMethod NarutoGame.Benchmark.HandSealAudit.Run -sealqa
    public sealed class HandSealAudit : MonoBehaviour
    {
        public static void Run()
        {
            if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "-sealqa") < 0)
                throw new InvalidOperationException("Run in batch mode with -sealqa.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod]
        static void StartAudit()
        {
            if (Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-sealqa") >= 0)
                new GameObject("Seal QA").AddComponent<HandSealAudit>();
        }

        int _errors;
        void Check(bool pass, string message)
        {
            if (pass) return;
            _errors++;
            Debug.LogError("Seal QA: " + message);
        }

        IEnumerator Start()
        {
            Time.captureFramerate = 120;
            Camera camera = null;
            bool video = Array.IndexOf(Environment.GetCommandLineArgs(), "-sealvideo") >= 0;
            if (video || Array.IndexOf(Environment.GetCommandLineArgs(), "-sealframes") >= 0)
            {
                camera = new GameObject("Seal Preview").AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.095f, .14f, .21f);
                camera.fieldOfView = 31;
                camera.nearClipPlane = .02f;
                var sun = new GameObject("Key").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = .80f;
                sun.transform.rotation = Quaternion.Euler(38, 12, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.32f,.34f,.38f);
            }
            foreach (string name in new[] { "NarutoV2", "Naruto", "Sasuke", "Sakura", "Kakashi" })
            {
                string path = name == "NarutoV2" ? "VerticalSlice/NarutoV2/NarutoHeroV2" :
                    $"Characters/{name}Hero/{name}Hero";
                var actor = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/" + path + ".prefab"),
                    new Vector3(8, 0, -6), Quaternion.Euler(0, 137, 0));
                var fx = actor.GetComponent<HeroSignatureVFX>();
                var hero = actor.GetComponent<NarutoHeroController>();
                var animator = hero.Animator;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
                var left = Bone(HumanBodyBones.LeftHand);
                var right = Bone(HumanBodyBones.RightHand);
                var li = Bone(HumanBodyBones.LeftIndexIntermediate);
                var ri = Bone(HumanBodyBones.RightIndexIntermediate);
                foreach (bool ultimate in new[] { false, true })
                {
                    string label = name + (ultimate ? "_Q" : "_E");
                    hero.PlayAction("Idle", 0);
                    for (int j = 0; j < 10; j++) yield return null;
                    var center = Bone(HumanBodyBones.Head).position + actor.transform.forward * .17f - Vector3.up * .13f;
                    hero.PlayAction(ultimate || name == "Sakura" ? "ShadowClone" : "Rasengan", .05f, true);
                    if (ultimate) fx.TriggerSecondarySkill(); else fx.TriggerPrimarySkill();
                    float start = Time.time, closest = 10, jump = 0, angle = 0;
                    Vector3 l = left.position, r = right.position;
                    Quaternion ql = left.rotation, qr = right.rotation;
                    while (Time.time - start < .58f)
                    {
                        yield return null;
                        float age = Time.time - start - Time.deltaTime;
                        if (age < .35f)
                        {
                            jump = Mathf.Max(jump, Vector3.Distance(left.position,l), Vector3.Distance(right.position,r));
                            angle = Mathf.Max(angle, Quaternion.Angle(left.rotation,ql), Quaternion.Angle(right.rotation,qr));
                        }
                        l = left.position; r = right.position;
                        ql = left.rotation; qr = right.rotation;
                        int show = ultimate ? (name == "Kakashi" ? 27 : 21) :
                            (name == "Sakura" ? 10 : name.StartsWith("Naruto") ? 15 : 28);
                        int frame = Mathf.RoundToInt(age * 120);
                        if (camera && frame == show)
                        {
                            var focus = Vector3.Lerp((l+r)*.5f, Bone(HumanBodyBones.Head).position, .54f);
                            camera.transform.position = focus + actor.transform.rotation * new Vector3(.12f,.065f,1.44f);
                            camera.transform.LookAt(focus);
                            Capture(camera, label);
                        }
                        if (video && frame >= 0 && frame < 64)
                        {
                            camera.transform.position = center + actor.transform.rotation * new Vector3(.19f,.07f,1.86f);
                            camera.transform.LookAt(center);
                            Capture(camera, label, frame);
                        }
                        if (age < .04f || age > .23f) continue;
                        closest = Mathf.Min(closest, Vector3.Distance(l,r));
                        if (ultimate && name.StartsWith("Naruto") && age > .15f)
                        {
                            Check(Vector3.Distance(li.position, ri.position) < .05f, label + " index contact");
                            Check(Mathf.Abs(Vector3.Dot(li.up,ri.up)) < .25f, label + " crossing");
                        }
                    }
                    Debug.Log($"Seal QA {label}: closest wrists={closest:F3}m, max step={jump:F3}m, wrist={angle:F1}deg, impact={fx.ImpactAge:F3}s, IK={fx.PoseFrames}");
                    Check(closest < .19f && fx.PoseFrames > 0, label + " pose");
                    Check(jump < .23f && angle < 58f, label + " discontinuity");
                    float strike = ultimate ? (name == "Sakura" ? HeroSignatureVFX.HealTime : HeroSignatureVFX.SealTime)
                        : (name == "Sakura" ? HeroSignatureVFX.SlamTime : HeroSignatureVFX.ThrustTime);
                    Check(Mathf.Abs(fx.ImpactAge - strike) <= .012f, label + " timing");
                    fx.CancelCast();
                }
                Destroy(actor);
                yield return null;
            }
            Debug.Log("Seal QA errors=" + _errors);
            EditorApplication.Exit(_errors == 0 ? 0 : 1);
        }

        static void Capture(Camera camera, string label, int frame = -1)
        {
            var previous = RenderTexture.active;
            bool video = frame >= 0;
            var target = RenderTexture.GetTemporary(video ? 960 : 1080, video ? 960 : 900, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                string folder = video ? "Logs/SealFrames" : "Docs/HandSeals";
                Directory.CreateDirectory(folder);
                if (video) File.WriteAllBytes($"{folder}/{label}_{frame:00}.jpg", image.EncodeToJPG(96));
                else File.WriteAllBytes($"{folder}/{label}.png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }
    }
}
#endif
