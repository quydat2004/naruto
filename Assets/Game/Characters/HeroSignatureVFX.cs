using NarutoGame.Audio;
using NarutoGame.Animation;
using NarutoGame.Player;
using NarutoGame.VFX;
using UnityEngine;

namespace NarutoGame.Characters
{
    public enum HeroSignatureType
    {
        NarutoRasenganClone,
        SasukeChidori,
        SakuraCherryBlossomHeal,
        KakashiRaikiriKamui
    }

    // Refine the combat stance after the locomotion rig has processed foot IK.
    [DefaultExecutionOrder(50)]
    public sealed class HeroSignatureVFX : MonoBehaviour
    {
        public HeroSignatureType signatureType;
        public Material primaryVfxMaterial;
        public Material secondaryVfxMaterial;
        public Transform handSocket;

        public const float ThrustTime = 0.48f, SlamTime = 0.16f, SealTime = 0.24f, HealTime = 0.22f;
        public bool Casting { get; private set; }
        public bool HoldingPose => Casting && Time.time - _started < _strike + 0.22f;
        public int StrokeVertices => _art?.VertexCount ?? 0;
        public int PoseFrames { get; private set; }
        public float ImpactAge { get; private set; }

        Animator _animator;
        NarutoHeroController _hero;
        Transform _left, _right, _head;
        Transform _hips, _leftFoot, _rightFoot, _leftToes, _rightToes;
        float _soleLift;
        SkillArt _art;
        HandSealMotion _seals;
        int _castSerial;
        bool _ultimate, _released;
        float _started, _strike;
        Vector3 _origin, _lastPosition;
        Quaternion _rotation;
        bool Sakura => signatureType == HeroSignatureType.SakuraCherryBlossomHeal;
        bool Sasuke => signatureType == HeroSignatureType.SasukeChidori;
        bool Kakashi => signatureType == HeroSignatureType.KakashiRaikiriKamui;

        void Awake()
        {
            _hero = GetComponent<NarutoHeroController>();
            _animator = GetComponent<Animator>();
            if (_animator == null || !_animator.isHuman) return;
            _left = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _right = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            _leftToes = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
            _rightToes = _animator.GetBoneTransform(HumanBodyBones.RightToes);
            if (handSocket == null) handSocket = Sasuke ? _left : _right;
        }

        public void TriggerPrimarySkill() => Begin(false);
        public void TriggerSecondarySkill() => Begin(true);

        void Begin(bool ultimate)
        {
            _art ??= new SkillArt();
            if (_left && _right)
                _seals ??= new HandSealMotion(_animator, signatureType, _hero && _hero.heroId == "naruto_shippuden_v2");
            _seals?.Begin();
            _castSerial = _hero ? _hero.ActionSerial : 0;
            _ultimate = ultimate;
            _strike = ultimate ? (Sakura ? HealTime : SealTime) : (Sakura ? SlamTime : ThrustTime);
            _started = Time.time;
            _origin = _lastPosition = transform.position;
            _rotation = transform.rotation;
            _released = false;
            _soleLift = 0f;
            Casting = true;
            PoseFrames = 0;
            ImpactAge = -1f;
            _art.Start(signatureType, ultimate);
            _hero?.PulseChakraGlow(_art.Tint, ultimate ? 0.31f : 0.23f, _strike + 0.38f);
            if (Sasuke || (Kakashi && !ultimate))
                GameAudioManager.Instance?.PlaySfx("electric_chidori", 0.07f);
            if (Kakashi && ultimate)
            {
                GameAudioManager.Instance?.PlaySfx("kamui_warp", 0.05f);
                if (IsPlayer) NinjaThirdPersonCamera.Instance?.PulseFov(-3.5f, 0.38f);
            }
            if (Sakura && ultimate) GameAudioManager.Instance?.PlaySfx("jutsu_burst", 0.04f);
        }

        bool IsPlayer => NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.ActiveActor == transform;

        static float Ease(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));

