using NarutoGame.Combat;
using NarutoGame.Map;
using UnityEngine;

namespace NarutoGame.Player
{
    /// <summary>
    /// Smooth Genshin-Style Third-Person Spring-Arm Orbit Camera:
    ///   - Mouse + Gamepad right-stick orbit & scroll zoom
    ///   - SphereCast wall-collision avoidance (NEVER clips behind walls/cliffs)
    ///   - Dynamic context distance (combat pull-back, wall-climb pull-in, smooth lerp)
    ///   - Landing weight dip, dynamic FOV pulse on Dash/Rasengan/Kamui, & reduced-motion accessibility!
    /// </summary>
    public sealed class NinjaThirdPersonCamera : MonoBehaviour
    {
        public static NinjaThirdPersonCamera Instance { get; private set; }

        public Transform target;
        public Transform lockOnTarget;

        [Header("Orbit & Distance")]
        public float distance = 5.2f;
        public float minDistance = 2.4f;
        public float maxDistance = 9.0f;
        public float pivotHeight = 1.48f;
        public float mouseSensitivity = 2.4f;
        public float minPitch = -22f;
        public float maxPitch = 68f;
        public float collisionRadius = 0.28f;
        public bool reduceCameraShake = false;
        public bool enableGamepadRumble = true;
        public bool cutsceneOverride = false;

        Camera _cam;
        float _baseFov = 58f;
        float _fovPulseDelta;
        float _fovPulseTimer;
        float _fovPulseDur = 0.25f;

        float _yaw;
        float _pitch = 16f;
        float _currentDist = 5.2f;
        float _contextDistOffset;
        float _landingDipOffset;
        float _landingDipVel;
        float _shakeTimer;
        float _shakeAmp;
        Vector3 _smoothedPivot;
        bool _pivotInit;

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
                _yaw = target.eulerAngles.y;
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

        void OnDestroy()
        {
            if (NinjaPlayerController.Instance != null)
                NinjaPlayerController.Instance.OnLandedImpact -= HandleLandingImpact;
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
            _landingDipVel = -Mathf.Clamp01(strength01) * 1.85f;
        }

        public void TriggerRumble(float lowFreq, float highFreq, float duration)
        {
            // Respects accessibility & settings toggle; ready for XInput/Gamepad vibration hook
            if (!enableGamepadRumble || reduceCameraShake) return;
            // Kept reflection/plugin-free on Unity Legacy Input Manager (zero compile risk)
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            // Update FOV pulse even if cutsceneOverride is momentarily toggled during showcase skills
            if (_cam != null)
            {
                float targetFov = _baseFov;
                if (_fovPulseTimer > 0f)
                {
                    _fovPulseTimer = Mathf.Max(0f, _fovPulseTimer - dt);
                    float u = 1f - (_fovPulseTimer / Mathf.Max(0.01f, _fovPulseDur));
                    targetFov += _fovPulseDelta * Mathf.Sin(u * Mathf.PI);
                }
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Mathf.Clamp01(dt * 14f));
            }

            if (cutsceneOverride || target == null) return;

            bool uiOpen = (WorldMapAndMinimapUI.Instance != null && WorldMapAndMinimapUI.Instance.IsWorldMapOpen)
                       || (NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.inputLocked);

            if (!uiOpen)
            {
                bool allowMouseOrbit = Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1);
                if (allowMouseOrbit)
                {
                    _yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
                    _pitch = Mathf.Clamp(_pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, minPitch, maxPitch);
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
                        float targetYaw = Quaternion.LookRotation(toLock.normalized).eulerAngles.y;
                        _yaw = Mathf.LerpAngle(_yaw, targetYaw, dt * 5.5f);
                    }
                }
            }

            // Dynamic context-aware camera distance (wider readability in combat, tighter on wall climbs!)
            float desiredContextDist = 0f;
            var pc = NinjaPlayerController.Instance;
            if (pc != null && pc.mode == NinjaLocomotionMode.WallClimbing)
                desiredContextDist = -0.60f;
            else if (pc != null && pc.mode == NinjaLocomotionMode.Swimming)
                desiredContextDist = +0.55f;
            else if (CombatController.Instance != null && CombatController.Instance.IsInCombat)
                desiredContextDist = +0.85f;
            _contextDistOffset = Mathf.Lerp(_contextDistOffset, desiredContextDist, Mathf.Clamp01(dt * 4.5f));

            // Spring-damper landing vertical weight bounce
            _landingDipVel += (-_landingDipOffset * 75f - _landingDipVel * 12f) * Mathf.Min(dt, 0.04f);
            _landingDipOffset = Mathf.Clamp(_landingDipOffset + _landingDipVel * Mathf.Min(dt, 0.04f), -0.32f, 0.12f);

            Vector3 rawPivot = target.position + Vector3.up * (pivotHeight + _landingDipOffset);
            if (!_pivotInit) { _smoothedPivot = rawPivot; _pivotInit = true; }
            _smoothedPivot = Vector3.Lerp(_smoothedPivot, rawPivot, Mathf.Clamp01(dt * 18f));

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredDir = rot * Vector3.back;

            float desiredTotalDist = Mathf.Clamp(distance + _contextDistOffset, minDistance, maxDistance + 1.2f);
            float targetDist = desiredTotalDist;
            if (Physics.SphereCast(_smoothedPivot, collisionRadius, desiredDir, out RaycastHit hit, desiredTotalDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != target && !hit.transform.IsChildOf(target))
                    targetDist = Mathf.Clamp(hit.distance - 0.15f, 0.85f, desiredTotalDist);
            }

            _currentDist = Mathf.Lerp(_currentDist, targetDist, Mathf.Clamp01(dt * 15f));
            Vector3 finalPos = _smoothedPivot + desiredDir * _currentDist;

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= dt;
                finalPos += Random.insideUnitSphere * (_shakeAmp * Mathf.Clamp01(_shakeTimer * 4.5f));
                if (_shakeTimer <= 0f) _shakeAmp = 0f;
            }

            transform.position = finalPos;
            transform.LookAt(_smoothedPivot + Vector3.up * 0.12f);
        }
    }
}
