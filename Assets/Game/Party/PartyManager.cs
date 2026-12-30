using System;
using System.Collections.Generic;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using NarutoGame.Characters;
using UnityEngine;

namespace NarutoGame.Party
{
    [Serializable]
    public sealed class PartyMemberState
    {
        public string characterId;
        public string displayName;
        public GameObject actorObject;
        public NarutoHeroController heroController;
        public HeroSignatureVFX signatureVfx;
        public PartyMemberAI companionAi;
        public float maxHp = 1000f;
        public float currentHp = 1000f;
        public float maxChakra = 200f;
        public float currentChakra = 200f;
        public float maxStamina = 100f;
        public float currentStamina = 100f;
        public float attackPower = 100f;
        public float defense = 50f;
        public bool isHealer;
        public float skillCooldown;
        public float ultimateCooldown;
        public bool IsAlive => currentHp > 0.5f;

        float _staminaResumeAt, _chakraResumeAt;

        public void SpendStamina(float amount)
        {
            currentStamina = Mathf.Max(0f, currentStamina - amount);
            _staminaResumeAt = Time.time + 0.45f;
        }

        public void SpendTraversalChakra(float amount)
        {
            currentChakra = Mathf.Max(0f, currentChakra - amount);
            _chakraResumeAt = Time.time + 0.35f;
        }

        public void Recover(float dt)
        {
            if (Time.time >= _chakraResumeAt) currentChakra = Mathf.Min(maxChakra, currentChakra + 8f * dt);
            if (Time.time >= _staminaResumeAt) currentStamina = Mathf.Min(maxStamina, currentStamina + 22f * dt);
        }
    }

    /// <summary>
    /// Manages active 4-member shinobi party (default: Team 7 - Naruto, Sasuke, Sakura, Kakashi).
    /// Supports instant switching via keys 1-4 / Tab, preserves HP/Chakra/Cooldowns,
    /// and coordinates Companion AI roles (follow, assist combat, auto-heal).
    /// </summary>
    public sealed class PartyManager : MonoBehaviour
    {
        public static PartyManager Instance { get; private set; }

        public const int MaxPartySize = 4;
        public List<PartyMemberState> members = new List<PartyMemberState>();
        public int activeIndex = 0;
        public bool allowKeyboardSwitch = true;

        public event Action<int, PartyMemberState> OnActiveMemberChanged;
        public event Action OnPartyStatsChanged;

        public PartyMemberState ActiveMember =>
            (members != null && members.Count > 0 && activeIndex >= 0 && activeIndex < members.Count)
                ? members[activeIndex]
                : null;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            // Keep the serialized roster intact for the dedicated four-hero showcases.
            // A story session only exposes Naruto to saving, combat, AI and the HUD.
            if (gameObject.scene.name == "OpenWorld_Shinobi" && !IsTeamShowcase())
            {
                var naruto = members.Find(m => m != null && m.characterId == "Naruto");
                if (naruto == null) return;
                foreach (var m in members)
                {
                    if (m?.companionAi != null) m.companionAi.enabled = false;
                    if (m != naruto && m?.actorObject != null) m.actorObject.SetActive(false);
                }
                members.Clear();
                members.Add(naruto);
                activeIndex = 0;
                allowKeyboardSwitch = false;
            }
        }

        static bool IsTeamShowcase()
        {
            foreach (string arg in Environment.GetCommandLineArgs())
                switch (arg.ToLowerInvariant())
                {
                    case "-skillqa": case "-animvfxcompare": case "-vsdiag": case "-gate5verify":
                        return true;
                }
            return false;
        }

        void Start()
        {
            RefreshAiRoles();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < members.Count; i++)
            {
                var m = members[i];
                if (m == null) continue;
                if (m.skillCooldown > 0f) m.skillCooldown = Mathf.Max(0f, m.skillCooldown - dt);
                if (m.ultimateCooldown > 0f) m.ultimateCooldown = Mathf.Max(0f, m.ultimateCooldown - dt);
                // Passive chakra & stamina recovery
                if (m.IsAlive) m.Recover(dt);
            }

