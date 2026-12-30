using LeafVillage;
using NarutoGame.Animation;
using NarutoGame.Audio;
using NarutoGame.Characters;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using NarutoGame.VFX;
using UnityEngine;

namespace NarutoGame.Combat
{
    // One pending response per defender, with the original attacker as the only target.
    [DefaultExecutionOrder(65)]
    public sealed class CounterCast : MonoBehaviour
    {
        enum Phase { Idle, Pending, Seal, Flight, Fade }
        Phase _phase;
        PartyMemberState _member;
        EnemyAIController _enemy;
        bool _hostile;
        Transform _target, _left, _right;
        NarutoHeroController _hero;
        LeafActor _actor;
        Animator _rig;
        AnimatorCullingMode? _savedCulling;
        HandSealMotion _seals;
        CounterArt _art;
        CounterTechnique _move;
        float _next, _begin, _ready, _expires;
        int _serial;
        Vector3 _from, _aim, _origin;
        bool _landed;
        Vector3 _contact;
        internal bool Flying => _phase == Phase.Flight;
        const float SealDuration = HeroSignatureVFX.SealTime;
        internal bool Busy => _phase is Phase.Pending or Phase.Seal or Phase.Flight;
        internal bool Signing => _phase == Phase.Seal;
        internal int Contacts { get; private set; }
        internal int Vertices => _art?.Vertices ?? 0;
        internal float Cooldown => Mathf.Max(0, _next - Time.time);
        bool Player => NinjaPlayerController.Instance && NinjaPlayerController.Instance.ActiveActor == _member.actorObject.transform;

        internal static void Retaliate(PartyMemberState member, EnemyAIController enemy, bool hostile)
        {
            if (member == null || !member.IsAlive || !member.actorObject || !enemy || !enemy.IsAlive) return;
            var owner = hostile ? enemy.gameObject : member.actorObject;
            var target = hostile ? member.actorObject.transform : enemy.transform;
            var move = CounterTechnique.Find(hostile ? enemy.enemyId : member.characterId);
            if (move == null || !owner.activeInHierarchy || !target.gameObject.activeInHierarchy) return;
            if (!owner.TryGetComponent<CounterCast>(out var cast)) cast = owner.AddComponent<CounterCast>();
            if (cast._phase != Phase.Idle || cast.Cooldown > 0) return;
            cast._member = member;
            cast._enemy = enemy;
            cast._target = target;
            cast._hostile = hostile;
            cast._move = move;
            cast._ready = Time.time + .17f;
            cast._expires = Time.time + 1.45f;
            cast._serial = cast._hero ? cast._hero.ActionSerial : 0;
            cast._phase = Phase.Pending;
            if (hostile) enemy.Counter = cast;
            else if (member.companionAi) member.companionAi.Counter = cast;
        }

        void Awake()
        {
            _hero = GetComponent<NarutoHeroController>();
            _actor = GetComponent<LeafActor>();
            var rig = GetComponentInChildren<Animator>();
            if (!rig || !rig.isHuman) return;
            _rig = rig;
            _left = rig.GetBoneTransform(HumanBodyBones.LeftHand);
            _right = rig.GetBoneTransform(HumanBodyBones.RightHand);
            if (!_left || !_right) return;
            var signature = GetComponent<HeroSignatureVFX>();
            _seals = new HandSealMotion(rig, signature ? signature.signatureType :
                HeroSignatureType.NarutoRasenganClone, _hero && _hero.Motion != null);
        }

        bool ClearPath()
        {
            Vector3 delta = _target.position - transform.position;
            if (delta.sqrMagnitude > _move.Range * _move.Range || Mathf.Abs(delta.y) > 2.6f) return false;
            return CombatController.ClearSight(transform.position, _target, transform);
        }

