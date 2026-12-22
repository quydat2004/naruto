using System;
using System.Collections.Generic;
using UnityEngine;

namespace NarutoGame.Characters
{
    public enum CharacterRole
    {
        PlayableHero,   // Full upgraded Hero rig (Team 7)
        PlayableCore,   // Unlockable playable core squad (Hinata, Shikamaru, Gaara, Itachi, RockLee, Neji)
        PartyAlly,      // Recruitable ally
        QuestNPC,       // Story / Side-quest giver & Mentor
        Boss,           // Major story or world boss
        TownNPC         // Village inhabitant / merchant / guard
    }

    public enum ChakraElement
    {
        Wind,
        Lightning,
        Fire,
        Water,
        Earth,
        Medical,
        Taijutsu,
        Shadow,
        Genjutsu
    }

    [Serializable]
    public sealed class CharacterRosterEntry
    {
        public string characterId;
        public string displayNameVi;
        public int wave;                 // 1..4
        public float heightCm;
        public string villageId;         // Konoha, Suna, Iwa, Kumo, Kiri, Ame, Oto, Kusa, Taki, Yu, Iron, Waves, Uzushio
        public CharacterRole role;
        public ChakraElement element;
        public string signatureSkillId;
        public string signatureSkillNameVi;
        public string ultimateSkillNameVi;
        public string prefabPath;
        public GameObject prefab;
        public bool isUpgradedHeroModel;
        public int baseMaxHp = 1000;
        public int baseMaxChakra = 200;
        public int baseAttack = 100;
        public int baseDefense = 50;
        // Technical hook for future subtitle/dialogue integration (TODO_SUBTITLE)
        public string dialogueGroupId;
    }

    /// <summary>
    /// Complete 49-character Naruto Open-World Cast Registry.
    /// Classifies playable heroes, core allies, quest NPCs, bosses, and village NPCs across all 13 regions.
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterRosterDatabase", menuName = "Naruto/Characters/Character Roster Database")]
    public sealed class CharacterRosterDatabase : ScriptableObject
    {
        public List<CharacterRosterEntry> entries = new List<CharacterRosterEntry>();

        public CharacterRosterEntry FindById(string id)
        {
            if (entries == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < entries.Count; i++)
                if (string.Equals(entries[i].characterId, id, StringComparison.OrdinalIgnoreCase))
                    return entries[i];
            return null;
        }

        public List<CharacterRosterEntry> GetByVillage(string villageId)
        {
            var list = new List<CharacterRosterEntry>();
            if (entries == null) return list;
            for (int i = 0; i < entries.Count; i++)
                if (string.Equals(entries[i].villageId, villageId, StringComparison.OrdinalIgnoreCase))
                    list.Add(entries[i]);
            return list;
        }

        public List<CharacterRosterEntry> GetPlayableCast()
        {
            var list = new List<CharacterRosterEntry>();
            if (entries == null) return list;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].role == CharacterRole.PlayableHero || entries[i].role == CharacterRole.PlayableCore)
                    list.Add(entries[i]);
            return list;
        }
    }
}
