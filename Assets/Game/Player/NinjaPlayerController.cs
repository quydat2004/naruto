using System;
using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using NarutoGame.Map;
using NarutoGame.NPC;
using NarutoGame.Party;
using NarutoGame.VerticalSlice;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Player
{
    public enum NinjaLocomotionMode
    {
        Grounded,
        Airborne,
        WallClimbing,
        WaterWalking,
        Swimming,
        Dashing
    }

    /// <summary>
    /// AAA Third-Person Shinobi 3C Movement Controller (Zero-Glitch Edition):
    ///   - Millimeter-accurate grounded CharacterController (skinWidth=0.02, bottom=0.000m -> ZERO 8cm floating!)
    ///   - Slope-projected movement + velocity-scaled downhill ground sticking + coyote/seam grace
    ///     -> ZERO hopping or Airborne flickering on Vermilion Bridge, stairs & hills!
    ///   - Strict dual-height static-wall climbing filter -> ZERO accidental climbing onto enemies, curbs or railings!
    ///   - Exact water-surface chakra walking (glides flush on water surface, never triggers on dry land!)
    ///   - Responsive combat movement lock + forward combat lunge + instant Dodge-cancel (ZERO ice-skating!)
    ///   - Seamless Jump/DoubleJump/Dash-exit into Locomotion WITHOUT resetting MoveSpeed to Idle!
    /// </summary>
    public sealed class NinjaPlayerController : MonoBehaviour
    {
        public static NinjaPlayerController Instance { get; private set; }
        static readonly int PropPlayerWorldPos = Shader.PropertyToID("_PlayerWorldPos");
        static readonly int PropLeftFoot = Shader.PropertyToID("_ShinobiLeftFoot");
        static readonly int PropRightFoot = Shader.PropertyToID("_ShinobiRightFoot");
        static readonly int PropRippleA = Shader.PropertyToID("_ShinobiRippleA");
        static readonly int PropRippleB = Shader.PropertyToID("_ShinobiRippleB");
        Transform _leftFoot, _rightFoot;
        Vector4 _recentRipple;

        [Header("Movement Tuning (Inertial & Realistic Walk / Jog / Sprint)")]
        public float walkSpeed = 1.95f;        // Scenic Konoha Walk (Left Alt hold or CapsLock toggle)
        public float jogSpeed = 4.50f;         // Default fluid athletic WASD Jog (stride-matched!)
        public float runSpeed = 7.80f;         // Explosive Shift Sprint (stride-matched!)
        public float acceleration = 13.8f;     // Smooth organic momentum ramp (NO robotic instant snap!)
        public float deceleration = 24.0f;     // Crisp athletic braking settle (fast 180-deg combat pivot!)
        public float airAcceleration = 13.0f;
        public float dashSpeed = 16.5f;
        public float dashDuration = 0.24f;
        public float jumpForce = 8.9f;
        public float gravity = 23.5f;
        public float climbSpeed = 5.4f;
        public float swimSpeed = 4.2f;
        public float waterSurfaceY = -2.80f;

        bool _walkToggle;

        [Header("Runtime State")]
        public NinjaLocomotionMode mode = NinjaLocomotionMode.Grounded;
        public bool inputLocked;

        // Automated QA virtual input hook (STRICTLY inactive during normal interactive play!)
        [NonSerialized] public bool useVirtualInput;
        [NonSerialized] public float vMoveX;
        [NonSerialized] public float vMoveZ;
        [NonSerialized] public bool vSprint;
        [NonSerialized] public bool vWalk;
        [NonSerialized] public bool vGuard;
        [NonSerialized] public bool vJumpDown;
        [NonSerialized] public bool vDashDown;

        public bool IsInvulnerable => _invulnTimer > 0f;
        public bool IsGuarding { get; private set; }
        public bool IsInCombatActionLock => _actionLockTimer > 0f;
        public float LastParryTime { get; private set; } = -10f;
        public string CurrentSurfaceTag { get; private set; } = "stone";
        public Vector3 HorizontalVelocity => _horizVel;
        public float PlanarSpeed => _horizVel.magnitude;

        CharacterController _cc;
        Transform _activeActor;
        NarutoHeroController _activeHero;
        ShinobiAnimationRigController _activeRig;
        PartyManager _party;

        Vector3 _horizVel;
        float _yawVelocity;
        float _verticalVel;
        float _dashTimer;
        float _invulnTimer;
        Vector3 _dashDir;
        bool _dashOnWater;
        int _jumpsUsed;
        Vector3 _wallNormal;
        float _wallPushTimer;
        float _coyoteTimer;
        float _jumpBuffer;
        bool _sprintExhausted;
        bool _climbExhausted;
        float _jumpGraceTimer;
        Vector3 _groundNormal = Vector3.up;
        string _lastOneShotAnim = "";
        float _footstepTimer;
        int _lastStepIndex = -1;
        float _waterRippleTimer;
        float _peakFallSpeed;

        // Combat Action Lock (prevents 7.8 m/s ice-skating & wall-clipping during hand-seals & melee swings!)
        float _actionLockTimer;
        bool _wasActionLocked;
        Animator _drivenAnimator;
        AnimatorCullingMode _previousCulling;
        float _actionMoveScale;
        Vector3 _actionLungeDir;
        float _actionLungeSpeed;
        float _actionLungeTimer;
        float _actionWallClearance = 0.54f;
        string _lastGroundColliderName = "";

        readonly RaycastHit[] _probeHits = new RaycastHit[24];

        public event Action<string> OnFootstep;
        public event Action<Vector3, string> OnFootstepWorld;
        public event Action<Vector3, float> OnLandedImpact;
        public event Action<Vector3, Vector3> OnDashTriggeredVfx;
        public event Action OnDashTriggered;
        public event Action OnJumpTriggered;

        public Transform ActiveActor => _activeActor;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            _party = PartyManager.Instance ?? FindObjectOfType<PartyManager>();
            if (_party != null)
            {
                _party.OnActiveMemberChanged += HandleActiveMemberChanged;
                BindToActiveMember(_party.ActiveMember);
            }
        }

        void OnDestroy()
        {
            if (_drivenAnimator) _drivenAnimator.cullingMode = _previousCulling;
            if (_party != null)
                _party.OnActiveMemberChanged -= HandleActiveMemberChanged;
        }

        void HandleActiveMemberChanged(int idx, PartyMemberState member)
        {
            BindToActiveMember(member);
        }

        public void BindToActiveMember(PartyMemberState member)
        {
            if (member == null || member.actorObject == null) return;

            if (_activeActor != null && _activeActor != member.actorObject.transform)
            {
                var oldCc = _activeActor.GetComponent<CharacterController>();
                if (oldCc != null) oldCc.enabled = false;
            }

            _activeActor = member.actorObject.transform;
            _yawVelocity = 0f;
            _activeHero = member.heroController ?? _activeActor.GetComponent<NarutoHeroController>();
            var animator = _activeActor.GetComponent<Animator>();
            // The active hero drives wrist sockets, foot contacts and melee
            // traces even between camera renders. Let party members cull again.
            if (_drivenAnimator != animator)
            {
                if (_drivenAnimator) _drivenAnimator.cullingMode = _previousCulling;
                _drivenAnimator = animator;
                if (animator)
                {
                    _previousCulling = animator.cullingMode;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }
            _leftFoot = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            _rightFoot = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            _activeRig = _activeActor.GetComponent<ShinobiAnimationRigController>() ?? _activeActor.gameObject.AddComponent<ShinobiAnimationRigController>();
            if (_activeActor.GetComponent<ShinobiSecondaryMotion>() == null)
                _activeActor.gameObject.AddComponent<ShinobiSecondaryMotion>();

            _cc = _activeActor.GetComponent<CharacterController>();
            if (_cc == null)
                _cc = _activeActor.gameObject.AddComponent<CharacterController>();

            // Exact millimeter-grounded capsule: bottom = center.y - height/2 - skinWidth = 0.85 - 0.83 - 0.02 = 0.000m!
            // radius = 0.40f (0.80m diameter -> fits cleanly through every 1.3m+ doorway while blocking shoulder/arm wall grazing!)
            // stepOffset = 0.34f: climbs Hokage Mansion's 0.31m stone threshold & all stairs cleanly while blocking tables (>=0.36m), beds, stools, crates & counters!
            _cc.radius = 0.40f;
            _cc.height = 1.66f;
            _cc.skinWidth = 0.02f;
            _cc.center = new Vector3(0f, 0.85f, 0f);
            _cc.slopeLimit = 50f;
            _cc.stepOffset = 0.34f;
            _cc.minMoveDistance = 0f;
            _cc.enabled = true;

            if (WorldChunkStreamer.Instance != null) WorldChunkStreamer.Instance.focusTarget = _activeActor;
            if (FogOfWarSystem.Instance != null) FogOfWarSystem.Instance.trackedPlayer = _activeActor;
            if (NinjaThirdPersonCamera.Instance != null) NinjaThirdPersonCamera.Instance.target = _activeActor;
        }

        /// <summary>
        /// Locks/damps horizontal movement & rotation briefly during melee swings, Rasengan or Hand Seals
        /// AND enforces wall-clearance so outstretched fists/kicks/Rasengan NEVER clip into walls!
        /// </summary>
        public void LockMovementForAction(float duration, float moveSpeedScale = 0.0f, Vector3 lungeDir = default, float lungeSpeed = 0f, float lungeDuration = 0.14f, float wallClearance = 0.62f)
        {
            _actionLockTimer = Mathf.Max(_actionLockTimer, duration);
            _actionMoveScale = Mathf.Clamp01(moveSpeedScale);
            _actionWallClearance = Mathf.Clamp(wallClearance, 0.42f, 0.82f);
            if (lungeSpeed > 0.05f && lungeDir.sqrMagnitude > 0.01f)
            {
                _actionLungeDir = new Vector3(lungeDir.x, 0f, lungeDir.z).normalized;
                _actionLungeSpeed = lungeSpeed;
                _actionLungeTimer = Mathf.Min(lungeDuration, duration);
            }
            else
            {
                _actionLungeSpeed = 0f;
                _actionLungeTimer = 0f;
            }
            // Bleed excess sprint momentum immediately so stationary seals stop crisply!
            if (_actionMoveScale < 0.20f)
                _horizVel *= 0.22f;
            // Immediately ensure wall clearance BEFORE outstretched limbs/Rasengan reach forward!
            EnforceActionWallClearance(_activeActor != null ? _activeActor.forward : Vector3.forward, _actionWallClearance, 1.0f);
        }

        public void ClearCombatActionLock()
        {
            _actionLockTimer = 0f;
            _actionLungeTimer = 0f;
            _actionLungeSpeed = 0f;
        }

        public void TeleportTo(Vector3 worldPos)
        {
            if (_activeActor == null) return;
            if (WorldChunkStreamer.Instance != null)
            {
                WorldChunkStreamer.Instance.ForceStreamImmediate(worldPos);
                worldPos.y = WorldChunkStreamer.Instance.SampleGroundHeight(worldPos, worldPos.y) + 0.04f;
            }
            else
            {
                // Always ground onto actual Konoha cobblestones/bridge so Respawn NEVER falls under the map!
                worldPos.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(worldPos.x, worldPos.z, Mathf.Max(worldPos.y, 1.5f), refY: worldPos.y) + 0.04f;
            }

            CombatController.Instance?.CancelForTeleport();
            if (_cc != null) _cc.enabled = false;
            _activeActor.position = worldPos;
            _yawVelocity = 0f;
            _horizVel = Vector3.zero;
            _verticalVel = 0f;
            _peakFallSpeed = 0f;
            _jumpsUsed = 0;
            _wallPushTimer = 0f;
            _dashTimer = 0f;
            _jumpGraceTimer = _jumpBuffer = _coyoteTimer = _invulnTimer = 0f;
            _footstepTimer = _waterRippleTimer = 0f;
            _lastStepIndex = -1;
            _groundNormal = Vector3.up;
            _lastOneShotAnim = "";
            _wasActionLocked = false;
            IsGuarding = false;
            LastParryTime = -10f;
            _activeHero?.SetGuardBarrierActive(false);
            ClearCombatActionLock();
            mode = NinjaLocomotionMode.Grounded;
            if (_cc != null) _cc.enabled = true;
            _activeRig?.ResetAfterTeleport();
            _activeHero?.Motion?.ResetMotion();
            _activeHero?.ReturnToLocomotionSmooth(0f);
            NinjaThirdPersonCamera.Instance?.SnapBehindTarget();
            FogOfWarSystem.Instance?.RevealAtPosition(worldPos, FogOfWarSystem.DefaultRevealRadiusMeters, true);
        }

        public bool TriggerDodgeDash(Vector3 desiredDir)
        {
            if (_activeActor == null || _cc == null || !_cc.enabled) return false;
            var state = _party != null ? _party.ActiveMember : null;
            if (_dashTimer > 0f || (state != null && state.currentStamina < 16f)) return false;

            // Responsive Dodge-Cancel: immediately releases any combat animation lock!
            ClearCombatActionLock();

            state?.SpendStamina(16f);
            _jumpBuffer = 0f;
            _dashTimer = dashDuration;
            _yawVelocity = 0f;
            _dashOnWater = mode == NinjaLocomotionMode.WaterWalking;
            _wallPushTimer = 0f;
            desiredDir.y = 0f;
            _invulnTimer = 0.30f;
            _dashDir = desiredDir.sqrMagnitude > 0.05f ? desiredDir.normalized : _activeActor.forward;
            _horizVel = _dashDir * runSpeed;
            _verticalVel = Mathf.Min(_verticalVel, -2.5f);
            mode = NinjaLocomotionMode.Dashing;
            bool forwardDash = _activeHero != null && _activeHero.Motion != null &&
                               Vector3.Dot(_activeActor.forward, _dashDir) > .78f && !IsGuarding;
            PlayOneShot(forwardDash ? "Dash" : "Dodge", 0.04f, forceRestart: true);
            OnDashTriggered?.Invoke();
            OnDashTriggeredVfx?.Invoke(_activeActor.position, _dashDir);
            NinjaThirdPersonCamera.Instance?.PulseFov(+5.0f, 0.26f);
            return true;
        }

        void ReadMovementInput(out float ix, out float iz)
        {
            if (useVirtualInput)
            {
                ix = vMoveX;
                iz = vMoveZ;
                return;
            }

            // Crisp direct keyboard digital input (opposite keys W+S / A+D cancel cleanly with ZERO axis lag!)
            float kx = 0f, kz = 0f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) kx += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  kx -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))    kz += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  kz -= 1f;

            if (Mathf.Abs(kx) > 0.01f || Mathf.Abs(kz) > 0.01f)
            {
                ix = kx;
                iz = kz;
                return;
            }

            // Fallback analog gamepad stick with generous deadzone (eliminates ghost drift!)
            float gx = Input.GetAxisRaw("Horizontal");
            float gz = Input.GetAxisRaw("Vertical");
            // A per-axis dead zone snaps shallow diagonals to a cardinal direction.
            bool active = gx * gx + gz * gz > 0.04f;
            ix = active ? gx : 0f;
            iz = active ? gz : 0f;
        }

        void LateUpdate()
        {
            if (!_activeActor) return;
            var p = _activeActor.position;
            Shader.SetGlobalVector(PropPlayerWorldPos, new Vector4(p.x, p.y, p.z, _horizVel.magnitude));
            Shader.SetGlobalVector(PropLeftFoot, Sole(_leftFoot));
            Shader.SetGlobalVector(PropRightFoot, Sole(_rightFoot));
        }

        static Vector4 Sole(Transform foot)
        {
            if (!foot) return Vector4.zero;
            var p = foot.position;
            return new Vector4(p.x, p.y - .088f, p.z, 1f);
        }

        void Update()
        {
            if (_activeActor == null || _cc == null || !_cc.enabled) return;


            if (Time.timeScale <= 0f) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_invulnTimer > 0f) _invulnTimer -= dt;
            if (_jumpGraceTimer > 0f) _jumpGraceTimer -= dt;
            if (_actionLockTimer > 0f) _actionLockTimer -= dt;
            if (_actionLungeTimer > 0f) _actionLungeTimer -= dt;

            bool mapBlocked = WorldMapAndMinimapUI.Instance != null && WorldMapAndMinimapUI.Instance.IsWorldMapOpen;
            if (inputLocked || mapBlocked)
            {
                _yawVelocity = 0f;
                IsGuarding = false;
                _activeRig?.SetGuarding(false);
                _activeHero?.SetGuardBarrierActive(false);
                _horizVel = Vector3.MoveTowards(_horizVel, Vector3.zero, deceleration * dt);
                if (!inputLocked)
                {
                    ApplyGravityOnly(dt);
                    _activeRig?.FeedLocomotionTelemetry(0f, _verticalVel, _cc.isGrounded, 0f);
                }
                return;
            }

            var state = _party != null ? _party.ActiveMember : null;

            var keys = CombatBindings.Current;
            bool guardNow = useVirtualInput ? vGuard : (Input.GetKey(keys[CombatAction.Guard]) || Input.GetKey(KeyCode.LeftControl));
            bool wasGuarding = IsGuarding;
            IsGuarding = guardNow && _actionLockTimer <= 0f && mode == NinjaLocomotionMode.Grounded;
            if (IsGuarding && !wasGuarding) LastParryTime = Time.time;
            _activeRig?.SetGuarding(IsGuarding);
            _activeHero?.SetGuardBarrierActive(IsGuarding);
            if (IsGuarding)
                EnforceActionWallClearance(_activeActor.forward, 0.50f, dt * 16f);

            ReadMovementInput(out float ix, out float iz);
            Vector3 inputDir = new Vector3(ix, 0f, iz);
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

            Transform camTf = Camera.main != null ? Camera.main.transform : _activeActor;
            Vector3 camFwd = Vector3.ProjectOnPlane(camTf.forward, Vector3.up).normalized;
            if (camFwd.sqrMagnitude < 0.01f) camFwd = Vector3.forward;
            Vector3 camRight = Vector3.Cross(Vector3.up, camFwd).normalized;
            Vector3 moveDir = (camFwd * inputDir.z + camRight * inputDir.x);

            bool sprintHeld = useVirtualInput ? vSprint : (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.JoystickButton8));
            if (!useVirtualInput && Input.GetKeyDown(KeyCode.CapsLock))
                _walkToggle = !_walkToggle;
            bool walkingSlow = useVirtualInput ? vWalk : (_walkToggle || Input.GetKey(KeyCode.LeftAlt));
            if (state == null || state.currentStamina >= 18f) _sprintExhausted = false;
            else if (state.currentStamina <= 2f) _sprintExhausted = true;
            bool sprinting = sprintHeld && !_sprintExhausted && moveDir.sqrMagnitude > 0.1f && !IsGuarding && _actionLockTimer <= 0f;
            float targetSpeed = IsGuarding ? walkSpeed * 0.85f : sprinting ? runSpeed : walkingSlow ? walkSpeed : jogSpeed;
            bool jumpPressed = useVirtualInput ? vJumpDown : (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0));
            vJumpDown = false;
            bool dashPressed = useVirtualInput ? vDashDown : (Input.GetKeyDown(keys[CombatAction.Dodge]) || Input.GetKeyDown(KeyCode.JoystickButton1));
            vDashDown = false;
            _jumpBuffer = jumpPressed ? 0.12f : Mathf.Max(0f, _jumpBuffer - dt);

            // 1. Dodge / Ninja Dash (C / Gamepad B)
            if (dashPressed)
                TriggerDodgeDash(moveDir);

            if (_dashTimer > 0f)
            {
                // Integrate the linear speed curve over the remaining fraction of the dash.
                float dashDt = Mathf.Min(dt, _dashTimer);
                float curve = Mathf.Lerp(0.55f, 1.15f, (_dashTimer - dashDt * 0.5f) / dashDuration);
                _dashTimer -= dashDt;
                float dashPlanar = dashSpeed * curve;
                if (_dashOnWater && !IsOverWaterSurface()) _dashOnWater = false;
                Vector3 dashMove = _dashDir * (dashPlanar * dashDt);
                dashMove.y = _dashOnWater
                    ? Mathf.Clamp(waterSurfaceY + 0.02f - _activeActor.position.y, -4f * dashDt, 4f * dashDt)
                    : -4f * dashDt;
                // Anti-tunneling sub-stepped Dash move (NEVER jumps through closed doors, walls, or props at 19 m/s!)
                bool hitWallDuringDash = MoveSafeSubstepped(dashMove, blockOnSteepWall: true);
                if (hitWallDuringDash)
                {
                    _dashTimer = 0f;
                    _horizVel = Vector3.zero;
                }
                _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(_dashDir), 1f - Mathf.Exp(-22f * dt));
                _activeRig?.FeedLocomotionTelemetry(hitWallDuringDash ? 0f : Mathf.Min(runSpeed, dashPlanar), 0f, _cc.isGrounded, 0f);

                if (_dashTimer <= 0f)
                {
                    bool dashGrounded = _cc.isGrounded || ProbeWalkableGround(0.28f, out _, out _);
                    mode = dashGrounded ? NinjaLocomotionMode.Grounded : NinjaLocomotionMode.Airborne;
                    if (_dashOnWater && IsOverWaterSurface())
                    {
                        mode = NinjaLocomotionMode.WaterWalking;
                        _verticalVel = 0f;
                        dashGrounded = true;
                    }
                    // Carry the stick strength and chosen gait through the dodge.
                    _horizVel = hitWallDuringDash ? Vector3.zero : (moveDir.sqrMagnitude > 0.04f ? moveDir * targetSpeed : _dashDir * 2.4f);
                    _activeRig?.ResetVelocityHistory();
                    if (dashGrounded)
                        _activeHero?.ReturnToLocomotionSmooth(0.10f);
                }
                return;
            }

            // 2. River / Water Surface (Exact surface-aligned Chakra Water-Walk vs Swim — NEVER triggers on dry ground!)
            if (_jumpGraceTimer <= 0f && _activeActor.position.y <= waterSurfaceY + 0.36f && IsOverWaterSurface())
            {
                bool hasChakra = state == null || state.currentChakra > (mode == NinjaLocomotionMode.Swimming ? 15f : 4f);
                if (hasChakra)
                {
                    if (mode != NinjaLocomotionMode.WaterWalking)
                    {
                        mode = NinjaLocomotionMode.WaterWalking;
                        _activeHero?.ReturnToLocomotionSmooth(0.08f);
                    }
                    if (state != null && moveDir.sqrMagnitude > 0.05f)
                        state.SpendTraversalChakra(5f * dt);
                    _verticalVel = 0f;
                    _jumpsUsed = 0;
                    _peakFallSpeed = 0f;
                    CurrentSurfaceTag = "water";

                    // Gently glue sandals flush onto waterSurfaceY (NEVER hovers 20cm above water!)
                    float targetWaterY = waterSurfaceY + 0.02f;
                    float corrY = Mathf.Clamp((targetWaterY - _activeActor.position.y) * 14f, -6f, 6f);
                    if (sprinting) state?.SpendStamina(10f * dt);
                    if (_actionLockTimer > 0f) targetSpeed *= _actionMoveScale;
                    MoveHorizontalInertial(moveDir, targetSpeed, dt, isWater: true, waterVerticalVel: corrY);

                    _waterRippleTimer -= dt;
                    if (_waterRippleTimer <= 0f)
                    {
                        _waterRippleTimer = _horizVel.magnitude > 2f ? 0.16f : 0.45f;
                        var foot = _activeRig ? _activeRig.FootContact() : _activeActor.position;
                        foot.y = waterSurfaceY + .04f;
                        OnFootstepWorld?.Invoke(foot, "water");
                        Shader.SetGlobalVector(PropRippleB, _recentRipple);
                        _recentRipple = new Vector4(foot.x, foot.z, Time.time, Mathf.Clamp(_horizVel.magnitude * .24f, .15f, 1f));
                        Shader.SetGlobalVector(PropRippleA, _recentRipple);
                    }
                    if (_jumpBuffer > 0f) PerformJump(extraBoost: 1.14f);
                    return;
                }
                else
                {
                    mode = NinjaLocomotionMode.Swimming;
                    _yawVelocity = 0f;
                    _verticalVel = Mathf.Lerp(_verticalVel, 0f, dt * 6f);
                    _horizVel = Vector3.MoveTowards(_horizVel, moveDir * swimSpeed, acceleration * 0.5f * dt);
                    Vector3 swimDelta = _horizVel * dt;
                    float targetSwimY = waterSurfaceY - 0.62f;
                    swimDelta.y = Mathf.Clamp((targetSwimY - _activeActor.position.y) * 6f, -3f, 3f) * dt;
                    _cc.Move(swimDelta);
                    if (_horizVel.sqrMagnitude > 0.05f)
                        _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(_horizVel.normalized), 1f - Mathf.Exp(-8f * dt));
                    PlayLoopingState("Swim", 0.14f);
                    _activeRig?.FeedLocomotionTelemetry(_horizVel.magnitude, 0f, false, 0f);
                    // Allow jumping cleanly out of water onto riverbanks/bridges even with 0 chakra!
                    if (_jumpBuffer > 0f)
                    {
                        _jumpsUsed = 0;
                        PerformJump(extraBoost: 1.18f);
                    }
                    return;
                }
            }

            // 3. Strict Static-Wall Chakra Climbing (Dual-Height Raycast + Ignores Self/Enemies/Clones/Curbs/Railings!)
            RaycastHit wallHit = default;
            bool hitClimbWall = _jumpGraceTimer <= 0f && moveDir.sqrMagnitude > 0.25f && _actionLockTimer <= 0f &&
                                TryFindClimbableStaticWall(moveDir.normalized, out wallHit);
            bool directWallPush = hitClimbWall && Vector3.Dot(moveDir.normalized, -wallHit.normal) > 0.78f;

            if (state == null || state.currentChakra >= 18f) _climbExhausted = false;
            else if (state.currentChakra <= 6f) _climbExhausted = true;
            if (directWallPush && sprintHeld && !_climbExhausted)
                _wallPushTimer += dt;
            else
                _wallPushTimer = 0f;

            bool wantsClimb = directWallPush && sprintHeld && !_climbExhausted &&
                              (mode == NinjaLocomotionMode.WallClimbing || _wallPushTimer >= 0.22f || (mode == NinjaLocomotionMode.Airborne && _wallPushTimer >= 0.08f));

            if (wantsClimb)
            {
                // Roof-eave anti-clip guard: NEVER jam Naruto upward through a house roof overhang into a hollow building!
                bool ceilingBlocked = HasOverheadCeiling(0.45f);
                if (ceilingBlocked)
                {
                    _wallPushTimer = 0f;
                    mode = (_cc.isGrounded || ProbeWalkableGround(0.32f, out _, out _)) ? NinjaLocomotionMode.Grounded : NinjaLocomotionMode.Airborne;
                    _verticalVel = Mathf.Min(_verticalVel, -1.5f);
                }
                else
                {
                    mode = NinjaLocomotionMode.WallClimbing;
                    _yawVelocity = 0f;
                    _wallNormal = wallHit.normal;
                    state?.SpendTraversalChakra(8f * dt);
                    // Maintain exact 0.48m standoff from wall surface so Naruto's palms/sandals climb ON the wall (ZERO body sinking!)
                    float distToWall = Vector3.Dot(_activeActor.position - wallHit.point, _wallNormal);
                    float standoffCorr = Mathf.Clamp((0.48f - distToWall) * 12f, -1.8f, 3.5f);
                    Vector3 climbMove = Vector3.up * (climbSpeed * dt) + _wallNormal * (standoffCorr * dt);
                    MoveSafeSubstepped(climbMove, blockOnSteepWall: false);
                    Vector3 wallFacing = Vector3.ProjectOnPlane(-_wallNormal, Vector3.up).normalized;
                    _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(wallFacing), 1f - Mathf.Exp(-14f * dt));
                    _verticalVel = 0f;
                    _horizVel = Vector3.zero;
                    _jumpsUsed = 0;
                    _peakFallSpeed = 0f;
                    PlayLoopingState("Climb", 0.10f);
                    _activeRig?.FeedLocomotionTelemetry(0f, climbSpeed, false, 0f);

                    if (jumpPressed)
                    {
                        _horizVel = -wallFacing * 6.5f;
                        _wallPushTimer = 0f;
                        _jumpBuffer = 0f;
                        _jumpsUsed = 1;
                        _coyoteTimer = 0f;
                        _verticalVel = jumpForce * 0.95f;
                        _jumpGraceTimer = 0.16f;
                        mode = NinjaLocomotionMode.Airborne;
                        PlayOneShot("Jump", 0.06f, forceRestart: true);
                        OnJumpTriggered?.Invoke();
                    }
                    return;
                }
            }
            else if (mode == NinjaLocomotionMode.WallClimbing)
            {
                // Clean exit from WallClimbing (e.g. reached ledge top or released Shift/W)!
                bool onGroundNow = _cc.isGrounded || ProbeWalkableGround(0.32f, out _, out _);
                mode = onGroundNow ? NinjaLocomotionMode.Grounded : NinjaLocomotionMode.Airborne;
                _verticalVel = onGroundNow ? -3.0f : (sprintHeld && !hitClimbWall ? 2.2f : 0f);
                _activeHero?.ReturnToLocomotionSmooth(0.08f);
            }

            // 4. Rock-Solid Ground Detection (Combines CC + Walkable SphereProbe + Downhill Seam Grace!)
            bool probeHit = ProbeWalkableGround(mode == NinjaLocomotionMode.Grounded ? 0.36f : 0.12f, out float probedFloorY, out Vector3 probedNormal);
            if (probeHit) _groundNormal = probedNormal;
            else _groundNormal = Vector3.up;

            bool rawGrounded = _jumpGraceTimer <= 0f && (_cc.isGrounded || (mode == NinjaLocomotionMode.Grounded && probeHit && (_activeActor.position.y - probedFloorY) <= 0.34f));
            if (rawGrounded)
            {
                _coyoteTimer = 0.11f;
                bool wasAirborne = mode == NinjaLocomotionMode.Airborne;
                bool wasOther = mode != NinjaLocomotionMode.Grounded;

                if (wasAirborne && _peakFallSpeed > 3.5f)
                {
                    _activeRig?.NotifyLandingImpact(_peakFallSpeed);
                    OnLandedImpact?.Invoke(_activeActor.position, _peakFallSpeed);

                    // ONLY play stationary two-footed Land squat if nearly stopped AND high drop!
                    // If running/sprinting, keep fluid Locomotion stride + procedural knee-squash dip (ZERO sliding squat!)
                    if (_peakFallSpeed > (_activeHero != null && _activeHero.Motion != null ? 5.5f : 11f) && _horizVel.magnitude < 1.8f && moveDir.sqrMagnitude < 0.1f)
                        PlayOneShot("Land", 0.05f, forceRestart: true);
                    else
                        _activeHero?.ReturnToLocomotionSmooth(0.07f);
                }
                else if (wasOther)
                {
                    _activeHero?.ReturnToLocomotionSmooth(0.08f);
                }

                _peakFallSpeed = 0f;
                mode = NinjaLocomotionMode.Grounded;
                _jumpsUsed = 0;
                UpdateSurfaceTag();
            }
            else
            {
                if (_coyoteTimer > 0f) _coyoteTimer -= dt;
                mode = NinjaLocomotionMode.Airborne;
                if (-_verticalVel > _peakFallSpeed) _peakFallSpeed = -_verticalVel;
            }

            // Jump / Double Jump (works seamlessly with coyote grace & cancels combat recovery if needed!)
            if (_jumpBuffer > 0f && _actionLockTimer <= 0.06f)
            {
                if (rawGrounded || _coyoteTimer > 0f || _jumpsUsed < 2)
                {
                    ClearCombatActionLock();
                    PerformJump(1.0f);
                }
            }

            if (sprinting && state != null)
            {
                state.SpendStamina(10f * dt);
            }

            // Apply Combat Action Movement Lock / Micro Forward Lunge cleanly + active wall-clearance guard!
            if (_actionLockTimer > 0f)
            {
                _wasActionLocked = true;
                targetSpeed *= _actionMoveScale;
                EnforceActionWallClearance(_activeActor.forward, _actionWallClearance, Mathf.Clamp01(dt * 18f));
            }
            else if (_wasActionLocked)
            {
                _wasActionLocked = false;
                // Smoothly cancel lingering attack recovery if player is actively steering out of combat!
                if (mode == NinjaLocomotionMode.Grounded && moveDir.sqrMagnitude > 0.08f && !IsGuarding)
                    _activeHero?.ReturnToLocomotionSmooth(0.09f);
            }

            MoveHorizontalInertial(moveDir, targetSpeed, dt, isWater: false);

            // Emergency out-of-world safety respawn
            if (_activeActor.position.y < -28f)
            {
                var world = ShinobiWorldRegionManager.Instance;
                if (world != null) world.FastTravelToVillage(world.ActiveVillageId);
                else TeleportTo(new Vector3(_activeActor.position.x, 2f, _activeActor.position.z));
            }
        }

        void MoveHorizontalInertial(Vector3 moveDir, float targetSpeed, float dt, bool isWater, float waterVerticalVel = 0f)
        {
            Vector3 desiredVel = moveDir * targetSpeed;

            if (_actionLungeTimer > 0f && _actionLungeSpeed > 0.05f)
            {
                // Smooth forward combat step during punches/kicks/Rasengan
                float lungeWeight = Mathf.Clamp01(_actionLungeTimer / 0.14f);
                desiredVel = _actionLungeDir * (_actionLungeSpeed * lungeWeight);
            }

            float dot = (_horizVel.sqrMagnitude > 0.04f && desiredVel.sqrMagnitude > 0.04f)
                ? Vector3.Dot(_horizVel.normalized, desiredVel.normalized) : 1f;
            float accelRate = _actionLockTimer > 0f
                ? (_actionLungeTimer > 0f ? 42f : deceleration * 1.8f)
                : (moveDir.sqrMagnitude > 0.04f
                    ? (mode == NinjaLocomotionMode.Airborne ? airAcceleration : (dot < -0.35f ? deceleration * 1.50f : acceleration))
                    : deceleration);

            // AAA Speed-Magnitude + Curved-Direction Steering:
            //   - Smooth organic speed ramp (16.5 m/s^2 from rest -> ZERO sudden 74 m/s^2 startup jerk or post-seal lurch!)
            //   - Silky curved heading blend when turning mid-run (ZERO linear velocity corner kink!)
            if (_actionLockTimer > 0f || moveDir.sqrMagnitude <= 0.04f)
            {
                _horizVel = Vector3.MoveTowards(_horizVel, desiredVel, accelRate * dt);
            }
            else if (dot < -0.35f)
            {
                // Crisp athletic braking on 180-degree reversal
                _horizVel = Vector3.MoveTowards(_horizVel, desiredVel, accelRate * dt);
            }
            else
            {
                float curSpd = _horizVel.magnitude;
                float tgtSpd = desiredVel.magnitude;
                float rate = tgtSpd >= curSpd ? (mode == NinjaLocomotionMode.Airborne ? airAcceleration : acceleration) : deceleration;
                float newSpd = Mathf.MoveTowards(curSpd, tgtSpd, rate * dt);
                Vector3 tgtDir = desiredVel / Mathf.Max(0.0001f, tgtSpd);
                Vector3 curDir = curSpd > 0.15f ? (_horizVel / curSpd) : tgtDir;
                float steerAlpha = 1f - Mathf.Exp(-(mode == NinjaLocomotionMode.Airborne ? 6f : 15.5f) * dt);
                Vector3 newDir = Vector3.Slerp(curDir, tgtDir, steerAlpha).normalized;
                _horizVel = newDir * newSpd;
            }
            if (_actionLungeTimer <= 0f && moveDir.sqrMagnitude < 0.01f && _horizVel.sqrMagnitude < 0.04f)
                _horizVel = Vector3.zero;

            // Compute vertical velocity with velocity-scaled downhill ground sticking (eliminates ALL bridge/slope hopping!)
            Vector3 motionVec;
            if (isWater)
            {
                motionVec = _horizVel + new Vector3(0f, waterVerticalVel, 0f);
            }
            else if (mode == NinjaLocomotionMode.Grounded && _jumpGraceTimer <= 0f)
            {
                // Project planar movement along walkable slope + strong downhill stick velocity!
                Vector3 slopedHoriz = _horizVel;
                if (_horizVel.sqrMagnitude > 0.01f && _groundNormal.y > 0.60f && _groundNormal.y < 0.999f)
                {
                    Vector3 proj = Vector3.ProjectOnPlane(_horizVel, _groundNormal);
                    if (proj.y < 0f) // Moving downhill -> follow slope cleanly!
                        slopedHoriz = proj.normalized * _horizVel.magnitude;
                }
                _verticalVel = -Mathf.Max(4.8f, _horizVel.magnitude * 0.95f);
                motionVec = slopedHoriz + new Vector3(0f, _verticalVel, 0f);
            }
            else
            {
                // Integrate displacement at the midpoint so jump height is stable across frame rates.
                motionVec = _horizVel + Vector3.up * (_verticalVel - 0.5f * gravity * dt);
                _verticalVel -= gravity * dt;
            }

            Vector3 posBeforeMove = _activeActor.position;
            bool forceWallSweep = _actionLockTimer > 0f || _actionLungeTimer > 0f;
            MoveSafeSubstepped(motionVec * dt, blockOnSteepWall: false, forceSweep: forceWallSweep);
            if (_verticalVel > 0f && (_cc.collisionFlags & CollisionFlags.Above) != 0)
            {
                _verticalVel = 0f;
                _jumpGraceTimer = 0f;
            }
            // A downward substep can press the capsule into a stair seam.
            // Retry only the untravelled portion on verified low treads.
            if (!isWater && !forceWallSweep && mode == NinjaLocomotionMode.Grounded &&
                _jumpGraceTimer <= 0f && _horizVel.sqrMagnitude > .25f)
            {
                Vector3 intended = _horizVel * dt;
                Vector3 moved = _activeActor.position - posBeforeMove;
                moved.y = 0;
                if (moved.sqrMagnitude < .16f * intended.sqrMagnitude)
                    TryStepUp(intended - moved);
            }
            // Measure ACTUAL achieved planar speed (prevents running-in-place full sprint speed into a solid wall!)
            Vector3 actualHorizDisp = _activeActor.position - posBeforeMove;
            actualHorizDisp.y = 0f;
            float achievedPlanarSpeed = actualHorizDisp.magnitude / Mathf.Max(0.0001f, dt);
            if (_horizVel.magnitude > 0.5f && achievedPlanarSpeed < _horizVel.magnitude * 0.35f)
                _horizVel = Vector3.ClampMagnitude(_horizVel, Mathf.Max(achievedPlanarSpeed, 0.25f));

            // Post-move grounded stabilization: prevents 1-frame stale airborne flicker on downhill crests!
            bool groundedForRig = isWater || mode == NinjaLocomotionMode.Grounded;
            if (!isWater && mode == NinjaLocomotionMode.Grounded && _jumpGraceTimer <= 0f)
            {
                if (!_cc.isGrounded && ProbeWalkableGround(0.36f, out float postFloorY, out _))
                {
                    float gap = _activeActor.position.y - postFloorY;
                    if (gap > 0.01f && gap <= 0.34f)
                        _cc.Move(Vector3.down * gap);
                }
                groundedForRig = _cc.isGrounded || ProbeWalkableGround(0.36f, out _, out _);
            }

            // Lock character facing during active combat strikes so WASD doesn't twist Naruto away from his punch/Rasengan!
            float turnRate = 0f;
            bool allowTurn = _actionLockTimer <= 0f || _actionMoveScale >= 0.35f;
            Transform lockTarget = IsGuarding && _activeHero != null && _activeHero.Motion != null
                ? CombatController.Instance?.LockedTarget?.TargetTransform : null;
            Vector3 toLock = lockTarget != null
                ? Vector3.ProjectOnPlane(lockTarget.position - _activeActor.position, Vector3.up) : Vector3.zero;
            bool focus = toLock.sqrMagnitude > .04f;
            if (allowTurn && (focus || moveDir.sqrMagnitude > 0.02f || _horizVel.sqrMagnitude > 0.25f))
            {
                float prevYaw = _activeActor.eulerAngles.y;
                Vector3 faceDir = focus ? toLock : moveDir.sqrMagnitude > 0.02f ? moveDir.normalized : _horizVel.normalized;
                // Limit angular velocity through a reversal and ease out as the
                // feet line up. Keep the lean driven by the actual turn.
                float targetYaw = Mathf.Atan2(faceDir.x, faceDir.z) * Mathf.Rad2Deg;
                float yaw = Mathf.SmoothDampAngle(prevYaw, targetYaw, ref _yawVelocity, 0.085f, 1150f, dt);
                _activeActor.rotation = Quaternion.Euler(0f, yaw, 0f);
                turnRate = Mathf.DeltaAngle(prevYaw, yaw) / Mathf.Max(0.0001f, dt);
            }
            else _yawVelocity = 0f;

            float speed = Mathf.Min(_horizVel.magnitude, achievedPlanarSpeed);
            _activeRig?.FeedLocomotionTelemetry(speed, groundedForRig ? 0f : _verticalVel, groundedForRig, turnRate);

            if (mode == NinjaLocomotionMode.Airborne && !isWater)
            {
                if (_verticalVel < -2.6f && _jumpGraceTimer <= 0f)
                    PlayLoopingState("Fall", 0.14f);
            }
            else if (speed > 0.35f && _actionLockTimer <= 0f)
            {
                int step = _activeRig != null ? _activeRig.CurrentStepIndex() : -1;
                _footstepTimer -= dt;
                bool footDown = step < 0 || step != _lastStepIndex;
                _lastStepIndex = step;
                if (footDown && _footstepTimer <= 0f)
                {
                    bool sprintingNow = speed > jogSpeed + 1.2f;
                    bool joggingNow = speed > walkSpeed + 0.8f;
                    // Debounce transitions. Controllers without a gait tree use timed steps.
                    _footstepTimer = step >= 0 ? 0.12f : sprintingNow ? 0.30f : joggingNow ? 0.40f : 0.53f;
                    OnFootstep?.Invoke(CurrentSurfaceTag);
                    if (sprintingNow || isWater || (joggingNow && Mathf.Abs(turnRate) > 85f))
                        OnFootstepWorld?.Invoke(_activeRig != null ? _activeRig.FootContact() : _activeActor.position, CurrentSurfaceTag);
                }
            }
            else
            {
                _lastStepIndex = -1;
                _footstepTimer = 0f;
            }
        }

        bool IsCharacterCollider(Transform t) => IsCharacterCollider(t, _activeActor);

        internal static bool IsCharacterCollider(Transform t, Transform actor)
        {
            if (t == null) return false;
            if (actor && (t == actor || t.IsChildOf(actor))) return true;
            if (t.GetComponentInParent<VillageResident>() != null) return true;
            if (t.GetComponentInParent<VillageNPCController>() != null) return true;
            if (t.GetComponentInParent<EnemyAIController>() != null) return true;
            if (t.GetComponentInParent<ShadowCloneTacticalAI>() != null) return true;
            if (t.GetComponentInParent<NarutoHeroController>() != null) return true;
            return false;
        }

        bool ProbeWalkableGround(float maxDistBelowFeet, out float floorY, out Vector3 floorNormal)
        {
            floorY = _activeActor.position.y;
            floorNormal = Vector3.up;

            // Cast downward from waist height with capsule-matched sphere radius to detect exact walkable terrain/bridge!
            Vector3 origin = _activeActor.position + Vector3.up * 0.55f;
            float castLen = 0.55f + maxDistBelowFeet;
            int count = Physics.SphereCastNonAlloc(origin, 0.24f, Vector3.down, _probeHits, castLen, ~0, QueryTriggerInteraction.Ignore);

            float bestY = float.NegativeInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var h = _probeHits[i];
                if (h.collider == null || IsCharacterCollider(h.transform)) continue;
                if (h.normal.y < 0.643f || h.point.y < _activeActor.position.y - maxDistBelowFeet) continue;
                if (h.point.y > _activeActor.position.y + 0.35f) continue; // Ignore overheads!
                if (h.point.y > bestY)
                {
                    bestY = h.point.y;
                    floorNormal = h.normal;
                    _lastGroundColliderName = h.collider.name;
                    found = true;
                }
            }
            if (found) floorY = bestY;
            return found;
        }

        bool IsOverWaterSurface()
        {
            // Water walking ONLY activates if the terrain/riverbed beneath Naruto is submerged below waterSurfaceY!
            // Prevents false water-walking on dry land or underground voids!
            Vector3 origin = new Vector3(_activeActor.position.x, waterSurfaceY + 1.5f, _activeActor.position.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, _probeHits, 14f, ~0, QueryTriggerInteraction.Ignore);
            float highestSubmergedFloor = float.NegativeInfinity;
            bool hasSubmergedBed = false;
            bool hasDryGroundAboveWater = false;

            for (int i = 0; i < count; i++)
            {
                var h = _probeHits[i];
                if (h.collider == null || IsCharacterCollider(h.transform)) continue;
                if (h.normal.y < 0.55f) continue;
                // Bridge deck sits ~5.5m above water (y ~ +2.8m) -> ignore decks way above Naruto's head!
                if (h.point.y > _activeActor.position.y + 1.2f) continue;
                if (h.point.y > waterSurfaceY + 0.15f)
                {
                    hasDryGroundAboveWater = true;
                }
                else
                {
                    if (h.point.y > highestSubmergedFloor)
                    {
                        highestSubmergedFloor = h.point.y;
                        hasSubmergedBed = true;
                    }
                }
            }

            if (hasDryGroundAboveWater) return false;
            // Also permit Konoha River Canal zone (Z in [-56..-38]) even if riverbed collider is deep/open
            bool inKonohaCanal = _activeActor.position.z >= -57f && _activeActor.position.z <= -37f &&
                                 Mathf.Abs(_activeActor.position.x) <= 132f && _activeActor.position.y >= waterSurfaceY - 2f;
            return hasSubmergedBed || inKonohaCanal;
        }

        bool TryFindClimbableStaticWall(Vector3 dir, out RaycastHit bestHit)
        {
            bestHit = default;
            // Dual-height static wall check: BOTH chest (0.85m) AND head (1.78m) must hit a steep static wall!
            // Guarantees ZERO climbing onto enemies, curbs, stairs, counters, stools, or bridge handrails!
            if (!FindClosestStaticWall(_activeActor.position + Vector3.up * 0.85f, dir, 0.62f, out RaycastHit chestHit))
                return false;
            if (!FindClosestStaticWall(_activeActor.position + Vector3.up * 1.78f, dir, 0.72f, out RaycastHit headHit))
                return false;
            if (Vector3.Dot(chestHit.normal, headHit.normal) < 0.75f)
                return false;

            bestHit = chestHit;
            return true;
        }

        /// <summary>
        /// Active wall-clearance standoff guard for outstretched actions (Combo1/2/3, Rasengan, Kunai, Guard, ShadowClone).
        /// Prevents arms, legs, head & Rasengan orb from sinking into walls when attacking close to buildings!
        /// </summary>
        void EnforceActionWallClearance(Vector3 reachDir, float requiredClearance, float blendWeight)
        {
            if (_activeActor == null || _cc == null || !_cc.enabled) return;
            Vector3 dir = new Vector3(reachDir.x, 0f, reachDir.z);
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();

            float sweepRad = 0.34f;
            float lowY = _cc.stepOffset + sweepRad + 0.04f;
            float highY = _cc.height - sweepRad - 0.06f;
            Vector3 p1 = _activeActor.position + Vector3.up * lowY;
            Vector3 p2 = _activeActor.position + Vector3.up * highY;

            // Cast forward to detect wall within reach zone (center-to-surface = hit.distance + sweepRad)
            float probeDist = Mathf.Max(0.15f, requiredClearance - sweepRad + 0.12f);
            int cnt = Physics.CapsuleCastNonAlloc(p1, p2, sweepRad, dir, _probeHits, probeDist, ~0, QueryTriggerInteraction.Ignore);
            float minSurfaceDist = float.MaxValue;
            Vector3 wallN = Vector3.zero;
            for (int i = 0; i < cnt; i++)
            {
                var h = _probeHits[i];
                if (h.collider == null || IsCharacterCollider(h.transform)) continue;
                if (Mathf.Abs(h.normal.y) >= 0.45f) continue;
                float surfDist = h.distance + sweepRad;
                if (surfDist < minSurfaceDist)
                {
                    minSurfaceDist = surfDist;
                    wallN = new Vector3(h.normal.x, 0f, h.normal.z).normalized;
                }
            }

            if (minSurfaceDist < requiredClearance && wallN.sqrMagnitude > 0.5f)
            {
                // Cancel any forward lunge pushing into the wall!
                if (_actionLungeTimer > 0f && Vector3.Dot(_actionLungeDir, -wallN) > 0.15f)
                {
                    _actionLungeSpeed = 0f;
                    _actionLungeTimer = 0f;
                }
                if (Vector3.Dot(_horizVel, -wallN) > 0f)
                    _horizVel = Vector3.ProjectOnPlane(_horizVel, wallN);

                float neededPush = Mathf.Clamp((requiredClearance - minSurfaceDist) * blendWeight, 0f, 0.24f);
                if (neededPush > 0.004f)
                {
                    // Verify space behind is unobstructed so Naruto never gets pushed through an opposite narrow wall!
                    bool backClear = true;
                    int backCnt = Physics.CapsuleCastNonAlloc(p1, p2, sweepRad, wallN, _probeHits, neededPush + 0.08f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < backCnt; i++)
                    {
                        var h = _probeHits[i];
                        if (h.collider == null || IsCharacterCollider(h.transform)) continue;
                        if (Mathf.Abs(h.normal.y) < 0.45f) { backClear = false; break; }
                    }
                    if (backClear)
                        _cc.Move(wallN * neededPush);
                }
            }
        }

        /// <summary>
        /// Anti-tunneling sub-stepped CharacterController move (max 0.10m per step + pre-sweep wall guard!).
        /// Guarantees Naruto can NEVER tunnel through closed doors, thin interior walls, or props even during a 19 m/s Dash or Rasengan lunge!
        /// </summary>
        bool MoveSafeSubstepped(Vector3 totalDelta, bool blockOnSteepWall, bool forceSweep = false)
        {
            float dist = totalDelta.magnitude;
            if (dist < 1e-5f) return false;

            if (!blockOnSteepWall && !forceSweep && dist <= 0.10f)
            {
                _cc.Move(totalDelta);
                return false;
            }

            const float maxStep = 0.10f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / maxStep), 1, 10);
            Vector3 stepDelta = totalDelta / steps;
            bool hitSteep = false;
            float sweepRad = _cc.radius * 0.92f;
            // Lower sphere strictly ABOVE stepOffset so walkable stairs/Hokage threshold (0.31m) NEVER get blocked as walls!
            float lowSphereY = _cc.stepOffset + sweepRad + 0.02f;
            float highSphereY = Mathf.Max(lowSphereY + 0.05f, _cc.height - sweepRad - 0.04f);

            for (int s = 0; s < steps; s++)
            {
                Vector3 horizStep = new Vector3(stepDelta.x, 0f, stepDelta.z);
                float hDist = horizStep.magnitude;
                if (hDist > 0.002f)
                {
                    Vector3 p1 = _activeActor.position + Vector3.up * lowSphereY;
                    Vector3 p2 = _activeActor.position + Vector3.up * highSphereY;
                    int cnt = Physics.CapsuleCastNonAlloc(p1, p2, sweepRad, horizStep / hDist, _probeHits, hDist + 0.06f, ~0, QueryTriggerInteraction.Ignore);
                    float closestSteep = float.MaxValue;
                    Vector3 steepN = Vector3.zero;
                    for (int i = 0; i < cnt; i++)
                    {
                        var h = _probeHits[i];
                        if (h.collider == null || IsCharacterCollider(h.transform)) continue;
                        if (Mathf.Abs(h.normal.y) >= 0.45f) continue; // Walkable slope, not a wall!
                        if (h.distance < closestSteep)
                        {
                            closestSteep = h.distance;
                            steepN = new Vector3(h.normal.x, 0f, h.normal.z).normalized;
                        }
                    }
                    if (closestSteep < hDist + 0.02f && steepN.sqrMagnitude > 0.5f)
                    {
                        hitSteep = true;
                        if (blockOnSteepWall)
                        {
                            float safeDist = Mathf.Max(0f, closestSteep - 0.02f);
                            _cc.Move((horizStep / hDist) * safeDist + new Vector3(0f, stepDelta.y, 0f));
                            return true;
                        }
                        Vector3 slid = Vector3.ProjectOnPlane(horizStep, steepN);
                        _cc.Move(slid + new Vector3(0f, stepDelta.y, 0f));
                        continue;
                    }
                }
                _cc.Move(stepDelta);
            }
            return hitSteep;
        }

        void TryStepUp(Vector3 remaining)
        {
            Vector3 feet = _activeActor.position;
            float probe = _cc.stepOffset + .04f;
            var dir = remaining.normalized;
            Vector3 ahead = feet + dir * (_cc.radius + .055f);
            if (!Physics.Raycast(ahead + Vector3.up * probe, Vector3.down, out var tread,
                probe, ~0, QueryTriggerInteraction.Ignore)) return;
            float rise = tread.point.y - feet.y;
            if (rise < .035f || rise > _cc.stepOffset || tread.normal.y < .85f ||
                IsCharacterCollider(tread.transform)) return;

            // A lip below a wall or door is not a step. Require headroom and
            // a clear horizontal path, then use the controller for every leg.
            float lift = rise + _cc.skinWidth;
            if (HasOverheadCeiling(lift)) return;
            Vector3 raised = feet + Vector3.up*lift;
            if (Physics.CapsuleCast(raised + Vector3.up*_cc.radius,
                raised + Vector3.up*(_cc.height-_cc.radius), _cc.radius-.01f, dir,
                remaining.magnitude+.025f, ~0, QueryTriggerInteraction.Ignore)) return;
            var flags = _cc.Move(Vector3.up * lift);
            if ((flags & CollisionFlags.Above) == 0) _cc.Move(remaining);
            _cc.Move(Vector3.down * (lift + .04f));
        }

        bool HasOverheadCeiling(float clearance)
        {
            Vector3 headOrigin = _activeActor.position + Vector3.up * (_cc.height - 0.30f);
            int cnt = Physics.SphereCastNonAlloc(headOrigin, 0.28f, Vector3.up, _probeHits, clearance + 0.25f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cnt; i++)
            {
                var h = _probeHits[i];
                if (h.collider == null || IsCharacterCollider(h.transform)) continue;
                if (h.normal.y < -0.25f) return true;
            }
            return false;
        }

        bool FindClosestStaticWall(Vector3 origin, Vector3 dir, float dist, out RaycastHit bestHit)
        {
            bestHit = default;
            int count = Physics.RaycastNonAlloc(origin, dir, _probeHits, dist, ~0, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var h = _probeHits[i];
                if (h.collider == null || IsCharacterCollider(h.transform)) continue;
                // NEVER climb onto closed InteractiveDoors!
                if (h.transform.GetComponentInParent<InteractiveDoor>() != null) continue;
                if (Mathf.Abs(h.normal.y) >= 0.30f) continue; // Only truly steep vertical walls!
                if (h.distance < minDist)
                {
                    minDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }
            return found;
        }

        void PerformJump(float extraBoost = 1.0f)
        {
            _jumpBuffer = 0f;
            _peakFallSpeed = 0f;
            bool isFirstJump = _jumpsUsed == 0;
            _verticalVel = (isFirstJump ? jumpForce : jumpForce * 0.94f) * extraBoost;
            _jumpsUsed++;
            _coyoteTimer = 0f;
            _jumpGraceTimer = 0.14f;
            mode = NinjaLocomotionMode.Airborne;
            PlayOneShot("Jump", 0.05f, forceRestart: true);
            if (!isFirstJump)
            {
                // Crisp athletic Shinobi midair double-jump spin + wind ring under sandals!
                _activeRig?.TriggerDoubleJumpFlip();
                NarutoGame.VFX.AnimeVFXLibrary.Instance?.PlayDoubleJumpBurst(_activeActor.position);
            }
            OnJumpTriggered?.Invoke();
            OnFootstepWorld?.Invoke(_activeActor.position, CurrentSurfaceTag);
        }

        void ApplyGravityOnly(float dt)
        {
            if (!_cc.isGrounded)
            {
                _verticalVel -= gravity * dt;
                _cc.Move(new Vector3(0f, _verticalVel * dt, 0f));
            }
        }

        void UpdateSurfaceTag()
        {
            // Check active Vertical Slice 6-village region first, then fine-grained ground surface under feet!
            var wm = ShinobiWorldRegionManager.Instance;
            if (wm != null && wm.ActiveVillage != null)
            {
                string vid = wm.ActiveVillageId;
                if (vid == "Suna") { CurrentSurfaceTag = "sand"; return; }
                if (vid == "Kumo") { CurrentSurfaceTag = "snow"; return; }
                if (vid == "Kiri" || vid == "Ame") { CurrentSurfaceTag = "wet_stone"; return; }
                if (vid == "Iwa") { CurrentSurfaceTag = "stone"; return; }
            }

            // Fine-grained surface detection inside Konoha (wood bridge, interiors, grass, stone road)
            var dm = KonohaDoorManager.Instance;
            if (dm != null && !string.IsNullOrEmpty(dm.CurrentInteriorNameVi))
            {
                CurrentSurfaceTag = "wood";
                return;
            }
            if (!string.IsNullOrEmpty(_lastGroundColliderName))
            {
                string gn = _lastGroundColliderName.ToLowerInvariant();
                if (gn.Contains("bridge") || gn.Contains("plank") || gn.Contains("wood") || gn.Contains("deck") || gn.Contains("porch"))
                {
                    CurrentSurfaceTag = "wood";
                    return;
                }
                if (gn.Contains("grass") || gn.Contains("meadow") || gn.Contains("lawn") || gn.Contains("hill"))
                {
                    CurrentSurfaceTag = "grass";
                    return;
                }
            }

            var reg = WorldRegionCatalog.FindNearestRegion(_activeActor.position);
            if (reg.regionId == "Suna") CurrentSurfaceTag = "sand";
            else if (reg.regionId == "Iron") CurrentSurfaceTag = "snow";
            else if (reg.regionId == "Kusa" || reg.regionId == "ForestOfDeath") CurrentSurfaceTag = "grass";
            else if (reg.regionId == "Ame" || reg.regionId == "Kiri") CurrentSurfaceTag = "wet_stone";
            else CurrentSurfaceTag = "stone";
        }

        void PlayLoopingState(string anim, float fade)
        {
            if (_activeHero == null) return;
            _lastOneShotAnim = anim;
            _activeHero.EnsureLoopingAction(anim, fade);
        }

        void PlayOneShot(string anim, float fade, bool forceRestart = false)
        {
            if (_activeHero == null) return;
            if (!forceRestart && _lastOneShotAnim == anim && _activeHero.actionElapsed < 0.35f) return;
            _lastOneShotAnim = anim;
            _activeHero.PlayAction(anim, fade);
        }
    }
}
