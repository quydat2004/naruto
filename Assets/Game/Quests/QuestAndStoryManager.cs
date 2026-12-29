using System;
using System.Collections;
using System.Collections.Generic;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Dialogue;
using NarutoGame.Enemies;
using NarutoGame.Map;
using NarutoGame.NPC;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Quests
{
    public enum QuestCategory { MainStory, SideQuest, Bounty, CollectScroll, EnvironmentalPuzzle, ClimbTrial, Arena }
    public enum QuestStatus   { Locked, Active, Completed }

    [Serializable]
    public sealed class QuestRecord
    {
        public string questId;
        public int chapterOrder;
        public QuestCategory category;
        public string titleVi;
        public string objectiveVi;
        public string targetRegionId;
        public Vector3 targetWorldPos;
        public string dialogueSequenceId; // TODO_SUBTITLE technical hook
        public string targetEnemyTag;
        public int requiredCount = 1;
        public int currentCount = 0;
        public int rewardRyo = 300;
        public int rewardXp = 250;
        public string unlockCharacterId = "";
        public QuestStatus status = QuestStatus.Locked;
    }

    /// <summary>
    /// Gate 5 Complete 7-Chapter Main Storyline (Start -> Villages -> Climax -> Ending -> Post-Game)
    /// + Side Quests, Bounties, Scroll Collectibles, Environmental Seal Puzzle, Climb Trial & Arena!
    /// All cutscenes run via Camera + Animations + VFX + Audio WITHOUT Subtitles (TODO_SUBTITLE).
    /// </summary>
    public sealed class QuestAndStoryManager : MonoBehaviour
    {
        public static QuestAndStoryManager Instance { get; private set; }

        public List<QuestRecord> quests = new List<QuestRecord>();
        public string trackedQuestId = "MQ_01";
        public bool IsMainStoryFinished { get; private set; }
        public bool IsPostGameUnlocked { get; private set; }
        public bool IsCutscenePlaying { get; private set; }

        public event Action<QuestRecord> OnQuestUpdated;
        public event Action<QuestRecord> OnQuestCompleted;
        public event Action OnEndingReached;
        public event Action<int, int, string> OnGrantRewards; // (ryo, xp, unlockCharId)

        CharacterRosterDatabase _roster;
        Transform _spawnRoot;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");
            _spawnRoot = new GameObject("WorldActors_NPCsAndEnemies").transform;
            _spawnRoot.SetParent(transform, false);
            InitializeNewGameQuests();
        }

        void OnEnable()
        {
            EnemyAIController.OnAnyEnemyDefeated += HandleEnemyDefeated;
            VillageNPCController.OnNpcInteracted += HandleNpcInteracted;
        }

        void OnDisable()
        {
            EnemyAIController.OnAnyEnemyDefeated -= HandleEnemyDefeated;
            VillageNPCController.OnNpcInteracted -= HandleNpcInteracted;
        }

        void Start()
        {
            PopulateVillageNPCs();
            SpawnEnemiesForActiveQuests();
            SyncTrackedQuestWaypoint();
        }

        public void InitializeNewGameQuests()
        {
            quests.Clear();
            IsMainStoryFinished = false;
            IsPostGameUnlocked = false;

            // === 7 MAIN STORY CHAPTERS (Full Beginning -> Village Arcs -> Climax -> Ending -> Post-Game) ===
            AddQuest("MQ_01", 1, QuestCategory.MainStory, "Chương 1: Hỏa Chí Khởi Đầu",
                "Đánh bại 2 nhẫn giả trinh sát xâm nhập Rừng Chết gần Konoha", "ForestOfDeath",
                new Vector3(-210f, 8f, 115f), "SEQ_MQ01_INTRO", "mq01_scout", 2, 350, 220, "", QuestStatus.Active);

            AddQuest("MQ_02", 2, QuestCategory.MainStory, "Chương 2: Bão Cát Sunagakure",
                "Tới Làng Cát (Suna) hỗ trợ Kazekage Gaara đánh bại Deidara", "Suna",
                new Vector3(-1400f, 24f, -820f), "SEQ_MQ02_SUNA", "boss_deidara", 1, 700, 480, "Gaara", QuestStatus.Locked);

            AddQuest("MQ_03", 3, QuestCategory.MainStory, "Chương 3: Sương Mù Kirigakure",
                "Vượt Sóng Quốc tới Làng Sương Mù (Kiri) đánh bại Hoshigaki Kisame", "Kiri",
                new Vector3(1500f, -6f, -920f), "SEQ_MQ03_KIRI", "boss_kisame", 1, 900, 620, "", QuestStatus.Locked);

            AddQuest("MQ_04", 4, QuestCategory.MainStory, "Chương 4: Hội Nghị Ngũ Đại Kage",
                "Tới Thiết Quốc (Iron) phá vỡ cuộc tập kích của Uchiha Obito", "Iron",
                new Vector3(-100f, 166f, 1620f), "SEQ_MQ04_KUMO_IRON", "boss_obito", 1, 1100, 780, "Itachi", QuestStatus.Locked);

            AddQuest("MQ_05", 5, QuestCategory.MainStory, "Chương 5: Cơn Mưa Amegakure",
                "Đột nhập tháp thép Làng Mưa (Ame) và đánh bại Pain (Thiên Đạo)", "Ame",
                new Vector3(-800f, 19f, 120f), "SEQ_MQ05_AME_PAIN", "boss_pain", 1, 1400, 960, "", QuestStatus.Locked);

            AddQuest("MQ_06", 6, QuestCategory.MainStory, "Chương 6: Quyết Chiến Thung Lũng Tận Cùng",
                "Đối đầu cao trào với Uchiha Madara tại Thung Lũng Tận Cùng", "Valley",
                new Vector3(650f, 48f, 355f), "SEQ_MQ06_VALLEY_CLIMAX", "boss_madara", 1, 2000, 1400, "", QuestStatus.Locked);

            AddQuest("MQ_07", 7, QuestCategory.MainStory, "Chương 7: Bình Minh Nhẫn Giới",
                "Trở về gặp Hokage Tsunade tại Konoha khép lại đại chiến & mở Hậu Game", "Konoha",
                new Vector3(0f, 2f, -125f), "SEQ_MQ07_ENDING", "npc_tsunade_ending", 1, 3000, 2000, "Hinata", QuestStatus.Locked);

            // === SIDE QUESTS, BOUNTIES, SCROLLS, PUZZLE, CLIMB TRIAL, ARENA ===
            AddQuest("SQ_BOUNTY_SUNA", 10, QuestCategory.Bounty, "[Truy Nã] Khôi Lỗi Sư Sasori",
                "Hạ gục Boss Sasori tại rìa Sa Mạc Suna", "Suna",
                new Vector3(-1340f, 24f, -890f), "", "boss_sasori", 1, 850, 520, "", QuestStatus.Active);

            AddQuest("SQ_SCROLLS", 11, QuestCategory.CollectScroll, "[Thu Thập] 5 Cuộn Thư Cổ Đại",
                "Khám phá & thu thập 5 Cuộn Thư Nhẫn Thuật rải rác tại 5 Đại Quốc", "Konoha",
                new Vector3(35f, 2f, -90f), "", "scroll_collect", 5, 600, 400, "Shikamaru", QuestStatus.Active);

            AddQuest("SQ_SEAL_PUZZLE", 12, QuestCategory.EnvironmentalPuzzle, "[Giải Đố] Tam Ấn Uzushio",
                "Kích hoạt 3 cột phong ấn Chakra tại Tàn Tích Uzushio", "Uzushio",
                new Vector3(1050f, -6f, -780f), "", "uzushio_seal", 3, 750, 450, "", QuestStatus.Active);

            AddQuest("SQ_CLIMB_TRIAL", 13, QuestCategory.ClimbTrial, "[Thử Thách] Chinh Phục Vách 7 Hokage",
                "Leo bằng Chakra lên đỉnh Vách Đá 7 Hokage (độ cao Y >= 70m)", "Konoha",
                new Vector3(0f, 78f, 130f), "", "hokage_climb", 1, 500, 350, "RockLee", QuestStatus.Active);

            AddQuest("SQ_ARENA", 14, QuestCategory.Arena, "[Đấu Trường] Võ Đài Chūnin Konoha",
                "Đánh bại đối thủ võ đài tinh nhuệ tại Sân Tập Konoha", "Konoha",
                new Vector3(95f, 2f, -130f), "", "arena_challenger", 2, 650, 420, "Neji", QuestStatus.Active);

            trackedQuestId = "MQ_01";
        }

        void AddQuest(string id, int order, QuestCategory cat, string title, string obj, string reg,
                      Vector3 pos, string dlgSeq, string tag, int req, int ryo, int xp, string unlockChar, QuestStatus status)
        {
            quests.Add(new QuestRecord
            {
                questId = id, chapterOrder = order, category = cat, titleVi = title, objectiveVi = obj,
                targetRegionId = reg, targetWorldPos = pos, dialogueSequenceId = dlgSeq,
                targetEnemyTag = tag, requiredCount = req, currentCount = 0,
                rewardRyo = ryo, rewardXp = xp, unlockCharacterId = unlockChar, status = status
            });
        }

        public QuestRecord GetTrackedQuest()
        {
            var q = FindQuest(trackedQuestId);
            if (q != null && q.status == QuestStatus.Active) return q;
            for (int i = 0; i < quests.Count; i++)
                if (quests[i].status == QuestStatus.Active && quests[i].category == QuestCategory.MainStory)
                    return quests[i];
            for (int i = 0; i < quests.Count; i++)
                if (quests[i].status == QuestStatus.Active)
                    return quests[i];
            return null;
        }

        public QuestRecord FindQuest(string id)
        {
            for (int i = 0; i < quests.Count; i++)
                if (string.Equals(quests[i].questId, id, StringComparison.OrdinalIgnoreCase))
                    return quests[i];
            return null;
        }

        public void ReportObjectiveProgress(string objectiveTag, int delta = 1, bool fastCutscene = false)
        {
            for (int i = 0; i < quests.Count; i++)
            {
                var q = quests[i];
                if (q.status != QuestStatus.Active) continue;
                if (!string.Equals(q.targetEnemyTag, objectiveTag, StringComparison.OrdinalIgnoreCase)) continue;

                q.currentCount = Mathf.Min(q.requiredCount, q.currentCount + delta);
                OnQuestUpdated?.Invoke(q);
                if (q.currentCount >= q.requiredCount)
                    CompleteQuest(q, fastCutscene);
            }
        }

        public void CompleteQuest(QuestRecord q, bool fastCutscene = false)
        {
            if (q == null || q.status == QuestStatus.Completed) return;
            q.status = QuestStatus.Completed;
            q.currentCount = q.requiredCount;

            OnGrantRewards?.Invoke(q.rewardRyo, q.rewardXp, q.unlockCharacterId);
            OnQuestCompleted?.Invoke(q);
            WorldMapAndMinimapUI.Instance?.ShowBanner($"Hoàn Thành: {q.titleVi}", $"+{q.rewardRyo} Ryo • +{q.rewardXp} XP" + (string.IsNullOrEmpty(q.unlockCharacterId) ? "" : $" • Mở khóa {q.unlockCharacterId}!"));

            // Advance Main Story Chain MQ_01 -> MQ_02 -> ... -> MQ_07 -> Post-Game!
            if (q.category == QuestCategory.MainStory)
            {
                int nextOrder = q.chapterOrder + 1;
                QuestRecord nextMain = null;
                for (int i = 0; i < quests.Count; i++)
                    if (quests[i].category == QuestCategory.MainStory && quests[i].chapterOrder == nextOrder)
                        nextMain = quests[i];

                if (nextMain != null)
                {
                    nextMain.status = QuestStatus.Active;
                    trackedQuestId = nextMain.questId;
                    StartCoroutine(PlayChapterCutscene(nextMain.dialogueSequenceId, nextMain.targetWorldPos, fastCutscene));
                    SpawnEnemiesForQuest(nextMain);
                }
                else if (q.questId == "MQ_07")
                {
                    IsMainStoryFinished = true;
                    IsPostGameUnlocked = true;
                    StartCoroutine(PlayEndingCutscene(fastCutscene));
                }
            }

            SyncTrackedQuestWaypoint();
        }

        IEnumerator PlayChapterCutscene(string seqId, Vector3 focusPoint, bool fast)
        {
            IsCutscenePlaying = true;
            if (!string.IsNullOrEmpty(seqId) && DialogueRunner.Instance != null)
            {
                bool done = false;
                DialogueRunner.Instance.PlaySequence(seqId, () => done = true, fastMode: fast);
                float guard = 0f;
                while (!done && guard < (fast ? 1.5f : 10f)) { guard += Time.deltaTime; yield return null; }
            }
            IsCutscenePlaying = false;
        }

        IEnumerator PlayEndingCutscene(bool fast)
        {
            IsCutscenePlaying = true;
            var cam = NinjaThirdPersonCamera.Instance;
            if (cam != null && !fast) cam.cutsceneOverride = true;

            // Ending Dialogue sequence WITHOUT subtitles (TODO_SUBTITLE)
            if (DialogueRunner.Instance != null)
            {
                bool done = false;
                DialogueRunner.Instance.PlaySequence("SEQ_MQ07_ENDING", () => done = true, fastMode: fast);
                float t = 0f;
                while (!done && t < (fast ? 1.5f : 8f))
                {
                    t += Time.deltaTime;
                    if (!fast && Camera.main != null)
                    {
                        float ang = t * 18f;
                        Vector3 center = new Vector3(0f, 18f, -120f);
                        Camera.main.transform.position = center + new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * 35f, 12f, -Mathf.Cos(ang * Mathf.Deg2Rad) * 35f);
                        Camera.main.transform.LookAt(new Vector3(0f, 24f, 40f));
                    }
                    yield return null;
                }
            }

            if (cam != null) cam.cutsceneOverride = false;
            IsCutscenePlaying = false;

            WorldMapAndMinimapUI.Instance?.ShowBanner("CHIẾN THẮNG! HÒA BÌNH NHẪN GIỚI", "Hoàn thành mạch truyện chính • Mở khóa chế độ Hậu Game & Võ Đài Tái Đấu Boss!");
            OnEndingReached?.Invoke();
        }

        public void SyncTrackedQuestWaypoint()
        {
            var ui = WorldMapAndMinimapUI.Instance;
            if (ui == null) return;
            var q = GetTrackedQuest();
            if (q != null)
            {
                ui.ActiveQuestWaypoint = q.targetWorldPos;
                ui.ActiveQuestTitle = q.titleVi;
            }
            else
            {
                ui.ActiveQuestWaypoint = null;
                ui.ActiveQuestTitle = "Khám phá tự do Hậu Game";
            }
        }

        void HandleEnemyDefeated(EnemyAIController enemy)
        {
            if (enemy == null) return;
            OnGrantRewards?.Invoke(enemy.rewardRyo, enemy.rewardXp, "");
            if (!string.IsNullOrEmpty(enemy.questTagId))
                ReportObjectiveProgress(enemy.questTagId, 1, fastCutscene: false);
        }

        void HandleNpcInteracted(VillageNPCController npc)
        {
            if (npc == null) return;
            if (npc.npcId == "Tsunade")
                ReportObjectiveProgress("npc_tsunade_ending", 1, fastCutscene: false);
        }

        void PopulateVillageNPCs()
        {
            // Place iconic village Kages, Merchants, Mentors & Citizens across the open world using the 49-cast prefabs!
            SpawnNpc("Tsunade",    "Tsunade (Hokage V)",     "Konoha", new Vector3(0f, 2f, -125f),     VillageNPCRole.QuestGiver,      "SEQ_MQ01_INTRO");
            SpawnNpc("Iruka",      "Umino Iruka (Cửa Hàng)", "Konoha", new Vector3(-14f, 2f, -135f),   VillageNPCRole.ShopMerchant,    "SEQ_NPC_SHOP");
            SpawnNpc("Jiraiya",    "Jiraiya (Sư Phụ Kỹ Năng)","Konoha",new Vector3(14f, 2f, -135f),    VillageNPCRole.SkillMentor,     "SEQ_NPC_MENTOR");
            SpawnNpc("Konohamaru", "Konohamaru",             "Konoha", new Vector3(6f, 2f, -142f),     VillageNPCRole.VillagerCitizen, "SEQ_NPC_VILLAGER");
            SpawnNpc("Hinata",     "Hyuga Hinata",           "Konoha", new Vector3(-8f, 2f, -148f),    VillageNPCRole.VillagerCitizen, "SEQ_NPC_VILLAGER");
            SpawnNpc("Gaara",      "Gaara (Kazekage V)",     "Suna",   new Vector3(-1398f, 25f, -842f),VillageNPCRole.QuestGiver,      "SEQ_MQ02_SUNA");
            SpawnNpc("Onoki",      "Onoki (Tsuchikage)",     "Iwa",    new Vector3(-1248f, 150f,1105f),VillageNPCRole.QuestGiver,      "SEQ_NPC_VILLAGER");
            SpawnNpc("A",          "A (Raikage IV)",         "Kumo",   new Vector3(1352f, 236f, 1206f),VillageNPCRole.QuestGiver,      "SEQ_MQ04_KUMO_IRON");
            SpawnNpc("Mei",        "Mei Terumi (Mizukage)",  "Kiri",   new Vector3(1502f, -5f, -944f), VillageNPCRole.QuestGiver,      "SEQ_MQ03_KIRI");
            SpawnNpc("Konan",      "Konan",                  "Ame",    new Vector3(-796f, 20f, 156f),  VillageNPCRole.QuestGiver,      "SEQ_MQ05_AME_PAIN");
        }

        void SpawnNpc(string charId, string dispVi, string village, Vector3 pos, VillageNPCRole role, string dlgSeq)
        {
            GameObject go = InstantiateCastModel(charId, $"NPC_{charId}", pos);
            var ctrl = go.AddComponent<VillageNPCController>();
            ctrl.npcId = charId;
            ctrl.displayNameVi = dispVi;
            ctrl.villageId = village;
            ctrl.npcRole = role;
            ctrl.dialogueSequenceId = dlgSeq;
        }

        public void SpawnEnemiesForActiveQuests()
        {
            for (int i = 0; i < quests.Count; i++)
                if (quests[i].status == QuestStatus.Active)
                    SpawnEnemiesForQuest(quests[i]);
        }

        public EnemyAIController SpawnEnemiesForQuest(QuestRecord q)
        {
            if (q == null || string.IsNullOrEmpty(q.targetEnemyTag)) return null;
            if (q.targetEnemyTag.StartsWith("npc_") || q.targetEnemyTag == "scroll_collect" || q.targetEnemyTag == "uzushio_seal" || q.targetEnemyTag == "hokage_climb")
                return null;

            EnemyAIController last = null;
            if (q.questId == "MQ_01")
            {
                last = SpawnEnemy("Kabuto", "Nhẫn Giả Trinh Sát 1", EnemyTier.ChuninScout, ChakraElement.Wind, 3, 380, 35, q.targetWorldPos + new Vector3(-3, 0, 0), q.targetEnemyTag, 160, 120);
                last = SpawnEnemy("Sai",    "Nhẫn Giả Trinh Sát 2", EnemyTier.ChuninScout, ChakraElement.Fire, 3, 380, 35, q.targetWorldPos + new Vector3( 3, 0, 0), q.targetEnemyTag, 160, 120);
            }
            else if (q.questId == "MQ_02")
                last = SpawnEnemy("Deidara", "Boss: Deidara (Akatsuki)", EnemyTier.StoryBoss, ChakraElement.Earth, 8, 1600, 75, q.targetWorldPos, q.targetEnemyTag, 700, 480);
            else if (q.questId == "MQ_03")
                last = SpawnEnemy("Kisame",  "Boss: Hoshigaki Kisame",   EnemyTier.StoryBoss, ChakraElement.Water, 12, 2100, 92, q.targetWorldPos, q.targetEnemyTag, 900, 620);
            else if (q.questId == "MQ_04")
                last = SpawnEnemy("Obito",   "Boss: Uchiha Obito",       EnemyTier.StoryBoss, ChakraElement.Fire, 16, 2600, 110, q.targetWorldPos, q.targetEnemyTag, 1100, 780);
            else if (q.questId == "MQ_05")
                last = SpawnEnemy("Pain",    "Boss: Pain (Thiên Đạo)",   EnemyTier.StoryBoss, ChakraElement.Wind, 20, 3200, 128, q.targetWorldPos, q.targetEnemyTag, 1400, 960);
            else if (q.questId == "MQ_06")
                last = SpawnEnemy("Madara",  "Boss Cuối: Uchiha Madara", EnemyTier.StoryBoss, ChakraElement.Fire, 25, 4200, 152, q.targetWorldPos, q.targetEnemyTag, 2000, 1400);
            else if (q.questId == "SQ_BOUNTY_SUNA")
                last = SpawnEnemy("Sasori",  "Boss Truy Nã: Sasori",     EnemyTier.StoryBoss, ChakraElement.Earth, 10, 1800, 82, q.targetWorldPos, q.targetEnemyTag, 850, 520);
            else if (q.questId == "SQ_ARENA")
            {
                last = SpawnEnemy("RockLee", "Võ Sĩ Võ Đài 1", EnemyTier.EliteJonin, ChakraElement.Taijutsu, 6, 700, 55, q.targetWorldPos + new Vector3(-2, 0, 0), q.targetEnemyTag, 250, 180);
                last = SpawnEnemy("Neji",    "Võ Sĩ Võ Đài 2", EnemyTier.EliteJonin, ChakraElement.Taijutsu, 7, 780, 62, q.targetWorldPos + new Vector3( 2, 0, 0), q.targetEnemyTag, 300, 200);
            }
            return last;
        }

        public EnemyAIController SpawnEnemy(string castId, string nameVi, EnemyTier tier, ChakraElement elem, int lvl, float hp, float atk, Vector3 pos, string tag, int ryo, int xp)
        {
            GameObject go = InstantiateCastModel(castId, $"Enemy_{castId}_{tag}", pos);
            if (!go.TryGetComponent<CapsuleCollider>(out var col))
                col = go.AddComponent<CapsuleCollider>();
            col.height = 1.75f; col.radius = 0.45f; col.center = new Vector3(0f, 0.88f, 0f);
            var ai = go.AddComponent<EnemyAIController>();
            ai.enemyId = castId;
            ai.displayNameVi = nameVi;
            ai.tier = tier;
            ai.element = elem;
            ai.level = lvl;
            ai.maxHp = hp;
            ai.currentHp = hp;
            ai.attackPower = atk;
            ai.questTagId = tag;
            ai.rewardRyo = ryo;
            ai.rewardXp = xp;
            return ai;
        }

        GameObject InstantiateCastModel(string castId, string objName, Vector3 pos)
        {
            var entry = _roster != null ? _roster.FindById(castId) : null;
            GameObject go;
            if (entry != null && entry.prefab != null)
            {
                go = Instantiate(entry.prefab, pos, Quaternion.identity, _spawnRoot);
                go.name = objName;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = objName;
                go.transform.SetParent(_spawnRoot, false);
                go.transform.position = pos;
            }
            return go;
        }
    }
}
