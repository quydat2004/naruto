using NarutoGame.Combat;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.VerticalSlice;
using UnityEngine;

namespace NarutoGame.Player
{
    /// <summary>
    /// Silky-Smooth Genshin/Storm-Style Third-Person Orbit Camera (100% Mouse Look!):
    ///   - Moving mouse orbits 360° around character automatically (cursor auto-locked during gameplay!)
    ///   - Scroll wheel zooms smoothly (2.4m .. 9.0m); Middle-Click / Tab toggles Lock-On
    ///   - Zero mouse-click attack conflict (skills are 100% Keyboard!)
    ///   - Exponential yaw/pitch smoothing, SphereCast wall collision avoidance, landing weight dip & FOV pulses
    ///   - Live panoramic Konoha flyby camera while Main Menu is open!
    /// </summary>
    public sealed class NinjaThirdPersonCamera : MonoBehaviour
    {
        public static NinjaThirdPersonCamera Instance { get; private set; }

        public Transform target;
        public Transform lockOnTarget;

        [Header("Orbit & Distance")]
        public float distance = 4.9f;
        public float minDistance = 2.3f;
        public float maxDistance = 9.0f;
        public float pivotHeight = 1.46f;
        public float mouseSensitivity = 2.2f;
        public float minPitch = -22f;
        public float maxPitch = 66f;
        public float collisionRadius = 0.28f;
        public bool invertY = false;
        public bool reduceCameraShake = false;
        public bool enableGamepadRumble = true;
        public bool cutsceneOverride = false;
        public bool menuPanoramaMode = false;
        public bool isPauseMenuOpen = false;

        Camera _cam;
        float _baseFov = 54f;
        float _fovPulseDelta;
        float _fovPulseTimer;
        float _fovPulseDur = 0.25f;

        float _targetYaw;
        const float TravelPitch = 8f;
        float _targetPitch = TravelPitch;
        float _yaw;
        float _pitch = TravelPitch;
        float _currentDist = 4.9f;
        float _contextDistOffset;
        float _duelAngle;
        Vector3 _duelFocus;
        float _landingDipOffset;
        float _landingDipVel;
        float _shakeTimer;
        float _shakeAmp;
        Vector3 _smoothedPivot;
        bool _pivotInit;
        int _cursorLockGraceFrames;
        readonly RaycastHit[] _camHits = new RaycastHit[16];

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _cam = GetComponent<Camera>();
            if (_cam != null) _baseFov = _cam.fieldOfView;
        }

        void Start()
        {
            if (target != null)
            {
                _yaw = _targetYaw = target.eulerAngles.y;
                _smoothedPivot = target.position + Vector3.up * pivotHeight;
                _pivotInit = true;
            }
            _currentDist = distance;

            if (NinjaPlayerController.Instance != null)
            {
                NinjaPlayerController.Instance.OnLandedImpact -= HandleLandingImpact;
                NinjaPlayerController.Instance.OnLandedImpact += HandleLandingImpact;
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || cutsceneOverride || menuPanoramaMode || isPauseMenuOpen) return;
            var hud = VerticalSliceAnimeHUD.Instance;
            if (hud && (hud.hideHudForPortraitShot || hud.IsMenuActive)) return;
            PartyManager.Instance?.ActiveMember?.signatureVfx?.DrawPortrait(Screen.width, Screen.height);
        }

        void OnDestroy()
        {
            if (NinjaPlayerController.Instance != null)
                NinjaPlayerController.Instance.OnLandedImpact -= HandleLandingImpact;
            SetCursorLocked(false);
        }

