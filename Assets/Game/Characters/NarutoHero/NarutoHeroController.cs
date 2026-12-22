using System;
using System.Collections.Generic;
using UnityEngine;

namespace NarutoGame.Characters
{
    /// <summary>
    /// Hero Character Controller for Naruto Shippuden (166cm) & shared base for Gate 2+ anime heroes.
    /// Drives:
    ///   - Genshin-style Face Shadow SDF head forward/right shader properties
    ///   - 12 Facial Blendshapes with natural blink + expression layering
    ///   - 18-clip Humanoid Animator state playback + Rasengan / Shadow Clone / Kunai VFX hooks
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class NarutoHeroController : MonoBehaviour
    {
        static readonly int PropFaceForward = Shader.PropertyToID("_FaceForward");
        static readonly int PropFaceRight   = Shader.PropertyToID("_FaceRight");

        [Header("Hero Metadata")]
        public string heroId = "naruto_shippuden";
        public string displayName = "Uzumaki Naruto";
        public float heightMeters = 1.66f;
        public bool isClone = false;

        [Header("References")]
        public Transform headBone;
        public SkinnedMeshRenderer[] faceRenderers;
        public NarutoHeroVFX vfx;

        [Header("Facial Expressions")]
        public bool autoBlink = true;
        [Range(0f, 1f)] public float smile;
        [Range(0f, 1f)] public float angry;
        [Range(0f, 1f)] public float surprise;
        [Range(0f, 1f)] public float talk;
        [Range(0f, 1f)] public float serious;
        [Range(-1f, 1f)] public float gazeX;
        [Range(-1f, 1f)] public float gazeY;

        [NonSerialized] public string currentAction = "Idle";
        [NonSerialized] public float actionElapsed;

        Animator _animator;
        MaterialPropertyBlock _faceMpb;
        readonly Dictionary<string, int>[] _blendMaps = new Dictionary<string, int>[4];

        public Animator Animator => _animator ? _animator : (_animator = GetComponent<Animator>());

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _faceMpb = new MaterialPropertyBlock();
            if (vfx == null && !isClone)
                vfx = GetComponent<NarutoHeroVFX>();

            AutoBindReferences();
        }

        public void AutoBindReferences()
        {
            if (headBone == null && Animator != null && Animator.isHuman)
                headBone = Animator.GetBoneTransform(HumanBodyBones.Head);

            if (faceRenderers == null || faceRenderers.Length == 0)
            {
                var found = new List<SkinnedMeshRenderer>();
                foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
                        found.Add(smr);
                }
                faceRenderers = found.ToArray();
            }

