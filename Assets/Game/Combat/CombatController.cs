using System;
using System.Collections;
using System.Collections.Generic;
using NarutoGame.Characters;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VFX;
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
    /// High-Feel Genshin-Style Shinobi Combat Controller:
    ///   - Anticipation -> Active Strike Window -> Impact -> Recovery timing on every attack
    ///   - 0.22s Input Buffer so fast combo chains feel effortless & zero inputs are dropped
    ///   - Responsive Dodge-Cancel during attack recovery so player is NEVER animation-locked
    ///   - Crisp Micro-Hitstop (42-85ms, disabled automatically during 0.25x slow-mo captures)
    ///   - Layered Anime Slash Trails, Elemental Hit Sparks, Miss-Swing Whoosh, & Perfect Dodge/Parry micro slow-mo!
    /// </summary>
    public sealed class CombatController : MonoBehaviour
    {
        public static CombatController Instance { get; private set; }

        public float attackRange = 3.25f;
        public float kunaiRange = 22f;
        public IDamageable LockedTarget { get; private set; }
        public bool IsInCombat => _combatActiveTimer > 0f || LockedTarget != null;

        int _comboStep;
        float _comboResetTimer;
        float _attackCooldown;
        float _kunaiCooldown;
        float _combatActiveTimer;
        bool _inRecoveryCancelWindow;

        // Input Buffer (0.22s window)
        string _bufferedAction = "";
        float _bufferTimer;

        bool _hitstopActive;
        bool _perfectSlowMoActive;

        public event Action<string, Vector3, float, bool> OnHitLanded;    // (reactionLabel, worldPos, dmg, isCrit)
        public event Action<string> OnSkillUsed;                          // skill id for Audio / Quest tracking
        public event Action OnMissSwing;                                  // crisp air whoosh when attack whiffs
        public event Action<bool, Vector3> OnPerfectDodgeOrParry;         // (isParry, worldPos)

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
            if (_combatActiveTimer > 0f) _combatActiveTimer -= dt;
            if (_bufferTimer > 0f)
            {
                _bufferTimer -= dt;
                if (_bufferTimer <= 0f) _bufferedAction = "";
            }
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

            // Dodge-cancel recovery immediately if player presses Dodge (C)
            if (Input.GetKeyDown(KeyCode.C) && _inRecoveryCancelWindow)
            {
                _attackCooldown = 0f;
                _bufferedAction = "";
                _inRecoveryCancelWindow = false;
            }

            // Capture inputs into 0.22s Input Buffer!
            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J)) BufferInput("Light");
            else if (Input.GetKeyDown(KeyCode.K)) BufferInput("Heavy");
            else if (Input.GetKeyDown(KeyCode.E)) BufferInput("Skill");
            else if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.V)) BufferInput("Ultimate");

            // Kunai Throw (R)
            if (Input.GetKeyDown(KeyCode.R) && _kunaiCooldown <= 0f)
                ExecuteKunaiThrow(party.ActiveMember);

            // Execute buffered action immediately when cooldown opens!
            if (!string.IsNullOrEmpty(_bufferedAction) && _attackCooldown <= 0f)
            {
                string act = _bufferedAction;
                _bufferedAction = "";
                _bufferTimer = 0f;
                if (act == "Light") ExecuteLightCombo(party.ActiveMember);
                else if (act == "Heavy") ExecuteHeavyStrike(party.ActiveMember);
                else if (act == "Skill") ExecuteSignatureSkill(party.ActiveMember);
                else if (act == "Ultimate") ExecuteUltimateJutsu(party, party.ActiveMember);
            }
        }

        void BufferInput(string actionKey)
        {
            _bufferedAction = actionKey;
            _bufferTimer = 0.22f;
        }

        public void ExecuteLightCombo(PartyMemberState active)
        {
            if (active == null || active.actorObject == null) return;
            _comboStep = (_comboStep % 3) + 1;
            _comboResetTimer = 1.25f;
            _attackCooldown = _comboStep == 3 ? 0.44f : 0.27f;
            _combatActiveTimer = 7.0f;
            _inRecoveryCancelWindow = false;

            string anim = $"Combo{_comboStep}";
            active.heroController?.PlayAction(anim, 0.05f);
            FaceNearestTargetIfClose(active.actorObject.transform, 5.5f);

            var elem = GetHeroElement(active.characterId);
            float dmgMult = _comboStep == 3 ? 1.40f : (_comboStep == 2 ? 1.02f : 0.88f);
            bool heavyFinisher = (_comboStep == 3);

            StartCoroutine(ResolveStrikePhases(
                active,
                anticipationSec: heavyFinisher ? 0.11f : 0.065f,
                damage: active.attackPower * dmgMult,
                radius: attackRange + (heavyFinisher ? 0.45f : 0f),
                elem: elem,
                heavyStagger: heavyFinisher,
                slashRadius: heavyFinisher ? 2.55f : 1.95f,
                mirrorSlash: _comboStep == 2,
                hitstopSec: heavyFinisher ? 0.062f : 0.038f,
                shakeAmp: heavyFinisher ? 0.14f : 0.06f
            ));

            OnSkillUsed?.Invoke(anim);
        }

        public void ExecuteHeavyStrike(PartyMemberState active)
        {
            if (active == null || active.actorObject == null || active.currentStamina < 20f) return;
            active.currentStamina -= 20f;
            _attackCooldown = 0.56f;
            _combatActiveTimer = 7.0f;
            _inRecoveryCancelWindow = false;

            active.heroController?.PlayAction("Combo3", 0.06f);
            FaceNearestTargetIfClose(active.actorObject.transform, 6.2f);

            StartCoroutine(ResolveStrikePhases(
                active,
                anticipationSec: 0.13f,
                damage: active.attackPower * 1.80f,
                radius: attackRange + 0.85f,
                elem: GetHeroElement(active.characterId),
                heavyStagger: true,
                slashRadius: 2.95f,
                mirrorSlash: false,
                hitstopSec: 0.072f,
                shakeAmp: 0.19f
            ));

            OnSkillUsed?.Invoke("HeavyStrike");
        }

        public void ExecuteKunaiThrow(PartyMemberState active)
        {
            if (active == null || active.actorObject == null) return;
            _kunaiCooldown = 0.52f;
            _combatActiveTimer = 6.0f;
            active.heroController?.PlayAction("KunaiThrow", 0.05f);
            var target = LockedTarget ?? FindBestTarget(active.actorObject.transform.position, kunaiRange);
            if (target != null && target.IsAlive)
            {
                Vector3 dir = (target.TargetTransform.position - active.actorObject.transform.position);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.05f)
                    active.actorObject.transform.rotation = Quaternion.LookRotation(dir.normalized);
                HitTarget(active, target, active.attackPower * 0.68f, ChakraElement.Taijutsu, dir.normalized, false);
            }
            OnSkillUsed?.Invoke("KunaiThrow");
        }

        public bool ExecuteSignatureSkill(PartyMemberState active)
        {
            if (active == null || active.actorObject == null || !active.IsAlive) return false;
            if (active.skillCooldown > 0f || active.currentChakra < 40f) return false;

            active.currentChakra -= 40f;
            active.skillCooldown = 5.5f;
            _attackCooldown = 0.62f;
            _combatActiveTimer = 8.0f;
            _inRecoveryCancelWindow = false;

            string anim = active.characterId == "Sakura" ? "Combo3" : "Rasengan";
            active.heroController?.PlayAction(anim, 0.05f);
            active.signatureVfx?.TriggerPrimarySkill();
            FaceNearestTargetIfClose(active.actorObject.transform, 8.5f);

            float radius = active.characterId == "Sakura" ? 5.8f : 4.4f;
            StartCoroutine(ResolveStrikePhases(
                active,
                anticipationSec: 0.14f,
                damage: active.attackPower * 2.60f,
                radius: radius,
                elem: GetHeroElement(active.characterId),
                heavyStagger: true,
                slashRadius: active.characterId == "Sakura" ? 0f : 3.1f,
                mirrorSlash: false,
                hitstopSec: 0.085f,
                shakeAmp: 0.25f
            ));

            OnSkillUsed?.Invoke($"Skill_{active.characterId}");
            return true;
        }

        public bool ExecuteUltimateJutsu(PartyManager party, PartyMemberState active)
        {
            if (active == null || active.actorObject == null || !active.IsAlive) return false;
            if (active.ultimateCooldown > 0f || active.currentChakra < 85f) return false;

            active.currentChakra -= 85f;
            active.ultimateCooldown = 14.0f;
            _attackCooldown = 0.78f;
            _combatActiveTimer = 9.0f;
            _inRecoveryCancelWindow = false;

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

            NinjaThirdPersonCamera.Instance?.TriggerShake(0.32f, 0.30f);
            NinjaThirdPersonCamera.Instance?.PulseFov(+5.0f, 0.38f);
            OnSkillUsed?.Invoke($"Ultimate_{active.characterId}");
            return true;
        }

        IEnumerator ResolveStrikePhases(PartyMemberState active, float anticipationSec, float damage, float radius,
            ChakraElement elem, bool heavyStagger, float slashRadius, bool mirrorSlash, float hitstopSec, float shakeAmp)
        {
            // Phase 1: Anticipation (clean readable wind-up!)
            if (anticipationSec > 0f)
                yield return new WaitForSeconds(anticipationSec);

            if (active == null || active.actorObject == null) yield break;

            // Phase 2: Active Strike — crisp anime slash ribbon arc!
            var theme = AnimeVFXLibrary.FromElement(elem);
            if (slashRadius > 0.1f && AnimeVFXLibrary.Instance != null)
            {
                Transform tf = active.actorObject.transform;
                Vector3 slashPos = tf.position + Vector3.up * 1.05f + tf.forward * 0.65f;
                AnimeVFXLibrary.Instance.PlaySlashArc(slashPos, tf.rotation, slashRadius, theme, mirrorSlash);
            }

            // Phase 3: Impact — hit check, sparks, micro-hitstop, shake, rumble (or air whoosh on miss!)
            int hitCount = DealAreaDamage(active, damage, radius, elem, heavyStagger);
            if (hitCount > 0)
            {
                NinjaThirdPersonCamera.Instance?.TriggerShake(shakeAmp, heavyStagger ? 0.20f : 0.12f);
                NinjaThirdPersonCamera.Instance?.TriggerRumble(heavyStagger ? 0.55f : 0.22f, heavyStagger ? 0.72f : 0.30f, 0.14f);
                TriggerMicroHitstop(hitstopSec);
            }
            else
            {
                OnMissSwing?.Invoke();
            }

            // Phase 4: Recovery Cancel Window (player can smoothly dodge-cancel out!)
            _inRecoveryCancelWindow = true;
            yield return new WaitForSeconds(0.18f);
            _inRecoveryCancelWindow = false;
        }

        public void TriggerPerfectDefenseFeedback(bool isParry, Vector3 worldPos)
        {
            AnimeVFXLibrary.Instance?.PlayParrySpark(worldPos, perfect: true);
            NinjaThirdPersonCamera.Instance?.TriggerShake(isParry ? 0.22f : 0.10f, 0.18f);
            NinjaThirdPersonCamera.Instance?.PulseFov(isParry ? -3.2f : +4.2f, 0.28f);
            NinjaThirdPersonCamera.Instance?.TriggerRumble(0.45f, 0.80f, 0.16f);
            OnPerfectDodgeOrParry?.Invoke(isParry, worldPos);
            TriggerPerfectSlowMo(0.16f, 0.28f);
        }

        void TriggerMicroHitstop(float realSeconds)
        {
            // NEVER interfere with 0.25x slow-mo captures or paused menus!
            if (_hitstopActive || _perfectSlowMoActive || Time.timeScale < 0.75f || realSeconds <= 0.005f) return;
            StartCoroutine(HitstopRoutine(realSeconds));
        }

        IEnumerator HitstopRoutine(float realSeconds)
        {
            _hitstopActive = true;
            float prevScale = Time.timeScale;
            Time.timeScale = 0.06f;
            yield return new WaitForSecondsRealtime(realSeconds);
            if (Time.timeScale < 0.2f) Time.timeScale = prevScale;
            _hitstopActive = false;
        }

        void TriggerPerfectSlowMo(float realSeconds, float slowScale)
        {
            if (_perfectSlowMoActive || Time.timeScale < 0.75f) return;
            StartCoroutine(PerfectSlowMoRoutine(realSeconds, slowScale));
        }

        IEnumerator PerfectSlowMoRoutine(float realSeconds, float slowScale)
        {
            _perfectSlowMoActive = true;
            float prev = Time.timeScale;
            Time.timeScale = slowScale;
            yield return new WaitForSecondsRealtime(realSeconds);
            if (Time.timeScale < 0.6f) Time.timeScale = prev;
            _perfectSlowMoActive = false;
        }

        int DealAreaDamage(PartyMemberState active, float baseDamage, float radius, ChakraElement elem, bool heavyStagger)
        {
            int hits = 0;
            Vector3 origin = active.actorObject.transform.position + active.actorObject.transform.forward * 1.25f;
            for (int i = _registeredTargets.Count - 1; i >= 0; i--)
            {
                var t = _registeredTargets[i];
                if (t == null || !t.IsAlive || t.TargetTransform == null) continue;
                float dist = Vector3.Distance(origin, t.TargetTransform.position);
                if (dist <= radius)
                {
                    Vector3 dir = (t.TargetTransform.position - active.actorObject.transform.position).normalized;
                    HitTarget(active, t, baseDamage, elem, dir, heavyStagger);
                    hits++;
                }
            }
            return hits;
        }

        void HitTarget(PartyMemberState active, IDamageable target, float rawDamage, ChakraElement elem, Vector3 dir, bool heavyStagger)
        {
            var (mult, reactLabel, bonusStun) = ElementalReactionSystem.Evaluate(target.ActiveElementAura, elem);
            bool isCrit = UnityEngine.Random.value < 0.22f;
            float finalDmg = rawDamage * mult * (isCrit ? 1.45f : 1.0f);

            target.ApplyHit(finalDmg, elem, dir, heavyStagger || bonusStun);
            Vector3 hitPos = target.TargetTransform.position + Vector3.up * 1.18f - dir * 0.25f;
            AnimeVFXLibrary.Instance?.PlayHitImpact(hitPos, AnimeVFXLibrary.FromElement(elem), heavy: heavyStagger || isCrit);
            OnHitLanded?.Invoke(reactLabel, target.TargetTransform.position + Vector3.up * 1.72f, finalDmg, isCrit);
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
