using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NarutoGame.Core;
using NarutoGame.Enemies;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Progression;
using NarutoGame.Quests;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Save
{
    public enum GameDifficulty { Easy = 0, Normal = 1, Hard = 2 }

    [Serializable]
    public sealed class UserSettingsData
    {
        public int settingsVersion = 2;
        public int graphicsTier = 0;         // 0=Thấp, 1=Trung bình, 2=Cao
        public int resolutionWidth = 1920;
        public int resolutionHeight = 1080;
        public bool fullscreen = false;
        public bool vsync = false;
        public int fpsCap = 0;               // 0=Unlimited, 30, 60, 120
        public float skillVolume = Audio.GameAudioManager.DefaultSkillVolume;
        public float sfxVolume = 0.75f;
        public float cameraSensitivity = 2.4f;
        public int difficulty = 1;           // 0=Dễ, 1=Thường, 2=Khó
        public bool reduceShakeAndFlash = false;
        public bool enableGamepadRumble = true;
        public bool aimAssistLockOn = true;
        public string keyInteract = "G";
        public string keySkill = "E";
        public string keyUltimate = "X";
        public string keyMap = "M";
    }

    [Serializable]
    public sealed class SavedMemberSnap
    {
        public string id;
        public float hp;
        public float chakra;
    }

    [Serializable]
    public sealed class SavedQuestSnap
    {
        public string id;
        public int status;
        public int count;
    }

    [Serializable]
    public sealed class SavedItemSnap { public string id; public int count; }

    [Serializable]
    public sealed class SavedSkillSnap { public string id; public int rank; }

    [Serializable]
    public sealed class GameSaveSlotData
    {
        public int saveVersion = 1;
        public string savedAtIso;
        public string regionNameVi;
        public float px, py, pz;
        public int activePartyIndex;
        public float timeOfDayHours;
        public int ryo;
        public int level;
        public int currentXp;
        public int skillPoints;
        public int weaponLevel;
        public int armorLevel;
        public bool mainStoryFinished;
        public bool postGameUnlocked;
        public string trackedQuestId;
        public List<SavedMemberSnap> party = new List<SavedMemberSnap>();
        public List<SavedQuestSnap> quests = new List<SavedQuestSnap>();
        public List<SavedItemSnap> items = new List<SavedItemSnap>();
        public List<SavedSkillSnap> skills = new List<SavedSkillSnap>();
        public List<string> unlockedChars = new List<string>();
        public List<string> unlockedAchievements = new List<string>();
        public string sha256Checksum;
    }

    /// <summary>
    /// Gate 6 Multi-Slot Save/Load System (Slots 0..3) + Settings Persistence:
    ///   - Atomic JSON save + .bak backup + SHA-256 corruption detection & fallback
    ///   - Companion binary Fog-of-War file (fog_slotN.bin)
    ///   - Zero PlayerPrefs for save data — stored cleanly under Application.persistentDataPath/Saves/
    /// </summary>
    public static class GameSaveSystem
    {
        public const int CurrentSaveVersion = 1;
        public static int PendingLoadSlotOnSceneStart = -1; // -1 = New Game, 0..3 = Load Slot
        public static UserSettingsData CachedSettings { get; private set; }

        internal static string AuditSaveDirectory { get; set; }

        public static string SavesDirectory
        {
            get
            {
                string dir = AuditSaveDirectory ?? Path.Combine(Application.persistentDataPath, "Saves");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string GetSlotPath(int slot) => Path.Combine(SavesDirectory, $"save_slot{slot}.json");
        public static string GetSettingsPath()     => Path.Combine(SavesDirectory, "user_settings.json");

        public static bool SlotExists(int slot) => File.Exists(GetSlotPath(slot)) || File.Exists(GetSlotPath(slot) + ".bak");

        public static int FindMostRecentSlot()
        {
            int best = -1;
            DateTime bestTime = DateTime.MinValue;
            for (int s = 0; s <= 3; s++)
            {
                string p = GetSlotPath(s);
                if (!File.Exists(p)) continue;
                var t = File.GetLastWriteTimeUtc(p);
                if (t > bestTime) { bestTime = t; best = s; }
            }
            return best;
        }

        public static string GetSlotSummaryVi(int slot)
        {
            var data = ReadSlotRaw(slot, out bool recoveredFromBackup, out string err);
            if (data == null) return $"Ô Lưu {slot}: [Trống]";
            string tag = recoveredFromBackup ? " (Đã khôi phục .bak)" : "";
            return $"Ô {slot}: Cấp {data.level} • {data.regionNameVi} • {data.ryo} Ryo • {data.savedAtIso}{tag}";
        }

        public static bool SaveGame(int slot, out string messageVi)
        {
            try
            {
                var data = new GameSaveSlotData
                {
                    saveVersion = CurrentSaveVersion,
                    savedAtIso = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    timeOfDayHours = WeatherAndDayNightManager.Instance != null ? WeatherAndDayNightManager.Instance.timeOfDayHours : 14.5f
                };

                Transform p = NinjaPlayerController.Instance != null ? NinjaPlayerController.Instance.ActiveActor : null;
                if (p == null && PartyManager.Instance != null && PartyManager.Instance.ActiveMember != null)
                    p = PartyManager.Instance.ActiveMember.actorObject?.transform;

                Vector3 pos = p != null ? p.position : new Vector3(0f, 2f, -145f);
                data.px = pos.x; data.py = pos.y; data.pz = pos.z;
                data.regionNameVi = WorldRegionCatalog.FindNearestRegion(pos).displayNameVi;

                var party = PartyManager.Instance;
                if (party != null)
                {
                    data.activePartyIndex = party.activeIndex;
                    foreach (var m in party.members)
                        data.party.Add(new SavedMemberSnap { id = m.characterId, hp = m.currentHp, chakra = m.currentChakra });
                }

                var prog = PlayerProgressionAndEconomy.Instance;
                if (prog != null)
                {
                    data.ryo = prog.ryo;
                    data.level = prog.level;
                    data.currentXp = prog.currentXp;
                    data.skillPoints = prog.skillPoints;
                    data.weaponLevel = prog.equippedWeaponLevel;
                    data.armorLevel = prog.equippedArmorLevel;
                    data.unlockedChars.AddRange(prog.unlockedCharacters);
                    foreach (var it in prog.inventory) data.items.Add(new SavedItemSnap { id = it.itemId, count = it.count });
                    foreach (var sk in prog.skillTree) data.skills.Add(new SavedSkillSnap { id = sk.skillId, rank = sk.currentRank });
                    foreach (var ac in prog.achievements) if (ac.unlocked) data.unlockedAchievements.Add(ac.id);
                }

                var qm = QuestAndStoryManager.Instance;
                if (qm != null)
                {
                    data.trackedQuestId = qm.trackedQuestId;
                    data.mainStoryFinished = qm.IsMainStoryFinished;
                    data.postGameUnlocked = qm.IsPostGameUnlocked;
                    foreach (var q in qm.quests)
                        data.quests.Add(new SavedQuestSnap { id = q.questId, status = (int)q.status, count = q.currentCount });
                }

                // Compute integrity checksum
                data.sha256Checksum = "";
                string unsignedJson = JsonUtility.ToJson(data, false);
                data.sha256Checksum = ComputeSha256(unsignedJson);
                string finalJson = JsonUtility.ToJson(data, true);

                string path = GetSlotPath(slot);
                string tmp = path + ".tmp";
                string bak = path + ".bak";
                File.WriteAllText(tmp, finalJson, Encoding.UTF8);
                if (File.Exists(path)) File.Copy(path, bak, true);
                File.Copy(tmp, path, true);
                File.Delete(tmp);

                // Save companion 2048x2048 binary Fog-of-War map!
                if (FogOfWarSystem.Instance != null)
                    FogOfWarSystem.Instance.SaveFogToFile(FogOfWarSystem.GetFogSavePath(slot));

                messageVi = $"Đã lưu thành công vào Ô {slot} ({data.regionNameVi})!";
                return true;
            }
            catch (Exception ex)
            {
                messageVi = $"Lỗi lưu game Ô {slot}: {ex.Message}";
                Debug.LogError($"[SAVE] {messageVi}");
                return false;
            }
        }

        public static bool LoadGame(int slot, out string messageVi)
        {
            var data = ReadSlotRaw(slot, out bool recoveredBak, out string err);
            if (data == null)
            {
                messageVi = $"Không thể tải Ô {slot}: {err}";
                return false;
            }

            // 1. Restore Fog binary FIRST
            if (FogOfWarSystem.Instance != null)
                FogOfWarSystem.Instance.LoadFogFromFile(FogOfWarSystem.GetFogSavePath(slot));

            // 2. Restore Player position & stream surrounding world chunks immediately
            Vector3 pos = new Vector3(data.px, data.py, data.pz);
            if (NinjaPlayerController.Instance != null)
                NinjaPlayerController.Instance.TeleportTo(pos);
            else if (WorldChunkStreamer.Instance != null)
                WorldChunkStreamer.Instance.ForceStreamImmediate(pos);

            // 3. Restore Time & Weather
            if (WeatherAndDayNightManager.Instance != null)
                WeatherAndDayNightManager.Instance.SetTimeOfDay(data.timeOfDayHours, pauseCycle: false);

            // 4. Restore Progression, Economy, Inventory, Skill Tree, Achievements
            var prog = PlayerProgressionAndEconomy.Instance;
            if (prog != null)
            {
                prog.ryo = data.ryo;
                prog.level = Mathf.Max(1, data.level);
                prog.currentXp = data.currentXp;
                prog.skillPoints = data.skillPoints;
                prog.equippedWeaponLevel = Mathf.Max(1, data.weaponLevel);
                prog.equippedArmorLevel = Mathf.Max(1, data.armorLevel);
                if (data.unlockedChars.Count > 0) prog.unlockedCharacters = new List<string>(data.unlockedChars);

                foreach (var it in data.items)
                {
                    var dst = prog.FindItem(it.id);
                    if (dst != null) dst.count = it.count;
                }
                foreach (var sk in data.skills)
                {
                    var dst = prog.skillTree.Find(x => x.skillId == sk.id);
                    if (dst != null) dst.currentRank = sk.rank;
                }
                foreach (var ac in prog.achievements)
                    ac.unlocked = data.unlockedAchievements.Contains(ac.id);
                prog.ApplyBonusesToParty();
            }

            // 5. Restore Party HP/Chakra/Active index
            var party = PartyManager.Instance;
            if (party != null)
            {
                foreach (var member in party.members)
                {
                    var saved = data.party.Find(s => s.id == member.characterId);
                    if (saved == null) continue;
                    member.currentHp = Mathf.Clamp(saved.hp, 1f, member.maxHp);
                    member.currentChakra = Mathf.Clamp(saved.chakra, 0f, member.maxChakra);
                }
                party.SwitchToIndex(Mathf.Clamp(data.activePartyIndex, 0, Mathf.Max(0, party.members.Count - 1)));
            }

            // 6. Restore Quests
            var qm = QuestAndStoryManager.Instance;
            if (qm != null)
            {
                qm.trackedQuestId = data.trackedQuestId;
                foreach (var sq in data.quests)
                {
                    var q = qm.FindQuest(sq.id);
                    if (q != null)
                    {
                        q.status = (QuestStatus)sq.status;
                        q.currentCount = sq.count;
                    }
                }
                qm.SyncTrackedQuestWaypoint();
            }

            messageVi = recoveredBak
                ? $"File lưu gốc bị lỗi — đã tự động khôi phục thành công từ bản sao lưu Ô {slot}!"
                : $"Đã tải thành công Ô {slot} (Cấp {data.level} • {data.regionNameVi})!";
            return true;
        }

        public static GameSaveSlotData ReadSlotRaw(int slot, out bool recoveredFromBackup, out string errorVi)
        {
            recoveredFromBackup = false;
            errorVi = "";
            string path = GetSlotPath(slot);
            if (TryParseAndVerify(path, out var data)) return data;

            string bak = path + ".bak";
            if (File.Exists(bak) && TryParseAndVerify(bak, out var bakData))
            {
                recoveredFromBackup = true;
                return bakData;
            }
            errorVi = File.Exists(path) ? "Tệp lưu bị hỏng dữ liệu hoặc sai mã kiểm tra SHA-256." : "Chưa có dữ liệu lưu.";
            return null;
        }

        static bool TryParseAndVerify(string path, out GameSaveSlotData data)
        {
            data = null;
            if (!File.Exists(path)) return false;
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                var parsed = JsonUtility.FromJson<GameSaveSlotData>(json);
                if (parsed == null || parsed.saveVersion != CurrentSaveVersion) return false;

                string storedHash = parsed.sha256Checksum ?? "";
                parsed.sha256Checksum = "";
                string computed = ComputeSha256(JsonUtility.ToJson(parsed, false));
                if (!string.Equals(storedHash, computed, StringComparison.OrdinalIgnoreCase))
                    return false;
                parsed.sha256Checksum = storedHash;
                data = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        // === SETTINGS PERSISTENCE ===
        public static UserSettingsData LoadOrCreateSettings()
        {
            if (CachedSettings != null) return CachedSettings;
            string p = GetSettingsPath();
            if (File.Exists(p))
            {
                try { CachedSettings = JsonUtility.FromJson<UserSettingsData>(File.ReadAllText(p, Encoding.UTF8)); }
                catch { CachedSettings = null; }
            }
            if (CachedSettings == null) CachedSettings = new UserSettingsData();
            if (CachedSettings.settingsVersion < 2)
            {
                CachedSettings.skillVolume = Audio.GameAudioManager.DefaultSkillVolume;
                CachedSettings.settingsVersion = 2;
            }
            ApplySettings(CachedSettings, saveToDisk: false);
            return CachedSettings;
        }

        public static void ApplySettings(UserSettingsData s, bool saveToDisk = true)
        {
            if (s == null) return;
            CachedSettings = s;

            if (GraphicsQualityManager.Instance != null)
            {
                GraphicsQualityManager.Instance.ApplyTier((GraphicsQualityTier)Mathf.Clamp(s.graphicsTier, 0, 2));
                GraphicsQualityManager.Instance.SetDisplayMode(s.fullscreen, s.resolutionWidth, s.resolutionHeight, savePref: false);
                GraphicsQualityManager.Instance.SetVSync(s.vsync);
                GraphicsQualityManager.Instance.SetTargetFrameRate(s.fpsCap > 0 ? s.fpsCap : -1);
            }

            if (NinjaThirdPersonCamera.Instance != null)
            {
                NinjaThirdPersonCamera.Instance.mouseSensitivity = s.cameraSensitivity;
                NinjaThirdPersonCamera.Instance.reduceCameraShake = s.reduceShakeAndFlash;
                NinjaThirdPersonCamera.Instance.enableGamepadRumble = s.enableGamepadRumble;
            }

            EnemyAIController.GlobalDifficultyMultiplier = s.difficulty == 0 ? 0.75f : (s.difficulty == 2 ? 1.45f : 1.0f);

            Audio.GameAudioManager.Instance?.SetVolumes(s.skillVolume, s.sfxVolume);

            if (saveToDisk)
            {
                try { File.WriteAllText(GetSettingsPath(), JsonUtility.ToJson(s, true), Encoding.UTF8); }
                catch { }
            }
        }

        internal static string ComputeSha256(string text)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
            var sb = new StringBuilder(64);
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }
    }
}
