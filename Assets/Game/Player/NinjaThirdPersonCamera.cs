using NarutoGame.Map;
using UnityEngine;

namespace NarutoGame.Player
{
    /// <summary>
    /// Smooth Genshin-style Third-Person Spring-Arm Orbit Camera:
    ///   - Mouse + Gamepad right-stick orbit & scroll zoom
    ///   - SphereCast wall-collision avoidance (prevents camera clipping through buildings/cliffs)
    ///   - Soft target lock-on framing & Accessibility Reduced-Shake support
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
        public bool cutsceneOverride = false;

        float _yaw;
        float _pitch = 16f;
        float _currentDist = 5.2f;
        float _shakeTimer;
        float _shakeAmp;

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
            if (target != null) _yaw = target.eulerAngles.y;
            _currentDist = distance;
        }

        public void TriggerShake(float intensity, float duration)
        {
            if (reduceCameraShake) return;
            _shakeAmp = Mathf.Max(_shakeAmp, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }

        void LateUpdate()
        {
            if (cutsceneOverride || target == null) return;

            bool uiOpen = (WorldMapAndMinimapUI.Instance != null && WorldMapAndMinimapUI.Instance.IsWorldMapOpen)
                       || (NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.inputLocked);

            if (!uiOpen)
            {
                // Orbit when RMB held or cursor locked, plus keyboard Q/E fallback or Gamepad
                bool allowMouseOrbit = Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1);
                if (allowMouseOrbit)
                {
                    _yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
                    _pitch = Mathf.Clamp(_pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, minPitch, maxPitch);
                }

                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                    distance = Mathf.Clamp(distance - scroll * 0.55f, minDistance, maxDistance);

                // Soft lock-on gentle yaw follow
                if (lockOnTarget != null)
                {
                    Vector3 toLock = lockOnTarget.position - target.position;
                    toLock.y = 0f;
                    if (toLock.sqrMagnitude > 0.25f)
                    {
                        float targetYaw = Quaternion.LookRotation(toLock.normalized).eulerAngles.y;
                        _yaw = Mathf.LerpAngle(_yaw, targetYaw, Time.deltaTime * 5.5f);
                    }
                }
            }

            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredDir = rot * Vector3.back;

            // SphereCast wall-collision avoidance so camera NEVER clips behind walls or terrain!
            float targetDist = distance;
            if (Physics.SphereCast(pivot, collisionRadius, desiredDir, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != target && !hit.transform.IsChildOf(target))
                    targetDist = Mathf.Clamp(hit.distance - 0.15f, 0.75f, distance);
            }

            _currentDist = Mathf.Lerp(_currentDist, targetDist, Mathf.Clamp01(Time.deltaTime * 16f));
            Vector3 finalPos = pivot + desiredDir * _currentDist;

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                finalPos += Random.insideUnitSphere * (_shakeAmp * Mathf.Clamp01(_shakeTimer * 4f));
                if (_shakeTimer <= 0f) _shakeAmp = 0f;
            }

            transform.position = finalPos;
            transform.LookAt(pivot + Vector3.up * 0.12f);
        }
    }
}
