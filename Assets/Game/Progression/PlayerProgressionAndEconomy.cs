using System;
using System.Collections.Generic;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.Quests;
using UnityEngine;

namespace NarutoGame.Progression
{
    public enum ItemCategory { FoodHeal, ChakraPill, UpgradeMaterial, WeaponGear, ArmorGear }

    [Serializable]
    public sealed class InventoryItem
    {
        public string itemId;
        public string nameVi;
        public string descVi;
        public ItemCategory category;
        public int count;
        public int buyPriceRyo;
        public int healHp;
        public int restoreChakra;
        public int bonusAtk;
        public int bonusDef;
    }

    [Serializable]
    public sealed class SkillNode
    {
        public string skillId;
        public string nameVi;
        public string effectVi;
        public int costPoints = 1;
        public int maxRank = 3;
        public int currentRank = 0;
        public float atkBonusPerRank;
        public float hpBonusPerRank;
        public float chakraBonusPerRank;
    }

    [Serializable]
    public sealed class AchievementEntry
    {
        public string id;
        public string titleVi;
        public string descVi;
        public bool unlocked;
    }

    /// <summary>
    /// Gate 6 Economy (Ryo), Shop, Inventory, Equipment Upgrade/Crafting, Level/XP,
    /// Skill Tree, Unlocked Playable Cast & Achievements Manager.
    /// </summary>
    public sealed class PlayerProgressionAndEconomy : MonoBehaviour
    {
        public static PlayerProgressionAndEconomy Instance { get; private set; }

        public int ryo = 650;
        public int level = 1;
        public int currentXp = 0;
        public int skillPoints = 2;
        public int equippedWeaponLevel = 1;
        public int equippedArmorLevel = 1;

        public List<InventoryItem> inventory = new List<InventoryItem>();
        public List<SkillNode> skillTree = new List<SkillNode>();
        public List<AchievementEntry> achievements = new List<AchievementEntry>();
        public List<string> unlockedCharacters = new List<string> { "Naruto", "Sasuke", "Sakura", "Kakashi" };

        public event Action OnProgressionChanged;

        public int XpToNextLevel => 200 + (level - 1) * 140;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeDefaults();
        }

        void OnEnable()
        {
            if (QuestAndStoryManager.Instance != null)
            {
                QuestAndStoryManager.Instance.OnGrantRewards += HandleQuestRewards;
                QuestAndStoryManager.Instance.OnEndingReached += HandleEndingReached;
            }
        }

        void Start()
        {
            if (QuestAndStoryManager.Instance != null)
            {
                QuestAndStoryManager.Instance.OnGrantRewards -= HandleQuestRewards;
                QuestAndStoryManager.Instance.OnGrantRewards += HandleQuestRewards;
                QuestAndStoryManager.Instance.OnEndingReached -= HandleEndingReached;
                QuestAndStoryManager.Instance.OnEndingReached += HandleEndingReached;
            }
            ApplyBonusesToParty();
        }

        void OnDisable()
        {
            if (QuestAndStoryManager.Instance != null)
            {
                QuestAndStoryManager.Instance.OnGrantRewards -= HandleQuestRewards;
                QuestAndStoryManager.Instance.OnEndingReached -= HandleEndingReached;
            }
        }