        public static void SetCursorLocked(bool locked)
        {
            if (locked && Instance && Cursor.lockState != CursorLockMode.Locked)
                Instance._cursorLockGraceFrames = 2;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void SnapBehindTarget()
        {
            if (target == null) return;
            _yaw = _targetYaw = target.eulerAngles.y;
            _pitch = _targetPitch = TravelPitch;
            _cursorLockGraceFrames = 2;
            _contextDistOffset = 0f;
            _duelAngle = 0;
            _duelFocus = Vector3.zero;
            _smoothedPivot = target.position + Vector3.up * pivotHeight;
            _pivotInit = true;
            _currentDist = distance;
            _landingDipOffset = _landingDipVel = _shakeTimer = _shakeAmp = _fovPulseTimer = 0f;
        }

        void HandleLandingImpact(Vector3 pos, float impactSpeed)
        {
            TriggerLandingDip(Mathf.Clamp01(impactSpeed / 14f));
            TriggerRumble(0.18f, 0.25f, 0.10f);
        }

        public void TriggerShake(float intensity, float duration)
        {
            if (reduceCameraShake) return;
            _shakeAmp = Mathf.Max(_shakeAmp, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        public void PulseFov(float deltaDeg, float duration)
        {
            if (reduceCameraShake) deltaDeg *= 0.25f;
            _fovPulseDelta = deltaDeg;
            _fovPulseDur = Mathf.Max(0.10f, duration);
            _fovPulseTimer = _fovPulseDur;
        }

        public void TriggerLandingDip(float strength01)
        {
            if (reduceCameraShake) strength01 *= 0.3f;
            _landingDipVel = -Mathf.Clamp01(strength01) * 1.65f;
        }

        public void TriggerRumble(float lowFreq, float highFreq, float duration)
        {
            if (!enableGamepadRumble || reduceCameraShake) return;
        }

        void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.05f);

            // Live Panoramic Konoha Showcase Camera while Main Menu is open!
            if (menuPanoramaMode && !cutsceneOverride)
            {
                SetCursorLocked(false);
                float t = Time.unscaledTime * 0.16f;
                Vector3 camPos = new Vector3(Mathf.Sin(t) * 18f - 4f, 25.5f + Mathf.Sin(t * 0.7f) * 2.2f, -54f + Mathf.Cos(t * 0.5f) * 6f);
                Vector3 lookAt = new Vector3(Mathf.Sin(t * 0.5f) * 6f, 41.5f, 58f);
                transform.position = Vector3.Lerp(transform.position, camPos, Mathf.Clamp01(dt * 3.5f));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation((lookAt - transform.position).normalized), Mathf.Clamp01(dt * 3.5f));
                return;
            }

            if (_cam != null)
            {
                float targetFov = _baseFov;
                // Smooth exhilarating dynamic Sprint FOV expansion (+4.2° at 7.8 m/s Sprint!)
                var pcFov = NinjaPlayerController.Instance;
                if (pcFov != null && !menuPanoramaMode && !cutsceneOverride)
                {
                    float sprint01 = Mathf.Clamp01((pcFov.PlanarSpeed - 4.6f) / 3.2f);
                    targetFov += sprint01 * 4.2f;
                }
                if (_fovPulseTimer > 0f)
                {
                    _fovPulseTimer = Mathf.Max(0f, _fovPulseTimer - dt);
                    float u = 1f - (_fovPulseTimer / Mathf.Max(0.01f, _fovPulseDur));
                    targetFov += _fovPulseDelta * Mathf.Sin(u * Mathf.PI);
                }
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Mathf.Clamp01(dt * 8.5f));
            }

            if (cutsceneOverride || target == null) return;

            bool uiOpen = isPauseMenuOpen
                       || (WorldMapAndMinimapUI.Instance != null && WorldMapAndMinimapUI.Instance.IsWorldMapOpen)
                       || (NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.inputLocked);

            if (uiOpen || VerticalSliceAnimeHUD.UsingMapCursor)
            {
                SetCursorLocked(false);
                _cursorLockGraceFrames = 2;
            }
            else
            {
                // Auto-lock cursor in active gameplay so mouse ALWAYS smoothly rotates camera 360°!
                if (Application.isFocused && Cursor.lockState != CursorLockMode.Locked)
                {
                    SetCursorLocked(true);
                    _cursorLockGraceFrames = 2; // Absorb Windows/Unity 1-frame cursor-lock delta spike!
                }

                // Re-lock on any click inside game window if focus returned
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
                {
                    if (Cursor.lockState != CursorLockMode.Locked)
                        _cursorLockGraceFrames = 2;
                    SetCursorLocked(true);
                }

                // Validate Lock-On target (auto-release if destroyed, dead, or >32m out of combat range!)
                if (lockOnTarget != null)
                {
                    var dmg = lockOnTarget.GetComponent<IDamageable>();
                    bool invalid = !lockOnTarget.gameObject.activeInHierarchy
                                || (dmg != null && !dmg.IsAlive)
                                || Vector3.Distance(target.position, lockOnTarget.position) > 32f;
                    if (invalid)
                    {
                        lockOnTarget = null;
                        CombatController.Instance?.ClearLockOn();
                    }
                }

                if (_cursorLockGraceFrames > 0)
                {
                    _cursorLockGraceFrames--;
                }
                else
                {
                    float mx = Mathf.Clamp(Input.GetAxisRaw("Mouse X"), -22f, 22f);
                    float my = Mathf.Clamp(Input.GetAxisRaw("Mouse Y"), -22f, 22f);
                    if (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1))
                    {
                        // Soften horizontal mouse yaw during active Lock-On so cursor never jitter-fights target tracking!
                        float yawScale = lockOnTarget != null ? 0.22f : 1.0f;
                        _targetYaw += mx * mouseSensitivity * yawScale;
                        float pitchDelta = invertY ? (my * mouseSensitivity) : (-my * mouseSensitivity);
                        _targetPitch = Mathf.Clamp(_targetPitch + pitchDelta, minPitch, maxPitch);
                    }
                }

                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                    distance = Mathf.Clamp(distance - scroll * 0.55f, minDistance, maxDistance);

