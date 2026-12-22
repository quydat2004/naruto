using System;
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
    /// Gate 5 Third-Person Shinobi 3C Movement Controller:
    ///   - Smooth Walk / Ninja Sprint / Dodge-Dash (with i-frames) / Jump & Double-Jump
    ///   - Chakra Wall / Cliff / Tree Climbing (consumes chakra while scaling vertical surfaces)
    ///   - Chakra Water-Walking on ocean/rivers/canals (auto-falls into Swimming when chakra runs dry!)
    ///   - Full Keyboard + Gamepad input & instant sync when swapping active Team 7 / Party members
    /// </summary>
    public sealed class NinjaPlayerController : MonoBehaviour
    {
        public static NinjaPlayerController Instance { get; private set; }

        [Header("Movement Tuning")]
        public float walkSpeed = 4.6f;
        public float runSpeed = 9.2f;
        public float dashSpeed = 18.5f;
        public float dashDuration = 0.24f;
        public float jumpForce = 8.4f;
        public float gravity = 22.0f;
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

        CharacterController _cc;
        Transform _activeActor;
        NarutoHeroController _activeHero;
        PartyManager _party;

        Vector3 _velocity;
        float _dashTimer;
        float _invulnTimer;
        Vector3 _dashDir;
        int _jumpsUsed;
        Vector3 _wallNormal;
        string _lastAnim = "Idle";
        float _footstepTimer;

        public event Action<string> OnFootstep; // surface tag for Gate 6 Audio!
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

            // Remove old CharacterController from previous actor so companion AI doesn't fight it
            if (_activeActor != null && _activeActor != member.actorObject.transform)
            {
                var oldCc = _activeActor.GetComponent<CharacterController>();
                if (oldCc != null) oldCc.enabled = false;
            }

            _activeActor = member.actorObject.transform;
            _activeHero  = member.heroController ?? _activeActor.GetComponent<NarutoHeroController>();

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
            _velocity = Vector3.zero;
            if (_cc != null) _cc.enabled = true;
            FogOfWarSystem.Instance?.RevealAtPosition(worldPos, FogOfWarSystem.DefaultRevealRadiusMeters, true);
        }

        void Update()
        {
            if (_activeActor == null || _cc == null || !_cc.enabled) return;

            float dt = Time.deltaTime;
            if (_invulnTimer > 0f) _invulnTimer -= dt;

            // Pause movement if World Map or UI modal is open
            bool uiBlocked = inputLocked || (WorldMapAndMinimapUI.Instance != null && WorldMapAndMinimapUI.Instance.IsWorldMapOpen);
            if (uiBlocked)
            {
                IsGuarding = false;
                ApplyGravityOnly(dt);
                SetAnim("Idle");
                return;
            }

            var state = _party != null ? _party.ActiveMember : null;

            // Guard / Parry (F or LeftCtrl)
            bool guardNow = Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.LeftControl);
            if (guardNow && !IsGuarding) LastParryTime = Time.time;
            IsGuarding = guardNow;

            // Move Input (WASD + Arrow Keys + Gamepad Left Stick)
            float ix = Input.GetAxisRaw("Horizontal");
            float iz = Input.GetAxisRaw("Vertical");
            Vector3 inputDir = new Vector3(ix, 0f, iz);
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

            Transform camTf = Camera.main != null ? Camera.main.transform : _activeActor;
            Vector3 camFwd = Vector3.ProjectOnPlane(camTf.forward, Vector3.up).normalized;
            if (camFwd.sqrMagnitude < 0.01f) camFwd = Vector3.forward;
            Vector3 camRight = Vector3.Cross(Vector3.up, camFwd).normalized;
            Vector3 moveDir = (camFwd * inputDir.z + camRight * inputDir.x);

            // 1. Dodge / Ninja Dash (LeftShift tap or C / Gamepad B)
            bool dashPressed = Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton1);
            if (dashPressed && _dashTimer <= 0f && (state == null || state.currentStamina >= 18f))
            {
                if (state != null) state.currentStamina -= 18f;
                _dashTimer = dashDuration;
                _invulnTimer = 0.28f; // Perfect dodge i-frame window!
                _dashDir = moveDir.sqrMagnitude > 0.05f ? moveDir.normalized : _activeActor.forward;
                mode = NinjaLocomotionMode.Dashing;
                SetAnim("Dodge");
                OnDashTriggered?.Invoke();
            }

            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                _cc.Move(_dashDir * (dashSpeed * dt) + Vector3.down * (2f * dt));
                _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(_dashDir), dt * 18f);
                return;
            }

            // 2. Check Water Surface (Sea/Kiri/Waves/Rivers: Chakra Water-Walk vs Swim!)
            bool atWaterLevel = _activeActor.position.y <= waterSurfaceY + 0.35f && !_cc.isGrounded;
            if (atWaterLevel)
            {
                bool hasChakra = state == null || state.currentChakra > 4f;
                if (hasChakra)
                {
                    mode = NinjaLocomotionMode.WaterWalking;
                    if (state != null && moveDir.sqrMagnitude > 0.05f)
                        state.currentChakra = Mathf.Max(0f, state.currentChakra - 6f * dt);
                    Vector3 p = _activeActor.position;
                    p.y = waterSurfaceY + 0.12f;
                    _velocity.y = 0f;
                    _jumpsUsed = 0;
                    CurrentSurfaceTag = "water";
                    MoveHorizontal(moveDir, Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed, dt, isWater: true);
                    if (Input.GetKeyDown(KeyCode.Space)) PerformJump();
                    return;
                }
                else
                {
                    mode = NinjaLocomotionMode.Swimming;
                    _velocity.y = Mathf.Lerp(_velocity.y, 0f, dt * 6f);
                    Vector3 swimDelta = moveDir * (swimSpeed * dt);
                    if (_activeActor.position.y < waterSurfaceY - 0.85f) swimDelta.y += 2.5f * dt;
                    _cc.Move(swimDelta);
                    if (moveDir.sqrMagnitude > 0.05f)
                        _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, Quaternion.LookRotation(moveDir.normalized), dt * 8f);
                    SetAnim("Swim");
                    return;
                }
            }

            // 3. Check Chakra Wall / Tree / Cliff Climbing!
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
                _velocity.y = 0f;
                _jumpsUsed = 0;
                SetAnim("Climb");
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    // Wall-kick jump!
                    _velocity = _wallNormal * 6.5f + Vector3.up * (jumpForce * 0.95f);
                    mode = NinjaLocomotionMode.Airborne;
                    SetAnim("Jump");
                    OnJumpTriggered?.Invoke();
                }
                return;
            }

            // 4. Grounded & Airborne Standard Shinobi Movement
            bool grounded = _cc.isGrounded;
            if (grounded)
            {
                if (mode == NinjaLocomotionMode.Airborne && _velocity.y < -6f)
                    SetAnim("Land");
                mode = NinjaLocomotionMode.Grounded;
                _jumpsUsed = 0;
                if (_velocity.y < -2f) _velocity.y = -2f;
                UpdateSurfaceTag();
            }
            else
            {
                mode = NinjaLocomotionMode.Airborne;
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
                    state.currentStamina = Mathf.Max(0f, state.currentStamina - 12f * dt);
                else
                    sprinting = false;
            }

            float targetSpeed = IsGuarding ? walkSpeed * 0.45f : (sprinting ? runSpeed : walkSpeed);
            MoveHorizontal(moveDir, targetSpeed, dt, isWater: false);

            // Prevent falling below ocean floor safety net
            if (_activeActor.position.y < -28f)
            {
                Vector3 safe = _activeActor.position;
                safe.y = WorldChunkStreamer.Instance != null ? WorldChunkStreamer.Instance.SampleGroundHeight(safe, 2f) + 1.5f : 5f;
                TeleportTo(safe);
            }
        }

        void MoveHorizontal(Vector3 moveDir, float speed, float dt, bool isWater)
        {
            Vector3 horiz = moveDir * speed;
            if (!isWater) _velocity.y -= gravity * dt;

            Vector3 totalMove = (horiz + new Vector3(0f, _velocity.y, 0f)) * dt;
            _cc.Move(totalMove);

            if (moveDir.sqrMagnitude > 0.04f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir.normalized);
                _activeActor.rotation = Quaternion.Slerp(_activeActor.rotation, targetRot, Mathf.Clamp01(dt * 12f));
            }

            if (mode == NinjaLocomotionMode.Airborne)
            {
                SetAnim(_velocity.y > 0.5f ? "Jump" : "Fall");
            }
            else if (moveDir.sqrMagnitude > 0.08f)
            {
                bool running = speed > walkSpeed + 1.0f;
                SetAnim(running ? "Run" : "Walk");
                _footstepTimer -= dt;
                if (_footstepTimer <= 0f)
                {
                    _footstepTimer = running ? 0.30f : 0.46f;
                    OnFootstep?.Invoke(CurrentSurfaceTag);
                }
            }
            else
            {
                SetAnim("Idle");
            }
        }

        void PerformJump()
        {
            _velocity.y = _jumpsUsed == 0 ? jumpForce : jumpForce * 0.88f;
            _jumpsUsed++;
            mode = NinjaLocomotionMode.Airborne;
            SetAnim("Jump");
            OnJumpTriggered?.Invoke();
        }

        void ApplyGravityOnly(float dt)
        {
            if (!_cc.isGrounded)
            {
                _velocity.y -= gravity * dt;
                _cc.Move(new Vector3(0f, _velocity.y * dt, 0f));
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

        void SetAnim(string anim)
        {
            if (_lastAnim == anim || _activeHero == null) return;
            // Don't interrupt active combat animation until finished
            if (_activeHero.currentAction == "Combo1" || _activeHero.currentAction == "Combo2" ||
                _activeHero.currentAction == "Combo3" || _activeHero.currentAction == "Rasengan" ||
                _activeHero.currentAction == "ShadowClone" || _activeHero.currentAction == "KunaiThrow")
            {
                if (_activeHero.actionElapsed < 0.48f) return;
            }
            _lastAnim = anim;
            _activeHero.PlayAction(anim, 0.09f);
        }
    }
}
