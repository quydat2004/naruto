using System;
using System.Collections.Generic;
using NarutoGame.Characters;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.Player;
using UnityEngine;

namespace NarutoGame.Combat
{
    public interface IDamageable
    {
        Transform TargetTransform { get; }
        string DisplayName { get; }
        float CurrentHp { get; }
        float MaxHp { get; }
        bool IsAlive { get; }
        ChakraElement ActiveElementAura { get; }
        void ApplyHit(float rawDamage, ChakraElement attackElement, Vector3 hitDirection, bool heavyStagger);
    }

    public static class ElementalReactionSystem
    {
        /// <summary>
        /// Computes anime elemental reactions when an attack hits a target carrying an elemental aura.
        /// </summary>
        public static (float multiplier, string reactionNameVi, bool bonusStun) Evaluate(ChakraElement aura, ChakraElement incoming)
        {
            if ((aura == ChakraElement.Wind && incoming == ChakraElement.Fire) ||
                (aura == ChakraElement.Fire && incoming == ChakraElement.Wind))
                return (1.45f, "HỎA PHONG BỘC PHÁ!", false);

            if ((aura == ChakraElement.Lightning && incoming == ChakraElement.Water) ||
                (aura == ChakraElement.Water && incoming == ChakraElement.Lightning))
                return (1.40f, "LÔI THỦY CẢM ĐIỆN!", true);

            if ((aura == ChakraElement.Earth && incoming == ChakraElement.Fire) ||
                (aura == ChakraElement.Fire && incoming == ChakraElement.Earth))
                return (1.35f, "DUNG NHAM PHÁ GIÁP!", true);

            if ((aura == ChakraElement.Wind && incoming == ChakraElement.Lightning) ||
                (aura == ChakraElement.Lightning && incoming == ChakraElement.Wind))
                return (1.35f, "BÃO LÔI TRẢM!", false);

            return (1.0f, "", false);
        }
    }

    /// <summary>
    /// Gate 5 Shinobi Combat Controller:
    ///   - LMB: 3-hit light combo (Combo1 -> Combo2 -> Combo3)
    ///   - RMB: Heavy Guard-Breaker strike
    ///   - R: Kunai / Shuriken ranged throw
    ///   - E: Character Signature Jutsu (Rasengan / Chidori / Cherry Blossom Impact / Raikiri)
    ///   - X / V: Ultimate Jutsu (Shadow Clone / Chidori Stream / Mystical Palm Team Heal / Kamui)
    ///   - Q: Soft Target Lock-on
    ///   - Integrated with Elemental Reactions, Parry Counter, Camera Shake, and Progression Stats!
    /// </summary>
    public sealed class CombatController : MonoBehaviour
    {
        public static CombatController Instance { get; private set; }

        public float attackRange = 3.2f;
        public float kunaiRange = 22f;
        public IDamageable LockedTarget { get; private set; }

        int _comboStep;
        float _comboResetTimer;
        float _attackCooldown;
        float _kunaiCooldown;

        public event Action<string, Vector3, float, bool> OnHitLanded; // (reactionLabel, worldPos, dmg, isCrit)
        public event Action<string> OnSkillUsed; // skill id for Audio / Quest tracking!

        readonly List<IDamageable> _registeredTargets = new List<IDamageable>();

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void RegisterTarget(IDamageable t)
        {
            if (t != null && !_registeredTargets.Contains(t))
                _registeredTargets.Add(t);
        }

        public void UnregisterTarget(IDamageable t)
        {
            _registeredTargets.Remove(t);
            if (LockedTarget == t) ClearLockOn();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_attackCooldown > 0f) _attackCooldown -= dt;
            if (_kunaiCooldown > 0f) _kunaiCooldown -= dt;
            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= dt;
                if (_comboResetTimer <= 0f) _comboStep = 0;
            }

            if (LockedTarget != null && (!LockedTarget.IsAlive || LockedTarget.TargetTransform == null))
                ClearLockOn();

            bool uiBlocked = (WorldMapAndMinimapUI.Instance != null && WorldMapAndMinimapUI.Instance.IsWorldMapOpen)
                          || (NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.inputLocked);
            if (uiBlocked) return;

            var party = PartyManager.Instance;
            if (party == null || party.ActiveMember == null || !party.ActiveMember.IsAlive) return;

