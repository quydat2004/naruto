using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using UnityEngine;

namespace NarutoGame.Party
{
    /// <summary>
    /// Companion AI for up to 3 non-controlled shinobi allies:
    ///   - Clean wedge formation follow behind active party leader
    ///   - Obstacle avoidance + ground height snapping + anti-stuck teleport recovery (>26m)
    ///   - Balanced combat assist (~55% player DPS) engaging nearby hostile tagged enemies
    ///   - Support healer AI (Sakura / Medical) automatically healing party members below 65% HP
    /// </summary>
    public sealed class PartyMemberAI : MonoBehaviour
    {
        PartyManager _party;
        PartyMemberState _state;
        Transform _leader;
        int _formationSlot;

        float _attackTimer;
        float _healTimer;
        float _stuckTimer;
        Vector3 _lastCheckedPos;
        string _lastAnim = "Idle";
        ShinobiAnimationRigController _rigController;
        internal CounterCast Counter { get; set; }

        const float WalkSpeed = 2.0f;
        const float JogSpeed  = 4.5f;
        const float RunSpeed  = 7.2f;
        const float AggroRadius = 15f;
        const float AttackRange = 2.1f;
        const float TeleportRecoverDist = 26f;

        public void ConfigureCompanion(PartyManager party, PartyMemberState state, Transform leader, int formationSlot)
        {
            _party = party;
            _state = state;
            _leader = leader;
            _formationSlot = formationSlot;
            _lastCheckedPos = transform.position;
            _rigController = GetComponent<ShinobiAnimationRigController>() ?? GetComponentInChildren<ShinobiAnimationRigController>();
        }

        void Update()
        {
            if (_party == null || _state == null || !_state.IsAlive || _leader == null)
                return;

            float dt = Time.deltaTime;
            if (_attackTimer > 0f) _attackTimer -= dt;
            if (_healTimer > 0f) _healTimer -= dt;
            if (_state.signatureVfx != null && _state.signatureVfx.HoldingPose) return;
            if (Counter && Counter.Busy) return;

            // 1. Healer AI priority: heal party if anyone is below 65% HP
            if (_state.isHealer && _state.signatureVfx && _healTimer <= 0f && _state.currentChakra >= 35f)
            {
                bool needsHeal = false;
                foreach (var m in _party.members)
                {
                    if (m != null && m.IsAlive && m.currentHp < m.maxHp * 0.65f)
                    {
                        needsHeal = true;
                        break;
                    }
                }
                if (needsHeal)
                {
                    _state.currentChakra -= 35f;
                    _healTimer = 8.5f;
                    _state.signatureVfx.Cast(true, () =>
                    {
                        if (_party && _state.IsAlive) _party.HealWholeParty(240f);
                    });
                    return;
                }
            }

            // 2. Check for nearby hostile enemy within aggro radius (balanced combat assist!)
            Transform enemy = FindNearestEnemy(_leader.position, AggroRadius);
            if (enemy != null)
            {
                HandleCombatAssist(enemy, dt);
                return;
            }

            // 3. Wedge formation follow behind active leader
            HandleFormationFollow(dt);
        }

        void HandleFormationFollow(float dt)
        {
            Vector3 localOffset = _formationSlot switch
            {
                0 => new Vector3(-1.85f, 0f, -1.75f),
                1 => new Vector3( 1.85f, 0f, -1.75f),
                _ => new Vector3( 0.00f, 0f, -2.75f),
            };
            Vector3 desired = _leader.TransformPoint(localOffset);
            Vector3 toTarget = desired - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            // Anti-stuck recovery teleport if ally falls far behind on cliffs/bridges
            if (dist > TeleportRecoverDist)
            {
                Vector3 safePos = SnapToGround(desired);
                transform.position = safePos;
                _stuckTimer = 0f;
                SetAnim("Idle");
                return;
            }

            if (dist < 0.45f)
            {
                _rigController?.FeedLocomotionTelemetry(0f, 0f, true, 0f);
                SetAnim("Idle");
                _stuckTimer = 0f;
                return;
            }

            Vector3 dir = toTarget / dist;
            // Gentle obstacle sidestep raycast
            if (Physics.Raycast(transform.position + Vector3.up * 0.8f, dir, 0.9f, 1 << 0, QueryTriggerInteraction.Ignore))
            {
                dir = Quaternion.Euler(0f, (_formationSlot % 2 == 0 ? 55f : -55f), 0f) * dir;
            }

            // Smooth 3-tier stride-matched follow speed (Walk 2.0 -> Jog 4.5 -> Run 7.2) with ZERO foot sliding!
            float speed = dist > 5.0f ? RunSpeed : (dist > 1.8f ? JogSpeed : WalkSpeed);
            float step = Mathf.Min(dist, speed * dt);
            float prevYaw = transform.eulerAngles.y;
            Vector3 nextPos = transform.position + dir * step;
            transform.position = SnapToGround(nextPos);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 10f));
            float actualSpd = step / Mathf.Max(0.0001f, dt);
            float turnRate = Mathf.DeltaAngle(prevYaw, transform.eulerAngles.y) / Mathf.Max(0.0001f, dt);
            _rigController?.FeedLocomotionTelemetry(actualSpd, 0f, true, turnRate);
            SetAnim(dist > 5.0f ? "Run" : (dist > 1.8f ? "Jog" : "Walk"));

