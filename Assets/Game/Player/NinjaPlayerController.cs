using System;
using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.Map;
using NarutoGame.Party;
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
    /// Upgraded Genshin-Feel Third-Person Shinobi 3C Movement Controller:
    ///   - Smooth inertial acceleration, deceleration, braking weight shift & 180° pivot damping
    ///   - Feeds exact planar velocity, vertical velocity & turn rate to ShinobiAnimationRigController
    ///     (Blend Tree + stride-matched speed + Foot IK -> ZERO foot sliding!)
    ///   - Smooth Jump anticipation, airborne drag, height-scaled landing compression + dust VFX callback
    ///   - Seamless Chakra Wall/Tree Climbing & Chakra Water-Walking <-> Swimming with ripple callbacks
    ///   - Publishes global shader _PlayerWorldPos every frame for living grass/foliage brush-through!
    /// </summary>
    public sealed class NinjaPlayerController : MonoBehaviour
    {
        public static NinjaPlayerController Instance { get; private set; }
        static readonly int PropPlayerWorldPos = Shader.PropertyToID("_PlayerWorldPos");

        [Header("Movement Tuning (Inertial & Responsive)")]
        public float walkSpeed = 4.2f;
        public float runSpeed = 8.4f;
        public float acceleration = 28.0f;
        public float deceleration = 22.0f;
        public float airAcceleration = 11.0f;
        public float dashSpeed = 17.5f;
        public float dashDuration = 0.25f;
        public float jumpForce = 8.8f;
        public float gravity = 23.0f;
        public float climbSpeed = 5.4f;
        public float swimSpeed = 4.2f;
        public float waterSurfaceY = -9.6f;

        [Header("Runtime State")]
        public NinjaLocomotionMode mode = NinjaLocomotionMode.Grounded;
        public bool inputLocked;
        public bool IsInvulnerable => _invulnTimer > 0f;
        public bool IsGuarding { get; private set; }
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
        float _verticalVel;
        float _dashTimer;
        float _invulnTimer;
        Vector3 _dashDir;
        int _jumpsUsed;
        Vector3 _wallNormal;
        string _lastOneShotAnim = "";
        float _footstepTimer;
        float _waterRippleTimer;
        float _peakFallSpeed;

        public event Action<string> OnFootstep;
        public event Action<Vector3, string> OnFootstepWorld;      // (pos, surface) for dust/water VFX
        public event Action<Vector3, float> OnLandedImpact;        // (pos, impactDownSpeed) for dust ring & camera dip
        public event Action<Vector3, Vector3> OnDashTriggeredVfx;  // (pos, dir) for afterimage & chakra trail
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
            _activeHero  = member.heroController ?? _activeActor.GetComponent<NarutoHeroController>();
            _activeRig   = _activeActor.GetComponent<ShinobiAnimationRigController>() ?? _activeActor.gameObject.AddComponent<ShinobiAnimationRigController>();
            if (_activeActor.GetComponent<ShinobiSecondaryMotion>() == null)
                _activeActor.gameObject.AddComponent<ShinobiSecondaryMotion>();

            _cc = _activeActor.GetComponent<CharacterController>();
            if (_cc == null)
            {
                _cc = _activeActor.gameObject.AddComponent<CharacterController>();
                _cc.radius = 0.34f;
                _cc.height = 1.66f;
                _cc.center = new Vector3(0f, 0.83f, 0f);
                _cc.slopeLimit = 52f;
                _cc.stepOffset = 0.48f;
            }
            _cc.enabled = true;

            if (WorldChunkStreamer.Instance != null) WorldChunkStreamer.Instance.focusTarget = _activeActor;
            if (FogOfWarSystem.Instance != null) FogOfWarSystem.Instance.trackedPlayer = _activeActor;
            if (NinjaThirdPersonCamera.Instance != null) NinjaThirdPersonCamera.Instance.target = _activeActor;
        }

        public void TeleportTo(Vector3 worldPos)
        {
            if (_activeActor == null) return;
            if (WorldChunkStreamer.Instance != null)
            {
                WorldChunkStreamer.Instance.ForceStreamImmediate(worldPos);
                worldPos.y = WorldChunkStreamer.Instance.SampleGroundHeight(worldPos, worldPos.y) + 0.12f;
            }
            if (_cc != null) _cc.enabled = false;
            _activeActor.position = worldPos;
            _horizVel = Vector3.zero;
            _verticalVel = 0f;
            if (_cc != null) _cc.enabled = true;
            FogOfWarSystem.Instance?.RevealAtPosition(worldPos, FogOfWarSystem.DefaultRevealRadiusMeters, true);
        }

        public bool TriggerDodgeDash(Vector3 desiredDir)
        {
            var state = _party != null ? _party.ActiveMember : null;
            if (_dashTimer > 0f || (state != null && state.currentStamina < 16f)) return false;

            if (state != null) state.currentStamina -= 16f;
            _dashTimer = dashDuration;
            _invulnTimer = 0.30f; // Crisp perfect-dodge i-frame window
            _dashDir = desiredDir.sqrMagnitude > 0.05f ? desiredDir.normalized : _activeActor.forward;
            _horizVel = _dashDir * runSpeed;
            mode = NinjaLocomotionMode.Dashing;
            PlayOneShot("Dodge", 0.05f);
            OnDashTriggered?.Invoke();
            OnDashTriggeredVfx?.Invoke(_activeActor.position, _dashDir);
            NinjaThirdPersonCamera.Instance?.PulseFov(+5.5f, 0.28f);
            return true;
        }

        void Update()
        {
            if (_activeActor == null || _cc == null || !_cc.enabled) return;

            // Update global shader vector so world foliage/grass gently brushes aside as character runs!
            Shader.SetGlobalVector(PropPlayerWorldPos, new Vector4(_activeActor.position.x, _activeActor.position.y, _activeActor.position.z, _horizVel.magnitude));

            float dt = Time.deltaTime;
            if (_invulnTimer > 0f) _invulnTimer -= dt;

            bool uiBlocked = inputLocked || (WorldMapAndMinimapUI.Instance != null && WorldMapAndMinimapUI.Instance.IsWorldMapOpen);
            if (uiBlocked)
            {
                IsGuarding = false;
                _horizVel = Vector3.MoveTowards(_horizVel, Vector3.zero, deceleration * dt);
                ApplyGravityOnly(dt);
                _activeRig?.FeedLocomotionTelemetry(0f, _verticalVel, _cc.isGrounded, 0f);
                return;
            }

            var state = _party != null ? _party.ActiveMember : null;

            bool guardNow = Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.LeftControl);
            if (guardNow && !IsGuarding) LastParryTime = Time.time;
            IsGuarding = guardNow;

            float ix = Input.GetAxisRaw("Horizontal");
            float iz = Input.GetAxisRaw("Vertical");
            Vector3 inputDir = new Vector3(ix, 0f, iz);
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

            Transform camTf = Camera.main != null ? Camera.main.transform : _activeActor;
            Vector3 camFwd = Vector3.ProjectOnPlane(camTf.forward, Vector3.up).normalized;
            if (camFwd.sqrMagnitude < 0.01f) camFwd = Vector3.forward;
            Vector3 camRight = Vector3.Cross(Vector3.up, camFwd).normalized;
            Vector3 moveDir = (camFwd * inputDir.z + camRight * inputDir.x);

            // 1. Dodge / Ninja Dash (C / Gamepad B)
            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton1))
                TriggerDodgeDash(moveDir);

            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                float curve = Mathf.Lerp(0.45f, 1.15f, _dashTimer / dashDuration);
                _cc.Move(_dashDir * (dashSpeed * curve * dt) + Vector3.down * (2f * dt));
                _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(_dashDir), dt * 20f);
                _activeRig?.FeedLocomotionTelemetry(dashSpeed * curve, 0f, true, 0f);
                return;
            }

            // 2. Water Surface (Chakra Water-Walk vs Swim with chakra ripple callbacks!)
            bool atWaterLevel = _activeActor.position.y <= waterSurfaceY + 0.35f && !_cc.isGrounded;
            if (atWaterLevel)
            {
                bool hasChakra = state == null || state.currentChakra > 4f;
                if (hasChakra)
                {
                    mode = NinjaLocomotionMode.WaterWalking;
                    if (state != null && moveDir.sqrMagnitude > 0.05f)
                        state.currentChakra = Mathf.Max(0f, state.currentChakra - 6f * dt);
                    _verticalVel = 0f;
                    _jumpsUsed = 0;
                    CurrentSurfaceTag = "water";
                    MoveHorizontalInertial(moveDir, Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed, dt, isWater: true);
                    _waterRippleTimer -= dt;
                    if (_waterRippleTimer <= 0f)
                    {
                        _waterRippleTimer = _horizVel.magnitude > 2f ? 0.16f : 0.45f;
                        OnFootstepWorld?.Invoke(new Vector3(_activeActor.position.x, waterSurfaceY + 0.06f, _activeActor.position.z), "water");
                    }
                    if (Input.GetKeyDown(KeyCode.Space)) PerformJump();
                    return;
                }
                else
                {
                    mode = NinjaLocomotionMode.Swimming;
                    _verticalVel = Mathf.Lerp(_verticalVel, 0f, dt * 6f);
                    _horizVel = Vector3.MoveTowards(_horizVel, moveDir * swimSpeed, acceleration * 0.5f * dt);
                    Vector3 swimDelta = _horizVel * dt;
                    if (_activeActor.position.y < waterSurfaceY - 0.85f) swimDelta.y += 2.5f * dt;
                    _cc.Move(swimDelta);
                    if (_horizVel.sqrMagnitude > 0.05f)
                        _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(_horizVel.normalized), dt * 7f);
                    PlayOneShot("Swim", 0.12f);
                    _activeRig?.FeedLocomotionTelemetry(_horizVel.magnitude, 0f, false, 0f);
                    return;
                }
            }

            // 3. Chakra Wall / Cliff / Tree Climbing
            RaycastHit wallHit = default;
            bool pushingWall = moveDir.sqrMagnitude > 0.25f &&
                               Physics.Raycast(_activeActor.position + Vector3.up * 0.9f, moveDir.normalized, out wallHit, 0.72f, ~0, QueryTriggerInteraction.Ignore) &&
                               Mathf.Abs(wallHit.normal.y) < 0.42f;
            if (pushingWall && (Input.GetKey(KeyCode.LeftShift) || mode == NinjaLocomotionMode.WallClimbing) && (state == null || state.currentChakra > 6f))
            {
                mode = NinjaLocomotionMode.WallClimbing;
                _wallNormal = wallHit.normal;
                if (state != null) state.currentChakra = Mathf.Max(0f, state.currentChakra - 8f * dt);
                Vector3 climbMove = Vector3.up * (climbSpeed * dt) - _wallNormal * (1.2f * dt);
                _cc.Move(climbMove);
                _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(-_wallNormal), dt * 14f);
                _verticalVel = 0f;
                _horizVel = Vector3.zero;
                _jumpsUsed = 0;
                PlayOneShot("Climb", 0.10f);
                _activeRig?.FeedLocomotionTelemetry(0f, climbSpeed, false, 0f);
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    _horizVel = _wallNormal * 6.5f;
                    _verticalVel = jumpForce * 0.95f;
                    mode = NinjaLocomotionMode.Airborne;
                    PlayOneShot("Jump", 0.06f);
                    OnJumpTriggered?.Invoke();
                }
                return;
            }

            // 4. Grounded & Airborne Smooth Inertial Movement
            bool grounded = _cc.isGrounded;
            if (grounded)
            {
                if (mode == NinjaLocomotionMode.Airborne && _peakFallSpeed > 4.2f)
                {
                    // Height-scaled landing absorption + dust ring + gentle camera dip!
                    _activeRig?.NotifyLandingImpact(_peakFallSpeed);
                    OnLandedImpact?.Invoke(_activeActor.position, _peakFallSpeed);
                    if (_peakFallSpeed > 9.5f) PlayOneShot("Land", 0.06f);
                }
                _peakFallSpeed = 0f;
                mode = NinjaLocomotionMode.Grounded;
                _jumpsUsed = 0;
                if (_verticalVel < -2f) _verticalVel = -2f;
                UpdateSurfaceTag();
            }
            else
            {
                mode = NinjaLocomotionMode.Airborne;
                if (-_verticalVel > _peakFallSpeed) _peakFallSpeed = -_verticalVel;
            }

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0))
            {
                if (grounded || _jumpsUsed < 2)
                    PerformJump();
            }

            bool sprinting = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.JoystickButton8)) && moveDir.sqrMagnitude > 0.1f && !IsGuarding;
            if (sprinting && state != null)
            {
                if (state.currentStamina > 2f)
                    state.currentStamina = Mathf.Max(0f, state.currentStamina - 10f * dt);
                else
                    sprinting = false;
            }

            float targetSpeed = IsGuarding ? walkSpeed * 0.45f : (sprinting ? runSpeed : walkSpeed);
            MoveHorizontalInertial(moveDir, targetSpeed, dt, isWater: false);

            if (_activeActor.position.y < -28f)
            {
                Vector3 safe = _activeActor.position;
                safe.y = WorldChunkStreamer.Instance != null ? WorldChunkStreamer.Instance.SampleGroundHeight(safe, 2f) + 1.5f : 5f;
                TeleportTo(safe);
            }
        }

        void MoveHorizontalInertial(Vector3 moveDir, float targetSpeed, float dt, bool isWater)
        {
            Vector3 desiredVel = moveDir * targetSpeed;

            // Smooth 180-degree pivot deceleration (realistic shinobi plant-step instead of instant slide-snap!)
            float dot = (_horizVel.sqrMagnitude > 1f && desiredVel.sqrMagnitude > 1f)
                ? Vector3.Dot(_horizVel.normalized, desiredVel.normalized) : 1f;
            float accelRate = moveDir.sqrMagnitude > 0.04f
                ? (mode == NinjaLocomotionMode.Airborne ? airAcceleration : (dot < -0.35f ? deceleration * 1.45f : acceleration))
                : deceleration;

            _horizVel = Vector3.MoveTowards(_horizVel, desiredVel, accelRate * dt);
            if (!isWater) _verticalVel -= gravity * dt;

            _cc.Move((_horizVel + new Vector3(0f, _verticalVel, 0f)) * dt);

            float turnRate = 0f;
            if (_horizVel.sqrMagnitude > 0.12f)
            {
                float prevYaw = _activeActor.eulerAngles.y;
                Quaternion targetRot = Quaternion.LookRotation(_horizVel.normalized);
                float rotSpeed = dot < -0.35f ? 9.5f : 13.5f;
                _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, targetRot, Mathf.Clamp01(dt * rotSpeed));
                turnRate = Mathf.DeltaAngle(prevYaw, _activeActor.eulerAngles.y) / Mathf.Max(0.0001f, dt);
            }

            float speed = _horizVel.magnitude;
            _activeRig?.FeedLocomotionTelemetry(speed, _verticalVel, mode != NinjaLocomotionMode.Airborne, turnRate);

            if (mode == NinjaLocomotionMode.Airborne)
            {
                if (_verticalVel < -2.2f) PlayOneShot("Fall", 0.14f);
            }
            else if (speed > 0.45f)
            {
                _footstepTimer -= dt;
                if (_footstepTimer <= 0f)
                {
                    bool running = speed > walkSpeed + 1.0f;
                    _footstepTimer = running ? 0.27f : 0.44f;
                    OnFootstep?.Invoke(CurrentSurfaceTag);
                    if (running || isWater)
                        OnFootstepWorld?.Invoke(_activeActor.position, CurrentSurfaceTag);
                }
            }
        }

        void PerformJump()
        {
            _verticalVel = _jumpsUsed == 0 ? jumpForce : jumpForce * 0.90f;
            _jumpsUsed++;
            mode = NinjaLocomotionMode.Airborne;
            PlayOneShot("Jump", 0.06f);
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
            var reg = WorldRegionCatalog.FindNearestRegion(_activeActor.position);
            if (reg.regionId == "Suna") CurrentSurfaceTag = "sand";
            else if (reg.regionId == "Iron") CurrentSurfaceTag = "snow";
            else if (reg.regionId == "Kusa" || reg.regionId == "ForestOfDeath") CurrentSurfaceTag = "grass";
            else if (reg.regionId == "Ame" || reg.regionId == "Kiri") CurrentSurfaceTag = "wet_stone";
            else CurrentSurfaceTag = "stone";
        }

        void PlayOneShot(string anim, float fade)
        {
            if (_activeHero == null) return;
            if (_lastOneShotAnim == anim && _activeHero.actionElapsed < 0.35f) return;
            _lastOneShotAnim = anim;
            _activeHero.PlayAction(anim, fade);
        }
    }
}