        // Key the wrist paths in actor space. Humanoid IK solves elbows and shoulders
        // for each avatar while the authored clips retain their stance and footwork.
        void OnAnimatorIK(int layer)
        {
            if (!Casting || layer != 0 || _left == null || _right == null || Time.deltaTime <= 0f) return;
            float t = Time.time - _started;
            float release = t - _strike;
            float w = Ease(t / Mathf.Min(0.13f, _strike * 0.62f)) * (1f - Ease((release - 0.07f) / 0.24f));
            if (Interrupted) return;
            if (w <= 0f) return;
            PoseFrames++;
            float drive = Ease((release + 0.135f) / 0.175f);
            float recoil = Ease((release - 0.04f) / 0.21f);
            Vector3 left, right;
            if (_ultimate)
            {
                left = new Vector3(-0.07f, 1.24f, 0.38f);
                right = new Vector3(0.07f, 1.24f, 0.38f);
                float open = Ease((release + 0.015f) / 0.165f);
                if (Sakura)
                {
                    left = Vector3.Lerp(left, new Vector3(-0.57f, 1.54f, 0.33f), open);
                    right = Vector3.Lerp(right, new Vector3(0.57f, 1.54f, 0.33f), open);
                }
                else if (Kakashi)
                {
                    left = Vector3.Lerp(left, new Vector3(-0.14f, 1.54f, 0.24f), drive);
                    right = Vector3.Lerp(right, new Vector3(0.28f, 1.22f, 0.75f), open);
                }
                else if (Sasuke)
                {
                    left = Vector3.Lerp(left, new Vector3(-0.76f, 0.99f, 0.19f), open);
                    right = Vector3.Lerp(right, new Vector3(0.76f, 0.99f, 0.19f), open);
                }
                else
                {
                    float brace = w * (1f-open);
                    _animator.bodyPosition -= Vector3.up * (.061f*brace);
                    _animator.bodyRotation = Quaternion.AngleAxis(6*brace, transform.right)*_animator.bodyRotation;
                    float arc = Mathf.Sin(open*Mathf.PI);
                    left += new Vector3(-.48f, -.26f, -.16f)*open + new Vector3(-.06f,.09f,.13f)*arc;
                    right += new Vector3(.48f, -.26f, -.16f)*open + new Vector3(.06f,.09f,.13f)*arc;
                }
            }
            else if (Sakura)
            {
                float punch = Ease((release + 0.085f) / 0.105f);
                // Take the fist straight from the braced palm into the downward arc.
                right = Vector3.Lerp(new Vector3(.07f, 1.26f, .30f), new Vector3(0.14f, 0.37f, 0.59f), punch);
                left = Vector3.Lerp(new Vector3(-.06f, 1.20f, .30f), new Vector3(-0.55f, 1.1f, -0.19f), punch);
                _animator.bodyRotation = Quaternion.AngleAxis(23f * w * punch, transform.right) * _animator.bodyRotation;
                _animator.bodyPosition -= Vector3.up * (0.16f * w * punch);
            }
            else
            {
                float wind = Mathf.Sin(t * 15f);
                right = Vector3.Lerp(new Vector3(0.36f, Kakashi ? 0.78f : 1.02f, 0.26f),
                    new Vector3(0.10f, Kakashi ? 1.36f : 1.15f, 0.96f - 0.14f * recoil), drive);
                left = Vector3.Lerp(new Vector3(0.08f, 1.17f + 0.06f * wind, 0.46f),
                    new Vector3(-0.53f, 1.0f, -0.27f), drive);
                if (Sasuke)
                {
                    left = Vector3.Lerp(new Vector3(-0.44f, 0.76f, 0.23f), new Vector3(-0.12f, 1.07f, 0.88f), drive);
                    right = Vector3.Lerp(new Vector3(-0.1f, 0.96f, 0.37f), new Vector3(0.52f, 1.17f, -0.34f), drive);
                }
                else if (!Kakashi)
                {
                    float load = Ease(t/.32f)*(1-drive);
                    float push = drive*(1-recoil);
                    right += new Vector3(.058f,-.084f,-.18f)*load + Vector3.up*(.085f*Mathf.Sin(drive*Mathf.PI));
                    left += new Vector3(-.27f,.04f,.09f)*load;
                    _animator.bodyPosition += transform.rotation * new Vector3(.035f*load,-.05f*load-.03f*push,.052f*push) * w;
                    _animator.bodyRotation = Quaternion.AngleAxis((12*load-10*push)*w,transform.up)
                                           * Quaternion.AngleAxis(6*push*w,transform.right)*_animator.bodyRotation;
                }
            }
            SetWrist(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, left, w, -1);
            SetWrist(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, right, w, 1);
            Plant(AvatarIKGoal.LeftFoot, w);
            Plant(AvatarIKGoal.RightFoot, w);
        }

        void Plant(AvatarIKGoal foot, float weight)
        {
            Vector3 p = _animator.GetIKPosition(foot);
            float floor = transform.position.y + 0.10f;
            if (p.y > floor + 0.05f) return;
            p.y = Mathf.Max(p.y, floor);
            _animator.SetIKPositionWeight(foot, weight);
            _animator.SetIKPosition(foot, p);
        }

