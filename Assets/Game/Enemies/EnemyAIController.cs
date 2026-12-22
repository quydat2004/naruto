using System;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Party;
using NarutoGame.Player;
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
    /// Gate 5 Enemy & Multi-Phase Story Boss AI Controller:
    ///   - Patrol -> Detect -> Chase -> Attack / Signature Boss AoE -> Evade -> Defeat
    ///   - Integrates with CombatController (IDamageable + Elemental Aura) & PartyMemberAI (TakeDamage)
    ///   - Scales cleanly with game Difficulty (Easy / Normal / Hard)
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

            // Ensure registration even if CombatController woke up later
            CombatController.Instance?.RegisterTarget(this);

            float dt = Time.deltaTime;
            if (_attackTimer > 0f) _attackTimer -= dt;
            if (_specialTimer > 0f) _specialTimer -= dt;
            if (_auraTimer > 0f) _auraTimer -= dt;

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

            // Retreat to home if leash exceeded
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

                // Boss or Elite ranged/special jutsu burst
                if ((tier == EnemyTier.StoryBoss || tier == EnemyTier.EliteJonin) && distToPlayer < 13f && _specialTimer <= 0f)
                {
                    ExecuteSpecialBossJutsu(player);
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
            DeliverDamageToPlayer(attackPower);
        }

        void ExecuteSpecialBossJutsu(Transform player)
        {
            _specialTimer = IsEnragedPhase2 ? 6.5f : 9.5f;
            SpawnBossAuraFlash();
            if (Vector3.Distance(transform.position, player.position) < 9.0f)
                DeliverDamageToPlayer(attackPower * 1.65f);
        }

        void DeliverDamageToPlayer(float rawDmg)
        {
            var pc = NinjaPlayerController.Instance;
            if (pc != null)
            {
                if (pc.IsInvulnerable)
                {
                    // Perfect Dodge! Reward player with bonus chakra!
                    var active = PartyManager.Instance?.ActiveMember;
                    if (active != null) active.currentChakra = Mathf.Min(active.maxChakra, active.currentChakra + 25f);
                    return;
                }
                if (pc.IsGuarding)
                {
                    bool perfectParry = (Time.time - pc.LastParryTime) <= 0.35f;
                    if (perfectParry)
                    {
                        // Parry reflects stagger onto attacker!
                        _staggerTimer = 1.2f;
                        ApplyHit(attackPower * 0.7f, ChakraElement.Taijutsu, -transform.forward, true);
                        return;
                    }
                    rawDmg *= 0.25f;
                }
            }

            PartyManager.Instance?.ApplyDamageToActive(rawDmg);
        }

        // Legacy SendMessage hook for PartyMemberAI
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

            if (heavyStagger && tier != EnemyTier.StoryBoss)
                _staggerTimer = 0.55f;
            else if (heavyStagger)
                _staggerTimer = 0.22f;

            if (hitDirection.sqrMagnitude > 0.01f)
            {
                Vector3 kb = new Vector3(hitDirection.x, 0f, hitDirection.z).normalized * (heavyStagger ? 0.55f : 0.18f);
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
            OnAnyEnemyDefeated?.Invoke(this);
            // Smoothly deactivate defeated enemy body after short delay
            Destroy(gameObject, 1.2f);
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
            var ring = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = transform.position + Vector3.up * 1.1f;
            ring.transform.localScale = Vector3.one * 3.8f;
            var mr = ring.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (WorldChunkStreamer.Instance != null && WorldChunkStreamer.Instance.landmarkGlowMaterial != null)
                mr.sharedMaterial = WorldChunkStreamer.Instance.landmarkGlowMaterial;
            Destroy(ring, 0.45f);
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