        public void InitializeDefaults()
        {
            ryo = 650;
            level = 1;
            currentXp = 0;
            skillPoints = 2;
            equippedWeaponLevel = 1;
            equippedArmorLevel = 1;
            unlockedCharacters = new List<string> { "Naruto", "Sasuke", "Sakura", "Kakashi" };

            inventory = new List<InventoryItem>
            {
                new InventoryItem { itemId = "ichiraku_ramen", nameVi = "Mì Ramen Ichiraku", descVi = "Hồi 450 HP cho nhân vật đang điều khiển", category = ItemCategory.FoodHeal, count = 4, buyPriceRyo = 120, healHp = 450 },
                new InventoryItem { itemId = "chakra_pill",    nameVi = "Binh Lương Hoàn (Chakra)", descVi = "Hồi 140 Chakra ngay lập tức", category = ItemCategory.ChakraPill, count = 3, buyPriceRyo = 140, restoreChakra = 140 },
                new InventoryItem { itemId = "kunai_steel",    nameVi = "Thép Rèn Nhẫn Cụ", descVi = "Nguyên liệu chế tạo & nâng cấp vũ khí/giáp", category = ItemCategory.UpgradeMaterial, count = 3, buyPriceRyo = 180 },
                new InventoryItem { itemId = "anbu_blade",     nameVi = "Đoản Đao Anbu", descVi = "Trang bị tăng 18 điểm Công", category = ItemCategory.WeaponGear, count = 1, buyPriceRyo = 420, bonusAtk = 18 },
                new InventoryItem { itemId = "jonin_vest",     nameVi = "Giáp Hộ Thân Jonin", descVi = "Trang bị tăng 16 điểm Thủ", category = ItemCategory.ArmorGear, count = 1, buyPriceRyo = 380, bonusDef = 16 },
            };

            skillTree = new List<SkillNode>
            {
                new SkillNode { skillId = "sk_rasengan",  nameVi = "Cường Hóa Loa Toàn Hoàn", effectVi = "+16 Sức công mỗi cấp", costPoints = 1, maxRank = 3, atkBonusPerRank = 16f },
                new SkillNode { skillId = "sk_vitality",  nameVi = "Thể Chất Uzumaki",        effectVi = "+180 Máu tối đa mỗi cấp", costPoints = 1, maxRank = 3, hpBonusPerRank = 180f },
                new SkillNode { skillId = "sk_chakra",    nameVi = "Điều Hòa Tiên Chakra",    effectVi = "+45 Chakra tối đa mỗi cấp", costPoints = 1, maxRank = 3, chakraBonusPerRank = 45f },
                new SkillNode { skillId = "sk_lightning", nameVi = "Lôi Độn Tốc Chiến",       effectVi = "+14 Công & +30 Chakra mỗi cấp", costPoints = 1, maxRank = 3, atkBonusPerRank = 14f, chakraBonusPerRank = 30f },
                new SkillNode { skillId = "sk_medical",   nameVi = "Bách Hào Trị Liệu",       effectVi = "+200 Máu tối đa mỗi cấp", costPoints = 1, maxRank = 3, hpBonusPerRank = 200f },
            };

            achievements = new List<AchievementEntry>
            {
                new AchievementEntry { id = "ach_start",   titleVi = "Bước Chân Nhẫn Giả",  descVi = "Bắt đầu hành trình tại Làng Lá Konoha", unlocked = true },
                new AchievementEntry { id = "ach_shop",    titleVi = "Khách Quen Ichiraku", descVi = "Mua vật phẩm hoặc nâng cấp trang bị lần đầu" },
                new AchievementEntry { id = "ach_skill",   titleVi = "Lĩnh Ngộ Nhẫn Thuật", descVi = "Mở khóa kỹ năng trong Cây Kỹ Năng" },
                new AchievementEntry { id = "ach_rich",    titleVi = "Thương Gia Nhẫn Giới",descVi = "Sở hữu trên 1.500 Ryo" },
                new AchievementEntry { id = "ach_level5",  titleVi = "Thăng Cấp Jonin",     descVi = "Đạt cấp độ 5 trở lên" },
                new AchievementEntry { id = "ach_ending",  titleVi = "Anh Hùng Nhẫn Giới",  descVi = "Hoàn thành toàn bộ 7 chương cốt truyện chính" },
            };
        }

        void HandleQuestRewards(int addRyo, int addXp, string unlockCharId)
        {
            AddRyo(addRyo);
            AddXp(addXp);
            if (!string.IsNullOrEmpty(unlockCharId) && !unlockedCharacters.Contains(unlockCharId))
                unlockedCharacters.Add(unlockCharId);
            OnProgressionChanged?.Invoke();
        }

        void HandleEndingReached()
        {
            UnlockAchievement("ach_ending");
        }

        public void AddRyo(int amount)
        {
            ryo = Mathf.Max(0, ryo + amount);
            if (ryo >= 1500) UnlockAchievement("ach_rich");
            OnProgressionChanged?.Invoke();
        }

        public void AddXp(int amount)
        {
            currentXp += Mathf.Max(0, amount);
            while (currentXp >= XpToNextLevel && level < 50)
            {
                currentXp -= XpToNextLevel;
                level++;
                skillPoints++;
                WorldMapAndMinimapUI.Instance?.ShowBanner($"THĂNG CẤP! Cấp {level}", "+1 Điểm Kỹ Năng • Chỉ số của Naruto tăng lên!");
            }
            if (level >= 5) UnlockAchievement("ach_level5");
            ApplyBonusesToParty();
            OnProgressionChanged?.Invoke();
        }

