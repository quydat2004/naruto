using System.Collections.Generic;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Animation
{
    /// <summary>
    /// Spring-Damper Secondary Motion for Anime Hair, Headband Tails, Jacket Hems & Cloak.
    /// Drives the dedicated secondary skeleton bones authored on our 65-bone Team 7 rigs
    /// (HairCrown, LeftSideHair, RightSideHair, HeadbandTailL1/L2, HeadbandTailR1/R2, JacketHemBack/L/R)
    /// responding smoothly to character velocity, turning inertia, jump/fall drag, and regional wind,
    /// with strict angular clamping so hair NEVER clips into the face or jitters wildly!
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class ShinobiSecondaryMotion : MonoBehaviour
    {
        sealed class SpringBone
        {
            public Transform bone;
            public Quaternion inputRotation, lastRotation;
            public bool applied;
            public Vector3 dragVelocity;
            public Vector3 smoothedDragLocal;
            public float stiffness;
            public float damping;
            public float maxAngleDeg;
            public float windScale;
            public float phaseOffset;
            public bool preventForwardFaceClip;
            public bool isUpwardBone;
        }

        readonly List<SpringBone> _bones = new List<SpringBone>(12);
        Vector3 _prevWorldPos;
        Vector3 _worldVelocity;
        float _prevYaw;
        float _yawRateDeg;
        bool _initialized;

        void Start()
        {
            InitializeBones();
        }

        public void InitializeBones()
        {
            if (_initialized) return;
            _initialized = true;
            _bones.Clear();

            // Register secondary bones with tuned Genshin-style soft weight & anti-clipping clamps
            // HairCrown points UP (+Y), unlike hanging tails/hems (-Y), so mark isUpward: true to invert pitch sign!
            Register("HairCrown",       stiffness: 18f, damping: 0.78f, maxDeg: 12f, wind: 0.35f, noFaceClip: true,  isUpward: true);
            Register("LeftSideHair",    stiffness: 16f, damping: 0.76f, maxDeg: 18f, wind: 0.45f, noFaceClip: true,  isUpward: false);
            Register("RightSideHair",   stiffness: 16f, damping: 0.76f, maxDeg: 18f, wind: 0.45f, noFaceClip: true,  isUpward: false);
            Register("HeadbandTailL1",  stiffness: 12f, damping: 0.72f, maxDeg: 34f, wind: 1.00f, noFaceClip: false, isUpward: false);
            Register("HeadbandTailL2",  stiffness: 10f, damping: 0.68f, maxDeg: 42f, wind: 1.35f, noFaceClip: false, isUpward: false);
            Register("HeadbandTailR1",  stiffness: 12f, damping: 0.72f, maxDeg: 34f, wind: 1.00f, noFaceClip: false, isUpward: false);
            Register("HeadbandTailR2",  stiffness: 10f, damping: 0.68f, maxDeg: 42f, wind: 1.35f, noFaceClip: false, isUpward: false);
            Register("JacketHemBack",   stiffness: 15f, damping: 0.76f, maxDeg: 24f, wind: 0.65f, noFaceClip: false, isUpward: false);
            Register("JacketHemL",      stiffness: 17f, damping: 0.80f, maxDeg: 18f, wind: 0.50f, noFaceClip: false, isUpward: false);
            Register("JacketHemR",      stiffness: 17f, damping: 0.80f, maxDeg: 18f, wind: 0.50f, noFaceClip: false, isUpward: false);
            Register("LeftJacketHem",   stiffness: 17f, damping: 0.80f, maxDeg: 18f, wind: 0.50f, noFaceClip: false, isUpward: false);
            Register("RightJacketHem",  stiffness: 17f, damping: 0.80f, maxDeg: 18f, wind: 0.50f, noFaceClip: false, isUpward: false);

            _prevWorldPos = transform.position;
            _prevYaw = transform.eulerAngles.y;
        }

        void Register(string boneName, float stiffness, float damping, float maxDeg, float wind, bool noFaceClip, bool isUpward)
        {
            Transform t = FindDeep(transform, boneName);
            if (t == null) return;
            _bones.Add(new SpringBone
            {
                bone = t,
                stiffness = stiffness,
                damping = damping,
                maxAngleDeg = maxDeg,
                windScale = wind,
                phaseOffset = _bones.Count * 1.17f,
                preventForwardFaceClip = noFaceClip,
                isUpwardBone = isUpward
            });
        }

        // Restore the previous input on bones omitted by a clip or a culled
        // Animator. A spring correction must never become the next rest pose.
        void RestorePose()
        {
            foreach (var sb in _bones)
            {
                if (sb.applied && sb.bone && sb.bone.localRotation == sb.lastRotation)
                    sb.bone.localRotation = sb.inputRotation;
                sb.applied = false;
            }
        }

        void Update()
        {
            if (Time.deltaTime > 0) RestorePose();
        }

        void OnDisable()
        {
            RestorePose();
            _initialized = false;
        }

        // Exact damped oscillator for a constant goal over the current frame.
        // All registered damping ratios are between 0 and 1.
        static void Spring(SpringBone sb, Vector3 goal, float dt)
        {
            float omega = sb.stiffness * 1.38f;
            float decay = sb.damping * omega;
            float rate = omega * Mathf.Sqrt(1f - sb.damping * sb.damping);
            float envelope = Mathf.Exp(-decay * dt);
            float c = envelope * Mathf.Cos(rate * dt);
            float s = envelope * Mathf.Sin(rate * dt) / rate;
            Vector3 error = sb.smoothedDragLocal - goal;
            sb.smoothedDragLocal = goal + (c + decay*s)*error + s*sb.dragVelocity;
            sb.dragVelocity = (c - decay*s)*sb.dragVelocity - (omega*omega*s)*error;
        }

        void LateUpdate()
        {
            if (!_initialized) InitializeBones();
            if (_bones.Count == 0 || Time.deltaTime <= 0f) return;

            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 curPos = transform.position;
            Vector3 rawVel = (curPos - _prevWorldPos) / dt;
            // Clamp teleport velocity spikes so fast travel never explodes spring bones!
            if (rawVel.sqrMagnitude > 625f)
            {
                rawVel = _worldVelocity = Vector3.zero;
                _prevYaw = transform.eulerAngles.y;
                _yawRateDeg = 0f;
                foreach (var bone in _bones)
                    bone.smoothedDragLocal = bone.dragVelocity = Vector3.zero;
            }
            _worldVelocity = Vector3.Lerp(_worldVelocity, rawVel, 1f - Mathf.Exp(-14f * dt));
            _prevWorldPos = curPos;

            float curYaw = transform.eulerAngles.y;
            float dYaw = Mathf.DeltaAngle(_prevYaw, curYaw) / dt;
            _yawRateDeg = Mathf.Lerp(_yawRateDeg, Mathf.Clamp(dYaw, -480f, 480f), 1f - Mathf.Exp(-12f * dt));
            _prevYaw = curYaw;

            // Regional wind intensity (stronger in Suna sandstorm, Kumo peaks, Ame rain!)
            float windBoost = 1.0f;
            if (WeatherAndDayNightManager.Instance != null)
            {
                var w = WeatherAndDayNightManager.Instance.ActiveWeather;
                if (w == RegionWeatherType.Sand || w == RegionWeatherType.CloudPeak) windBoost = 2.1f;
                else if (w == RegionWeatherType.Rain || w == RegionWeatherType.Snow) windBoost = 1.6f;
            }

            // Convert world inertia into character local frame
            Vector3 localVel = transform.InverseTransformDirection(_worldVelocity);
            float time = Time.time;

            for (int i = 0; i < _bones.Count; i++)
            {
                var sb = _bones[i];
                if (sb.bone == null) continue;

                // Target drag vector in character local space:
                //   - Running forward (+Z) drags hair/tails/cloak smoothly backward (-Z)
                //   - Falling (-Y) lifts hair/cloak softly upward (+Y)
                //   - Turning right (+yawRate) swings tails/hair softly left (-X)
                float flutter = Mathf.Sin(time * (3.1f + sb.windScale) + sb.phaseOffset) * 0.16f * sb.windScale * windBoost
                              + Mathf.Cos(time * 5.4f + sb.phaseOffset * 1.7f) * 0.07f * sb.windScale * windBoost;

                Vector3 targetDrag = new Vector3(
                    -localVel.x * 0.06f - (_yawRateDeg * 0.0011f) + flutter * 0.75f,
                    Mathf.Clamp(-localVel.y * 0.08f, -0.35f, 0.55f),
                    -localVel.z * 0.095f - 0.12f * sb.windScale * windBoost + flutter * 0.45f
                );

                Spring(sb, targetDrag, dt);

                // Prevent hair from swinging forward into the character's eyes/face!
                if (sb.preventForwardFaceClip && sb.smoothedDragLocal.z > 0.03f)
                    sb.smoothedDragLocal.z = 0.03f;

                // Upward-pointing HairCrown needs inverted pitch/roll sign so running forward sweeps crown BACKWARD instead of into eyes!
                float dirSign = sb.isUpwardBone ? -1f : 1f;
                float pitchDeg = Mathf.Clamp((-sb.smoothedDragLocal.z * 38f - sb.smoothedDragLocal.y * 26f) * dirSign, -sb.maxAngleDeg, sb.maxAngleDeg);
                float rollDeg  = Mathf.Clamp(sb.smoothedDragLocal.x * 36f * dirSign, -sb.maxAngleDeg, sb.maxAngleDeg);
                float yawDeg   = Mathf.Clamp(sb.smoothedDragLocal.x * 18f, -sb.maxAngleDeg * 0.60f, sb.maxAngleDeg * 0.60f);

                // World-axis-safe additive rotation: immune to arbitrary Blender bone rolls!
                // Running forward drags hair/tails/hems cleanly backward along -transform.forward, NEVER into face!
                Quaternion worldSpring =
                    Quaternion.AngleAxis(pitchDeg, transform.right) *
                    Quaternion.AngleAxis(yawDeg, transform.up) *
                    Quaternion.AngleAxis(rollDeg, transform.forward);
                sb.inputRotation = sb.bone.localRotation;
                sb.bone.rotation = worldSpring * sb.bone.rotation;
                sb.lastRotation = sb.bone.localRotation;
                sb.applied = true;
            }
        }

        static Transform FindDeep(Transform parent, string targetName)
        {
            foreach (Transform c in parent)
            {
                if (c.name == targetName) return c;
                var f = FindDeep(c, targetName);
                if (f != null) return f;
            }
            return null;
        }
    }
}
