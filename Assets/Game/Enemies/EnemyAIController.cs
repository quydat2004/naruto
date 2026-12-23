using System;
using System.Collections;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Party;
using NarutoGame.Player;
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
        public ChakraElement ActiveElementAura { get; private set; }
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
        float _recoilTimer;
        Vector3 _recoilAxis;
        float _recoilStrength;
        bool _telegraphRunning;
        Animator _animator;
        float _difficultyMult = 1.0f;

        public static float GlobalDifficultyMultiplier = 1.0f; // Easy=0.75, Normal=1.0, Hard=1.45

        void Awake()
        {
            _homePos = transform.position;
            _patrolPoint = _homePos;
            _animator = GetComponentInChildren<Animator>();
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
            CombatController.Instance?.UnregisterTarget(this);
        }

        void Update()
        {
            if (!IsAlive) return;

            CombatController.Instance?.RegisterTarget(this);

            float dt = Time.deltaTime;
            if (_attackTimer > 0f) _attackTimer -= dt;
            if (_specialTimer > 0f) _specialTimer -= dt;
            if (_auraTimer > 0f) _auraTimer -= dt;

            // Smooth physical directional hit-recoil tilt & upright spring recovery!
            if (_recoilTimer > 0f)
            {
                _recoilTimer -= dt;
                float u = Mathf.Clamp01(_recoilTimer / 0.24f);
                float deg = Mathf.Sin(u * Mathf.PI) * _recoilStrength;
                Vector3 e = transform.eulerAngles;
                transform.rotation = Quaternion.Euler(0f, e.y, 0f) * Quaternion.AngleAxis(deg, _recoilAxis);
            }
            else
            {
                Vector3 e = transform.eulerAngles;
                if (Mathf.Abs(Mathf.DeltaAngle(e.x, 0f)) > 0.5f || Mathf.Abs(Mathf.DeltaAngle(e.z, 0f)) > 0.5f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, e.y, 0f), dt * 14f);
            }

            if (_staggerTimer > 0f)
            {
                _staggerTimer -= dt;
                aiState = EnemyAIState.Staggered;
                return;
            }

            Transform player = GetActivePlayerTransform();
            if (player == null) return;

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
            else if (distToPlayer <= detectRange || currentHp < maxHp * 0.99f)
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
        }

        void ExecuteAttack(Transform player)
        {
            _attackTimer = tier == EnemyTier.StoryBoss ? 1.35f : 1.75f;
            AnimeVFXLibrary.Instance?.PlaySlashArc(transform.position + Vector3.up * 1.0f + transform.forward * 0.5f,
                transform.rotation, 1.8f, AnimeVFXLibrary.FromElement(element), false);
            DeliverDamageToPlayer(attackPower);
        }

        IEnumerator ExecuteTelegraphedBossJutsu(Transform player)
        {
            _telegraphRunning = true;
            _specialTimer = IsEnragedPhase2 ? 6.5f : 9.5f;
            float aoeRadius = 8.6f;

            // Crystal-clear Crimson Danger Zone ring for 0.85s so player reads exact hitbox & dodge timing!
            AnimeVFXLibrary.Instance?.PlayBossDangerTelegraph(transform.position, aoeRadius, 0.85f);
            yield return new WaitForSeconds(0.85f);

            _telegraphRunning = false;
            if (!IsAlive) yield break;

            SpawnBossAuraFlash();
            if (player != null && Vector3.Distance(transform.position, player.position) < aoeRadius)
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
                    bool perfectParry = (Time.time - pc.LastParryTime) <= 0.35f;
                    if (perfectParry)
                    {
                        _staggerTimer = 1.25f;
                        CombatController.Instance?.TriggerPerfectDefenseFeedback(isParry: true, pc.ActiveActor.position + Vector3.up * 1.2f);
                        ApplyHit(attackPower * 0.75f, ChakraElement.Taijutsu, -transform.forward, true);
                        return;
                    }
                    AnimeVFXLibrary.Instance?.PlayParrySpark(pc.ActiveActor.position + Vector3.up * 1.15f, perfect: false);
                    rawDmg *= 0.25f;
                }
            }

            PartyManager.Instance?.ApplyDamageToActive(rawDmg);
        }

        public void TakeDamage(float dmg)
        {
            ApplyHit(dmg, ChakraElement.Taijutsu, Vector3.zero, false);
        }

        public void ApplyHit(float rawDamage, ChakraElement attackElement, Vector3 hitDirection, bool heavyStagger)
        {
            if (!IsAlive) return;
            currentHp = Mathf.Max(0f, currentHp - Mathf.Max(4f, rawDamage));
            ActiveElementAura = attackElement;
            _auraTimer = 6.0f;

            // Directional impact recoil (tilts away from strike direction so hits feel genuinely weighty!)
            Vector3 localHit = transform.InverseTransformDirection(hitDirection.sqrMagnitude > 0.01f ? hitDirection.normalized : -transform.forward);
            _recoilAxis = Vector3.Cross(Vector3.up, localHit).normalized;
            if (_recoilAxis.sqrMagnitude < 0.01f) _recoilAxis = Vector3.right;
            _recoilStrength = heavyStagger ? 22f : 11f;
            _recoilTimer = 0.24f;

            if (heavyStagger && tier != EnemyTier.StoryBoss)
                _staggerTimer = 0.55f;
            else if (heavyStagger)
                _staggerTimer = 0.22f;

            if (hitDirection.sqrMagnitude > 0.01f)
            {
                Vector3 kb = new Vector3(hitDirection.x, 0f, hitDirection.z).normalized * (heavyStagger ? 0.58f : 0.20f);
                transform.position = SnapGround(transform.position + kb);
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
            CombatController.Instance?.UnregisterTarget(this);
            AnimeVFXLibrary.Instance?.PlayKageBunshinSmoke(transform.position + Vector3.up * 0.9f);
            OnAnyEnemyDefeated?.Invoke(this);
            Destroy(gameObject, 1.0f);
        }

        void MoveToward(Vector3 targetPos, float spd, float dt)
        {
            Vector3 to = targetPos - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d < 0.05f) return;
            Vector3 dir = to / d;
            Vector3 next = transform.position + dir * (spd * dt);
            transform.position = SnapGround(next);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 10f));
        }

        void FaceTarget(Vector3 pos, float dt)
        {
            Vector3 to = pos - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), Mathf.Clamp01(dt * 12f));
        }

        Vector3 SnapGround(Vector3 pos)
        {
            if (WorldChunkStreamer.Instance != null)
            {
                float gy = WorldChunkStreamer.Instance.SampleGroundHeight(pos, pos.y);
                if (Mathf.Abs(gy - pos.y) < 12f) pos.y = gy + 0.04f;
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
