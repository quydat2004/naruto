using NarutoGame.Audio;
using NarutoGame.Party;
using NarutoGame.Progression;
using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    public sealed partial class VerticalSliceAnimeHUD
    {
        public const int MaxUpgradeLevel = 5;
        static readonly int[] UpgradeCosts = { 180, 280, 400, 560, 750 };

        internal int UpgHp { get; set; }
        internal int UpgChakra { get; set; }
        internal int UpgAtk { get; set; }
        internal int UpgDef { get; set; }
        internal int TotalUpgradeLevel => UpgHp + UpgChakra + UpgAtk + UpgDef;

        bool _baseStatsCaptured;
        float _baseMaxHp = 1200f;
        float _baseMaxChakra = 260f;
        float _baseAtk = 135f;
        float _baseDef = 60f;
        string _upgradeNotice;

        void EnsureBaseStatsCaptured()
        {
            if (_baseStatsCaptured) return;
            var m = PartyManager.Instance?.ActiveMember;
            if (m == null) return;
            _baseMaxHp = m.maxHp;
            _baseMaxChakra = m.maxChakra;
            _baseAtk = m.attackPower;
            _baseDef = m.defense;
            _baseStatsCaptured = true;
        }

        internal void ApplyShinobiUpgrades(bool healDelta)
        {
            var m = PartyManager.Instance?.ActiveMember;
            if (m == null) return;
            EnsureBaseStatsCaptured();

            float prevMaxHp = m.maxHp;
            float prevMaxCk = m.maxChakra;
            m.maxHp = _baseMaxHp + UpgHp * 180f;
            m.maxChakra = _baseMaxChakra + UpgChakra * 35f;
            m.attackPower = _baseAtk + UpgAtk * 15f;
            m.defense = _baseDef + UpgDef * 10f;

            if (healDelta)
            {
                if (m.maxHp > prevMaxHp) m.currentHp = Mathf.Min(m.maxHp, m.currentHp + (m.maxHp - prevMaxHp));
                if (m.maxChakra > prevMaxCk) m.currentChakra = Mathf.Min(m.maxChakra, m.currentChakra + (m.maxChakra - prevMaxCk));
            }
            else
            {
                m.currentHp = Mathf.Min(m.currentHp, m.maxHp);
                m.currentChakra = Mathf.Min(m.currentChakra, m.maxChakra);
            }
        }

        internal int GetUpgradeLevel(int track) => track switch
        {
            0 => UpgHp,
            1 => UpgChakra,
            2 => UpgAtk,
            _ => UpgDef
        };

        internal int GetNextUpgradeCost(int track)
        {
            int lvl = GetUpgradeLevel(track);
            return lvl >= MaxUpgradeLevel ? 0 : UpgradeCosts[Mathf.Clamp(lvl, 0, UpgradeCosts.Length - 1)];
        }

        internal bool TryBuyUpgrade(int track)
        {
            var wallet = PlayerProgressionAndEconomy.Instance;
            int lvl = GetUpgradeLevel(track);
            if (!wallet || lvl >= MaxUpgradeLevel) return false;
            int cost = UpgradeCosts[lvl];
            if (wallet.ryo < cost)
            {
                _upgradeNotice = $"Cần {cost} Ryo (hiện có {wallet.ryo} Ryo) • Làm ấn làng hoặc thử thách F7 để kiếm thêm.";
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.04f);
                return false;
            }

            wallet.ryo -= cost;
            switch (track)
            {
                case 0: UpgHp++; break;
                case 1: UpgChakra++; break;
                case 2: UpgAtk++; break;
                default: UpgDef++; break;
            }
            ApplyShinobiUpgrades(healDelta: true);
            GameAudioManager.Instance?.PlaySfx("upgrade_forge", 0.03f);
            GameAudioManager.Instance?.PlaySfx("coin_ryo", 0.04f);
            _upgradeNotice = "Đã cường hóa thành công!";
            SaveJourney();
            return true;
        }

        internal void OpenUpgrades()
        {
            EnsureBaseStatsCaptured();
            OpenPauseMenu();
            _upgradeNotice = null;
            _activeMenu = MenuPanel.Upgrades;
        }

        void DrawUpgradesModal(float w, float h, float s)
        {
            EnsureBaseStatsCaptured();
            s = Mathf.Min(s, w / 1080f, h / 760f);
            float pw = 960f * s;
            float ph = 656f * s;
            float px = (w - pw) * 0.5f;
            float py = (h - ph) * 0.5f;
            Rect Box(float a, float b, float width, float height) => new Rect(px + a * s, py + b * s, width * s, height * s);

            var wallet = PlayerProgressionAndEconomy.Instance;
            var hero = PartyManager.Instance?.ActiveMember;
            int ryo = wallet ? wallet.ryo : 0;
            int ramenCount = wallet?.FindItem("ichiraku_ramen")?.count ?? 0;

            DrawSolid(new Rect(0f, 0f, w, h), new Color(0.02f, 0.03f, 0.06f, 0.78f));
            DrawRoundedCard(new Rect(px, py, pw, ph), ColObsidianDeep, ColGoldSoft, 0.75f, s);

            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.fontSize = Mathf.RoundToInt(27 * s);
            _titleStyle.normal.textColor = ColGold;
            GUI.Label(Box(0, 18, 960, 42), "LÒ RÈN & NÂNG CẤP NHẪN GIẢ", _titleStyle);

            string statsLine = hero != null
                ? $"Ngân khố: {ryo} Ryo   •   Mì Ramen: {ramenCount}   •   Cấp {28 + TotalUpgradeLevel}   •   HP {hero.maxHp:0}  /  CK {hero.maxChakra:0}  /  Công {hero.attackPower:0}  /  Thủ {hero.defense:0}"
                : $"Ngân khố: {ryo} Ryo";
            _bodyStyle.alignment = TextAnchor.MiddleCenter;
            _bodyStyle.fontSize = Mathf.RoundToInt(15.5f * s);
            _bodyStyle.normal.textColor = ColIvory;
            GUI.Label(Box(24, 62, 912, 28), statsLine, _bodyStyle);

            var rows = new (string name, string desc, Color tint, int lvl)[]
            {
                ("Thể Chất Uzumaki",     "+180 Sinh lực tối đa mỗi cấp", new Color(0.36f, 0.88f, 0.48f), UpgHp),
                ("Mạch Tiên Chakra",     "+35 Chakra tối đa mỗi cấp",    new Color(0.28f, 0.82f, 1.00f), UpgChakra),
                ("Thể Thuật & Nhẫn Cụ",  "+15 Sức tấn công mỗi cấp",     new Color(0.98f, 0.56f, 0.24f), UpgAtk),
                ("Nhẫn Giáp Hộ Thân",    "+10 Phòng thủ giảm sát thương mỗi cấp", new Color(0.92f, 0.80f, 0.36f), UpgDef)
            };

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                bool maxed = row.lvl >= MaxUpgradeLevel;
                int cost = GetNextUpgradeCost(i);
                bool canAfford = !maxed && ryo >= cost;

                Rect card = Box(36, 108 + i * 106, 888, 92);
                DrawRoundedCard(card, ColObsidianCard, maxed ? ColGold : new Color(row.tint.r, row.tint.g, row.tint.b, 0.52f), 0.25f, s);
                DrawSolid(new Rect(card.x + 2f * s, card.y + 10f * s, 4f * s, card.height - 20f * s), row.tint);

                _titleStyle.alignment = TextAnchor.MiddleLeft;
                _titleStyle.fontSize = Mathf.RoundToInt(20 * s);
                _titleStyle.normal.textColor = ColIvory;
                GUI.Label(new Rect(card.x + 20f * s, card.y + 14f * s, 320f * s, 28f * s), row.name, _titleStyle);

                _bodyStyle.alignment = TextAnchor.MiddleLeft;
                _bodyStyle.fontSize = Mathf.RoundToInt(14.5f * s);
                _bodyStyle.normal.textColor = ColMuted;
                GUI.Label(new Rect(card.x + 20f * s, card.y + 46f * s, 360f * s, 24f * s), row.desc, _bodyStyle);

                // 5 rank pips
                float pipX = card.x + 410f * s;
                float pipY = card.y + 38f * s;
                for (int k = 0; k < MaxUpgradeLevel; k++)
                {
                    Rect pip = new Rect(pipX + k * 34f * s, pipY, 26f * s, 14f * s);
                    DrawSolid(pip, k < row.lvl ? row.tint : new Color(0.16f, 0.20f, 0.28f, 0.90f));
                    DrawBorder(pip, 1f * s, k < row.lvl ? ColIvory : ColGoldHairline);
                }

                _keyStyle.fontSize = Mathf.RoundToInt(13 * s);
                _keyStyle.normal.textColor = maxed ? ColGold : ColMuted;
                GUI.Label(new Rect(pipX, card.y + 14f * s, 166f * s, 20f * s), $"Cấp {row.lvl} / {MaxUpgradeLevel}", _keyStyle);

                Rect btn = new Rect(card.xMax - 206f * s, card.y + 22f * s, 188f * s, 48f * s);
                string label = maxed ? "TỐI ĐA" : $"NÂNG CẤP  •  {cost}";
                if (DrawAnimeButton(btn, label, canAfford, s) && !maxed)
                    TryBuyUpgrade(i);
            }

            if (!string.IsNullOrEmpty(_upgradeNotice))
            {
                _bodyStyle.alignment = TextAnchor.MiddleCenter;
                _bodyStyle.fontSize = Mathf.RoundToInt(15 * s);
                _bodyStyle.normal.textColor = ColGold;
                GUI.Label(Box(36, 540, 888, 28), _upgradeNotice, _bodyStyle);
            }

            if (DrawAnimeButton(Box(36, 582, 388, 50), $"MUA MÌ ICHIRAKU  •  120 Ryo  ({ramenCount})", ryo >= 120, s))
            {
                var item = wallet?.FindItem("ichiraku_ramen");
                if (wallet && item != null && wallet.ryo >= 120)
                {
                    wallet.ryo -= 120;
                    item.count++;
                    GameAudioManager.Instance?.PlaySfx("coin_ryo", 0.04f);
                    _upgradeNotice = $"Đã mua 1 phần Mì Ramen Ichiraku (tổng {item.count} phần).";
                    SaveJourney();
                }
                else
                {
                    _upgradeNotice = "Cần 120 Ryo để mua Mì Ramen Ichiraku.";
                }
            }

            if (DrawAnimeButton(Box(714, 582, 210, 50), "ĐÓNG   [ESC]", false, s))
            {
                GameAudioManager.Instance?.PlaySfx("ui_click", 0.03f);
                CloseAllMenus();
            }
        }
    }
}
