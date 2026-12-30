using System;
using System.Collections;
using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using NarutoGame.VFX;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Enemies
{
    public enum EnemyTier
    {
        RogueGenin,
        ChuninScout,
        EliteJonin,
        SummonBeast,
        StoryBoss
    }

    public enum EnemyAIState
    {
        Patrol,
        Chase,
        Attack,
        Evade,
        Staggered,
        Dead
    }

    /// <summary>
    /// Upgraded Enemy & Multi-Phase Story Boss AI Controller:
    ///   - Directional Hit-Recoil Lean & visual knockback feedback on every hit
    ///   - Boss Danger-Zone Telegraph Ring (0.85s readable warning circle before Boss AoE bursts!)
    ///   - Perfect Dodge & Perfect Parry integration with micro slow-mo, parry sparks, and bonus chakra!
    /// </summary>
    public sealed class EnemyAIController : MonoBehaviour, IDamageable
    {
        public static event Action<EnemyAIController> OnAnyEnemyDefeated;

        [Header("Identity")]
        public string enemyId = "rogue_genin";
        public string displayNameVi = "Nhẫn Giả Phản Bội";
        public EnemyTier tier = EnemyTier.RogueGenin;
        public ChakraElement element = ChakraElement.Fire;
        public int level = 3;
        public int rewardRyo = 120;
        public int rewardXp = 85;
        public string questTagId = "";

        [Header("Stats")]
        public float maxHp = 420f;
        public float currentHp = 420f;
        public float attackPower = 48f;
        public float detectRange = 20f;
        public float attackRange = 2.6f;
        public float moveSpeed = 4.6f;

        [Header("Runtime")]
        public EnemyAIState aiState = EnemyAIState.Patrol;
        // SpawnEnemy assigns element after Awake. A hit overrides it for six seconds.
        public ChakraElement ActiveElementAura => _auraTimer > 0f ? _hitElement : element;
        ChakraElement _hitElement;
        public bool IsEnragedPhase2 { get; private set; }

        public Transform TargetTransform => transform;
        public string DisplayName => displayNameVi;
        public float CurrentHp => currentHp;
        public float MaxHp => maxHp;
        public bool IsAlive => aiState != EnemyAIState.Dead && currentHp > 0.5f;

        Vector3 _homePos;
        Vector3 _patrolPoint;
        float _attackTimer;
        float _specialTimer;
        float _staggerTimer;
        float _auraTimer;
        Vector3 _knockbackVel;
        bool _telegraphRunning;
        const float MeleeTime = .28f, BurstTime = .85f, BurstRadius = 8.6f;
        SkillRibbons _warning;
        HandSealMotion _seals;
        float _lowerHandsAt = float.NegativeInfinity;
        AnimatorCullingMode? _previousCulling;
        Transform _leftHand, _rightHand;
        float _contactAt;
        Vector3 _burstOrigin;
        internal bool ChargingBurst => _telegraphRunning;
        internal bool Busy => _telegraphRunning || _meleeWindupRunning || _staggerTimer > 0;
        internal bool Sparring { get; set; }
        internal CounterCast Counter { get; set; }
        internal void Bind(float duration) => _staggerTimer = Mathf.Max(_staggerTimer, duration);
        internal int WarningVertices => _warning?.VertexCount ?? 0;
        bool _meleeWindupRunning;
        Coroutine _meleeWindupCoroutine;
        Animator _animator;
        ShinobiAnimationRigController _rigController;
        NarutoHeroController _heroController;
        float _lastFrameSpeed;
        float _lastFrameTurnRate;
        float _difficultyMult = 1.0f;
        readonly RaycastHit[] _wallHits = new RaycastHit[12];

        public static float GlobalDifficultyMultiplier = 1.0f; // Easy=0.75, Normal=1.0, Hard=1.45

        void Awake()
        {
            _homePos = transform.position;
            _patrolPoint = _homePos;
            _animator = GetComponentInChildren<Animator>();
            _rigController = GetComponent<ShinobiAnimationRigController>() ?? GetComponentInChildren<ShinobiAnimationRigController>();
            _heroController = GetComponent<NarutoHeroController>() ?? GetComponentInChildren<NarutoHeroController>();
            _difficultyMult = GlobalDifficultyMultiplier;
            maxHp *= _difficultyMult;
            currentHp = maxHp;
            attackPower *= _difficultyMult;
        }

        void OnEnable()
        {
            CombatController.Instance?.RegisterTarget(this);
        }

        void OnDisable()
        {
            StopAllCoroutines();
            _meleeWindupRunning = _telegraphRunning = false;
            _lowerHandsAt = float.NegativeInfinity;
            RestoreCulling();
            _meleeWindupCoroutine = null;
            _warning?.Clear();
            CombatController.Instance?.UnregisterTarget(this);
        }

        void OnDestroy() => _warning?.Dispose();

        void RestoreCulling()
        {
            if (_animator && _previousCulling.HasValue) _animator.cullingMode = _previousCulling.Value;
            _previousCulling = null;
        }

        void LateUpdate()
        {
            // Finish the baked opening of the hands even after the danger ring expires.
            float recovery = Time.time - _lowerHandsAt;
            if (_previousCulling.HasValue && !_telegraphRunning && (recovery >= .23f || !IsAlive))
                RestoreCulling();
            if (IsAlive && _seals != null && recovery >= 0 && recovery < .23f && Time.deltaTime > 0f)
                _seals.Apply(true, HeroSignatureVFX.SealTime + recovery);
            if ((!_meleeWindupRunning && !_telegraphRunning) || !IsAlive)
            {
                if (WarningVertices > 0) _warning.Clear();
                return;
            }
            float progress = Mathf.Clamp01(1-(_contactAt-Time.time)/(_telegraphRunning ? BurstTime : MeleeTime));
            if (_telegraphRunning && _seals != null && Time.deltaTime > 0f)
                _seals.Apply(true, progress * HeroSignatureVFX.SealTime);
            var cam = Camera.main;
            if (!cam || (cam.transform.position-transform.position).sqrMagnitude > 48*48)
            {
                _warning?.Clear();
                return;
            }
            _warning ??= new SkillRibbons();
            _warning.Begin(cam.transform);
            if (_telegraphRunning)
                _warning.Danger(_burstOrigin+Vector3.up*.085f, BurstRadius, progress);
            // Converging embers distinguish the incoming strike from the blue guard.
            var point = transform.position + Vector3.up*1.33f + transform.forward*.36f;
            if (_telegraphRunning && _seals != null)
                point = (_leftHand.position + _rightHand.position) * .5f + transform.forward * .09f;
            var red = new Color(1,.073f,.021f,.94f);
            float r = .06f+.39f*(1-progress);
            bool signing = _telegraphRunning && _seals != null;
            _warning.Glow(point,.39f, new Color(1,.095f,.016f,signing ? .18f : .28f+.37f*progress));
            if (signing) r = Mathf.Max(.21f, r);
            for (int i=0;i<3;i++)
            {
                float angle = i*2.0944f + 2.6f*progress;
                _warning.Sweep(point,cam.transform.right,cam.transform.up,r*1.15f,r,angle,1.79f,
                    Vector3.zero,.055f,red,.34f);
            }
            _warning.Glint(point,signing ? .04f+.04f*progress : .08f+.19f*progress,red);
            _warning.Draw();
        }

        void Update()
        {
            if (!IsAlive || Time.deltaTime <= 0f) return;

            CombatController.Instance?.RegisterTarget(this);

            float dt = Time.deltaTime;
            if (_attackTimer > 0f) _attackTimer -= dt;
            if (_specialTimer > 0f) _specialTimer -= dt;
            if (_auraTimer > 0f) _auraTimer -= dt;

            // Grounded CapsuleCast wall-checked knockback slide (ZERO wall clipping, ZERO bowling-pin tipping!)
            if (_knockbackVel.sqrMagnitude > 0.01f)
            {
                Vector3 kbStep = _knockbackVel * dt;
                float kbDist = kbStep.magnitude;
                if (kbDist > 0.001f)
                {
                    Vector3 kbDir = kbStep / kbDist;
                    if (!HitsStaticWallCapsule(kbDir, kbDist + 0.08f, out _))
                        transform.position = SnapGround(transform.position + kbStep);
                    else
                        _knockbackVel = Vector3.zero;
                }
                _knockbackVel = Vector3.MoveTowards(_knockbackVel, Vector3.zero, 18f * dt);
            }

            if (_staggerTimer > 0f)
            {
                _staggerTimer -= dt;
                aiState = EnemyAIState.Staggered;
                _rigController?.FeedLocomotionTelemetry(0f, 0f, true, 0f);
                return;
            }

            if (Sparring || _meleeWindupRunning || _telegraphRunning || (Counter && Counter.Busy))
            {
                _rigController?.FeedLocomotionTelemetry(0f, 0f, true, 0f);
                return;
            }

            _lastFrameSpeed = 0f;
            _lastFrameTurnRate = 0f;

            Transform player = GetActivePlayerTransform();
            if (player == null)
            {
                _rigController?.FeedLocomotionTelemetry(0f, 0f, true, 0f);
                return;
            }

            float distToPlayer = Vector3.Distance(transform.position, player.position);
            float distFromHome = Vector3.Distance(transform.position, _homePos);

            // Boss Phase 2 Enrage at <50% HP
            if (tier == EnemyTier.StoryBoss && !IsEnragedPhase2 && currentHp < maxHp * 0.5f)
            {
                IsEnragedPhase2 = true;
                attackPower *= 1.25f;
                moveSpeed *= 1.15f;
                SpawnBossAuraFlash();
            }

            if (distFromHome > 55f && tier != EnemyTier.StoryBoss)
            {
                aiState = EnemyAIState.Patrol;
                MoveToward(_homePos, moveSpeed * 1.1f, dt);
                return;
            }

            if (distToPlayer <= attackRange)
            {
                aiState = EnemyAIState.Attack;
                FaceTarget(player.position, dt);
                if (_attackTimer <= 0f)
                    ExecuteAttack(player);
            }
            else if (distToPlayer <= detectRange || (currentHp < maxHp * 0.99f && distToPlayer <= Mathf.Max(55f, detectRange * 1.5f)))
            {
                aiState = EnemyAIState.Chase;
                MoveToward(player.position, moveSpeed, dt);

                if ((tier == EnemyTier.StoryBoss || tier == EnemyTier.EliteJonin) && distToPlayer < 13f && _specialTimer <= 0f && !_telegraphRunning)
                {
                    StartCoroutine(ExecuteTelegraphedBossJutsu(player));
                }
            }
            else
            {
                aiState = EnemyAIState.Patrol;
                if (Vector3.Distance(transform.position, _patrolPoint) < 1.2f)
                {
                    Vector2 r = UnityEngine.Random.insideUnitCircle * 6.5f;
                    _patrolPoint = _homePos + new Vector3(r.x, 0f, r.y);
                }
                MoveToward(_patrolPoint, moveSpeed * 0.45f, dt);
            }

            // Always feed exact physical planar velocity & turn rate to Humanoid BlendTree + Foot IK (ZERO sliding!)
            _rigController?.FeedLocomotionTelemetry(_lastFrameSpeed, 0f, true, _lastFrameTurnRate);
        }

        void ExecuteAttack(Transform player)
        {
            if (_meleeWindupRunning) return;
            _attackTimer = tier == EnemyTier.StoryBoss ? 1.45f : 1.85f;
            _meleeWindupCoroutine = StartCoroutine(ExecuteMeleeWindupRoutine(player));
        }

        IEnumerator ExecuteMeleeWindupRoutine(Transform player)
        {
            _meleeWindupRunning = true;
            float contactAt = _contactAt = Time.time + MeleeTime;
            Vector3 origin = transform.position;
            if (_heroController != null)
            {
                string[] combos = { "Combo1", "Combo2", "Combo3" };
                int index = UnityEngine.Random.Range(0, combos.Length);
                if (_heroController.Motion == null)
                    _heroController.PlayAction(combos[index], 0.06f);
                else
                {
                    // Commit to a short step in the original direction. Dodging cannot tow the rival.
                    float startAt = contactAt - ActionMotion.Contact(index + 1);
                    Vector3 gap = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
                    Vector3 direction = gap.normalized;
                    bool guarding = NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.IsGuarding;
                    float reach = (guarding ? 1.23f : 1.0f) + (index == 2 ? .12f : 0);
                    float distance = Mathf.Clamp(gap.magnitude - reach, 0, 1.48f);
                    float travelled = 0;
                    bool blocked = false;
                    bool started = false;
                    while (Time.time < contactAt)
                    {
                        yield return null;
                        if (!IsAlive || !player) break;
                        if (!started && Time.time >= startAt)
                        {
                            _heroController.PlayAction(combos[index], .06f);
                            started = true;
                        }
                        FaceTarget(transform.position + direction, Time.deltaTime);
                        if (blocked) continue;
                        float target = distance * Mathf.SmoothStep(0, 1, 1 - (contactAt - Time.time) / .218f);
                        float separation = Vector3.Distance(transform.position, player.position);
                        float step = Mathf.Min(target - travelled, separation - .94f);
                        if (step <= .001f) continue;
                        if (HitsStaticWallCapsule(direction, step + .14f, out _)) { blocked = true; continue; }
                        var next = SnapGround(transform.position + direction * step);
                        if (Mathf.Abs(next.y - transform.position.y) > .32f) { blocked = true; continue; }
                        transform.position = next;
                        travelled += step;
                    }
                }
            }
            else if (_animator != null && _animator.HasState(0, Animator.StringToHash("Base Layer.Attack")))
            {
                _animator.CrossFadeInFixedTime("Base Layer.Attack", 0.08f, 0);
            }

            while (Time.time < contactAt) yield return null;
            _meleeWindupRunning = false;
            _meleeWindupCoroutine = null;
            if (!IsAlive || _staggerTimer > 0f) yield break;

            AnimeVFXLibrary.Instance?.PlaySlashArc(transform.position + Vector3.up * 1.05f + transform.forward * 0.55f,
                transform.rotation, 1.9f, AnimeVFXLibrary.FromElement(element), false);

            if (player == null || Vector3.Distance(origin, player.position) > attackRange + .75f) yield break;
            if (_heroController != null && _heroController.Motion != null)
            {
                var remaining = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
                if (HitsStaticWallCapsule(remaining.normalized, remaining.magnitude, out _)) yield break;
            }
            if (CombatController.ClearSight(transform.position, player, transform)) DeliverDamageToPlayer(attackPower);
        }

        IEnumerator ExecuteTelegraphedBossJutsu(Transform player)
        {
            _telegraphRunning = true;
            _specialTimer = IsEnragedPhase2 ? 6.5f : 9.5f;
            _burstOrigin = transform.position;
            _contactAt = Time.time + BurstTime;
            if (_heroController && _animator && _animator.isHuman)
            {
                _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
                _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (_leftHand && _rightHand)
                {
                    var signature = _heroController.GetComponent<HeroSignatureVFX>();
                    // The arena rival shares the V2 rig and action pass but has its own heroId.
                    _seals ??= new HandSealMotion(_animator, signature ? signature.signatureType :
                        HeroSignatureType.NarutoRasenganClone, _heroController.Motion != null);
                    // Keep the full upper-body pose current across camera cuts and LOD changes.
                    _previousCulling = _animator.cullingMode;
                    _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    _heroController.PlayAction("ShadowClone", .08f, skipDefaultVfx: true);
                    _rigController?.SetShoutPeak(BurstTime);
                    _seals.Begin();
                }
            }
            while (Time.time < _contactAt && IsAlive) yield return null;

            _telegraphRunning = false;
            if (!IsAlive) yield break;
            _lowerHandsAt = Time.time;

            AnimeVFXLibrary.Instance?.PlayHitImpact(_burstOrigin + Vector3.up*1.15f,
                AnimeVFXLibrary.FromElement(element), heavy:true);
            if (player != null && player == GetActivePlayerTransform() &&
                Vector3.Distance(_burstOrigin, player.position) < BurstRadius &&
                CombatController.ClearSight(_burstOrigin, player, transform))
                DeliverDamageToPlayer(attackPower * 1.65f);
        }

        void DeliverDamageToPlayer(float rawDmg)
        {
            var pc = NinjaPlayerController.Instance;
            if (pc != null)
            {
                if (pc.IsInvulnerable)
                {
                    // Perfect Dodge! Reward chakra + crisp slow-mo shimmer + golden spark!
                    var active = PartyManager.Instance?.ActiveMember;
                    if (active != null) active.currentChakra = Mathf.Min(active.maxChakra, active.currentChakra + 25f);
                    CombatController.Instance?.TriggerPerfectDefenseFeedback(isParry: false, pc.ActiveActor.position + Vector3.up * 1.1f);
                    return;
                }
                if (pc.IsGuarding)
                {
                    Vector3 contact = pc.ActiveActor.position + Vector3.up * 1.16f + pc.ActiveActor.forward * .49f;
                    bool perfectParry = (Time.time - pc.LastParryTime) <= 0.35f;
                    if (perfectParry)
                    {
                        PartyManager.Instance?.ActiveMember?.heroController?.Motion?.Brace(true);
                        CombatController.Instance?.TriggerPerfectDefenseFeedback(isParry: true, contact);
                        ApplyHit(attackPower * 0.75f, ChakraElement.Taijutsu, -transform.forward, true);
                        _staggerTimer = 1.25f;
                        return;
                    }
                    AnimeVFXLibrary.Instance?.PlayParrySpark(contact, perfect: false);
                    rawDmg *= 0.25f;
                }
            }

            PartyManager.Instance?.ApplyDamageToActive(rawDmg, pc != null && pc.IsGuarding, this);
        }

        // Only ordinary attacks carry a source. Returned damage, parries and
        // scripted HP changes cannot start a second retaliation.
        internal void ReceiveAttack(PartyMemberState attacker, float damage, ChakraElement type, Vector3 direction, bool heavy)
        {
            ApplyHit(damage, type, direction, heavy);
            if (IsAlive) CounterCast.Retaliate(attacker, this, true);
        }

        public void TakeDamage(float dmg)
        {
            ApplyHit(dmg, ChakraElement.Taijutsu, Vector3.zero, false);
        }

        public void ApplyHit(float rawDamage, ChakraElement attackElement, Vector3 hitDirection, bool heavyStagger)
        {
            if (!IsAlive) return;
            currentHp = Mathf.Max(0f, currentHp - Mathf.Max(4f, rawDamage));
            _hitElement = attackElement;
            _auraTimer = 6.0f;

            if (heavyStagger && tier != EnemyTier.StoryBoss)
                _staggerTimer = 0.55f;
            else if (heavyStagger)
                _staggerTimer = 0.22f;

            // Cancel enemy melee wind-up cleanly if staggered by heavy strike!
            if (heavyStagger && _meleeWindupCoroutine != null)
            {
                StopCoroutine(_meleeWindupCoroutine);
                _meleeWindupCoroutine = null;
                _meleeWindupRunning = false;
            }

            if (_heroController != null)
                _heroController.PlayAction("Hit", 0.05f);
            else if (_animator != null && _animator.HasState(0, Animator.StringToHash("Base Layer.Hit")))
                _animator.CrossFadeInFixedTime("Base Layer.Hit", 0.06f, 0);

            if (hitDirection.sqrMagnitude > 0.01f)
            {
                Vector3 kbDir = new Vector3(hitDirection.x, 0f, hitDirection.z).normalized;
                _knockbackVel = kbDir * (heavyStagger ? 4.4f : 1.9f);
            }

            if (currentHp <= 0.5f)
                Die();
        }

        public void ForceDefeatForScriptedTest()
        {
            if (IsAlive)
            {
                currentHp = 0f;
                Die();
            }
        }

        void Die()
        {
            aiState = EnemyAIState.Dead;
            _rigController?.FeedLocomotionTelemetry(0f, 0f, true, 0f);
            if (_heroController != null)
                _heroController.PlayAction("Knockdown", 0.06f);
            else if (_animator != null && _animator.HasState(0, Animator.StringToHash("Base Layer.Knockdown")))
                _animator.CrossFadeInFixedTime("Base Layer.Knockdown", 0.08f, 0);
            CombatController.Instance?.UnregisterTarget(this);
            AnimeVFXLibrary.Instance?.PlayKageBunshinSmoke(transform.position + Vector3.up * 0.9f);
            if (!Sparring) OnAnyEnemyDefeated?.Invoke(this);
            Destroy(gameObject, 1.0f);
        }

        bool HitsStaticWallCapsule(Vector3 dir, float dist, out RaycastHit bestWall)
        {
            bestWall = default;
            Vector3 p1 = transform.position + Vector3.up * 0.46f;
            Vector3 p2 = transform.position + Vector3.up * 1.38f;
            int cnt = Physics.CapsuleCastNonAlloc(p1, p2, 0.42f, dir, _wallHits, dist, ~0, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < cnt; i++)
            {
                var h = _wallHits[i];
                if (h.collider == null || h.transform == transform || h.transform.IsChildOf(transform)) continue;
                if (h.transform.GetComponentInParent<NarutoHeroController>() != null) continue;
                if (Mathf.Abs(h.normal.y) >= 0.45f) continue;
                if (h.distance < minDist) { minDist = h.distance; bestWall = h; found = true; }
            }
            return found;
        }

        void MoveToward(Vector3 targetPos, float spd, float dt)
        {
            Vector3 to = targetPos - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d < 0.05f || spd <= 0.01f) return;
            Vector3 dir = to / d;
            float step = Mathf.Min(d, spd * dt);

            // Full-body CapsuleCast wall obstacle slide (ZERO corner/shoulder clipping into Konoha houses!)
            if (HitsStaticWallCapsule(dir, step + 0.14f, out RaycastHit wHit))
            {
                Vector3 slide = Vector3.ProjectOnPlane(dir, new Vector3(wHit.normal.x, 0f, wHit.normal.z).normalized);
                slide.y = 0f;
                if (slide.sqrMagnitude < 0.04f) return;
                dir = slide.normalized;
                step *= 0.65f;
                if (HitsStaticWallCapsule(dir, step + 0.10f, out _)) return;
            }

            Vector3 next = transform.position + dir * step;
            float prevYaw = transform.eulerAngles.y;
            transform.position = SnapGround(next);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-11f * dt));
            _lastFrameSpeed = step / Mathf.Max(0.0001f, dt);
            _lastFrameTurnRate = Mathf.DeltaAngle(prevYaw, transform.eulerAngles.y) / Mathf.Max(0.0001f, dt);
        }

        void FaceTarget(Vector3 pos, float dt)
        {
            Vector3 to = pos - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-12f * dt));
        }

        Vector3 SnapGround(Vector3 pos)
        {
            if (WorldChunkStreamer.Instance != null)
            {
                float gy = WorldChunkStreamer.Instance.SampleGroundHeight(pos, pos.y);
                if (Mathf.Abs(gy - pos.y) < 12f) pos.y = gy + 0.02f;
            }
            else
            {
                // Vertical Slice Konoha cobblestone / plaza / bridge ground grounding (ZERO floating or sinking!)
                float gy = VerticalSliceSpawnAligner.SampleKonohaFloorY(pos.x, pos.z, pos.y, refY: pos.y);
                if (Mathf.Abs(gy - pos.y) < 6f) pos.y = gy + 0.02f;
            }
            return pos;
        }

        void SpawnBossAuraFlash()
        {
            if (AnimeVFXLibrary.Instance != null)
            {
                AnimeVFXLibrary.Instance.PlayHitImpact(transform.position + Vector3.up * 1.15f, AnimeVFXLibrary.FromElement(element), heavy: true);
                return;
            }
            var ring = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = transform.position + Vector3.up * 1.1f;
            ring.transform.localScale = Vector3.one * 3.8f;
            Destroy(ring, 0.35f);
        }

        static Transform GetActivePlayerTransform()
        {
            if (NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.ActiveActor != null)
                return NinjaPlayerController.Instance.ActiveActor;
            if (PartyManager.Instance != null && PartyManager.Instance.ActiveMember != null && PartyManager.Instance.ActiveMember.actorObject != null)
                return PartyManager.Instance.ActiveMember.actorObject.transform;
            return null;
        }
    }
}