        // The humanoid solver can lower a supporting ankle when the other leg
        // stretches. Correct the residual on the rig only, leaving the capsule fixed.
        void SupportStance(float age)
        {
            if (_hips == null || _leftFoot == null || _rightFoot == null || age > 1.02f || Interrupted) return;
            float lowest = Mathf.Min(_leftFoot.position.y, _rightFoot.position.y) - 0.088f;
            if (_leftToes != null && _rightToes != null)
                lowest = Mathf.Min(lowest, Mathf.Min(_leftToes.position.y, _rightToes.position.y) - 0.028f);
            float lift = Mathf.Clamp(transform.position.y - lowest, 0f, 0.14f);
            _soleLift = Mathf.Max(lift, Mathf.MoveTowards(_soleLift, 0f, Time.deltaTime * 0.75f));
            _hips.position += Vector3.up * (_soleLift * (1f - Ease((age - 0.8f) / 0.22f)));
        }

        void SetWrist(AvatarIKGoal wrist, AvatarIKHint elbow, Vector3 point, float weight, int side)
        {
            _animator.SetIKPositionWeight(wrist, weight * 0.94f);
            _animator.SetIKPosition(wrist, transform.position + transform.rotation * point);
            _animator.SetIKHintPositionWeight(elbow, weight * 0.64f);
            _animator.SetIKHintPosition(elbow, transform.position + transform.rotation * new Vector3(side * 0.57f, 0.89f, 0.03f));
        }

        bool Interrupted => _hero != null && (_hero.ActionSerial != _castSerial || _hero.currentAction == "Dash" ||
            _hero.currentAction == "Dodge" || _hero.currentAction == "Knockdown" || _hero.currentAction == "Hit");

        void LateUpdate()
        {
            if (!Casting || Time.deltaTime <= 0f) return;
            float age = Time.time - _started;
            float after = age - _strike;
            if (after > (_ultimate ? 1.26f : 0.78f) || (transform.position - _lastPosition).sqrMagnitude > 16f)
            {
                CancelCast();
                return;
            }
            _lastPosition = transform.position;
            SupportStance(age);
            float seal = Interrupted || _seals == null ? 0f : _seals.Apply(_ultimate, age);
            if (!_ultimate && _hero && _hero.vfx) _hero.vfx.FollowRasenganHand();
            if (!_released)
            {
                _origin = transform.position;
                _rotation = transform.rotation;
                if (after >= 0f)
                {
                    _released = true;
                    ImpactAge = age;
                    Release();
                }
            }
            var cam = Camera.main;
            if (cam == null || (cam.transform.position - _origin).sqrMagnitude > 3600f)
            {
                _art.Clear();
                return;
            }
            Vector3 palm = handSocket != null ? handSocket.position : transform.position + Vector3.up;
            if (_ultimate && _left != null && _right != null)
                palm = Kakashi && _head != null ? _head.position : (_left.position + _right.position) * 0.5f;
            var points = _ultimate && _hero && _hero.vfx ? _hero.vfx.SummonPoints : null;
            _art.Draw(cam.transform, _origin, _rotation, palm, age, _strike, IsPlayer, seal, points);
        }

        void Release()
        {
            if (signatureType == HeroSignatureType.NarutoRasenganClone && _ultimate && !Interrupted && _left && _right)
            {
                var l = _animator.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate);
                var r = _animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate);
                Vector3 contact = l && r ? (l.position + r.position) * .5f : (_left.position + _right.position) * .5f;
                AnimeVFXLibrary.Instance?.PlayParrySpark(contact, perfect: false);
            }
            if (Sakura && !_ultimate)
            {
                AnimeVFXLibrary.Instance?.PlaySakuraGroundSlam(_origin + transform.forward * 0.84f);
                GameAudioManager.Instance?.PlaySfx("earth_shatter", 0.07f);
                if (IsPlayer)
                {
                    NinjaThirdPersonCamera.Instance?.TriggerShake(0.24f, 0.22f);
                    NinjaThirdPersonCamera.Instance?.PulseFov(3.8f, 0.28f);
                }
            }
            if (Sakura && _ultimate) AnimeVFXLibrary.Instance?.PlaySakuraHealLotus(transform);
            if (Kakashi && _ultimate)
                AnimeVFXLibrary.Instance?.PlayKamuiVortex(_origin + transform.forward * 2.15f + Vector3.up * 1.28f);
        }

        public void CancelCast()
        {
            Casting = false;
            _art?.Clear();
        }

        void OnDisable() => CancelCast();
        void OnDestroy() => _art?.Dispose();
    }
}
