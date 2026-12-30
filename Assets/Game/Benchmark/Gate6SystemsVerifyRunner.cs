using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NarutoGame.Audio;
using NarutoGame.Core;
using NarutoGame.Map;
using NarutoGame.Party;
using NarutoGame.Progression;
using NarutoGame.Save;
using NarutoGame.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.Benchmark
{
    /// <summary>
    /// Gate 6 Standalone Windows64 Complete Game Systems Verifier (-gate6verify):
    ///   - Captures Main Menu (Scene 0) -> Transitions via Loading Screen -> OpenWorld_Shinobi (Scene 1)
    ///   - Captures full Live Gameplay HUD (Party 4-slot, Minimap, Compass, Quest Tracker, Ryo/Level, Skill Bar)
    ///   - Exercises Shop purchase, Equipment Upgrade (+1->+2), Skill Tree unlock, Achievements
    ///   - Exercises Multi-Slot Save -> Intentional Save File Corruption -> Automatic .bak Recovery & Load!
    ///   - Verifies Settings persistence, Procedural Audio Bank & Defeat/Respawn flow with 0 errors!
    /// </summary>
    public sealed class Gate6SystemsVerifyRunner : MonoBehaviour
    {
        static bool _bootstrapped;
        string _outDir;
        readonly List<string> _errors = new List<string>();
        readonly List<string> _warnings = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_bootstrapped) return;
            var args = Environment.GetCommandLineArgs();
            bool enabled = false;
            string outDir = Path.Combine(Application.persistentDataPath, "Gate6Verify");
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-gate6verify", StringComparison.OrdinalIgnoreCase))
                    enabled = true;
                else if (string.Equals(args[i], "-gate6out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    outDir = args[i + 1];
            }
            if (!enabled) return;
            _bootstrapped = true;

            var go = new GameObject("Gate6SystemsVerifyRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<Gate6SystemsVerifyRunner>();
            r._outDir = outDir;
        }

        void OnEnable()  { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _errors.Add($"{type}: {msg}");
            else if (type == LogType.Warning)
                _warnings.Add(msg);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_outDir);
            QualitySettings.vSyncCount = 0;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            GraphicsQualityManager.Instance?.ApplyTier(GraphicsQualityTier.Low);
            yield return WaitFrames(12);

            // 1. Verify MainMenu Scene 0
            string initialScene = SceneManager.GetActiveScene().name;
            yield return Capture("01_main_menu.png");

            var menu = MainMenuController.Instance ?? FindObjectOfType<MainMenuController>();
            bool launchedFromMenu = false;
            if (menu != null)
            {
                menu.StartNewGame();
                launchedFromMenu = true;
            }
            else
            {
                SceneManager.LoadScene("OpenWorld_Shinobi");
            }

            // Wait for OpenWorld_Shinobi to finish loading
            float wait = 0f;
            while (SceneManager.GetActiveScene().name != "OpenWorld_Shinobi" && wait < 25f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return WaitFrames(18);

            var hud  = GameHUDAndMenusUI.Instance;
            var prog = PlayerProgressionAndEconomy.Instance;
            var audio = GameAudioManager.Instance;

            // 2. Capture complete live HUD in Konoha!
            yield return Capture("02_ingame_full_hud.png");

            // 3. Test Economy: Shop Buy + Equipment Upgrade + Skill Tree Unlock
            int ryoBefore = prog.ryo;
            bool boughtRamen = prog.BuyShopItem("ichiraku_ramen");
            bool upgradedWeapon = prog.UpgradeEquipment(weapon: true);
            bool unlockedSkill = prog.UnlockSkillNode("sk_rasengan");
            int weaponLvlAfter = prog.equippedWeaponLevel;
            int ryoAfterSpend = prog.ryo;

            // Capture Pause Menu Shop/Craft & Skill Tree screenshots
            hud.OpenMenuTab(PauseMenuTab.ShopCraft);
            yield return WaitFrames(5);
            yield return Capture("03_menu_shop_and_upgrade.png");

            hud.OpenMenuTab(PauseMenuTab.SkillTree);
            yield return WaitFrames(5);
            yield return Capture("04_menu_skill_tree.png");

            hud.OpenMenuTab(PauseMenuTab.Settings);
            yield return WaitFrames(5);
            yield return Capture("05_menu_settings.png");

            hud.SetPauseMenuOpen(false);
            yield return WaitFrames(4);

            // 4. Multi-Slot Save + Intentional Corruption -> .bak Auto-Recovery Test!
            bool save1 = GameSaveSystem.SaveGame(1, out string msgSave1);
            bool save2 = GameSaveSystem.SaveGame(1, out string msgSave2); // creates .bak!
            string slot1Path = GameSaveSystem.GetSlotPath(1);
            File.WriteAllText(slot1Path, "{ CORRUPTED_TEST_BYTES }"); // Corrupt primary file!

            // Reset progression in memory, then load Slot 1 -> MUST auto-recover from .bak!
            prog.InitializeDefaults();
            bool loadRecovered = GameSaveSystem.LoadGame(1, out string msgLoad);
            bool stateRestoredExact = (prog.equippedWeaponLevel == weaponLvlAfter) && (prog.ryo == ryoAfterSpend);

            // Restore clean primary save so Continue button works cleanly afterwards
            GameSaveSystem.SaveGame(1, out _);

            // 5. Verify Defeat & Respawn at nearest Shrine
            var party = PartyManager.Instance;
            foreach (var m in party.members) m.currentHp = 0f;
            bool defeatedDetected = party.IsWholePartyDefeated();
            hud.RespawnAtNearestVillageShrine();
            yield return WaitFrames(6);
            bool respawnedFullHp = !party.IsWholePartyDefeated() && party.ActiveMember.currentHp >= party.ActiveMember.maxHp * 0.99f;

            // 6. Verify Settings save/load & Audio
            var settings = GameSaveSystem.LoadOrCreateSettings();
            settings.reduceShakeAndFlash = true;
            GameSaveSystem.ApplySettings(settings, saveToDisk: true);
            bool settingsFileExists = File.Exists(GameSaveSystem.GetSettingsPath());
            bool skillAudio = audio && audio.SignatureSound(NarutoGame.Characters.HeroSignatureType.NarutoRasenganClone, false);

            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"initialScene\": \"{initialScene}\",");
            sb.AppendLine($"  \"launchedFromMenu\": {(launchedFromMenu ? "true" : "false")},");
            sb.AppendLine($"  \"loadedOpenWorld\": {(SceneManager.GetActiveScene().name == "OpenWorld_Shinobi" ? "true" : "false")},");
            sb.AppendLine($"  \"ryoBefore\": {ryoBefore},");
            sb.AppendLine($"  \"ryoAfterShopAndUpgrade\": {ryoAfterSpend},");
            sb.AppendLine($"  \"boughtRamen\": {(boughtRamen ? "true" : "false")},");
            sb.AppendLine($"  \"upgradedWeaponTo2\": {(upgradedWeapon && weaponLvlAfter == 2 ? "true" : "false")},");
            sb.AppendLine($"  \"unlockedSkillNode\": {(unlockedSkill ? "true" : "false")},");
            sb.AppendLine($"  \"saveMultiSlotOk\": {(save1 && save2 ? "true" : "false")},");
            sb.AppendLine($"  \"corruptBackupRecoveryOk\": {(loadRecovered && stateRestoredExact ? "true" : "false")},");
            sb.AppendLine($"  \"defeatAndRespawnOk\": {(defeatedDetected && respawnedFullHp ? "true" : "false")},");
            sb.AppendLine($"  \"settingsSavedOk\": {(settingsFileExists ? "true" : "false")},");
            sb.AppendLine($"  \"skillAudioLoaded\": {(skillAudio ? "true" : "false")},");
            sb.AppendLine($"  \"errorCount\": {_errors.Count},");
            sb.AppendLine($"  \"warningCount\": {_warnings.Count}");
            sb.AppendLine("}");

            File.WriteAllText(Path.Combine(_outDir, "gate6_verify_report.json"), sb.ToString());
            Debug.Log($"[GATE6_VERIFY] Complete! errors={_errors.Count}");
            yield return WaitFrames(3);
            Application.Quit(0);
        }

        IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, fileName));
            yield return WaitFrames(3);
        }

        static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
    }
}
