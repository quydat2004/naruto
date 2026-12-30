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
        static readonly int PropGlowColor   = Shader.PropertyToID("_GlowColor");
        static readonly int PropGlowInt     = Shader.PropertyToID("_GlowIntensity");
        static readonly int PropCloneWave   = Shader.PropertyToID("_CloneWave");
        static readonly int HashLocomotion  = Animator.StringToHash("Base Layer.Locomotion");
        static readonly int HashIdle        = Animator.StringToHash("Base Layer.Idle");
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

        public ActionMotion Motion { get; private set; }
        public int ActionSerial { get; private set; }
        Animator _animator;
        ShinobiAnimationRigController _rigController;
        HeroSignatureVFX _signature;
        MaterialPropertyBlock _faceMpb;
        MaterialPropertyBlock _bodyGlowMpb;
        SkinnedMeshRenderer[] _allBodyRenderers;
        Color _auraColor = new Color(0.18f, 0.82f, 1.0f, 1f);
        float _auraPeak;
        float _auraTimer;
        float _auraDuration = 0.45f;
        readonly Dictionary<string, int>[] _blendMaps = new Dictionary<string, int>[4];
        bool _hasLocomotionBlendTree;
        bool _rasenganGroundBurstFired;
        bool _skipDefaultVfx;
        float _cloneStart, _cloneLifetime;

        internal void SummonClone(float lifetime, float delay)
        {
            isClone = true;
            _cloneStart = Time.time + delay;
            _cloneLifetime = lifetime > 0 ? lifetime - delay : float.PositiveInfinity;
            PlayAction("Idle", .02f, skipDefaultVfx: true);
        }

        public Animator Animator => _animator ? _animator : (_animator = GetComponent<Animator>());

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _signature = GetComponent<HeroSignatureVFX>();
            _rigController = GetComponent<ShinobiAnimationRigController>();
            if (_animator.isHuman && _animator.runtimeAnimatorController != null &&
                _animator.runtimeAnimatorController.name == "NarutoHeroV2")
                Motion = GetComponent<ActionMotion>() ?? gameObject.AddComponent<ActionMotion>();
            _faceMpb = new MaterialPropertyBlock();
            _bodyGlowMpb = new MaterialPropertyBlock();
            _allBodyRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (vfx == null && !isClone)
                vfx = GetComponent<NarutoHeroVFX>();

            AutoBindReferences();
        }

        public void PulseChakraGlow(Color glowCol, float peakIntensity = 0.85f, float duration = 0.55f)
        {
            _auraColor = glowCol;
            _auraPeak = peakIntensity;
            _auraDuration = Mathf.Max(0.10f, duration);
            _auraTimer = _auraDuration;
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

        /// <summary>
        /// Smoothly exits Jump/Fall/Dodge/Climb back into Locomotion or Idle WITHOUT zeroing MoveSpeed!
        /// Eliminates the ugly mid-sprint Idle snap when landing or finishing a Dash!
        /// </summary>
        public void ReturnToLocomotionSmooth(float fadeSeconds = 0.08f)
        {
            if (Animator == null || Animator.runtimeAnimatorController == null) return;
            float curMove = Animator.GetFloat(ParamMoveSpeed);
            bool moving = curMove > 0.05f;
            int targetHash = (moving && _hasLocomotionBlendTree)
                ? HashLocomotion
                : (Animator.HasState(0, HashIdle) ? HashIdle : HashLocomotion);
            currentAction = moving ? "Run" : "Idle";
            actionElapsed = 0f;
            if (fadeSeconds <= 0f)
                Animator.Play(targetHash, 0, 0f);
            else
                Animator.CrossFadeInFixedTime(targetHash, fadeSeconds, 0);
        }

        public void SetGuardBarrierActive(bool active)
        {
            if (!isClone && vfx != null)
                vfx.SetGuardBarrierActive(active);
        }

        public void EnsureLoopingAction(string stateName, float fadeSeconds = 0.12f)
        {
            if (Animator == null || Animator.runtimeAnimatorController == null || string.IsNullOrEmpty(stateName))
                return;
            var cur = Animator.GetCurrentAnimatorStateInfo(0);
            if (cur.IsName(stateName))
            {
                currentAction = stateName;
                return;
            }
            if (Animator.IsInTransition(0) && Animator.GetNextAnimatorStateInfo(0).IsName(stateName))
            {
                currentAction = stateName;
                return;
            }
            PlayAction(stateName, fadeSeconds);
        }

        public void PlayAction(string stateName, float fadeSeconds = 0.08f, bool skipDefaultVfx = false)
        {
            if (Animator == null || Animator.runtimeAnimatorController == null || string.IsNullOrEmpty(stateName))
                return;

            currentAction = stateName;
            actionElapsed = 0f;
            ActionSerial++;
            _skipDefaultVfx = skipDefaultVfx;
            _rasenganGroundBurstFired = false;

            if (_rigController == null)
                _rigController = GetComponent<ShinobiAnimationRigController>();

            // Route Idle vs Walk/Jog/Run cleanly (supports dedicated Idle state + Walk/Jog/Run Locomotion BlendTree!)
            if (stateName == "Idle")
            {
                Animator.SetFloat(ParamMoveSpeed, 0.0f);
                _rigController?.SetScriptedLocomotionHint(0f, 0f);
                int idleHash = Animator.HasState(0, HashIdle) ? HashIdle : HashLocomotion;
                if (fadeSeconds <= 0f)
                    Animator.Play(idleHash, 0, 0f);
                else
                    Animator.CrossFadeInFixedTime(idleHash, fadeSeconds, 0);
            }
            else if (_hasLocomotionBlendTree && (stateName == "Walk" || stateName == "Jog" || stateName == "Run"))
            {
                float targetBlend = stateName == "Run" ? 1.00f : (stateName == "Jog" ? 0.56f : 0.24f);
                float hintSpeed   = stateName == "Run" ? 7.80f : (stateName == "Jog" ? 4.50f : 1.95f);
                Animator.SetFloat(ParamMoveSpeed, targetBlend);
                _rigController?.SetScriptedLocomotionHint(hintSpeed, 0.65f);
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

            if (!isClone && !skipDefaultVfx && vfx != null)
            {
                if (stateName == "ShadowClone")
                {
                    vfx.TriggerShadowCloneBurstDelayed(.24f, 3.6f);
                    PulseChakraGlow(new Color(1.0f, 0.74f, 0.24f, 1f), 0.30f, 0.52f);
                }
                else if (stateName == "Rasengan")
                {
                    PulseChakraGlow(new Color(0.16f, 0.78f, 1.0f, 1f), 0.34f, 0.85f);
                }
                else if (stateName == "Combo3")
                {
                    PulseChakraGlow(new Color(1.0f, 0.54f, 0.20f, 1f), 0.28f, 0.34f);
                }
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
            UpdateChakraAuraGlow();

            // Auto-sync currentAction back to Idle/Run once Animator returns to Idle/Locomotion (fixes permanent angry face bug!)
            if (Animator != null && actionElapsed > 0.18f && !Animator.IsInTransition(0))
            {
                var stCur = Animator.GetCurrentAnimatorStateInfo(0);
                if (stCur.IsName("Idle") && currentAction != "Idle")
                    currentAction = "Idle";
                else if (stCur.IsName("Locomotion") && currentAction != "Run" && currentAction != "Walk" && currentAction != "Jog")
                    currentAction = "Run";
            }

            // Natural blink rhythm (never erases smile/angry/talk mouth expressions!)
            float blinkWeight = 0f;
            if (autoBlink)
            {
                float cycle = Mathf.Repeat(Time.time + (GetInstanceID() & 7) * 0.37f, 4.1f);
                blinkWeight = Mathf.Clamp01(1f - Mathf.Abs(cycle - 0.11f) * 14f);
            }
            UpdateExpressions(blinkWeight);

            if (!isClone && vfx != null && !(_signature && _signature.ControlsOrb))
            {
                if (currentAction == "Rasengan" && !_skipDefaultVfx)
                {
                    var st = Animator.GetCurrentAnimatorStateInfo(0);
                    bool inState = st.IsName("Rasengan");
                    float norm = inState ? Mathf.Clamp01(st.normalizedTime) : Mathf.Clamp01(actionElapsed / 1.15f);
                    bool show = actionElapsed >= .18f && norm >= .10f && norm <= .90f && actionElapsed < 1.30f;
                    vfx.SetRasenganActive(show, norm);

                    if (!_rasenganGroundBurstFired && actionElapsed >= .48f)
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

        void UpdateChakraAuraGlow()
        {
            if (_allBodyRenderers == null || _allBodyRenderers.Length == 0) return;
            float glowVal = 0f;
            if (_auraTimer > 0f)
            {
                _auraTimer = Mathf.Max(0f, _auraTimer - Time.deltaTime);
                float u = 1f - (_auraTimer / _auraDuration);
                glowVal = _auraPeak * Mathf.Sin(u * Mathf.PI);
            }

            if (isClone)
            {
                float age = Time.time - _cloneStart;
                float visible = Mathf.SmoothStep(0, 1, Mathf.Min(age/.29f, (_cloneLifetime-age)/.26f));
                var p = transform.position;
                var wave = new Vector4(p.x, p.y - .16f + 2.22f*visible, p.z, 1);
                _faceMpb.SetVector(PropCloneWave, wave);
                _bodyGlowMpb.SetVector(PropCloneWave, wave);
            }
            // Keep face vectors separate from the clothing property block.
            for (int i = 0; i < _allBodyRenderers.Length; i++)
            {
                var smr = _allBodyRenderers[i];
                if (smr == null) continue;
                bool isFace = false;
                if (faceRenderers != null)
                {
                    for (int f = 0; f < faceRenderers.Length; f++)
                        if (faceRenderers[f] == smr) { isFace = true; break; }
                }
                if (isFace)
                {
                    _faceMpb.SetColor(PropGlowColor, _auraColor);
                    _faceMpb.SetFloat(PropGlowInt, glowVal * 0.35f);
                    smr.SetPropertyBlock(_faceMpb);
                }
                else
                {
                    _bodyGlowMpb.SetColor(PropGlowColor, _auraColor);
                    _bodyGlowMpb.SetFloat(PropGlowInt, glowVal);
                    smr.SetPropertyBlock(_bodyGlowMpb);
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