        void Begin()
        {
            // A culled animator can write its previous pose back over the hand IK
            // when the character first becomes visible during a counter.
            if (_rig && _seals != null)
            {
                _savedCulling = _rig.cullingMode;
                _rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Vector3 dir = Vector3.ProjectOnPlane(_target.position - transform.position, Vector3.up);
            if (dir.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(dir);
            if (!_hostile && Player)
                NinjaPlayerController.Instance.LockMovementForAction(SealDuration + .09f, .06f);
            if (_hero)
            {
                _hero.PlayAction("ShadowClone", .07f, skipDefaultVfx: true);
                _hero.PulseChakraGlow(_move.Tint, .25f, .76f);
                _serial = _hero.ActionSerial;
            }
            else if (_actor) _actor.Play("Special", .07f);
            _seals?.Begin();
            _landed = false;
            _origin = transform.position;
            _begin = Time.time;
            _next = Time.time + (_hostile ? 6f : 5f);
            _phase = Phase.Seal;
            VerticalSliceAnimeHUD.Instance?.AnnounceCounter(_move.Name, _hostile);
        }

        void LateUpdate()
        {
            if (_phase == Phase.Idle || Time.deltaTime <= 0) return;
            if (_phase != Phase.Fade && (!_target || !_target.gameObject.activeInHierarchy ||
                !_enemy || !_enemy.IsAlive || !_member.actorObject || !_member.IsAlive))
            {
                Cancel();
                return;
            }

            if (_phase == Phase.Pending)
            {
                if (Time.time > _expires) { Cancel(); return; }
                if (Time.time < _ready || (_hostile && _enemy.Busy)) return;
                // A deliberate attack or dodge takes precedence over an automatic response.
                if (!_hostile && ((_hero && _serial != _hero.ActionSerial && _hero.currentAction != "Hit") ||
                    (Player && (NinjaPlayerController.Instance.IsGuarding || NinjaPlayerController.Instance.IsInvulnerable))))
                {
                    Cancel();
                    return;
                }
                if (!ClearPath()) { Cancel(); return; }
                Begin();
            }

            float age = Time.time - _begin;
            float flight = (age - SealDuration) / _move.Travel;
            bool interrupted = _hero && _serial != _hero.ActionSerial;
            if (_phase == Phase.Seal && (interrupted || (_hostile && _enemy.Busy)))
            {
                Cancel();
                return;
            }
            if (!interrupted && _seals != null && age < SealDuration + .21f)
                _seals.Apply(true, age);
            else RestoreCulling();
            if (_phase == Phase.Seal)
            {
                _from = _left && _right ? (_left.position + _right.position) * .5f :
                    transform.position + Vector3.up * 1.25f;
                _aim = _target.position + Vector3.up;
                if (flight >= 0)
                {
                    if (!ClearPath()) { Cancel(); return; }
                    _phase = Phase.Flight;
                    GameAudioManager.Instance?.PlayCounter(_move, contact: false);
                }
            }
            if (_phase == Phase.Flight && flight >= 1)
            {
                _phase = Phase.Fade;
                if (ClearPath() && _move.Reaches(_origin, _aim, _target.position))
                    Contact();
            }
            if (age > SealDuration + _move.Travel + .36f) { Cancel(); return; }
            var camera = Camera.main;
            if (!camera || (camera.transform.position - transform.position).sqrMagnitude > 48 * 48)
            {
                _art?.Clear();
                return;
            }
            _art ??= new CounterArt();
            _art.Draw(camera.transform, _move, _origin, _from, _aim, age, flight, _landed, _contact);
        }

        void Contact()
        {
            var party = PartyManager.Instance;
            if (!party) return;
            _contact = _target.position + Vector3.up;
            Vector3 dir = Vector3.ProjectOnPlane(_target.position - transform.position, Vector3.up).normalized;
            if (_hostile)
            {
                var player = Player ? NinjaPlayerController.Instance : null;
                if (player && player.IsInvulnerable) return;
                bool guarded = player && player.IsGuarding;
                float damage = _enemy.attackPower * _move.Power * (guarded ? .25f : 1f);
                party.ApplyDamage(_member, damage, guarded, null, _enemy.Sparring);
                if (!guarded && _member.IsAlive)
                {
                    if (_move.Drains) _member.currentChakra = Mathf.Max(0, _member.currentChakra - 16);
                    if (player && _move.Binds) player.LockMovementForAction(.56f, 0f);
                    if (player && _move.Pushes) player.LockMovementForAction(.24f, 0, dir, 7.5f, .22f);
                }
            }
            else
            {
                float damage = _member.attackPower * _move.Power;
                _enemy.ApplyHit(damage, _move.Element, dir, _move.Pushes);
                if (_move.Binds) _enemy.Bind(.7f);
                if (_move.Drains) _member.currentChakra = Mathf.Min(_member.maxChakra, _member.currentChakra + 16);
                VerticalSliceAnimeHUD.Instance?.ShowCounterDamage(_contact, damage);
            }
            _landed = true;
            Contacts++;
            GameAudioManager.Instance?.PlayCounter(_move, contact: true);
            AnimeVFXLibrary.Instance?.PlayHitImpact(_contact, AnimeVFXLibrary.FromElement(_move.Element), _move.Pushes);
        }

        void RestoreCulling()
        {
            if (_rig && _savedCulling.HasValue) _rig.cullingMode = _savedCulling.Value;
            _savedCulling = null;
        }

        internal void Cancel()
        {
            RestoreCulling();
            _phase = Phase.Idle;
            _target = null;
            _art?.Clear();
            if (_actor && _actor.action == "Special" && isActiveAndEnabled && _enemy && _enemy.IsAlive)
                _actor.Play("Idle");
        }

        void OnDisable() => Cancel();
        void OnDestroy() => _art?.Dispose();
    }
}
