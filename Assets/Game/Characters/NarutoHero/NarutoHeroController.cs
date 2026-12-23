using System;
using System.Collections.Generic;
using NarutoGame.Animation;
using NarutoGame.VFX;
using UnityEngine;

namespace NarutoGame.Characters
{
    /// <summary>
    /// Hero Character Controller for Naruto Shippuden (166cm) & shared base for Team 7 + anime heroes.
    /// Drives:
    ///   - Genshin-style Face Shadow SDF head forward/right shader properties
    ///   - 12 Facial Blendshapes with natural blink + expression layering (NO subtitles: TODO_SUBTITLE)
    ///   - Smooth Locomotion BlendTree + 18-clip Humanoid Animator action playback + layered VFX hooks
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class NarutoHeroController : MonoBehaviour
    {
        static readonly int PropFaceForward = Shader.PropertyToID("_FaceForward");
        static readonly int PropFaceRight   = Shader.PropertyToID("_FaceRight");
        static readonly int HashLocomotion  = Animator.StringToHash("Base Layer.Locomotion");
        static readonly int ParamMoveSpeed  = Animator.StringToHash("MoveSpeed");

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
        ShinobiAnimationRigController _rigController;
        MaterialPropertyBlock _faceMpb;
        readonly Dictionary<string, int>[] _blendMaps = new Dictionary<string, int>[4];
        bool _hasLocomotionBlendTree;
        bool _rasenganGroundBurstFired;

        public Animator Animator => _animator ? _animator : (_animator = GetComponent<Animator>());

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _rigController = GetComponent<ShinobiAnimationRigController>();
            _faceMpb = new MaterialPropertyBlock();
            if (vfx == null && !isClone)
                vfx = GetComponent<NarutoHeroVFX>();

            AutoBindReferences();
        }

        public void AutoBindReferences()
        {
            if (headBone == null && Animator != null && Animator.isHuman)
                headBone = Animator.GetBoneTransform(HumanBodyBones.Head);

            if (Animator != null && Animator.runtimeAnimatorController != null)
                _hasLocomotionBlendTree = Animator.HasState(0, HashLocomotion);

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
            _rasenganGroundBurstFired = false;

            if (_rigController == null)
                _rigController = GetComponent<ShinobiAnimationRigController>();

            // Route Idle/Walk/Run cleanly through Locomotion BlendTree when upgraded controller is present!
            if (_hasLocomotionBlendTree && (stateName == "Idle" || stateName == "Walk" || stateName == "Run"))
            {
                float targetBlend = stateName == "Run" ? 1.0f : (stateName == "Walk" ? 0.48f : 0.0f);
                float hintSpeed   = stateName == "Run" ? 8.2f : (stateName == "Walk" ? 4.0f : 0.0f);
                Animator.SetFloat(ParamMoveSpeed, targetBlend);
                _rigController?.SetScriptedLocomotionHint(hintSpeed, stateName == "Idle" ? 0f : 0.65f);
                if (fadeSeconds <= 0f)
                    Animator.Play(HashLocomotion, 0, 0f);
                else
                    Animator.CrossFadeInFixedTime(HashLocomotion, fadeSeconds, 0);
            }
            else
            {
                string fullState = "Base Layer." + stateName;
                if (!Animator.HasState(0, Animator.StringToHash(fullState)) && _hasLocomotionBlendTree)
                    fullState = "Base Layer.Locomotion";

                if (fadeSeconds <= 0f)
                    Animator.Play(fullState, 0, 0f);
                else
                    Animator.CrossFadeInFixedTime(fullState, fadeSeconds, 0, 0f);
            }

            // Notify animation rig for facial shout / combat stance timing
            bool isCombat = stateName.StartsWith("Combo") || stateName == "Rasengan" || stateName == "ShadowClone" || stateName == "KunaiThrow";
            bool isShout  = stateName == "Rasengan" || stateName == "ShadowClone" || stateName == "Combo3";
            if (isCombat && _rigController != null)
                _rigController.NotifyCombatAction(stateName, isShout);
            else if (stateName == "Hit" && _rigController != null)
                _rigController.NotifyHitReaction();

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
            string fullState = "Base Layer." + stateName;
            if (!Animator.HasState(0, Animator.StringToHash(fullState)) && _hasLocomotionBlendTree)
                fullState = "Base Layer.Locomotion";
            Animator.Play(fullState, 0, Mathf.Clamp01(normalizedTime));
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

            // Natural blink rhythm (never erases smile/angry/talk mouth expressions!)
            float blinkWeight = 0f;
            if (autoBlink)
            {
                float cycle = Mathf.Repeat(Time.time + (GetInstanceID() & 7) * 0.37f, 4.1f);
                blinkWeight = Mathf.Clamp01(1f - Mathf.Abs(cycle - 0.11f) * 14f);
            }
            UpdateExpressions(blinkWeight);

            if (!isClone && vfx != null)
            {
                if (currentAction == "Rasengan")
                {
                    var st = Animator.GetCurrentAnimatorStateInfo(0);
                    bool inState = st.IsName("Rasengan");
                    float norm = inState ? Mathf.Clamp01(st.normalizedTime) : Mathf.Clamp01(actionElapsed / 1.15f);
                    bool show = norm >= 0.08f && norm <= 0.92f && actionElapsed < 1.35f;
                    vfx.SetRasenganActive(show, norm);

                    if (!_rasenganGroundBurstFired && norm >= 0.42f)
                    {
                        _rasenganGroundBurstFired = true;
                        AnimeVFXLibrary.Instance?.PlayRasenganGroundBurst(transform.position + transform.forward * 1.15f);
                    }
                    if (!show && actionElapsed > 0.95f)
                        currentAction = "Idle";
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