            if (!allowKeyboardSwitch || members.Count <= 1) return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) SwitchToIndex(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) SwitchToIndex(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) SwitchToIndex(2);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) SwitchToIndex(3);
            else if (Input.GetKeyDown(KeyCode.Tab))
            {
                for (int step = 1; step <= members.Count; step++)
                {
                    int next = (activeIndex + step) % members.Count;
                    if (members[next] != null && members[next].IsAlive)
                    {
                        SwitchToIndex(next);
                        break;
                    }
                }
            }
        }

        public bool SwitchToIndex(int newIndex)
        {
            if (members == null || newIndex < 0 || newIndex >= members.Count) return false;
            if (newIndex == activeIndex) return false;
            if (members[newIndex] == null || !members[newIndex].IsAlive) return false;

            activeIndex = newIndex;
            RefreshAiRoles();
            OnActiveMemberChanged?.Invoke(activeIndex, ActiveMember);
            OnPartyStatsChanged?.Invoke();
            return true;
        }

        public void HealWholeParty(float amount)
        {
            if (members == null) return;
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] != null && members[i].IsAlive)
                    members[i].currentHp = Mathf.Min(members[i].maxHp, members[i].currentHp + amount);
            }
            OnPartyStatsChanged?.Invoke();
        }

        public void ReviveAndRestoreAll()
        {
            if (members == null) return;
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] == null) continue;
                members[i].currentHp = members[i].maxHp;
                members[i].currentChakra = members[i].maxChakra;
                members[i].currentStamina = members[i].maxStamina;
                members[i].skillCooldown = 0f;
                members[i].ultimateCooldown = 0f;
            }
            OnPartyStatsChanged?.Invoke();
        }

        public void ApplyDamageToActive(float rawDamage, bool guarded = false, EnemyAIController source = null)
        {
            ApplyDamage(ActiveMember, rawDamage, guarded, source);
        }

        internal void ApplyDamage(PartyMemberState m, float rawDamage, bool guarded, EnemyAIController source, bool training = false)
        {
            if (m == null || !m.IsAlive) return;
            float mitigated = Mathf.Max(5f, rawDamage - m.defense * 0.35f);
            m.currentHp = Mathf.Max(training ? Mathf.Min(1f, m.currentHp) : 0f, m.currentHp - mitigated);
            if (m.currentHp <= 0.5f)
                m.heroController?.PlayAction("Knockdown", 0.05f);
            else if (guarded && m.heroController != null && m.heroController.Motion != null)
                m.heroController.Motion.Brace(false);
            else
                m.heroController?.PlayAction("Hit", 0.05f);
            OnPartyStatsChanged?.Invoke();

            if (m.IsAlive && source && !guarded)
                CounterCast.Retaliate(m, source, false);
            if (!m.IsAlive && m == ActiveMember)
            {
                // Auto-switch to next living party member if available
                for (int i = 0; i < members.Count; i++)
                {
                    if (members[i] != null && members[i].IsAlive)
                    {
                        SwitchToIndex(i);
                        return;
                    }
                }
            }
        }

        public bool IsWholePartyDefeated()
        {
            if (members == null || members.Count == 0) return false;
            for (int i = 0; i < members.Count; i++)
                if (members[i] != null && members[i].IsAlive)
                    return false;
            return true;
        }

        public void RefreshAiRoles()
        {
            var leader = ActiveMember;
            Transform leaderTf = leader != null && leader.actorObject != null ? leader.actorObject.transform : null;

            int slot = 0;
            for (int i = 0; i < members.Count; i++)
            {
                var m = members[i];
                if (m == null || m.actorObject == null) continue;
                bool isLeader = (i == activeIndex);
                if (m.companionAi != null)
                {
                    m.companionAi.enabled = !isLeader;
                    if (!isLeader)
                    {
                        m.companionAi.ConfigureCompanion(this, m, leaderTf, slot);
                        slot++;
                    }
                }
            }
        }
    }
}