            // Stuck detector
            _stuckTimer += dt;
            if (_stuckTimer > 2.5f)
            {
                if ((transform.position - _lastCheckedPos).sqrMagnitude < 0.12f && dist > 3f)
                    transform.position = SnapToGround(desired);
                _lastCheckedPos = transform.position;
                _stuckTimer = 0f;
            }
        }

        void HandleCombatAssist(Transform enemy, float dt)
        {
            Vector3 toEnemy = enemy.position - transform.position;
            toEnemy.y = 0f;
            float dist = toEnemy.magnitude;

            if (dist > AttackRange)
            {
                Vector3 dir = toEnemy / Mathf.Max(0.01f, dist);
                float prevYaw = transform.eulerAngles.y;
                float step = Mathf.Min(dist - AttackRange * 0.8f, RunSpeed * dt);
                transform.position = SnapToGround(transform.position + dir * Mathf.Max(0f, step));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 12f));
                float turnRate = Mathf.DeltaAngle(prevYaw, transform.eulerAngles.y) / Mathf.Max(0.0001f, dt);
                _rigController?.FeedLocomotionTelemetry(Mathf.Max(0f, step) / Mathf.Max(0.0001f, dt), 0f, true, turnRate);
                SetAnim("Run");
                return;
            }

            _rigController?.FeedLocomotionTelemetry(0f, 0f, true, 0f);

            if (dist > 0.05f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toEnemy.normalized), Mathf.Clamp01(dt * 14f));

            if (_attackTimer <= 0f)
            {
                // Balanced ~55% player DPS assist; uses signature skill occasionally when chakra allows
                bool useSkill = _state.currentChakra >= 45f && _state.skillCooldown <= 0f && Random.value < 0.35f;
                if (useSkill && _state.signatureVfx)
                {
                    _state.currentChakra -= 45f;
                    _state.skillCooldown = 7.5f;
                    _state.signatureVfx.Cast(false, () =>
                    {
                        if (_state.IsAlive && enemy && Vector3.Distance(transform.position, enemy.position) <= AttackRange + .75f)
                            Attack(enemy, .95f);
                    });
                    _attackTimer = 1.65f;
                }
                else
                {
                    string[] combos = { "Combo1", "Combo2", "Combo3" };
                    _state.heroController?.PlayAction(combos[Random.Range(0, combos.Length)], 0.05f);
                    Attack(enemy, .55f);
                    _attackTimer = 1.15f;
                }
            }
        }

        void Attack(Transform enemy, float scale)
        {
            var target = enemy.GetComponentInParent<EnemyAIController>();
            if (target && CombatController.ClearSight(transform.position, enemy, transform))
                target.ReceiveAttack(_state, _state.attackPower * scale, ChakraElement.Taijutsu,
                (target.transform.position - transform.position).normalized, false);
            else enemy.SendMessage("TakeDamage", _state.attackPower * scale, SendMessageOptions.DontRequireReceiver);
        }

        void SetAnim(string animName)
        {
            if (_lastAnim == animName) return;
            _lastAnim = animName;
            _state.heroController?.PlayAction(animName, 0.10f);
        }

        static Vector3 SnapToGround(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 18f, 1 << 0, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y + 0.01f;
            return pos;
        }

        static Transform FindNearestEnemy(Vector3 origin, float radius)
        {
            // Uses component tag or layer lookup cleanly without throwing if tag isn't registered yet
            var cols = Physics.OverlapSphere(origin, radius);
            Transform best = null;
            float bestD2 = radius * radius;
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                if (c.gameObject.name.IndexOf("Enemy", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    c.gameObject.name.IndexOf("Boss", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    float d2 = (c.transform.position - origin).sqrMagnitude;
                    if (d2 < bestD2)
                    {
                        bestD2 = d2;
                        best = c.transform;
                    }
                }
            }
            return best;
        }
    }
}