        public bool BuyShopItem(string itemId)
        {
            var item = FindItem(itemId);
            if (item == null || ryo < item.buyPriceRyo) return false;
            ryo -= item.buyPriceRyo;
            item.count++;
            UnlockAchievement("ach_shop");
            ApplyBonusesToParty();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool UseConsumable(string itemId)
        {
            var item = FindItem(itemId);
            var active = PartyManager.Instance?.ActiveMember;
            if (item == null || item.count <= 0 || active == null) return false;

            if (item.category == ItemCategory.FoodHeal)
                active.currentHp = Mathf.Min(active.maxHp, active.currentHp + item.healHp);
            else if (item.category == ItemCategory.ChakraPill)
                active.currentChakra = Mathf.Min(active.maxChakra, active.currentChakra + item.restoreChakra);
            else
                return false;

            item.count--;
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool UpgradeEquipment(bool weapon)
        {
            int curLvl = weapon ? equippedWeaponLevel : equippedArmorLevel;
            if (curLvl >= 10) return false;
            int costRyo = 200 * curLvl;
            var mat = FindItem("kunai_steel");
            if (ryo < costRyo || mat == null || mat.count < 1) return false;

            ryo -= costRyo;
            mat.count -= 1;
            if (weapon) equippedWeaponLevel++;
            else equippedArmorLevel++;

            UnlockAchievement("ach_shop");
            ApplyBonusesToParty();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool UnlockSkillNode(string skillId)
        {
            var node = skillTree.Find(s => s.skillId == skillId);
            if (node == null || node.currentRank >= node.maxRank || skillPoints < node.costPoints)
                return false;

            skillPoints -= node.costPoints;
            node.currentRank++;
            UnlockAchievement("ach_skill");
            ApplyBonusesToParty();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public void ApplyBonusesToParty()
        {
            var party = PartyManager.Instance;
            if (party == null) return;
            // The six-village character has its own fixed combat stats. Buying food
            // must not replace them with the legacy campaign's starting stats.
            if (party.gameObject.scene.name == "VerticalSlice_KonohaNaruto") return;

            float bonusAtk = (level - 1) * 8f + (equippedWeaponLevel - 1) * 14f;
            float bonusDef = (level - 1) * 4f + (equippedArmorLevel - 1) * 10f;
            float bonusHp  = (level - 1) * 65f;
            float bonusChk = (level - 1) * 15f;

            foreach (var s in skillTree)
            {
                bonusAtk += s.currentRank * s.atkBonusPerRank;
                bonusHp  += s.currentRank * s.hpBonusPerRank;
                bonusChk += s.currentRank * s.chakraBonusPerRank;
            }

            foreach (var m in party.members)
            {
                if (m == null) continue;
                float baseHp = m.characterId == "Kakashi" ? 1250 : (m.characterId == "Naruto" ? 1200 : (m.characterId == "Sakura" ? 1150 : 1100));
                float baseAtk = m.characterId == "Sasuke" ? 140 : (m.characterId == "Kakashi" ? 138 : (m.characterId == "Naruto" ? 125 : 118));
                float baseDef = m.characterId == "Sakura" ? 72 : (m.characterId == "Kakashi" ? 70 : 62);
                float baseChk = m.characterId == "Naruto" ? 300 : 260;

                float hpRatio = m.maxHp > 1f ? Mathf.Clamp01(m.currentHp / m.maxHp) : 1f;
                m.maxHp = baseHp + bonusHp;
                m.currentHp = Mathf.Max(1f, m.maxHp * hpRatio);
                m.maxChakra = baseChk + bonusChk;
                m.currentChakra = Mathf.Min(m.maxChakra, m.currentChakra + 10f);
                m.attackPower = baseAtk + bonusAtk;
                m.defense = baseDef + bonusDef;
            }
        }

        public InventoryItem FindItem(string id) => inventory.Find(i => string.Equals(i.itemId, id, StringComparison.OrdinalIgnoreCase));

        public void UnlockAchievement(string id)
        {
            var a = achievements.Find(x => x.id == id);
            if (a != null && !a.unlocked)
            {
                a.unlocked = true;
                WorldMapAndMinimapUI.Instance?.ShowBanner($"Thành Tựu Mở Khóa: {a.titleVi}", a.descVi);
                OnProgressionChanged?.Invoke();
            }
        }
    }
}
