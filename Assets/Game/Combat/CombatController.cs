using System;
using System.Collections;
using System.Collections.Generic;
using NarutoGame.Animation;
using NarutoGame.Characters;
using NarutoGame.Enemies;
using NarutoGame.Map;
using NarutoGame.NPC;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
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
        public const float CounterWindow = 1.15f;
        public const float KunaiDelay = .52f, SkillDelay = 5.5f, UltimateDelay = 14f;
        public float KunaiCooldown => Mathf.Max(0, _kunaiCooldown);
        float _counterUntil;
        PartyMemberState _counterOwner;
        public bool Parried { get; private set; }
        public float CounterRemaining => _counterOwner != null && _counterOwner.IsAlive &&
            PartyManager.Instance && PartyManager.Instance.ActiveMember == _counterOwner
                ? Mathf.Max(0, _counterUntil - Time.time) : 0;

        int _comboStep;
        float _comboResetTimer;
        float _attackCooldown;
        float _kunaiCooldown;
        float _combatActiveTimer;
        bool _inRecoveryCancelWindow;
        int _travelVersion;

        public void CancelForTeleport()
        {
            foreach (var counter in FindObjectsOfType<CounterCast>()) counter.Cancel();
            VerticalSliceAnimeHUD.Instance?.EndSparring();
            VerticalSliceAnimeHUD.Instance?.EndVillageTrial();
            // Invalidate pending attacks while allowing hitstop to restore the clock.
            _travelVersion++;
            var party = PartyManager.Instance;
            if (party != null)
                foreach (var member in party.members)
                {
                    member.signatureVfx?.CancelCast();
                    if (member.heroController != null && member.heroController.vfx != null)
                        member.heroController.vfx.CancelPendingSkills();
                }
            ClearLockOn();
            _bufferedAction = "";
            _bufferTimer = _comboResetTimer = _combatActiveTimer = 0f;
            _comboStep = 0;
            _counterOwner = null;
            _inRecoveryCancelWindow = false;
        }

        // Input Buffer (0.22s window)
        string _bufferedAction = "";
        float _bufferTimer;
        float _lmbSuppressUntil;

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
                          || (NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.inputLocked)
                          || (NinjaThirdPersonCamera.Instance != null && (NinjaThirdPersonCamera.Instance.menuPanoramaMode || NinjaThirdPersonCamera.Instance.isPauseMenuOpen));
            if (uiBlocked)
            {
                // Prevent clicking Main Menu / Pause buttons with LMB from firing a stray punch upon closing UI!
                _lmbSuppressUntil = Time.unscaledTime + 0.24f;
                return;
            }

            var party = PartyManager.Instance;
            if (party == null || party.ActiveMember == null || !party.ActiveMember.IsAlive) return;

            bool partyUsesNumKeys = party.allowKeyboardSwitch && party.members != null && party.members.Count > 1;
            // Lock-on toggle (Middle Mouse, or Tab when not reserved by multi-member PartyManager)
            if (Input.GetMouseButtonDown(2) || (!partyUsesNumKeys && Input.GetKeyDown(KeyCode.Tab)))
                ToggleLockOn(party.ActiveMember.actorObject.transform.position);

            // Dodge-cancel recovery immediately if player presses Dodge (C)
            var keys = CombatBindings.Current;
            if (Input.GetKeyDown(keys[CombatAction.Dodge]) && _inRecoveryCancelWindow)
            {
                _attackCooldown = 0f;
                _bufferedAction = "";
                _inRecoveryCancelWindow = false;
            }

            bool lmbAttack = Input.GetMouseButtonDown(0)
                          && !VerticalSliceAnimeHUD.UsingMapCursor
                          && Cursor.lockState == CursorLockMode.Locked
                          && Time.unscaledTime >= _lmbSuppressUntil;
            bool doorInRange = KonohaDoorManager.Instance != null
                            && (KonohaDoorManager.Instance.NearestInteractableDoor != null || KonohaDoorManager.Instance.ConsumedInteractThisFrame);
            bool fAttack = !doorInRange && Input.GetKeyDown(KeyCode.F);

            bool npcInRange = VillageNPCController.AnyNpcInInteractRange || VillageLife.AtRamenCounter;
            if (lmbAttack || fAttack || Input.GetKeyDown(keys[CombatAction.Light])) BufferInput("Light");
            else if ((!partyUsesNumKeys && keys.ShortcutDown(KeyCode.Alpha1)) || (!npcInRange && Input.GetKeyDown(KeyCode.G)) || Input.GetKeyDown(keys[CombatAction.Heavy])) BufferInput("Heavy");
            else if ((!partyUsesNumKeys && keys.ShortcutDown(KeyCode.Alpha3)) || Input.GetKeyDown(keys[CombatAction.Skill])) BufferInput("Skill");
            else if ((!partyUsesNumKeys && (keys.ShortcutDown(KeyCode.Alpha4) || keys.ShortcutDown(KeyCode.Alpha5))) ||
                Input.GetKeyDown(keys[CombatAction.Ultimate]) || keys.ShortcutDown(KeyCode.X) || keys.ShortcutDown(KeyCode.V)) BufferInput("Ultimate");

            // Kunai Throw (2 or R)
            if (((!partyUsesNumKeys && keys.ShortcutDown(KeyCode.Alpha2)) || Input.GetKeyDown(keys[CombatAction.Kunai])) && _kunaiCooldown <= 0f)
                BufferInput("Kunai");

            // Execute buffered action immediately when cooldown opens!
            if (!string.IsNullOrEmpty(_bufferedAction) && _attackCooldown <= 0f)
            {
                string act = _bufferedAction;
                _bufferedAction = "";
                _bufferTimer = 0f;
                if (act == "Kunai") ExecuteKunaiThrow(party.ActiveMember);
                else if (act == "Light") ExecuteLightCombo(party.ActiveMember);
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

        static bool HasActionPass(PartyMemberState active) =>
            active.heroController != null && active.heroController.Motion != null;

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
            NinjaPlayerController.Instance?.LockMovementForAction(
                duration: _comboStep == 3 ? 0.34f : 0.24f,
                moveSpeedScale: 0.08f,
                lungeDir: active.actorObject.transform.forward,
                lungeSpeed: _comboStep == 3 ? 3.2f : 2.3f,
                lungeDuration: 0.12f,
                wallClearance: HasActionPass(active) ? .82f : (_comboStep == 3 ? 0.68f : 0.62f));

            var elem = GetHeroElement(active.characterId);
            float dmgMult = _comboStep == 3 ? 1.40f : (_comboStep == 2 ? 1.02f : 0.88f);
            bool heavyFinisher = (_comboStep == 3);

            StartCoroutine(ResolveStrikePhases(
                active,
                anticipationSec: HasActionPass(active) ? ActionMotion.Contact(_comboStep) : heavyFinisher ? 0.11f : 0.065f,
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
            if (active == null || active.actorObject == null || !active.IsAlive) return;
            bool counter = active == _counterOwner && CounterRemaining > 0;
            if (!counter && active.currentStamina < 20f) return;
            if (counter) _counterOwner = null;
            else active.SpendStamina(20f);
            _attackCooldown = 0.56f;
            _combatActiveTimer = 7.0f;
            _inRecoveryCancelWindow = false;

            active.heroController?.PlayAction("Combo3", 0.06f);
            active.heroController?.Motion?.BeginHeavyKick(counter);
            if (counter)
            {
                active.heroController?.PulseChakraGlow(new Color(1f,.56f,.09f),.75f,.46f);
                NinjaThirdPersonCamera.Instance?.PulseFov(-2.5f,.24f);
            }
            FaceNearestTargetIfClose(active.actorObject.transform, 6.2f);
            NinjaPlayerController.Instance?.LockMovementForAction(
                duration: 0.38f,
                moveSpeedScale: 0.05f,
                lungeDir: active.actorObject.transform.forward,
                lungeSpeed: 3.4f,
                lungeDuration: 0.14f,
                wallClearance: HasActionPass(active) ? .82f : 0.68f);

            StartCoroutine(ResolveStrikePhases(
                active,
                anticipationSec: HasActionPass(active) ? ActionMotion.SweepContact : 0.13f,
                damage: active.attackPower * (counter ? 2.4f : 1.8f),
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
            _kunaiCooldown = KunaiDelay;
            _attackCooldown = Mathf.Max(_attackCooldown, .27f);
            _combatActiveTimer = 6.0f;
            var target = VisibleTarget(active.actorObject.transform, kunaiRange);
            Vector3 aimDir = active.actorObject.transform.forward;
            if (target != null && target.IsAlive && target.TargetTransform != null)
            {
                Vector3 toT = (target.TargetTransform.position + Vector3.up * 1.15f) - (active.actorObject.transform.position + Vector3.up * 1.24f);
                Vector3 flat = new Vector3(toT.x, 0f, toT.z);
                if (flat.sqrMagnitude > 0.05f)
                    active.actorObject.transform.rotation = Quaternion.LookRotation(flat.normalized);
                if (toT.sqrMagnitude > 0.05f)
                    aimDir = toT.normalized;
            }

            active.heroController?.PlayAction("KunaiThrow", 0.05f, skipDefaultVfx: true);
            NinjaPlayerController.Instance?.LockMovementForAction(duration: HasActionPass(active) ? .23f : .18f,
                moveSpeedScale: 0.45f, wallClearance: HasActionPass(active) ? .82f : .62f);
            if (HasActionPass(active)) active.heroController.vfx?.DrawKunai(aimDir);
            StartCoroutine(ReleasePhysicalKunai(active, aimDir));
        }

        IEnumerator ReleasePhysicalKunai(PartyMemberState active, Vector3 aimDir)
        {
            int version = _travelVersion;
            int serial = active.heroController != null ? active.heroController.ActionSerial : -1;
            yield return new WaitForSeconds(HasActionPass(active) ? ActionMotion.Contact(2) : .14f);
            if (version != _travelVersion) yield break;
            if (active == null || active.actorObject == null || !active.IsAlive) yield break;

            if (active.heroController != null && serial != active.heroController.ActionSerial) yield break;
            OnSkillUsed?.Invoke("KunaiThrow");
            var nvfx = active.actorObject.GetComponent<NarutoHeroVFX>();
            if (nvfx != null)
            {
                nvfx.SpawnKunaiProjectile(aimDir, kunaiRange + 3f, (hitDmg, hitPt, dir) =>
                {
                    if (active != null && active.actorObject != null && hitDmg != null && hitDmg.IsAlive)
                        HitTarget(active, hitDmg, active.attackPower * 0.72f, ChakraElement.Taijutsu, dir, false);
                });
            }
            else
            {
                var target = VisibleTarget(active.actorObject.transform, kunaiRange);
                if (target != null && target.IsAlive)
                    HitTarget(active, target, active.attackPower * 0.72f, ChakraElement.Taijutsu, aimDir, false);
            }
        }

        public bool ExecuteSignatureSkill(PartyMemberState active)
        {
            if (active == null || active.actorObject == null || !active.IsAlive) return false;
            if (active.skillCooldown > 0f || active.currentChakra < 40f || !active.signatureVfx ||
                !active.signatureVfx.isActiveAndEnabled || active.signatureVfx.WindingUp) return false;

            active.currentChakra -= 40f;
            active.skillCooldown = SkillDelay;
            _attackCooldown = HeroSignatureVFX.ThrustTime + .14f;
            _combatActiveTimer = 8.0f;
            _inRecoveryCancelWindow = false;

            bool thrust = active.characterId != "Sakura";
            FaceNearestTargetIfClose(active.actorObject.transform, 8.5f);
            active.signatureVfx.Cast(false, () =>
            {
                if (!this || !active.IsAlive) return;
                StartCoroutine(ResolveStrikePhases(active, 0f, active.attackPower * 2.60f,
                    active.signatureVfx.ImpactRadius, GetHeroElement(active.characterId), heavyStagger: true,
                    slashRadius: 0f, mirrorSlash: false, hitstopSec: .085f, shakeAmp: .25f));
                OnSkillUsed?.Invoke($"Skill_{active.characterId}");
            });
            NinjaPlayerController.Instance?.LockMovementForAction(
                duration: HandSealMotion.LeadTime + (thrust ? .72f : .48f),
                moveSpeedScale: 0.08f,
                wallClearance: thrust ? 0.76f : 0.64f);
            StartCoroutine(DelayedSkillLunge(active, thrust));
            return true;
        }

        IEnumerator DelayedSkillLunge(PartyMemberState active, bool thrust)
        {
            int version = _travelVersion;
            int serial = active.heroController.ActionSerial;
            yield return new WaitForSeconds(thrust ? HeroSignatureVFX.ThrustTime - .06f : HandSealMotion.LeadTime);
            if (version != _travelVersion) yield break;
            if (active == null || active.actorObject == null || !active.IsAlive) yield break;
            if (!active.signatureVfx.WindingUp || active.heroController.ActionSerial != serial) yield break;
            if (PartyManager.Instance != null && PartyManager.Instance.ActiveMember != active) yield break;
            FaceNearestTargetIfClose(active.actorObject.transform, 9.5f);
            NinjaPlayerController.Instance?.LockMovementForAction(
                duration: 0.30f,
                moveSpeedScale: 0.06f,
                lungeDir: active.actorObject.transform.forward,
                lungeSpeed: thrust ? 6.2f : 4.4f,
                lungeDuration: thrust ? .22f : .20f,
                wallClearance: thrust ? .78f : .64f);
        }

        public bool ExecuteUltimateJutsu(PartyManager party, PartyMemberState active)
        {
            if (active == null || active.actorObject == null || !active.IsAlive) return false;
            if (active.ultimateCooldown > 0f || active.currentChakra < 85f || !active.signatureVfx ||
                !active.signatureVfx.isActiveAndEnabled || active.signatureVfx.WindingUp) return false;

            active.currentChakra -= 85f;
            active.ultimateCooldown = UltimateDelay;
            _attackCooldown = 0.78f;
            _combatActiveTimer = 9.0f;
            _inRecoveryCancelWindow = false;

            if (!active.isHealer && active.characterId != "Sakura")
                FaceNearestTargetIfClose(active.actorObject.transform, 10.0f);
            active.signatureVfx.Cast(true, () =>
            {
                if (!this || !active.IsAlive) return;
                bool heal = active.isHealer || active.characterId == "Sakura";
                if (heal) party?.HealWholeParty(active.maxHp * .45f);
                DealAreaDamage(active, active.attackPower * (heal ? 1.45f : 3.85f), active.signatureVfx.ImpactRadius,
                    heal ? ChakraElement.Medical : GetHeroElement(active.characterId), heavyStagger: true);
                NinjaThirdPersonCamera.Instance?.TriggerShake(.28f, .26f);
                NinjaThirdPersonCamera.Instance?.PulseFov(4.6f, .34f);
                OnSkillUsed?.Invoke($"Ultimate_{active.characterId}");
            });
            NinjaPlayerController.Instance?.LockMovementForAction(duration: HeroSignatureVFX.SealTime + .20f,
                moveSpeedScale: 0.0f, wallClearance: 0.54f);
            return true;
        }

        IEnumerator ResolveStrikePhases(PartyMemberState active, float anticipationSec, float damage, float radius,
            ChakraElement elem, bool heavyStagger, float slashRadius, bool mirrorSlash, float hitstopSec, float shakeAmp)
        {
            // Phase 1: Anticipation (clean readable wind-up!)
            int version = _travelVersion;
            bool tracked = slashRadius > .1f && HasActionPass(active);
            int serial = tracked ? active.heroController.ActionSerial : -1;
            if (anticipationSec > 0f)
                yield return new WaitForSeconds(anticipationSec);

            if (version != _travelVersion || active == null || active.actorObject == null || !active.IsAlive) yield break;

            // Phase 2: Active Strike — crisp anime slash ribbon arc!
            if (tracked && (active.heroController == null || serial != active.heroController.ActionSerial)) yield break;
            var theme = AnimeVFXLibrary.FromElement(elem);
            if (!tracked && slashRadius > 0.1f && AnimeVFXLibrary.Instance != null)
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
            else if (slashRadius > .1f)
            {
                OnMissSwing?.Invoke();
            }

            // Phase 4: Recovery Cancel Window (player can smoothly dodge-cancel out!)
            _inRecoveryCancelWindow = true;
            yield return new WaitForSeconds(0.18f);
            if (version != _travelVersion || (tracked && (active.heroController == null || serial != active.heroController.ActionSerial))) yield break;
            _inRecoveryCancelWindow = false;
        }

        public void TriggerPerfectDefenseFeedback(bool isParry, Vector3 worldPos)
        {
            var active = PartyManager.Instance?.ActiveMember;
            if (active != null && active.IsAlive && HasActionPass(active))
            {
                _counterOwner = active;
                _counterUntil = Time.time + CounterWindow;
                Parried = isParry;
                active.heroController.Motion.PerfectDefense(worldPos, isParry);
            }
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
            bool menuPaused = VerticalSliceAnimeHUD.Instance != null && VerticalSliceAnimeHUD.Instance.IsMenuActive;
            if (!menuPaused && Time.timeScale > 0.001f && Time.timeScale < 0.2f)
                Time.timeScale = prevScale;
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
            bool menuPaused = VerticalSliceAnimeHUD.Instance != null && VerticalSliceAnimeHUD.Instance.IsMenuActive;
            if (!menuPaused && Time.timeScale > 0.001f && Time.timeScale < 0.6f)
                Time.timeScale = prev;
            _perfectSlowMoActive = false;
        }

        // Unity runs combat on the main thread. Ignore fighters in the ray, but
        // never let an offset strike centre start on the far side of a wall.
        static readonly RaycastHit[] SightHits = new RaycastHit[32];

        internal static bool ClearSight(Vector3 origin, Transform target, Transform actor = null)
        {
            var delta = target.position - origin;
            if (delta.sqrMagnitude < .0001f) return true;
            int count = Physics.RaycastNonAlloc(origin + Vector3.up, delta.normalized, SightHits,
                delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = SightHits[i].transform;
                if (!hit.IsChildOf(target) && !NinjaPlayerController.IsCharacterCollider(hit, actor)) return false;
            }
            return count < SightHits.Length;
        }

        int DealAreaDamage(PartyMemberState active, float baseDamage, float radius, ChakraElement elem, bool heavyStagger)
        {
            int hits = 0;
            Vector3 origin = active.actorObject.transform.position + active.actorObject.transform.forward * HeroSignatureVFX.ImpactOffset;
            for (int i = _registeredTargets.Count - 1; i >= 0; i--)
            {
                var t = _registeredTargets[i];
                if (t == null || !t.IsAlive || t.TargetTransform == null) continue;
                float dist = Vector3.Distance(origin, t.TargetTransform.position);
                if (dist <= radius && ClearSight(active.actorObject.transform.position, t.TargetTransform, active.actorObject.transform))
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

            if (target is EnemyAIController enemy)
                enemy.ReceiveAttack(active, finalDmg, elem, dir, heavyStagger || bonusStun);
            else target.ApplyHit(finalDmg, elem, dir, heavyStagger || bonusStun);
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

        internal IDamageable FindBestTarget(Vector3 origin, float maxDist)
        {
            IDamageable best = null;
            float bestD2 = maxDist * maxDist;
            for (int i = 0; i < _registeredTargets.Count; i++)
            {
                var t = _registeredTargets[i];
                if (t == null || !t.IsAlive || t.TargetTransform == null) continue;
                float d2 = (t.TargetTransform.position - origin).sqrMagnitude;
                if (d2 < bestD2 && ClearSight(origin, t.TargetTransform)) { bestD2 = d2; best = t; }
            }
            return best;
        }

        IDamageable VisibleTarget(Transform actor, float range)
        {
            var t = LockedTarget;
            if (t != null && t.IsAlive && t.TargetTransform &&
                (t.TargetTransform.position - actor.position).sqrMagnitude <= range * range &&
                ClearSight(actor.position, t.TargetTransform, actor)) return t;
            return FindBestTarget(actor.position, range);
        }

        void FaceNearestTargetIfClose(Transform actor, float dist)
        {
            var t = VisibleTarget(actor, dist);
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
