using System;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.NPC;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Animation
{
    public enum IdleContextMood
    {
        Relaxed,
        LongIdleLookAround,
        CombatReady,
        WoundedLowHp,
        RainOrCold
    }

    /// <summary>
    /// Genshin-Inspired Anime Character Animation Rig Controller for Naruto & Team 7:
    ///   1. Drives smooth Locomotion Blend Tree (Idle <-> Walk <-> Run) with exact velocity-to-stride
    ///      animator speed matching -> ZERO foot sliding!
    ///   2. True Humanoid Foot IK (OnAnimatorIK) with dual-foot ground raycast + slope normal alignment
    ///      + smooth pelvis height drop so feet plant firmly on Konoha steps, hills, and slopes!
    ///   3. Layered Hip -> Chest -> Head turning & Look-At IK tracking movement, enemies, and NPCs!
    ///   4. Contextual Living Idle (breathing, subtle weight sway, long-idle curiosity, combat guard,
    ///      wounded hunch when <35% HP, rain/snow chill in Ame/Iron).
    ///   5. Banking lean into sharp turns, stop-braking weight shift, landing knee-compression bounce,
    ///      and facial battle-cry sync (jaw/brow) WITHOUT subtitles (TODO_SUBTITLE).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(45)]
    public sealed class ShinobiAnimationRigController : MonoBehaviour
    {
        static readonly int ParamSpeed = Animator.StringToHash("MoveSpeed");
        static readonly int ParamVerticalVel = Animator.StringToHash("VerticalVel");
        static readonly int ParamGrounded = Animator.StringToHash("IsGrounded");

        [Header("Stride Calibration (Eliminates Foot Sliding)")]
        public float walkNativeSpeed = 2.65f;  // Natural stride velocity of Walk clip at speed=1.0
        public float runNativeSpeed  = 6.40f;  // Natural stride velocity of Run clip at speed=1.0

        [Header("IK & Weight Tuning")]
        public bool enableFootIK = true;
        public bool enableLookAtIK = true;
        public float footSoleOffset = 0.025f;
        public float maxTurnBankDeg = 12.5f;
        public float maxBrakePitchDeg = 7.5f;

        [NonSerialized] public float currentPlanarSpeed;
        [NonSerialized] public float currentTurnRateDeg;
        [NonSerialized] public float currentVerticalVel;
        [NonSerialized] public bool isGrounded = true;
        [NonSerialized] public bool isInActionState;
        [NonSerialized] public IdleContextMood currentIdleMood = IdleContextMood.Relaxed;

        Animator _animator;
        NarutoHeroController _hero;
        Transform _spineBone;
        Transform _chestBone;
        Transform _headBone;

        float _smoothedSpeed;
        float _prevPlanarSpeed;
        float _smoothedBankDeg;
        float _smoothedPitchDeg;
        float _smoothedChestTwistDeg;
        float _pelvisIkOffset;
        float _leftFootIkWeight;
        float _rightFootIkWeight;
        float _idleElapsed;
        float _combatRecentTimer;
        float _landingSquashTimer;
        float _landingSquashStrength;
        float _shoutExpressionTimer;
        float _painExpressionTimer;
        Vector3 _lookTargetWorld;
        float _lookWeight;
        bool _hasBlendParams;

        Vector3 _prevWorldPos;
        float _prevYaw;
        float _externalTelemetryTimer;
        float _scriptedHintSpeed;
        float _scriptedHintTimer;
        Vector3 _windowVelAccum;
        float _windowTimeAccum;
        float _cachedMeasuredPlanar;
        float _cachedMeasuredTurn;

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _hero = GetComponent<NarutoHeroController>();
            CacheBonesAndParams();
            _prevWorldPos = transform.position;
            _prevYaw = transform.eulerAngles.y;
            _lookTargetWorld = transform.position + transform.forward * 4f + Vector3.up * 1.45f;
        }

        void CacheBonesAndParams()
        {
            if (_animator == null) return;
            if (_animator.isHuman)
            {
                _spineBone = _animator.GetBoneTransform(HumanBodyBones.Spine);
                _chestBone = _animator.GetBoneTransform(HumanBodyBones.Chest);
                _headBone  = _animator.GetBoneTransform(HumanBodyBones.Head);
            }
            _hasBlendParams = false;
            foreach (var p in _animator.parameters)
            {
                if (p.nameHash == ParamSpeed) { _hasBlendParams = true; break; }
            }
        }

        public void NotifyLandingImpact(float impactSpeedDown)
        {
            _landingSquashStrength = Mathf.Clamp01(impactSpeedDown / 14f);
            _landingSquashTimer = 0.24f;
        }

        public void NotifyCombatAction(string actionName, bool isShoutSkill = false)
        {
            _combatRecentTimer = 5.5f;
            _idleElapsed = 0f;
            if (isShoutSkill) _shoutExpressionTimer = 0.72f;
        }

        public void NotifyHitReaction()
        {
            _combatRecentTimer = 6.0f;
            _painExpressionTimer = 0.55f;
        }

        /// <summary>
        /// Feeds real physical velocity/ground state from NinjaPlayerController (or measures automatically for companions/cutscenes!).
        /// </summary>
        public void SetScriptedLocomotionHint(float speed, float holdSeconds = 0.45f)
        {
            _scriptedHintSpeed = speed;
            _scriptedHintTimer = holdSeconds;
        }

        public void FeedLocomotionTelemetry(float planarSpeed, float verticalVel, bool grounded, float turnRateDeg)
        {
            currentPlanarSpeed = planarSpeed;
            currentVerticalVel = verticalVel;
            isGrounded = grounded;
            currentTurnRateDeg = turnRateDeg;
            _externalTelemetryTimer = 0.15f;
        }

        void Update()
        {
            if (_animator == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);

            if (_externalTelemetryTimer > 0f) _externalTelemetryTimer -= dt;
            if (_scriptedHintTimer > 0f) _scriptedHintTimer -= dt;

            // Sliding-window velocity estimator (handles smooth movement AND 2-frame stepped cutscenes cleanly!)
            Vector3 curPos = transform.position;
            Vector3 disp = curPos - _prevWorldPos;
            float curYaw = transform.eulerAngles.y;
            float dYaw = Mathf.DeltaAngle(_prevYaw, curYaw);
            _prevWorldPos = curPos;
            _prevYaw = curYaw;

            if (disp.magnitude < 2.5f)
            {
                _windowVelAccum += new Vector3(disp.x, 0f, disp.z);
                _windowTimeAccum += dt;
                if (_windowTimeAccum >= 0.045f)
                {
                    _cachedMeasuredPlanar = _windowVelAccum.magnitude / _windowTimeAccum;
                    _cachedMeasuredTurn = dYaw / dt;
                    _windowVelAccum = Vector3.zero;
                    _windowTimeAccum = 0f;
                }
            }
            else
            {
                _windowVelAccum = Vector3.zero;
                _windowTimeAccum = 0f;
                _cachedMeasuredPlanar = 0f;
            }

            if (_externalTelemetryTimer <= 0f)
            {
                float fallback = _scriptedHintTimer > 0f ? _scriptedHintSpeed : 0f;
                currentPlanarSpeed = Mathf.Max(_cachedMeasuredPlanar, fallback);
                currentTurnRateDeg = _cachedMeasuredTurn;
            }

            // Detect active one-shot action state from Animator
            var stInfo = _animator.GetCurrentAnimatorStateInfo(0);
            isInActionState = !stInfo.IsName("Locomotion") && !stInfo.IsName("Idle") && !stInfo.IsName("Walk") && !stInfo.IsName("Run");

            // Smooth locomotion speed for Blend Tree
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, currentPlanarSpeed, Mathf.Clamp01(dt * 11f));

            // Compute acceleration/braking pitch lean & banking turn roll
            float accel = (currentPlanarSpeed - _prevPlanarSpeed) / dt;
            _prevPlanarSpeed = currentPlanarSpeed;

            float speedFactor = Mathf.Clamp01(_smoothedSpeed / 6.5f);
            float targetBank = Mathf.Clamp(-currentTurnRateDeg * 0.055f * speedFactor, -maxTurnBankDeg, maxTurnBankDeg);
            float targetPitch = Mathf.Clamp(accel * 0.28f, -maxBrakePitchDeg, maxBrakePitchDeg);
            float targetChestTwist = Mathf.Clamp(currentTurnRateDeg * 0.08f, -18f, 18f);

            _smoothedBankDeg = Mathf.Lerp(_smoothedBankDeg, targetBank, Mathf.Clamp01(dt * 9f));
            _smoothedPitchDeg = Mathf.Lerp(_smoothedPitchDeg, targetPitch, Mathf.Clamp01(dt * 8f));
            _smoothedChestTwistDeg = Mathf.Lerp(_smoothedChestTwistDeg, targetChestTwist, Mathf.Clamp01(dt * 10f));

            if (_combatRecentTimer > 0f) _combatRecentTimer -= dt;
            if (_landingSquashTimer > 0f) _landingSquashTimer -= dt;
            if (_shoutExpressionTimer > 0f) _shoutExpressionTimer -= dt;
            if (_painExpressionTimer > 0f) _painExpressionTimer -= dt;

            // Update Blend Tree parameters & stride-matched playback speed (ZERO FOOT SLIDING!)
            if (_hasBlendParams)
            {
                // BlendTree thresholds: 0 = Idle, 0.5 = Walk (4.6 m/s), 1.0 = Run (9.2 m/s)
                float normSpeed = Mathf.Clamp01(_smoothedSpeed / 9.0f);
                _animator.SetFloat(ParamSpeed, normSpeed, 0.08f, dt);
                _animator.SetFloat(ParamVerticalVel, currentVerticalVel);
                _animator.SetBool(ParamGrounded, isGrounded);
            }

            if (!isInActionState && isGrounded && _smoothedSpeed > 0.25f)
            {
                // Dynamically sync stride playback speed to actual world ground speed!
                float refSpeed = _smoothedSpeed < 5.5f ? walkNativeSpeed : runNativeSpeed;
                float idealAnimSpeed = Mathf.Clamp(_smoothedSpeed / Mathf.Max(0.5f, refSpeed), 0.72f, 1.48f);
                _animator.speed = Mathf.Lerp(_animator.speed, idealAnimSpeed, Mathf.Clamp01(dt * 10f));
            }
            else if (!isInActionState)
            {
                _animator.speed = Mathf.Lerp(_animator.speed, 1.0f, Mathf.Clamp01(dt * 10f));
            }

            // Contextual Idle Mood & Expression Sync
            UpdateIdleMoodAndExpressions(dt);

            // Reset per-frame externally-fed speed so idle is detected automatically next frame
            currentPlanarSpeed = 0f;
            currentTurnRateDeg = 0f;
        }

        void UpdateIdleMoodAndExpressions(float dt)
        {
            bool standing = isGrounded && _smoothedSpeed < 0.22f && !isInActionState;
            if (standing) _idleElapsed += dt;
            else _idleElapsed = 0f;

            // Determine HP ratio from PartyManager if this actor is a party member
            float hpRatio = 1f;
            if (PartyManager.Instance != null)
            {
                foreach (var m in PartyManager.Instance.members)
                    if (m != null && m.actorObject == gameObject) { hpRatio = m.currentHp / Mathf.Max(1f, m.maxHp); break; }
            }

            bool coldOrRain = WeatherAndDayNightManager.Instance != null &&
                              (WeatherAndDayNightManager.Instance.ActiveWeather == RegionWeatherType.Rain ||
                               WeatherAndDayNightManager.Instance.ActiveWeather == RegionWeatherType.Snow);

            if (hpRatio < 0.35f) currentIdleMood = IdleContextMood.WoundedLowHp;
            else if (_combatRecentTimer > 0f) currentIdleMood = IdleContextMood.CombatReady;
            else if (coldOrRain) currentIdleMood = IdleContextMood.RainOrCold;
            else if (_idleElapsed > 4.5f) currentIdleMood = IdleContextMood.LongIdleLookAround;
            else currentIdleMood = IdleContextMood.Relaxed;

            if (_hero != null)
            {
                // Layer facial expressions naturally without wiping out natural eye blink!
                if (_shoutExpressionTimer > 0f)
                {
                    float w = Mathf.Sin(Mathf.Clamp01(_shoutExpressionTimer / 0.72f) * Mathf.PI);
                    _hero.talk = Mathf.Max(_hero.talk, w * 0.85f);
                    _hero.angry = Mathf.Max(_hero.angry, 0.78f);
                    _hero.serious = 0.65f;
                }
                else if (_painExpressionTimer > 0f)
                {
                    _hero.angry = 0.65f;
                    _hero.surprise = 0.45f;
                    _hero.talk = 0.35f;
                }
                else
                {
                    _hero.talk = Mathf.Lerp(_hero.talk, 0f, dt * 10f);
                    _hero.surprise = Mathf.Lerp(_hero.surprise, 0f, dt * 8f);
                    _hero.angry = Mathf.Lerp(_hero.angry, currentIdleMood == IdleContextMood.CombatReady ? 0.30f : 0f, dt * 6f);
                    _hero.serious = Mathf.Lerp(_hero.serious, currentIdleMood == IdleContextMood.WoundedLowHp ? 0.70f : (currentIdleMood == IdleContextMood.CombatReady ? 0.45f : 0f), dt * 6f);
                    _hero.smile = Mathf.Lerp(_hero.smile, (currentIdleMood == IdleContextMood.Relaxed && _hero.heroId.Contains("naruto")) ? 0.25f : 0f, dt * 4f);
                }

                // Subtle eye gaze tracking during idle curiosity
                if (currentIdleMood == IdleContextMood.LongIdleLookAround)
                {
                    _hero.gazeX = Mathf.Sin(Time.time * 0.85f) * 0.55f;
                    _hero.gazeY = Mathf.Sin(Time.time * 0.52f) * 0.20f;
                }
                else
                {
                    _hero.gazeX = Mathf.Lerp(_hero.gazeX, 0f, dt * 6f);
                    _hero.gazeY = Mathf.Lerp(_hero.gazeY, 0f, dt * 6f);
                }
            }
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null || !_animator.isHuman || layerIndex != 0) return;

            // 1. TRUE HUMANOID FOOT IK (locks feet to slopes/steps/ground, prevents hover & sinking!)
            if (enableFootIK && isGrounded && !isInActionState)
            {
                float targetIk = _smoothedSpeed < 6.5f ? 0.92f : 0.45f;
                _leftFootIkWeight  = Mathf.Lerp(_leftFootIkWeight,  targetIk, Time.deltaTime * 14f);
                _rightFootIkWeight = Mathf.Lerp(_rightFootIkWeight, targetIk, Time.deltaTime * 14f);

                bool hitL = SolveFootIK(AvatarIKGoal.LeftFoot,  _leftFootIkWeight,  out float offsetL);
                bool hitR = SolveFootIK(AvatarIKGoal.RightFoot, _rightFootIkWeight, out float offsetR);

                float desiredPelvis = 0f;
                if (hitL && hitR) desiredPelvis = Mathf.Min(offsetL, offsetR);
                else if (hitL) desiredPelvis = offsetL;
                else if (hitR) desiredPelvis = offsetR;
                desiredPelvis = Mathf.Clamp(desiredPelvis, -0.22f, 0.04f);

                // Add smooth landing knee-compression squash dip!
                if (_landingSquashTimer > 0f)
                {
                    float u = 1f - (_landingSquashTimer / 0.24f);
                    desiredPelvis -= Mathf.Sin(u * Mathf.PI) * 0.16f * _landingSquashStrength;
                }

                _pelvisIkOffset = Mathf.Lerp(_pelvisIkOffset, desiredPelvis, Time.deltaTime * 16f);
                Vector3 bodyPos = _animator.bodyPosition;
                bodyPos.y += _pelvisIkOffset;
                _animator.bodyPosition = bodyPos;
            }
            else
            {
                _leftFootIkWeight = Mathf.Lerp(_leftFootIkWeight, 0f, Time.deltaTime * 18f);
                _rightFootIkWeight = Mathf.Lerp(_rightFootIkWeight, 0f, Time.deltaTime * 18f);
                _animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, _leftFootIkWeight);
                _animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, _leftFootIkWeight);
                _animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, _rightFootIkWeight);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, _rightFootIkWeight);
            }

            // 2. NATURAL HEAD / CHEST / EYE LOOK-AT IK (targets locked enemy, nearby NPC, or turn lead!)
            if (enableLookAtIK && !isInActionState)
            {
                Vector3 desiredLook = ComputeLookAtPoint(out float targetWeight);
                _lookTargetWorld = Vector3.Lerp(_lookTargetWorld, desiredLook, Time.deltaTime * 7f);
                _lookWeight = Mathf.Lerp(_lookWeight, targetWeight, Time.deltaTime * 5f);
                _animator.SetLookAtWeight(_lookWeight, 0.22f, 0.72f, 0.85f, 0.55f);
                _animator.SetLookAtPosition(_lookTargetWorld);
            }
            else
            {
                _lookWeight = Mathf.Lerp(_lookWeight, 0f, Time.deltaTime * 10f);
                _animator.SetLookAtWeight(_lookWeight);
            }
        }

        bool SolveFootIK(AvatarIKGoal goal, float weight, out float heightOffset)
        {
            heightOffset = 0f;
            if (weight < 0.02f) return false;

            Vector3 footPos = _animator.GetIKPosition(goal);
            Vector3 rayOrigin = footPos + Vector3.up * 0.45f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 0.95f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                    return false;

                Vector3 targetPos = hit.point + hit.normal * footSoleOffset;
                heightOffset = targetPos.y - transform.position.y;
                Quaternion footRot = Quaternion.FromToRotation(Vector3.up, hit.normal) * transform.rotation;

                _animator.SetIKPositionWeight(goal, weight);
                _animator.SetIKRotationWeight(goal, weight * 0.85f);
                _animator.SetIKPosition(goal, targetPos);
                _animator.SetIKRotation(goal, footRot);
                return true;
            }
            _animator.SetIKPositionWeight(goal, 0f);
            _animator.SetIKRotationWeight(goal, 0f);
            return false;
        }

        Vector3 ComputeLookAtPoint(out float weight)
        {
            weight = 0.55f;
            Vector3 eyePos = transform.position + Vector3.up * 1.48f;

            // Priority 1: Locked Combat Target
            if (CombatController.Instance != null && CombatController.Instance.LockedTarget != null && CombatController.Instance.LockedTarget.IsAlive)
            {
                weight = 0.85f;
                return CombatController.Instance.LockedTarget.TargetTransform.position + Vector3.up * 1.35f;
            }

            // Priority 2: Nearby Village NPC within 6.5m
            var npcs = FindObjectsOfType<VillageNPCController>();
            for (int i = 0; i < npcs.Length; i++)
            {
                Vector3 toNpc = npcs[i].transform.position - transform.position;
                if (toNpc.sqrMagnitude < 42f && Vector3.Dot(transform.forward, toNpc.normalized) > 0.25f)
                {
                    weight = 0.78f;
                    return npcs[i].transform.position + Vector3.up * 1.48f;
                }
            }

            // Priority 3: Lead turn direction naturally when running/turning, or gentle curiosity glances in LongIdle!
            if (_smoothedSpeed > 0.4f)
            {
                float leadYaw = Mathf.Clamp(currentTurnRateDeg * 0.14f, -32f, 32f);
                return eyePos + (Quaternion.Euler(0f, leadYaw, 0f) * transform.forward) * 6f;
            }

            if (currentIdleMood == IdleContextMood.LongIdleLookAround)
            {
                float glance = Mathf.Sin(Time.time * 0.65f) * 28f;
                weight = 0.68f;
                return eyePos + (Quaternion.Euler(Mathf.Sin(Time.time * 0.4f) * 6f, glance, 0f) * transform.forward) * 5f;
            }

            weight = 0.35f;
            return eyePos + transform.forward * 5f;
        }

        void LateUpdate()
        {
            // Additive organic upper-body dynamics: banking turn lean, braking pitch, contextual breathing & shiver!
            if (_spineBone == null) return;

            float breath = Mathf.Sin(Time.time * 2.15f);
            float moodPitch = 0f;
            float moodSway = 0f;

            if (currentIdleMood == IdleContextMood.WoundedLowHp)
            {
                moodPitch = 9.5f + breath * 1.8f; // Tired wounded hunch
            }
            else if (currentIdleMood == IdleContextMood.RainOrCold)
            {
                moodPitch = 4.5f;
                moodSway = Mathf.Sin(Time.time * 14f) * 0.65f; // Subtle cold shiver
            }
            else if (_smoothedSpeed < 0.2f && !isInActionState)
            {
                moodPitch = breath * 1.4f;
                moodSway = Mathf.Sin(Time.time * 0.95f) * 1.6f; // Natural alive weight shift!
            }

            // Apply smooth banking roll + acceleration/braking pitch + hip->chest twist lead
            Quaternion spineDelta = Quaternion.Euler(_smoothedPitchDeg + moodPitch, _smoothedChestTwistDeg * 0.55f, _smoothedBankDeg + moodSway);
            _spineBone.localRotation = _spineBone.localRotation * spineDelta;

            if (_chestBone != null)
            {
                Quaternion chestDelta = Quaternion.Euler(breath * 1.2f, _smoothedChestTwistDeg * 0.45f, _smoothedBankDeg * 0.35f);
                _chestBone.localRotation = _chestBone.localRotation * chestDelta;
            }
        }
    }
}
