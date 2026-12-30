using System;
using NarutoGame.Audio;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.Progression;
using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    public sealed class VillageTrialDef
    {
        public string villageId;
        public string villageNameVi;
        public string characterId;
        public string guardianNameVi;
        public string titleVi;
        public float maxHp;
        public float attackPower;
        public int firstClearRyo;
        public int replayRyo;
        public int bit;
        public Color accent;
    }

    public sealed partial class VerticalSliceAnimeHUD
    {
        public static readonly VillageTrialDef[] VillageTrialCatalog =
        {
            new VillageTrialDef
            {
                villageId = "Konoha", villageNameVi = "Làng Lá", characterId = "Kakashi",
                guardianNameVi = "Hatake Kakashi", titleVi = "Thử Thách Lôi Truyền",
                maxHp = 1600f, attackPower = 56f, firstClearRyo = 300, replayRyo = 75, bit = 1,
                accent = new Color(0.46f, 0.88f, 0.42f, 1f)
            },
            new VillageTrialDef
            {
                villageId = "Suna", villageNameVi = "Làng Cát", characterId = "Gaara",
                guardianNameVi = "Gaara", titleVi = "Thử Thách Sa Phược Cữu",
                maxHp = 1850f, attackPower = 60f, firstClearRyo = 300, replayRyo = 75, bit = 2,
                accent = new Color(0.96f, 0.70f, 0.28f, 1f)
            },
            new VillageTrialDef
            {
                villageId = "Kiri", villageNameVi = "Làng Sương Mù", characterId = "Kisame",
                guardianNameVi = "Hoshigaki Kisame", titleVi = "Thử Thách Đại Giao Đạn",
                maxHp = 2000f, attackPower = 64f, firstClearRyo = 300, replayRyo = 75, bit = 4,
                accent = new Color(0.32f, 0.84f, 0.90f, 1f)
            },
            new VillageTrialDef
            {
                villageId = "Kumo", villageNameVi = "Làng Mây", characterId = "KillerBee",
                guardianNameVi = "Killer Bee", titleVi = "Thử Thách Thất Kiếm Vũ",
                maxHp = 2100f, attackPower = 68f, firstClearRyo = 300, replayRyo = 75, bit = 8,
                accent = new Color(0.98f, 0.86f, 0.34f, 1f)
            },
            new VillageTrialDef
            {
                villageId = "Iwa", villageNameVi = "Làng Đá", characterId = "Deidara",
                guardianNameVi = "Deidara", titleVi = "Thử Thách Đất Sét Nổ C2",
                maxHp = 2200f, attackPower = 70f, firstClearRyo = 300, replayRyo = 75, bit = 16,
                accent = new Color(0.88f, 0.46f, 0.28f, 1f)
            },
            new VillageTrialDef
            {
                villageId = "Ame", villageNameVi = "Làng Mưa", characterId = "Pain",
                guardianNameVi = "Pain (Thiên Đạo)", titleVi = "Thử Thách Thần La Thiên Chinh",
                maxHp = 2500f, attackPower = 76f, firstClearRyo = 300, replayRyo = 75, bit = 32,
                accent = new Color(0.42f, 0.78f, 1.00f, 1f)
            }
        };

        EnemyAIController _trialBoss;
        VillageTrialDef _activeTrial;
        bool _trialRewarded;
        float _trialCleanupAt;
        string _trialError;

        internal EnemyAIController TrialOpponent => _trialBoss;
        internal int Trials { get; set; }
        internal int TrialCount
        {
            get
            {
                int c = 0;
                for (int i = Trials; i > 0; i &= i - 1) c++;
                return c;
            }
        }

        public static VillageTrialDef FindVillageTrial(string villageId)
        {
            for (int i = 0; i < VillageTrialCatalog.Length; i++)
                if (string.Equals(VillageTrialCatalog[i].villageId, villageId, StringComparison.OrdinalIgnoreCase))
                    return VillageTrialCatalog[i];
            return VillageTrialCatalog[0];
        }

        internal void EndVillageTrial()
        {
            if (_trialBoss != null)
            {
                _trialBoss.gameObject.SetActive(false);
                Destroy(_trialBoss.gameObject);
                _trialBoss = null;
            }
            _activeTrial = null;
            _trialRewarded = false;
            _trialCleanupAt = 0f;
            _until[0] = 0f;
        }

        internal void OpenTrials()
        {
            if (!_roster) _roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");
            if (!_roster) return;
            OpenPauseMenu();
            _trialError = null;
            _activeMenu = MenuPanel.Trials;
        }

        internal bool StartVillageTrial(string villageId, bool allowTeleport = true)
        {
            if (!_roster) _roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");
            var def = FindVillageTrial(villageId);
            if (!_roster || def == null) return false;
            var entry = _roster.FindById(def.characterId);
            if (entry == null || !entry.prefab || CounterTechnique.Find(entry.characterId) == null) return false;

            var wm = ShinobiWorldRegionManager.Instance;
            if (allowTeleport && wm != null && !string.Equals(wm.ActiveVillageId, def.villageId, StringComparison.OrdinalIgnoreCase))
                wm.FastTravelToVillage(def.villageId, triggerBanner: false);

            var hero = NinjaPlayerController.Instance?.ActiveActor;
            if (!hero) return false;

            EndSparring();
            EndVillageTrial();

            float[] radii = { 3.55f, 2.75f };
            for (int ri = 0; ri < radii.Length; ri++)
            {
                float dist = radii[ri];
                for (int i = 0; i < 8; ++i)
                {
                    float angle = ((i + 1) / 2) * (i % 2 == 0 ? -45f : 45f);
                    Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.ProjectOnPlane(hero.forward, Vector3.up).normalized;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    Vector3 center = hero.position + Vector3.up;
                    if (Physics.SphereCast(center, 0.23f, dir, out _, dist, ~0, QueryTriggerInteraction.Ignore))
                        continue;
                    if (!Physics.Raycast(center + dir * dist, Vector3.down, out var floor, 2.1f, ~0, QueryTriggerInteraction.Ignore)
                        || floor.normal.y < 0.78f)
                        continue;
                    Vector3 pos = floor.point + Vector3.up * 0.025f;
                    if (Physics.CheckCapsule(pos + Vector3.up * 0.4f, pos + Vector3.up * 1.55f, 0.34f, ~0, QueryTriggerInteraction.Ignore))
                        continue;

                    var go = Instantiate(entry.prefab, pos, Quaternion.LookRotation(-dir));
                    go.name = "Enemy_Trial_" + entry.characterId;
                    if (go.TryGetComponent<PartyMemberAI>(out var ai)) ai.enabled = false;
                    if (!go.TryGetComponent<Collider>(out var body) || !body.enabled)
                    {
                        var capsule = go.AddComponent<CapsuleCollider>();
                        capsule.height = 1.72f;
                        capsule.radius = 0.34f;
                        capsule.center = Vector3.up * 0.86f;
                    }

                    _trialBoss = go.GetComponent<EnemyAIController>() ?? go.AddComponent<EnemyAIController>();
                    _trialBoss.Sparring = false;
                    _trialBoss.enemyId = entry.characterId;
                    _trialBoss.displayNameVi = $"THỬ THÁCH {def.villageNameVi.ToUpperInvariant()}  •  {def.guardianNameVi.ToUpperInvariant()}";
                    _trialBoss.tier = EnemyTier.StoryBoss;
                    _trialBoss.element = entry.element;
                    _trialBoss.maxHp = _trialBoss.currentHp = def.maxHp;
                    _trialBoss.attackPower = def.attackPower;
                    _trialBoss.detectRange = 36f;
                    _trialBoss.moveSpeed = 5.0f;
                    _trialBoss.rewardRyo = 0;
                    _trialBoss.rewardXp = 0;
                    go.SetActive(true);

                    _activeTrial = def;
                    _trialRewarded = false;
                    _trialCleanupAt = 0f;
                    hero.rotation = Quaternion.LookRotation(dir);
                    NinjaThirdPersonCamera.Instance?.SnapBehindTarget();
                    GameAudioManager.Instance?.PlaySfx("trial_gong", 0.02f);
                    Notice($"Thử thách {def.villageNameVi} • {def.guardianNameVi}");
                    CloseAllMenus();
                    return true;
                }
            }
            _trialError = "Hãy di chuyển ra khoảng sân bằng phẳng, thoáng hơn rồi thử lại.";
            return false;
        }

        void UpdateVillageTrial()
        {
            if (_trialBoss == null) return;

            if (!_trialBoss.IsAlive)
            {
                if (!_trialRewarded && _activeTrial != null)
                {
                    _trialRewarded = true;
                    _trialCleanupAt = Time.time + 2.2f;
                    CompleteActiveTrial(_activeTrial);
                }
                else if (_trialCleanupAt > 0f && Time.time >= _trialCleanupAt)
                {
                    EndVillageTrial();
                }
                return;
            }

            var actor = PartyManager.Instance?.ActiveMember?.actorObject;
            if (!actor || !_playing || (actor.transform.position - _trialBoss.transform.position).sqrMagnitude > 48f * 48f)
                EndVillageTrial();
        }

        void CompleteActiveTrial(VillageTrialDef def)
        {
            var wallet = PlayerProgressionAndEconomy.Instance;
            bool firstClear = (Trials & def.bit) == 0;
            Trials |= def.bit;
            int reward = firstClear ? def.firstClearRyo : def.replayRyo;
            bool allSixJustFinished = firstClear && Trials == 63;
            if (allSixJustFinished) reward += 800;

            if (wallet != null) wallet.ryo += reward;

            var member = PartyManager.Instance?.ActiveMember;
            if (member != null && member.IsAlive)
            {
                member.currentHp = Mathf.Min(member.maxHp, member.currentHp + member.maxHp * 0.35f);
                member.currentChakra = Mathf.Min(member.maxChakra, member.currentChakra + member.maxChakra * 0.45f);
            }

            GameAudioManager.Instance?.PlaySfx("trial_gong", 0.02f);
            GameAudioManager.Instance?.PlaySfx("coin_ryo", 0.04f);

            string banner = allSixJustFinished
                ? $"HỘ VỆ NHẪN GIỚI (6/6) • +{reward} Ryo"
                : firstClear
                    ? $"Thắng {def.guardianNameVi} ({TrialCount}/6) • +{reward} Ryo"
                    : $"Tái đấu thắng {def.guardianNameVi} • +{reward} Ryo";
            Notice(banner);
            SaveJourney();
        }

        void DrawTrialModal(float w, float h, float s)
        {
            s = Mathf.Min(s, w / 1160f, h / 780f);
            float pw = 1080f * s;
            float ph = 690f * s;
            float px = (w - pw) * 0.5f;
            float py = (h - ph) * 0.5f;
            Rect Box(float a, float b, float width, float height) => new Rect(px + a * s, py + b * s, width * s, height * s);

            DrawSolid(new Rect(0f, 0f, w, h), new Color(0.02f, 0.03f, 0.06f, 0.78f));
            DrawRoundedCard(new Rect(px, py, pw, ph), ColObsidianDeep, ColGoldSoft, 0.75f, s);

            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.fontSize = Mathf.RoundToInt(28 * s);
            _titleStyle.normal.textColor = ColGold;
            GUI.Label(Box(0, 18, 1080, 44), "THỬ THÁCH LỤC ĐẠI NHẪN THÔN", _titleStyle);

            string sub = _trialError ?? (Trials == 63
                ? "Danh hiệu HỘ VỆ NHẪN GIỚI (6/6)  •  Có thể tái đấu nhận +75 Ryo mỗi trận"
                : $"Chinh phục thủ lĩnh 6 làng ({TrialCount}/6)  •  Thắng lần đầu +300 Ryo  •  Đủ 6/6 thưởng thêm +800 Ryo");
            _bodyStyle.alignment = TextAnchor.MiddleCenter;
            _bodyStyle.fontSize = Mathf.RoundToInt(17 * s);
            _bodyStyle.normal.textColor = _trialError != null ? ColVermilion : ColIvory;
            GUI.Label(Box(30, 64, 1020, 32), sub, _bodyStyle);

            for (int i = 0; i < VillageTrialCatalog.Length; i++)
            {
                var def = VillageTrialCatalog[i];
                bool cleared = (Trials & def.bit) != 0;
                var move = CounterTechnique.Find(def.characterId);
                int col = i % 2;
                int row = i / 2;
                Rect card = Box(36 + col * 514, 114 + row * 158, 494, 144);
                bool hover = card.Contains(Event.current.mousePosition);

                DrawRoundedCard(card, hover ? new Color(0.13f, 0.17f, 0.25f, 0.96f) : ColObsidianCard,
                    cleared ? ColGold : (hover ? def.accent : new Color(def.accent.r, def.accent.g, def.accent.b, 0.55f)),
                    0.35f, s);
                DrawSolid(new Rect(card.x + 2f * s, card.y + 10f * s, 4f * s, card.height - 20f * s), def.accent);

                _menuSubStyle.alignment = TextAnchor.MiddleLeft;
                _menuSubStyle.fontSize = Mathf.RoundToInt(13 * s);
                _menuSubStyle.normal.textColor = def.accent;
                GUI.Label(new Rect(card.x + 18f * s, card.y + 12f * s, 260f * s, 22f * s), def.villageNameVi.ToUpperInvariant(), _menuSubStyle);

                _menuSubStyle.alignment = TextAnchor.MiddleRight;
                _menuSubStyle.normal.textColor = cleared ? ColGold : ColMuted;
                GUI.Label(new Rect(card.xMax - 196f * s, card.y + 12f * s, 180f * s, 22f * s),
                    cleared ? "ĐÃ CHINH PHỤC  •  +75 Ryo" : $"+{def.firstClearRyo} Ryo", _menuSubStyle);

                _titleStyle.alignment = TextAnchor.MiddleLeft;
                _titleStyle.fontSize = Mathf.RoundToInt(21 * s);
                _titleStyle.normal.textColor = ColIvory;
                GUI.Label(new Rect(card.x + 18f * s, card.y + 38f * s, 300f * s, 30f * s), def.guardianNameVi, _titleStyle);

                _bodyStyle.alignment = TextAnchor.MiddleLeft;
                _bodyStyle.fontSize = Mathf.RoundToInt(14.5f * s);
                _bodyStyle.normal.textColor = Color.Lerp(def.accent, Color.white, 0.45f);
                string skillLabel = move != null ? $"{move.Name}  •  HP {def.maxHp:0}" : def.titleVi;
                GUI.Label(new Rect(card.x + 18f * s, card.y + 72f * s, 310f * s, 24f * s), skillLabel, _bodyStyle);

                _bodyStyle.fontSize = Mathf.RoundToInt(13 * s);
                _bodyStyle.normal.textColor = ColMuted;
                GUI.Label(new Rect(card.x + 18f * s, card.y + 100f * s, 300f * s, 22f * s),
                    cleared ? "Đánh bại để rèn luyện & tích Ryo" : "Đấu trực tiếp tại cổng làng này", _bodyStyle);

                Rect btn = new Rect(card.xMax - 150f * s, card.yMax - 54f * s, 134f * s, 40f * s);
                if (DrawAnimeButton(btn, cleared ? "TÁI ĐẤU" : "THÁCH ĐẤU", !cleared, s))
                {
                    if (!StartVillageTrial(def.villageId, allowTeleport: true))
                        GameAudioManager.Instance?.PlaySfx("ui_click", 0.04f);
                    return;
                }
            }

            if (_trialBoss && DrawAnimeButton(Box(36, 610, 260, 50), "RÚT KHỎI THỬ THÁCH", false, s))
            {
                EndVillageTrial();
                CloseAllMenus();
                return;
            }
            if (DrawAnimeButton(Box(834, 610, 210, 50), "ĐÓNG   [ESC]", false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                CloseAllMenus();
            }
        }
    }
}
