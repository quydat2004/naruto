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
        static readonly int ParamGuarding = Animator.StringToHash("IsGuarding");

        [Header("Stride Calibration (Eliminates Foot Sliding Across Walk / Jog / Run)")]
        public float walkNativeSpeed = 1.95f;  // Natural stride velocity of 32-frame Walk clip at speed=1.0
        public float jogNativeSpeed  = 4.50f;  // Natural stride velocity of 24-frame Jog clip at speed=1.0
        public float runNativeSpeed  = 7.80f;  // Natural stride velocity of 18-frame Sprint clip at speed=1.0

        [Header("IK & Weight Tuning")]
        public bool enableFootIK = true;
        public bool enableLookAtIK = true;
        public float footSoleOffset = 0.002f;
        public float minAnkleSoleHeight = 0.088f; // Exact Naruto V5 LeftFoot ankle height (z=0.088m, sole=0.000m!)
        public float maxTurnBankDeg = 12.5f;      // Lively athletic carving lean into turns!
        public float maxBrakePitchDeg = 6.5f;     // Natural momentum forward-lean & braking recoil!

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
        Transform _upperL, _upperR, _foreL, _foreR;
        float _flight, _fall, _shoutPeak;

        float _smoothedSpeed;
        float _stopLoad, _brakeHold;
        float _weightShift, _strideTwist, _headBalance, _impactLoad;
        struct FootPlant
        {
            public bool planted;
            public Vector3 anchor, correction;
        }
        FootPlant _leftPlant, _rightPlant;
        internal float SupportShift => _weightShift;
        internal float FootCorrection => Mathf.Max(_leftPlant.correction.magnitude, _rightPlant.correction.magnitude);
        float _prevPlanarSpeed;
        float _smoothedBankDeg;
        float _smoothedPitchDeg;
        float _smoothedChestTwistDeg;
        float _pelvisIkOffset;
        float _leftFootIkWeight;
        float _rightFootIkWeight;
        float _leftStanceSmooth = 1f;
        float _rightStanceSmooth = 1f;
        float _idleElapsed;
        float _combatRecentTimer;
        float _landingSquashTimer;
        float _landingSquashStrength;
        float _doubleJumpFlipTimer;
        float _shoutExpressionTimer;
        float _painExpressionTimer;
        Vector3 _lookTargetWorld;
        float _lookWeight;
        bool _hasBlendParams;
        bool _hasGuardingParam;
        bool _isGuarding;

        Vector3 _prevWorldPos;
        float _prevYaw;
        float _externalTelemetryTimer;
        float _lastExternalPlanarSpeed;
        float _lastExternalTurnRate;
        float _scriptedHintSpeed;
        float _scriptedHintTimer;
        Vector3 _windowVelAccum;
        float _windowYawAccum;
        float _windowTimeAccum;
        float _cachedMeasuredPlanar;
        float _cachedMeasuredTurn;
        float _actionSuppressWeight;
        VillageNPCController[] _cachedNpcs;
        VillageWalker[] _walkers;
        float _npcCacheTimer;
        readonly RaycastHit[] _ikRayHits = new RaycastHit[16];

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
                _upperL = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _upperR = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _foreL = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _foreR = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
            _hasBlendParams = false;
            _hasGuardingParam = false;
            foreach (var p in _animator.parameters)
            {
                if (p.nameHash == ParamSpeed) _hasBlendParams = true;
                else if (p.nameHash == ParamGuarding) _hasGuardingParam = true;
            }
        }

        public void SetGuarding(bool guarding)
        {
            _isGuarding = guarding;
            if (_animator != null && _hasGuardingParam)
                _animator.SetBool(ParamGuarding, guarding);
        }

        public void NotifyLandingImpact(float impactSpeedDown)
        {
            _landingSquashStrength = Mathf.Clamp01(impactSpeedDown / 14f);
            _landingSquashTimer = 0.24f;
            _doubleJumpFlipTimer = 0f;
        }

        public void TriggerDoubleJumpFlip()
        {
            _doubleJumpFlipTimer = 0.34f;
        }

        public void NotifyCombatAction(string actionName, bool isShoutSkill = false)
        {
            _combatRecentTimer = 5.5f;
            _idleElapsed = 0f;
            if (isShoutSkill) SetShoutPeak(actionName == "Rasengan" ? .48f : .24f);
            else _shoutExpressionTimer = 0;
        }

        internal void SetShoutPeak(float time)
        {
            _shoutPeak = time;
            _shoutExpressionTimer = time + .24f;
        }

        public void NotifyHitReaction()
        {
            _combatRecentTimer = 6.0f;
            _painExpressionTimer = 0.55f;
            _shoutExpressionTimer = 0;
        }

        /// <summary>
        /// Feeds real physical velocity/ground state from NinjaPlayerController (or measures automatically for companions/cutscenes!).
        /// </summary>
        public void SetScriptedLocomotionHint(float speed, float holdSeconds = 0.45f)
        {
            _scriptedHintSpeed = speed;
            _scriptedHintTimer = holdSeconds;
        }

        public void ResetVelocityHistory()
        {
            _prevWorldPos = transform.position;
            _prevYaw = transform.eulerAngles.y;
            _prevPlanarSpeed = _smoothedSpeed;
            _windowVelAccum = Vector3.zero;
            _windowYawAccum = 0f;
            _windowTimeAccum = 0f;
            _cachedMeasuredPlanar = 0f;
            _cachedMeasuredTurn = 0f;
            _stopLoad = _brakeHold = 0f;
            _weightShift = _strideTwist = _headBalance = _impactLoad = 0f;
            _flight = _fall = 0;
            _leftPlant = _rightPlant = default;
            _smoothedPitchDeg = 0f;
            _smoothedBankDeg = 0f;
        }

        public void ResetAfterTeleport()
        {
            _scriptedHintTimer = _doubleJumpFlipTimer = _landingSquashTimer = 0f;
            _smoothedSpeed = _smoothedChestTwistDeg = _pelvisIkOffset = 0f;
            _leftFootIkWeight = _rightFootIkWeight = 0f;
            _leftStanceSmooth = _rightStanceSmooth = 1f;
            _lookTargetWorld = transform.position + transform.forward * 4f + Vector3.up * 1.45f;
            _lookWeight = 0f;
            SetGuarding(false);
            FeedLocomotionTelemetry(0f, 0f, true, 0f);
            ResetVelocityHistory();
            if (_animator == null || !_hasBlendParams) return;
            _animator.SetFloat(ParamSpeed, 0f);
            _animator.SetFloat(ParamVerticalVel, 0f);
            _animator.SetBool(ParamGrounded, true);
            _animator.speed = 1f;
        }

        // Walk, jog and sprint share heel strikes at phases 0 and 0.5.
        // Keep the contact clock tied to the blended clip through speed changes.
        public Vector3 FootContact()
        {
            if (!_animator || !_animator.isHuman) return transform.position;
            var left = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (!left || !right) return transform.position;
            var p = left.position.y < right.position.y ? left.position : right.position;
            p.y = transform.position.y + .025f;
            return p;
        }

        public int CurrentStepIndex()
        {
            if (_animator == null || !_animator.isActiveAndEnabled || !_animator.isInitialized) return -1;
            if (_isGuarding && _hero && _hero.Motion) return _hero.Motion.GuardSteps;
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            return state.IsName("Locomotion") ? Mathf.FloorToInt(state.normalizedTime * 2f) : -1;
        }

        public void FeedLocomotionTelemetry(float planarSpeed, float verticalVel, bool grounded, float turnRateDeg)
        {
            currentPlanarSpeed = planarSpeed;
            currentVerticalVel = verticalVel;
            isGrounded = grounded;
            currentTurnRateDeg = turnRateDeg;
            _lastExternalPlanarSpeed = planarSpeed;
            _lastExternalTurnRate = turnRateDeg;
            _externalTelemetryTimer = 0.07f;
        }

        void Update()
        {
            if (_animator == null || Time.deltaTime <= 0f) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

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
                _windowYawAccum += dYaw;
                _windowTimeAccum += dt;
                if (_windowTimeAccum >= 0.045f)
                {
                    _cachedMeasuredPlanar = _windowVelAccum.magnitude / _windowTimeAccum;
                    _cachedMeasuredTurn = _windowYawAccum / _windowTimeAccum;
                    _windowYawAccum = 0f;
                    _windowVelAccum = Vector3.zero;
                    _windowTimeAccum = 0f;
                }
            }
            else
            {
                _windowVelAccum = Vector3.zero;
                _windowTimeAccum = 0f;
                _windowYawAccum = _cachedMeasuredTurn = 0f;
                _cachedMeasuredPlanar = 0f;
            }

            if (_externalTelemetryTimer > 0f)
            {
                currentPlanarSpeed = _lastExternalPlanarSpeed;
                currentTurnRateDeg = _lastExternalTurnRate;
            }
            else
            {
                float fallback = _scriptedHintTimer > 0f ? _scriptedHintSpeed : 0f;
                currentPlanarSpeed = Mathf.Max(_cachedMeasuredPlanar, fallback);
                currentTurnRateDeg = _cachedMeasuredTurn;
            }

            // Detect active one-shot or guard action state (including in-flight transitions so IK NEVER fights action crossfades!)
            var stInfo = _animator.GetCurrentAnimatorStateInfo(0);
            bool curLoco = stInfo.IsName("Locomotion") || stInfo.IsName("Idle") || stInfo.IsName("Walk") || stInfo.IsName("Jog") || stInfo.IsName("Run");
            bool nextLoco = true;
            if (_animator.IsInTransition(0))
            {
                var nextInfo = _animator.GetNextAnimatorStateInfo(0);
                nextLoco = nextInfo.IsName("Locomotion") || nextInfo.IsName("Idle") || nextInfo.IsName("Walk") || nextInfo.IsName("Jog") || nextInfo.IsName("Run");
            }
            isInActionState = !(curLoco && nextLoco) || _isGuarding;
            var target = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) : stInfo;
            bool jumping = !isGrounded && (target.IsName("Jump") || target.IsName("Fall"));
            _flight = Mathf.Lerp(_flight, jumping ? 1 : 0, 1 - Mathf.Exp(-18*dt));
            _fall = Mathf.Lerp(_fall, Mathf.InverseLerp(3, -4, currentVerticalVel), 1 - Mathf.Exp(-13*dt));
            _actionSuppressWeight = Mathf.Lerp(_actionSuppressWeight, isInActionState ? 0f : 1f, 1f - Mathf.Exp(-14f * dt));

            // SINGLE clean critically-damped speed progression (NO double-damping fight between _smoothedSpeed and Animator!)
            float lerpRate = currentPlanarSpeed < _smoothedSpeed ? 24f : 14f;
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, currentPlanarSpeed, 1f - Mathf.Exp(-lerpRate * dt));
            if (currentPlanarSpeed < 0.08f && _smoothedSpeed < 0.08f) _smoothedSpeed = 0f;

            // Compute organic acceleration/braking pitch lean & banking turn roll (suppressed during action states!)
            float accel = Mathf.Clamp((_smoothedSpeed - _prevPlanarSpeed) / dt, -20f, 20f);
            _prevPlanarSpeed = _smoothedSpeed;

            // A short knee bend transfers momentum into the stance foot at a stop.
            if (_hero && _hero.Motion && isGrounded && !isInActionState && accel < -10 && _smoothedSpeed > 1.6f)
                _brakeHold = .105f;
            else _brakeHold = Mathf.Max(0f, _brakeHold-dt);
            float load = _brakeHold > 0 && currentPlanarSpeed < 2.1f && !isInActionState ? 1f : 0f;
            _stopLoad = Mathf.Lerp(_stopLoad,load,1f-Mathf.Exp(-(load>0 ? 25f : 12f)*dt));
            float speedFactor = Mathf.Clamp01(_smoothedSpeed / 5.5f) * _actionSuppressWeight;
            float targetBank = Mathf.Clamp(-currentTurnRateDeg * 0.044f * speedFactor, -maxTurnBankDeg, maxTurnBankDeg);
            float targetPitch = Mathf.Clamp(accel * 0.20f * _actionSuppressWeight, -maxBrakePitchDeg, maxBrakePitchDeg);
            float targetChestTwist = Mathf.Clamp(currentTurnRateDeg * 0.060f * _actionSuppressWeight, -14f, 14f);

            _smoothedBankDeg = Mathf.Lerp(_smoothedBankDeg, targetBank, 1f - Mathf.Exp(-8.5f * dt));
            _smoothedPitchDeg = Mathf.Lerp(_smoothedPitchDeg, targetPitch, 1f - Mathf.Exp(-8.0f * dt));
            _smoothedChestTwistDeg = Mathf.Lerp(_smoothedChestTwistDeg, targetChestTwist, 1f - Mathf.Exp(-9.5f * dt));

            if (_combatRecentTimer > 0f) _combatRecentTimer -= dt;
            if (_landingSquashTimer > 0f) _landingSquashTimer -= dt;
            // Quick absorption and a longer recovery. The stationary Land clip
            // already contains its own compression.
            float impactTime = .24f - _landingSquashTimer;
            _impactLoad = _landingSquashTimer > 0f && isGrounded
                ? Mathf.SmoothStep(0f, 1f, impactTime / .06f) *
                  Mathf.SmoothStep(0f, 1f, _landingSquashTimer / .18f) * _landingSquashStrength : 0f;
            if (_doubleJumpFlipTimer > 0f) _doubleJumpFlipTimer = Mathf.Max(0f, _doubleJumpFlipTimer - dt);
            if (_shoutExpressionTimer > 0f) _shoutExpressionTimer -= dt;
            if (_painExpressionTimer > 0f) _painExpressionTimer -= dt;

            // Piecewise-calibrated BlendTree mapping (Walk=1.95 @ 0.24, Jog=4.50 @ 0.56, Run=7.80 @ 1.00 -> ZERO foot sliding!)
            if (_hasBlendParams)
            {
                float normSpeed;
                if (_smoothedSpeed <= walkNativeSpeed)
                    normSpeed = Mathf.Lerp(0.00f, 0.24f, _smoothedSpeed / Mathf.Max(0.2f, walkNativeSpeed));
                else if (_smoothedSpeed <= jogNativeSpeed)
                    normSpeed = Mathf.Lerp(0.24f, 0.56f, (_smoothedSpeed - walkNativeSpeed) / Mathf.Max(0.2f, jogNativeSpeed - walkNativeSpeed));
                else
                    normSpeed = Mathf.Lerp(0.56f, 1.00f, Mathf.Clamp01((_smoothedSpeed - jogNativeSpeed) / Mathf.Max(0.2f, runNativeSpeed - jogNativeSpeed)));

                _animator.SetFloat(ParamSpeed, normSpeed);
                _animator.SetFloat(ParamVerticalVel, currentVerticalVel);
                _animator.SetBool(ParamGrounded, isGrounded);
            }

            if (isInActionState)
            {
                _animator.speed = 1.0f;
            }
            else
            {
                // The blend tree already smooths stride changes. Slow the walk cycle only
                // for sustained low-speed input, keeping full cadence through a pivot.
                float cadence = 1f;
                if (isGrounded && currentPlanarSpeed > 0.12f && currentPlanarSpeed < walkNativeSpeed)
                {
                    float walkRatio = currentPlanarSpeed / Mathf.Max(0.4f, walkNativeSpeed);
                    cadence = Mathf.Lerp(Mathf.Max(0.56f, walkRatio), 1f, Mathf.Abs(accel) / 8f);
                }
                else if (isGrounded && currentPlanarSpeed > runNativeSpeed)
                    cadence = Mathf.Min(1.14f, currentPlanarSpeed / Mathf.Max(0.4f, runNativeSpeed));

                float response = cadence > _animator.speed ? 24f : 10f;
                _animator.speed = Mathf.Lerp(_animator.speed, cadence, 1f - Mathf.Exp(-response * dt));
            }

            // Contextual Idle Mood & Expression Sync
            UpdateIdleMoodAndExpressions(dt);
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
                    float age = _shoutPeak + .24f - _shoutExpressionTimer;
                    float open = Mathf.SmoothStep(0, 1, (age-_shoutPeak+.13f)/.13f)
                               * Mathf.SmoothStep(1, 0, (age-_shoutPeak)/.22f);
                    _hero.talk = .92f * open;
                    _hero.angry = .53f + .35f*open;
                    _hero.serious = .62f - .33f*open;
                    _hero.smile = Mathf.MoveTowards(_hero.smile, 0, dt*5);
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
                    float lead = isInActionState ? 0 : Mathf.Clamp(-currentTurnRateDeg/560f, -.44f, .44f);
                    _hero.gazeX = Mathf.Lerp(_hero.gazeX, lead, 1f - Mathf.Exp(-13f*dt));
                    _hero.gazeY = Mathf.Lerp(_hero.gazeY, 0f, dt * 6f);
                }
            }
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null || !_animator.isHuman || layerIndex != 0) return;

            // 1. AAA GENSHIN-STYLE FOOT IK: Full 95% grounding on Idle/Walk/Guard slopes & stairs;
            //    retains light slope-adaptive grounding through Jog and smoothly fades to 0% by full Sprint!
            bool customGuard = _isGuarding && _hero && _hero.Motion && NinjaPlayerController.Instance &&
                               NinjaPlayerController.Instance.ActiveActor == transform;
            bool allowFootIk = enableFootIK && isGrounded && !customGuard && (!isInActionState || _isGuarding);
            if (allowFootIk)
            {
                float baseIk = _isGuarding ? 0.92f : Mathf.Lerp(0.95f, 0.0f, Mathf.Clamp01((_smoothedSpeed - 2.2f) / 3.4f));
                float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
                _leftFootIkWeight  = Mathf.Lerp(_leftFootIkWeight,  baseIk, blend);
                _rightFootIkWeight = Mathf.Lerp(_rightFootIkWeight, baseIk, blend);

                // Use the actual ankle separation after retargeting rather than a
                // separate timer, so shoulders and pelvis stay in phase with the feet.
                Vector3 stride = _animator.GetIKPosition(AvatarIKGoal.RightFoot) - _animator.GetIKPosition(AvatarIKGoal.LeftFoot);
                float walking = Mathf.SmoothStep(0f, 1f, _smoothedSpeed / walkNativeSpeed);
                float running = Mathf.InverseLerp(walkNativeSpeed, runNativeSpeed, _smoothedSpeed);
                float support = Mathf.Clamp(-stride.y / .085f, -1f, 1f);
                float shift = support * Mathf.Lerp(.032f, .012f, running) * walking;
                if (!_isGuarding)
                    shift += (1-walking)*(.013f*Mathf.Sin(Time.time*1.07f) + .006f*Mathf.Sin(Time.time*.49f));
                float twist = Mathf.Clamp(Vector3.Dot(stride, transform.forward) * 6f, -4.5f, 4.5f) * walking;
                float follow = 1f - Mathf.Exp(-19f * Time.deltaTime);
                _weightShift = Mathf.Lerp(_weightShift, shift, follow);
                _strideTwist = Mathf.Lerp(_strideTwist, twist, follow);
                bool hitL = SolveFootIK(AvatarIKGoal.LeftFoot, ref _leftPlant, _leftFootIkWeight, out float offsetL, out float stanceL);
                bool hitR = SolveFootIK(AvatarIKGoal.RightFoot, ref _rightPlant, _rightFootIkWeight, out float offsetR, out float stanceR);

                float desiredPelvis = 0f;
                if (hitL && stanceL > 0.35f && hitR && stanceR > 0.35f) desiredPelvis = Mathf.Min(offsetL, offsetR);
                else if (hitL && stanceL > 0.35f) desiredPelvis = offsetL;
                else if (hitR && stanceR > 0.35f) desiredPelvis = offsetR;
                desiredPelvis = Mathf.Clamp(desiredPelvis - _stopLoad*.046f, -0.20f, 0.03f);

                desiredPelvis -= Mathf.Lerp(.095f,.032f,running) * _impactLoad;

                _pelvisIkOffset = Mathf.Lerp(_pelvisIkOffset, desiredPelvis, 1f - Mathf.Exp(-18f * Time.deltaTime));
                Vector3 bodyPos = _animator.bodyPosition;
                bodyPos += transform.right * _weightShift;
                bodyPos.y += _pelvisIkOffset;
                _animator.bodyPosition = bodyPos;
            }
            else
            {
                float release = Mathf.Exp(-22f * Time.deltaTime);
                _leftPlant = _rightPlant = default;
                _strideTwist *= release;
                _weightShift *= release;
                _leftFootIkWeight *= release;
                _rightFootIkWeight *= release;
                _pelvisIkOffset *= release;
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
                // Eyes are driven via facial blendshapes, so eyesWeight = 0f keeps hair/headband bones untouched!
                _animator.SetLookAtWeight(_lookWeight, 0.22f, 0.72f, 0.0f, 0.55f);
                _animator.SetLookAtPosition(_lookTargetWorld);
            }
            else
            {
                _lookWeight = Mathf.Lerp(_lookWeight, 0f, Time.deltaTime * 10f);
                _animator.SetLookAtWeight(_lookWeight);
            }
        }

        bool SolveFootIK(AvatarIKGoal goal, ref FootPlant plant, float weight, out float heightOffset, out float stanceFactor)
        {
            heightOffset = 0f;
            stanceFactor = 0f;
            if (weight < 0.02f)
            {
                plant = default;
                _animator.SetIKPositionWeight(goal, 0f);
                _animator.SetIKRotationWeight(goal, 0f);
                return false;
            }

            Vector3 footPos = _animator.GetIKPosition(goal);
            Quaternion animFootRot = _animator.GetIKRotation(goal);

            // CRITICAL AAA FOOT-IK RULE: Use TRUE ankle-to-sole height (~0.086-0.088m on Naruto V2;
            // Unity's leftFeetBottomHeight under-reports 0.066m due to toes joint -> caused 2.2cm sinking during Walk!)
            float rawFootH = (goal == AvatarIKGoal.LeftFoot) ? _animator.leftFeetBottomHeight : _animator.rightFeetBottomHeight;
            float footBottomH = Mathf.Max(rawFootH, minAnkleSoleHeight);
            float soleLift = (footPos.y - footBottomH) - transform.position.y;
            // SmoothStep interpolates between its first two arguments. Normalize
            // the sole clearance first so a swinging foot can fully release.
            float rawStance = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.025f, 0.130f, soleLift));
            float stanceBlend = 1f - Mathf.Exp(-24f * Time.deltaTime);
            // Smooth per-foot stance factor temporally -> ZERO micro-pop when lifting/planting feet!
            if (goal == AvatarIKGoal.LeftFoot)
            {
                _leftStanceSmooth = Mathf.Lerp(_leftStanceSmooth, rawStance, stanceBlend);
                stanceFactor = _leftStanceSmooth;
            }
            else
            {
                _rightStanceSmooth = Mathf.Lerp(_rightStanceSmooth, rawStance, stanceBlend);
                stanceFactor = _rightStanceSmooth;
            }
            float effectiveWeight = weight * stanceFactor;

            if (effectiveWeight < 0.02f)
            {
                plant = default;
                _animator.SetIKPositionWeight(goal, 0f);
                _animator.SetIKRotationWeight(goal, 0f);
                return false;
            }

            if (TryFootGround(footPos, out var bestHit))
            {
                float preservedLift = Mathf.Max(0f, soleLift - 0.025f);
                Vector3 targetPos = new Vector3(footPos.x, bestHit.point.y + footBottomH + footSoleOffset + preservedLift, footPos.z);
                // Keep the loaded sole still during weight transfer. Let it roll
                // forward on toe-off and release before the next stride or pivot.
                if (soleLift > .056f || Mathf.Abs(currentTurnRateDeg) > 240f || _smoothedSpeed < .08f)
                    plant.planted = false;
                else if (!plant.planted && soleLift < .024f && _smoothedSpeed > .12f)
                {
                    plant.anchor = footPos;
                    plant.planted = true;
                }
                Vector3 correction = plant.anchor - footPos;
                correction.y = 0f;
                if (correction.sqrMagnitude > .14f * .14f) plant.planted = false;
                float response = 1f - Mathf.Exp(-(plant.planted ? 46f : 25f) * Time.deltaTime);
                plant.correction = Vector3.Lerp(plant.correction,
                    plant.planted ? Vector3.ClampMagnitude(correction, .065f) : Vector3.zero, response);
                targetPos += plant.correction * rawStance;
                heightOffset = (bestHit.point.y + footSoleOffset) - transform.position.y;

                Quaternion slopeAlign = Quaternion.FromToRotation(Vector3.up, bestHit.normal);
                Quaternion targetRot = slopeAlign * animFootRot;

                _animator.SetIKPositionWeight(goal, effectiveWeight);
                _animator.SetIKRotationWeight(goal, effectiveWeight * 0.82f);
                _animator.SetIKPosition(goal, targetPos);
                _animator.SetIKRotation(goal, targetRot);
                return true;
            }
            plant = default;
            _animator.SetIKPositionWeight(goal, 0f);
            _animator.SetIKRotationWeight(goal, 0f);
            return false;
        }

        internal bool TryFootGround(Vector3 footPos, out RaycastHit bestHit)
        {
            // Multi-hit filtered ground probe: STRICTLY ignores self, enemies, clones, and steep curbs/railings!
            Vector3 rayOrigin = new Vector3(footPos.x, transform.position.y + 0.48f, footPos.z);
            int count = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, _ikRayHits, 0.96f, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            bestHit = default;
            float bestDistToRoot = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var h = _ikRayHits[i];
                if (h.collider == null) continue;
                if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
                if (h.normal.y < 0.60f) continue; // Ignore curbs, rails, walls!
                if (NinjaPlayerController.IsCharacterCollider(h.transform, transform)) continue;
                float dy = h.point.y - transform.position.y;
                if (dy < -0.28f || dy > 0.16f) continue; // Reject side curbs, planter boxes, shelves, and deep holes!
                float absDy = Mathf.Abs(dy);
                if (absDy < bestDistToRoot)
                {
                    bestDistToRoot = absDy;
                    bestHit = h;
                    found = true;
                }
            }

            return found;
        }

        Vector3 ComputeLookAtPoint(out float weight)
        {
            weight = 0.55f;
            Vector3 eyePos = transform.position + Vector3.up * 1.48f;

            // Priority 1: Locked Combat Target
            if (CombatController.Instance != null && CombatController.Instance.LockedTarget != null && CombatController.Instance.LockedTarget.IsAlive)
            {
                Transform target = CombatController.Instance.LockedTarget.TargetTransform;
                if (target == transform && NinjaPlayerController.Instance != null)
                    target = NinjaPlayerController.Instance.ActiveActor;
                if (target != null && target != transform)
                {
                    weight = .85f;
                    return target.position + Vector3.up * 1.38f;
                }
            }

            // Priority 2: Cached Nearby Village NPC within 6.5m (NEVER calls FindObjectsOfType per frame!)
            _npcCacheTimer -= Time.deltaTime;
            if (_cachedNpcs == null || _npcCacheTimer <= 0f)
            {
                _cachedNpcs = FindObjectsOfType<VillageNPCController>();
                if (_hero && _walkers == null) _walkers = FindObjectsOfType<VillageWalker>();
                _npcCacheTimer = 5.0f;
            }
            // Return a passing greeting with a brief glance. Keep looking down
            // the road when sprinting, airborne or turning away from a passerby.
            if (_walkers != null && _smoothedSpeed < 2.5f && isGrounded &&
                CombatController.Instance?.IsInCombat != true)
            {
                float nearest = 18f;
                Vector3 focus = eyePos;
                foreach (var walker in _walkers)
                {
                    if (!walker || !walker.Greeting) continue;
                    Vector3 direction = walker.Eyes - eyePos;
                    if (direction.sqrMagnitude >= nearest || direction.sqrMagnitude < .81f ||
                        Vector3.Dot(direction.normalized,transform.forward) < .32f) continue;
                    nearest = direction.sqrMagnitude;
                    focus = walker.Eyes;
                }
                if (nearest < 18f)
                {
                    weight = .62f;
                    return focus;
                }
            }
            for (int i = 0; i < _cachedNpcs.Length; i++)
            {
                var npc = _cachedNpcs[i];
                if (npc == null) continue;
                Vector3 toNpc = npc.transform.position - transform.position;
                if (toNpc.sqrMagnitude < 42f && Vector3.Dot(transform.forward, toNpc.normalized) > 0.25f)
                {
                    weight = 0.78f;
                    return npc.transform.position + Vector3.up * 1.48f;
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
            if (_spineBone == null || Time.deltaTime <= 0f) return;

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

            // Crisp athletic midair Double-Jump forward tuck somersault (360-deg smooth visual flip!)
            if (_doubleJumpFlipTimer > 0f && _animator != null && _animator.isHuman)
            {
                Transform hipsBone = _animator.GetBoneTransform(HumanBodyBones.Hips);
                if (hipsBone != null)
                {
                    float u = 1f - (_doubleJumpFlipTimer / 0.34f);
                    float flipDeg = Mathf.SmoothStep(0f, 360f, u);
                    hipsBone.rotation = Quaternion.AngleAxis(flipDeg, transform.right) * hipsBone.rotation;
                }
                return;
            }

            // Open the arms for balance on descent. Never layer onto attacks or hand seals.
            if (_flight > .01f && _hero && (_hero.currentAction == "Jump" || _hero.currentAction == "Fall" || !isInActionState))
            {
                float spread = _flight * (5 + 18*_fall);
                RotateArm(_upperL, _foreL, -spread, -12*_flight*(1-_fall), 5*_flight);
                RotateArm(_upperR, _foreR, spread, 15*_flight*(1-_fall), -9*_flight);
            }
            if (_actionSuppressWeight < 0.02f) return;
            float w = _actionSuppressWeight;
            float run = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(jogNativeSpeed, runNativeSpeed, _smoothedSpeed));
            float lean = run*7f - _stopLoad*4f;
            if (!isInActionState)
            {
                float stride = _strideTwist*(1.6f-run);
                float settle = 1 - Mathf.Clamp01(_smoothedSpeed / walkNativeSpeed);
                float swing = Mathf.Sin(Time.time*2.15f-.68f)*settle;
                float bank = _smoothedBankDeg*.55f;
                float sweep = run*9 + _stopLoad*10;
                RotateArm(_upperL, _foreL, (-run*4+bank-swing)*w, (sweep+stride+2*swing)*w, (-run*5-3*settle)*w);
                RotateArm(_upperR, _foreR, (run*4+bank+swing)*w, (sweep-stride-2*swing)*w, (-run*5-4*settle)*w);
            }
            Quaternion worldDelta =
                Quaternion.AngleAxis((_smoothedBankDeg + moodSway) * w, transform.forward) *
                Quaternion.AngleAxis((_smoothedChestTwistDeg * 0.45f) * w, transform.up) *
                Quaternion.AngleAxis((_smoothedPitchDeg + lean + moodPitch + _impactLoad * 5f) * w, transform.right);
            _spineBone.rotation = worldDelta * _spineBone.rotation;

            if (_chestBone != null)
            {
                Quaternion chestWorldDelta =
                    Quaternion.AngleAxis((_smoothedBankDeg * 0.28f) * w, transform.forward) *
                    Quaternion.AngleAxis((_smoothedChestTwistDeg * 0.35f + _strideTwist) * w, transform.up) *
                    Quaternion.AngleAxis((breath * 1.0f) * w, transform.right);
                _chestBone.rotation = chestWorldDelta * _chestBone.rotation;
            }
            if (_headBone)
            {
                _headBalance = Mathf.Lerp(_headBalance, -.62f * _smoothedBankDeg, 1f - Mathf.Exp(-15f * Time.deltaTime));
                _headBone.rotation = Quaternion.AngleAxis(_headBalance * w, transform.forward)
                    * Quaternion.AngleAxis(-.8f * lean * w, transform.right)
                    * Quaternion.AngleAxis(-.56f * _strideTwist * w, transform.up) * _headBone.rotation;
            }
        }

        void RotateArm(Transform upper, Transform forearm, float roll, float sweep, float flex)
        {
            if (!upper || !forearm) return;
            upper.rotation = Quaternion.AngleAxis(roll, transform.forward)
                           * Quaternion.AngleAxis(sweep, transform.right) * upper.rotation;
            forearm.rotation = Quaternion.AngleAxis(flex, transform.right) * forearm.rotation;
        }
    }
}