                if (lockOnTarget != null)
                {
                    Vector3 toLock = lockOnTarget.position - target.position;
                    toLock.y = 0f;
                    if (toLock.sqrMagnitude > 0.25f)
                    {
                        float lockYaw = Quaternion.LookRotation(toLock.normalized).eulerAngles.y;
                        _targetYaw = Mathf.LerpAngle(_targetYaw, lockYaw, 1f - Mathf.Exp(-7.5f * dt));
                    }
                }
            }

            // Ultra-smooth exponential orbit interpolation (eliminates mouse micro-stutter!)
            float orbitLerp = 1f - Mathf.Exp(-24f * dt);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, orbitLerp);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, orbitLerp);

            float desiredContextDist = 0f;
            var pc = NinjaPlayerController.Instance;
            if (pc != null && pc.mode == NinjaLocomotionMode.WallClimbing)
                desiredContextDist = -0.55f;
            else if (pc != null && pc.mode == NinjaLocomotionMode.Swimming)
                desiredContextDist = +0.55f;
            else if (CombatController.Instance != null && CombatController.Instance.IsInCombat)
                desiredContextDist = +0.75f;
            _contextDistOffset = Mathf.Lerp(_contextDistOffset, desiredContextDist, Mathf.Clamp01(dt * 4.5f));

            // Spring-damper landing bounce
            _landingDipVel += (-_landingDipOffset * 78f - _landingDipVel * 13f) * Mathf.Min(dt, 0.04f);
            _landingDipOffset = Mathf.Clamp(_landingDipOffset + _landingDipVel * Mathf.Min(dt, 0.04f), -0.28f, 0.10f);

            Vector3 rawPivot = target.position + Vector3.up * (pivotHeight + _landingDipOffset);
            if (!_pivotInit) { _smoothedPivot = rawPivot; _pivotInit = true; }
            // Decoupled XZ vs Y pivot damping: responsive horizontal tracking + ultra-smooth vertical glide over stairs/bridges!
            float xzAlpha = 1f - Mathf.Exp(-18f * dt);
            float yAlpha  = 1f - Mathf.Exp(-11f * dt);
            _smoothedPivot = new Vector3(
                Mathf.Lerp(_smoothedPivot.x, rawPivot.x, xzAlpha),
                Mathf.Lerp(_smoothedPivot.y, rawPivot.y, yAlpha),
                Mathf.Lerp(_smoothedPivot.z, rawPivot.z, xzAlpha)
            );

            // Open the angle at melee range so both fighters remain visible.
            // Keep the collision sweep anchored on the player's side of walls.
            Vector3 gap = lockOnTarget ? lockOnTarget.position - target.position : Vector3.zero;
            float close = lockOnTarget ? Mathf.SmoothStep(1, 0, (gap.magnitude - 1.6f)/7.5f) : 0;
            float blend = 1 - Mathf.Exp(-7.5f*dt);
            _duelAngle = Mathf.Lerp(_duelAngle, 39f*close, blend);
            _duelFocus = Vector3.Lerp(_duelFocus,Vector3.ClampMagnitude(gap*.46f,1.7f)*close,blend);
            Quaternion rot = Quaternion.Euler(_pitch, _yaw - _duelAngle, 0f);
            Vector3 desiredDir = rot * Vector3.back;

            float desiredTotalDist = Mathf.Clamp(distance + _contextDistOffset, minDistance, maxDistance + 1.2f);
            // Start on the player's side of a wall, even if the pivot is still
            // catching up after a dash. Ease out of cover but retract immediately.
            Vector3 boom = _smoothedPivot + _duelFocus + desiredDir * desiredTotalDist - rawPivot;
            float boomLength = boom.magnitude;
            Vector3 castDir = boomLength > .001f ? boom / boomLength : desiredDir;
            float targetDist = boomLength;
            int hitCount = Physics.SphereCastNonAlloc(rawPivot, collisionRadius, castDir, _camHits, boomLength, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var h = _camHits[i];
                if (h.collider == null) continue;
                if (NinjaPlayerController.IsCharacterCollider(h.transform, target)) continue;
                if (Vector3.Dot(h.normal, castDir) >= 0f) continue;
                float cand = Mathf.Max(0f, h.distance - 0.08f);
                if (cand < targetDist) targetDist = cand;
            }

            // Never interpolate through an obstruction, including the first frame after travel.
            float safeDistance = Mathf.Max(0f, desiredTotalDist - (boomLength - targetDist));
            _currentDist = Mathf.Min(safeDistance, Mathf.Lerp(_currentDist, safeDistance, 1f - Mathf.Exp(-8f * dt)));
            float reach = Mathf.Max(0f, targetDist - (safeDistance - _currentDist));
            Vector3 finalPos = rawPivot + castDir * reach;

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= dt;
                float shake = _shakeAmp * Mathf.Clamp01(_shakeTimer * 4.5f);
                if (targetDist < boomLength) shake = Mathf.Min(shake, 0.06f);
                // Decaying impulse without changing the combat random sequence.
                float phase = _shakeTimer * 85f;
                finalPos += rot * new Vector3(Mathf.Sin(phase)*.53f, Mathf.Sin(phase*.71f)*.38f, 0) * shake;
                if (_shakeTimer <= 0f) _shakeAmp = 0f;
            }

            transform.position = finalPos;
            // A very short boom must not flip the viewing or movement direction.
            transform.rotation = Quaternion.LookRotation(-desiredDir + Vector3.up * (0.10f / Mathf.Max(1f, _currentDist)));
        }
    }
}
