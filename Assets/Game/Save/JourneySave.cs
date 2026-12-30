using System;
using System.IO;
using NarutoGame.Combat;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Progression;
using NarutoGame.VerticalSlice;
using UnityEngine;

namespace NarutoGame.Save
{
    // Six-village coordinates and inventory are independent of campaign slots.
    [Serializable]
    internal sealed class JourneySave
    {
        internal const string FileName = "six_villages.json";
        public int version = 3;
        public string village, savedAt, doorId;
        public bool atGate, hasWaypoint;
        public Vector3 position;
        public Vector2 waypoint;
        public float yaw, hp, chakra, stamina, skillCooldown, ultimateCooldown;
        public int ryo, ramen, trials, upgHp, upgChakra, upgAtk, upgDef;
        public string checksum;
        public int stamps;

        internal static JourneySave Capture(VerticalSliceAnimeHUD hud)
        {
            var world = ShinobiWorldRegionManager.Instance;
            var actor = NinjaPlayerController.Instance;
            var hero = PartyManager.Instance?.ActiveMember;
            var wallet = PlayerProgressionAndEconomy.Instance;
            var meal = wallet?.FindItem("ichiraku_ramen");
            if (!world || !actor || !actor.ActiveActor || hero == null || !hero.IsAlive || meal == null) return null;
            // Never resume mid-air, underwater, in a fight or behind a re-closed door.
            bool gate = actor.mode != NinjaLocomotionMode.Grounded ||
                CombatController.Instance?.IsInCombat == true ||
                !string.IsNullOrEmpty(KonohaDoorManager.Instance?.CurrentInteriorNameVi);
            return new JourneySave
            {
                village = world.ActiveVillageId, savedAt = DateTime.Now.ToString("dd/MM HH:mm"),
                atGate = gate, position = actor.ActiveActor.position, yaw = actor.ActiveActor.eulerAngles.y,
                hp = hero.currentHp, chakra = hero.currentChakra, stamina = hero.currentStamina,
                skillCooldown = hero.skillCooldown, ultimateCooldown = hero.ultimateCooldown,
                ryo = wallet.ryo, ramen = meal.count,
                trials = hud.Trials, upgHp = hud.UpgHp, upgChakra = hud.UpgChakra, upgAtk = hud.UpgAtk, upgDef = hud.UpgDef,
                hasWaypoint = hud.Waypoint.HasValue,
                waypoint = hud.Waypoint.GetValueOrDefault(), doorId = hud.PinnedDoorId,
                stamps = hud.Stamps
            };
        }

        internal bool Restore(VerticalSliceAnimeHUD hud)
        {
            var world = ShinobiWorldRegionManager.Instance;
            var player = NinjaPlayerController.Instance;
            var hero = PartyManager.Instance?.ActiveMember;
            var wallet = PlayerProgressionAndEconomy.Instance;
            var item = wallet?.FindItem("ichiraku_ramen");
            if (!world || !player || !player.ActiveActor || hero == null || item == null) return false;

            // Activate the destination geometry before testing a saved position.
            world.FastTravelToVillage(village, false);
            if (!atGate)
            {
                float floor = VerticalSliceSpawnAligner.SampleKonohaFloorY(position.x,position.z,float.NaN,position.y);
                if (Mathf.Abs(floor - position.y) < .35f && CanStand(player.ActiveActor, floor))
                {
                    player.ActiveActor.rotation = Quaternion.Euler(0, yaw, 0);
                    player.TeleportTo(position);
                }
                else atGate = true;
            }
            hud.Trials = Mathf.Clamp(trials, 0, 63);
            hud.UpgHp = Mathf.Clamp(upgHp, 0, VerticalSliceAnimeHUD.MaxUpgradeLevel);
            hud.UpgChakra = Mathf.Clamp(upgChakra, 0, VerticalSliceAnimeHUD.MaxUpgradeLevel);
            hud.UpgAtk = Mathf.Clamp(upgAtk, 0, VerticalSliceAnimeHUD.MaxUpgradeLevel);
            hud.UpgDef = Mathf.Clamp(upgDef, 0, VerticalSliceAnimeHUD.MaxUpgradeLevel);
            hud.ApplyShinobiUpgrades(healDelta: false);
            hero.currentHp = Mathf.Clamp(hp, 1, hero.maxHp);
            hero.currentChakra = Mathf.Clamp(chakra, 0, hero.maxChakra);
            hero.currentStamina = Mathf.Clamp(stamina, 0, hero.maxStamina);
            hero.skillCooldown = Mathf.Max(0, skillCooldown);
            hero.ultimateCooldown = Mathf.Max(0, ultimateCooldown);
            wallet.ryo = ryo;
            item.count = ramen;
            hud.Stamps = stamps;
            hud.RestoreWaypoint(hasWaypoint ? waypoint : (Vector2?)null, doorId);
            return true;
        }

        bool CanStand(Transform actor, float floor)
        {
            Vector3 p = new Vector3(position.x, floor, position.z);
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * .49f, p + Vector3.up * 1.29f,
                         .375f, ~0, QueryTriggerInteraction.Ignore))
                if (c.transform != actor && !c.transform.IsChildOf(actor)) return false;
            return true;
        }

        internal static JourneySave Read(string path, out bool recovered)
        {
            var data = ReadValid(path);
            recovered = data == null && File.Exists(path + ".bak");
            return data ?? ReadValid(path + ".bak");
        }

        static JourneySave ReadValid(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                string rawText = File.ReadAllText(path);
                var data = JsonUtility.FromJson<JourneySave>(rawText);
                if (data == null || (data.version != 1 && data.version != 2 && data.version != 3) || data.ryo < 0 || data.ramen < 0 ||
                    data.stamps < 0 || data.stamps > 63 || data.trials < 0 || data.trials > 63 ||
                    data.upgHp < 0 || data.upgChakra < 0 || data.upgAtk < 0 || data.upgDef < 0 ||
                    (data.version == 1 && data.stamps != 0) ||
                    data.hp <= 0 || ShinobiWorldRegionManager.FindVillage(data.village).id != data.village) return null;
                var expected = data.checksum;
                data.checksum = "";
                var payload = JsonUtility.ToJson(data);
                // Preserve exact verification for legacy v1 and v2 save files.
                if (data.version == 1) payload = payload.Replace(",\"stamps\":0}", "}");
                if (data.version == 2 && !rawText.Contains("\"trials\":"))
                    payload = payload.Replace(",\"trials\":0,\"upgHp\":0,\"upgChakra\":0,\"upgAtk\":0,\"upgDef\":0", "");
                return GameSaveSystem.ComputeSha256(payload) == expected ? data : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                return null;
            }
        }

        internal void Write(string path)
        {
            version = 3;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            checksum = "";
            checksum = GameSaveSystem.ComputeSha256(JsonUtility.ToJson(this));
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(this));
            if (ReadValid(temp) == null) throw new IOException("Checkpoint validation failed.");
            if (!File.Exists(path)) File.Move(temp, path);
            else File.Replace(temp, path, ReadValid(path) != null ? path + ".bak" : null);
        }
    }
}