            // Lock-on toggle (Q or Middle Mouse)
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetMouseButtonDown(2))
                ToggleLockOn(party.ActiveMember.actorObject.transform.position);

            // Light 3-hit Combo (LMB / J)
            if ((Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J)) && _attackCooldown <= 0f)
                ExecuteLightCombo(party.ActiveMember);

            // Heavy Attack (K)
            if (Input.GetKeyDown(KeyCode.K) && _attackCooldown <= 0f)
                ExecuteHeavyStrike(party.ActiveMember);

            // Kunai Throw (R)
            if (Input.GetKeyDown(KeyCode.R) && _kunaiCooldown <= 0f)
                ExecuteKunaiThrow(party.ActiveMember);

            // Signature Skill (E)
            if (Input.GetKeyDown(KeyCode.E))
                ExecuteSignatureSkill(party.ActiveMember);

            // Ultimate Jutsu (X or V)
            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.V))
                ExecuteUltimateJutsu(party, party.ActiveMember);
        }

        public void ExecuteLightCombo(PartyMemberState active)
        {
            _comboStep = (_comboStep % 3) + 1;
            _comboResetTimer = 1.15f;
            _attackCooldown = _comboStep == 3 ? 0.42f : 0.28f;

            string anim = $"Combo{_comboStep}";
            active.heroController?.PlayAction(anim, 0.05f);
            FaceNearestTargetIfClose(active.actorObject.transform, 5.5f);

            float dmgMult = _comboStep == 3 ? 1.35f : 0.90f;
            DealAreaDamage(active, active.attackPower * dmgMult, attackRange, GetHeroElement(active.characterId), heavyStagger: _comboStep == 3);
            OnSkillUsed?.Invoke(anim);
        }

        public void ExecuteHeavyStrike(PartyMemberState active)
        {
            if (active.currentStamina < 20f) return;
            active.currentStamina -= 20f;
            _attackCooldown = 0.58f;
            active.heroController?.PlayAction("Combo3", 0.06f);
            FaceNearestTargetIfClose(active.actorObject.transform, 6.0f);

            DealAreaDamage(active, active.attackPower * 1.75f, attackRange + 0.8f, GetHeroElement(active.characterId), heavyStagger: true);
            NinjaThirdPersonCamera.Instance?.TriggerShake(0.18f, 0.16f);
            OnSkillUsed?.Invoke("HeavyStrike");
        }

        public void ExecuteKunaiThrow(PartyMemberState active)
        {
            _kunaiCooldown = 0.55f;
            active.heroController?.PlayAction("KunaiThrow", 0.05f);
            var target = LockedTarget ?? FindBestTarget(active.actorObject.transform.position, kunaiRange);
            if (target != null && target.IsAlive)
            {
                Vector3 dir = (target.TargetTransform.position - active.actorObject.transform.position);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.05f)
                    active.actorObject.transform.rotation = Quaternion.LookRotation(dir.normalized);
                HitTarget(active, target, active.attackPower * 0.65f, ChakraElement.Taijutsu, dir.normalized, false);
            }
            OnSkillUsed?.Invoke("KunaiThrow");
        }

        public bool ExecuteSignatureSkill(PartyMemberState active)
        {
            if (active == null || !active.IsAlive) return false;
            if (active.skillCooldown > 0f || active.currentChakra < 40f) return false;

            active.currentChakra -= 40f;
            active.skillCooldown = 5.5f;
            _attackCooldown = 0.62f;

            string anim = active.characterId == "Sakura" ? "Combo3" : "Rasengan";
            active.heroController?.PlayAction(anim, 0.05f);
            active.signatureVfx?.TriggerPrimarySkill();
            FaceNearestTargetIfClose(active.actorObject.transform, 8.0f);

            float radius = active.characterId == "Sakura" ? 5.6f : 4.2f;
            DealAreaDamage(active, active.attackPower * 2.55f, radius, GetHeroElement(active.characterId), heavyStagger: true);
            NinjaThirdPersonCamera.Instance?.TriggerShake(0.26f, 0.25f);
            OnSkillUsed?.Invoke($"Skill_{active.characterId}");
            return true;
        }

        public bool ExecuteUltimateJutsu(PartyManager party, PartyMemberState active)
        {
            if (active == null || !active.IsAlive) return false;
            if (active.ultimateCooldown > 0f || active.currentChakra < 85f) return false;

            active.currentChakra -= 85f;
            active.ultimateCooldown = 14.0f;
            _attackCooldown = 0.78f;

            active.heroController?.PlayAction("ShadowClone", 0.06f);
            active.signatureVfx?.TriggerSecondarySkill();

            if (active.isHealer || active.characterId == "Sakura")
            {
                party?.HealWholeParty(active.maxHp * 0.45f);
                DealAreaDamage(active, active.attackPower * 1.45f, 6.0f, ChakraElement.Medical, heavyStagger: true);
            }
            else
            {
                FaceNearestTargetIfClose(active.actorObject.transform, 10.0f);
                DealAreaDamage(active, active.attackPower * 3.85f, 7.2f, GetHeroElement(active.characterId), heavyStagger: true);
            }

            NinjaThirdPersonCamera.Instance?.TriggerShake(0.38f, 0.35f);
            OnSkillUsed?.Invoke($"Ultimate_{active.characterId}");
            return true;
        }

        void DealAreaDamage(PartyMemberState active, float baseDamage, float radius, ChakraElement elem, bool heavyStagger)
        {
            Vector3 origin = active.actorObject.transform.position + active.actorObject.transform.forward * 1.2f;
            for (int i = _registeredTargets.Count - 1; i >= 0; i--)
            {
                var t = _registeredTargets[i];
                if (t == null || !t.IsAlive || t.TargetTransform == null) continue;
                float dist = Vector3.Distance(origin, t.TargetTransform.position);
                if (dist <= radius)
                {
                    Vector3 dir = (t.TargetTransform.position - active.actorObject.transform.position).normalized;
                    HitTarget(active, t, baseDamage, elem, dir, heavyStagger);
                }
            }
        }

        void HitTarget(PartyMemberState active, IDamageable target, float rawDamage, ChakraElement elem, Vector3 dir, bool heavyStagger)
        {
            var (mult, reactLabel, bonusStun) = ElementalReactionSystem.Evaluate(target.ActiveElementAura, elem);
            bool isCrit = UnityEngine.Random.value < 0.20f;
            float finalDmg = rawDamage * mult * (isCrit ? 1.45f : 1.0f);

            target.ApplyHit(finalDmg, elem, dir, heavyStagger || bonusStun);
            OnHitLanded?.Invoke(reactLabel, target.TargetTransform.position + Vector3.up * 1.6f, finalDmg, isCrit);
        }

        public void ToggleLockOn(Vector3 origin)
        {
            if (LockedTarget != null)
            {
                ClearLockOn();
                return;
            }
            LockedTarget = FindBestTarget(origin, 24f);
            if (NinjaThirdPersonCamera.Instance != null)
                NinjaThirdPersonCamera.Instance.lockOnTarget = LockedTarget?.TargetTransform;
        }

        public void ClearLockOn()
        {
            LockedTarget = null;
            if (NinjaThirdPersonCamera.Instance != null)
                NinjaThirdPersonCamera.Instance.lockOnTarget = null;
        }

        IDamageable FindBestTarget(Vector3 origin, float maxDist)
        {
            IDamageable best = null;
            float bestD2 = maxDist * maxDist;
            for (int i = 0; i < _registeredTargets.Count; i++)
            {
                var t = _registeredTargets[i];
                if (t == null || !t.IsAlive || t.TargetTransform == null) continue;
                float d2 = (t.TargetTransform.position - origin).sqrMagnitude;
                if (d2 < bestD2) { bestD2 = d2; best = t; }
            }
            return best;
        }

        void FaceNearestTargetIfClose(Transform actor, float dist)
        {
            var t = LockedTarget ?? FindBestTarget(actor.position, dist);
            if (t == null || t.TargetTransform == null) return;
            Vector3 d = t.TargetTransform.position - actor.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.04f)
                actor.rotation = Quaternion.LookRotation(d.normalized);
        }

        static ChakraElement GetHeroElement(string charId)
        {
            return charId switch
            {
                "Naruto" => ChakraElement.Wind,
                "Sasuke" => ChakraElement.Lightning,
                "Kakashi" => ChakraElement.Lightning,
                "Sakura" => ChakraElement.Medical,
                "Itachi" => ChakraElement.Fire,
                "Gaara" => ChakraElement.Earth,
                _ => ChakraElement.Wind
            };
        }
    }
}