            for (int i = 0; i < faceRenderers.Length && i < _blendMaps.Length; i++)
            {
                var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var mesh = faceRenderers[i] != null ? faceRenderers[i].sharedMesh : null;
                if (mesh != null)
                {
                    for (int b = 0; b < mesh.blendShapeCount; b++)
                    {
                        string bName = mesh.GetBlendShapeName(b);
                        int dot = bName.LastIndexOf('.');
                        if (dot >= 0) bName = bName.Substring(dot + 1);
                        map[bName] = b;
                    }
                }
                _blendMaps[i] = map;
            }
        }

        public void PlayAction(string stateName, float fadeSeconds = 0.08f)
        {
            if (Animator == null || Animator.runtimeAnimatorController == null || string.IsNullOrEmpty(stateName))
                return;

            currentAction = stateName;
            actionElapsed = 0f;

            if (fadeSeconds <= 0f)
                Animator.Play("Base Layer." + stateName, 0, 0f);
            else
                Animator.CrossFadeInFixedTime("Base Layer." + stateName, fadeSeconds, 0, 0f);

            if (!isClone && vfx != null)
            {
                if (stateName == "ShadowClone")
                    vfx.TriggerShadowCloneBurst(2.4f);
                else if (stateName == "KunaiThrow")
                    vfx.SpawnKunaiProjectile();
                else if (stateName != "Rasengan")
                    vfx.SetRasenganActive(false);
            }
        }

        public void SampleActionAt(string stateName, float normalizedTime)
        {
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            currentAction = stateName;
            Animator.Play("Base Layer." + stateName, 0, Mathf.Clamp01(normalizedTime));
            Animator.Update(0f);
            UpdateFaceSdfVectors();
            UpdateExpressions(0f);

            if (!isClone && vfx != null)
            {
                bool showRasengan = stateName == "Rasengan" && normalizedTime >= 0.15f && normalizedTime <= 0.90f;
                vfx.SetRasenganActive(showRasengan, normalizedTime);
            }
        }

        void LateUpdate()
        {
            actionElapsed += Time.deltaTime;
            UpdateFaceSdfVectors();

            float blinkWeight = 0f;
            if (autoBlink)
            {
                float cycle = Mathf.Repeat(Time.time, 3.8f);
                blinkWeight = Mathf.Clamp01(1f - Mathf.Abs(cycle - 0.12f) * 12f);
            }
            UpdateExpressions(blinkWeight);

            if (!isClone && vfx != null)
            {
                if (currentAction == "Rasengan")
                {
                    float norm = Animator.GetCurrentAnimatorStateInfo(0).IsName("Rasengan")
                        ? Mathf.Repeat(Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f)
                        : Mathf.Clamp01(actionElapsed / 1.2f);
                    vfx.SetRasenganActive(norm >= 0.12f && norm <= 0.92f, norm);
                }
                else
                {
                    vfx.SetRasenganActive(false);
                }
            }
        }

        void UpdateFaceSdfVectors()
        {
            if (faceRenderers == null || faceRenderers.Length == 0) return;
            Transform refT = headBone != null ? headBone : transform;
            Vector3 fwd = refT.forward;
            Vector3 right = refT.right;

            // Head bone in Unity Humanoid typically aligns forward with character forward
            if (Vector3.Dot(fwd, transform.forward) < 0.25f)
            {
                fwd = transform.forward;
                right = transform.right;
            }

            _faceMpb.SetVector(PropFaceForward, new Vector4(fwd.x, fwd.y, fwd.z, 0f));
            _faceMpb.SetVector(PropFaceRight, new Vector4(right.x, right.y, right.z, 0f));

            for (int i = 0; i < faceRenderers.Length; i++)
            {
                if (faceRenderers[i] != null)
                    faceRenderers[i].SetPropertyBlock(_faceMpb);
            }
        }

        void UpdateExpressions(float blinkWeight)
        {
            if (faceRenderers == null) return;
            bool combatPose = currentAction == "Combo1" || currentAction == "Combo2" || currentAction == "Combo3"
                           || currentAction == "Rasengan" || currentAction == "KunaiThrow";
            float effectiveAngry = Mathf.Max(angry, combatPose ? 0.55f : 0f);
            float gazeAtten = 1f - blinkWeight;

            for (int i = 0; i < faceRenderers.Length && i < _blendMaps.Length; i++)
            {
                var smr = faceRenderers[i];
                var map = _blendMaps[i];
                if (smr == null || map == null) continue;

                SetBlend(smr, map, "Blink", blinkWeight);
                SetBlend(smr, map, "Smile", smile);
                SetBlend(smr, map, "Angry", effectiveAngry);
                SetBlend(smr, map, "Surprise", surprise);
                SetBlend(smr, map, "Talk", talk);
                SetBlend(smr, map, "Serious", serious);
                SetBlend(smr, map, "LookLeft", Mathf.Clamp01(gazeX) * gazeAtten);
                SetBlend(smr, map, "LookRight", Mathf.Clamp01(-gazeX) * gazeAtten);
                SetBlend(smr, map, "LookUp", Mathf.Clamp01(gazeY) * gazeAtten);
                SetBlend(smr, map, "LookDown", Mathf.Clamp01(-gazeY) * gazeAtten);
            }
        }

        static void SetBlend(SkinnedMeshRenderer smr, Dictionary<string, int> map, string name, float value01)
        {
            if (map.TryGetValue(name, out int idx))
                smr.SetBlendShapeWeight(idx, Mathf.Clamp01(value01) * 100f);
        }
    }
}
