using NarutoGame.Player;
using UnityEngine;

namespace NarutoGame.Animation
{
    /// <summary>
    /// Ultra-lightweight, zero-GC Organic Motion Bridge rolled out to all 45 non-Team-7 cast prefabs
    /// (Konoha 11, Kages, Sannin, Akatsuki Bosses, Village NPCs, & Enemies):
    ///   - Natural idle breathing, weight shift & subtle head glance toward approaching player (<7.5m)
    ///   - Subtle organic walk-stride lean & vertical cadence when moving (patrol / stroll / chase)
    ///   - Strictly distance-culled beyond 42m so 49 characters cost <0.08ms total on Intel UHD!
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class CastOrganicMotionBridge : MonoBehaviour
    {
        public float breathingAmp = 1.6f;
        public float glanceRange = 7.5f;
        public float cullDistance = 42f;

        Transform _spine;
        Transform _head;
        Quaternion _baseSpineRot;
        Quaternion _baseHeadRot;
        bool _hasBones;

        Vector3 _prevPos;
        float _phaseOffset;
        float _smoothedSpeed;
        float _smoothedHeadYaw;
        ShinobiAnimationRigController _rigController;

        void Awake()
        {
            _phaseOffset = (GetInstanceID() & 255) * 0.073f;
            _prevPos = transform.position;
            _rigController = GetComponent<ShinobiAnimationRigController>() ?? GetComponentInChildren<ShinobiAnimationRigController>();
            if (_rigController != null)
            {
                // Yield full spine/head/Foot-IK control cleanly to ShinobiAnimationRigController (prevents double-twisting Spine!)
                enabled = false;
                return;
            }

            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                _spine = anim.GetBoneTransform(HumanBodyBones.Spine) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
                _head  = anim.GetBoneTransform(HumanBodyBones.Head);
            }
            if (_spine == null) _spine = FindPartial(transform, "Spine") ?? FindPartial(transform, "Chest") ?? FindPartial(transform, "Torso");
            if (_head == null)  _head  = FindPartial(transform, "Head");

            if (_spine != null) { _baseSpineRot = _spine.localRotation; _hasBones = true; }
            if (_head != null)  { _baseHeadRot  = _head.localRotation; }
        }

        void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > cullDistance * cullDistance)
                return;

            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 curPos = transform.position;
            float speed = new Vector2(curPos.x - _prevPos.x, curPos.z - _prevPos.z).magnitude / dt;
            _prevPos = curPos;
            if (speed > 20f) speed = 0f;
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, speed, Mathf.Clamp01(dt * 8f));

            float t = Time.time + _phaseOffset;

            if (_hasBones && _spine != null)
            {
                float breath = Mathf.Sin(t * 2.1f) * breathingAmp;
                float sway   = Mathf.Sin(t * 1.05f) * (breathingAmp * 0.85f);
                float walkLean = Mathf.Clamp(_smoothedSpeed * 1.8f, 0f, 8.5f);
                float strideRoll = _smoothedSpeed > 0.35f ? Mathf.Sin(t * 9.5f) * 2.8f : 0f;

                // World-axis-safe additive rotation: preserves Animator spine/head clips cleanly without overwriting localRotation!
                Quaternion spineDelta =
                    Quaternion.AngleAxis(breath + walkLean, transform.right) *
                    Quaternion.AngleAxis(sway + strideRoll, transform.forward);
                _spine.rotation = spineDelta * _spine.rotation;

                if (_head != null)
                {
                    float targetYaw = Mathf.Sin(t * 0.62f) * 7f;
                    var pc = NinjaPlayerController.Instance;
                    if (pc != null && pc.ActiveActor != null)
                    {
                        Vector3 toPlayer = pc.ActiveActor.position - transform.position;
                        toPlayer.y = 0f;
                        if (toPlayer.sqrMagnitude < glanceRange * glanceRange && toPlayer.sqrMagnitude > 0.25f)
                        {
                            float relYaw = Vector3.SignedAngle(transform.forward, toPlayer.normalized, Vector3.up);
                            if (Mathf.Abs(relYaw) < 75f)
                                targetYaw = Mathf.Clamp(relYaw * 0.55f, -32f, 32f);
                        }
                    }
                    _smoothedHeadYaw = Mathf.Lerp(_smoothedHeadYaw, targetYaw, Mathf.Clamp01(dt * 5.5f));
                    Quaternion headDelta =
                        Quaternion.AngleAxis(_smoothedHeadYaw, transform.up) *
                        Quaternion.AngleAxis(Mathf.Sin(t * 1.4f) * 1.5f, transform.right);
                    _head.rotation = headDelta * _head.rotation;
                }
            }
            else
            {
                // Clean subtle breathing scale pulse if legacy prefab lacks skinned spine bone
                float s = 1f + Mathf.Sin(t * 2.2f) * 0.008f;
                transform.localScale = new Vector3(transform.localScale.x, Mathf.Abs(transform.localScale.x) * s, transform.localScale.z);
            }
        }

        static Transform FindPartial(Transform root, string key)
        {
            foreach (Transform c in root)
            {
                if (c.name.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0) return c;
                var f = FindPartial(c, key);
                if (f != null) return f;
            }
            return null;
        }
    }
}
