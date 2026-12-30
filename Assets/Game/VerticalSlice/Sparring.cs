using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    public sealed partial class VerticalSliceAnimeHUD
    {
        EnemyAIController _sparring;
        internal EnemyAIController SparringOpponent => _sparring;
        EnemyAIController ActiveRival => _trialBoss ? _trialBoss : (_sparring ? _sparring : featuredRival);
        CharacterRosterDatabase _roster;
        int _page;
        string _practiceError;
        readonly string[] _responses = new string[2];
        readonly float[] _until = new float[2];

        internal void AnnounceCounter(string name, bool hostile)
        {
            int i = hostile ? 0 : 1;
            _responses[i] = (hostile ? "ĐỐI THỦ  •  " : "PHẢN CÔNG  •  ") + name;
            _until[i] = Time.time + 1.25f;
        }

        internal void ShowCounterDamage(Vector3 point, float damage) =>
            HandleHitLanded("", point + Vector3.up * .65f, damage, false);

        void DrawCounterNotices(float w, float h, float s)
        {
            for (int i = 0; i < 2; i++)
            {
                if (Time.time >= _until[i]) continue;
                var rect = new Rect(w * .5f - 268*s, h * .18f + 46*s*i, 536*s, 40*s);
                var accent = i == 0 ? new Color(1,.58f,.32f) : new Color(.36f,.9f,1);
                DrawRoundedCard(rect, ColObsidianDeep, accent, .5f, s);
                _titleStyle.fontSize = Mathf.RoundToInt(18*s);
                _titleStyle.alignment = TextAnchor.MiddleCenter;
                _titleStyle.normal.textColor = accent;
                GUI.Label(rect, _responses[i], _titleStyle);
            }
        }

        internal void EndSparring()
        {
            if (!_sparring) return;
            _sparring.gameObject.SetActive(false);
            Destroy(_sparring.gameObject);
            _sparring = null;
            _until[0] = 0;
        }

        internal bool StartSparring(CharacterRosterEntry entry)
        {
            var hero = NinjaPlayerController.Instance?.ActiveActor;
            if (!hero || !entry.prefab || CounterTechnique.Find(entry.characterId) == null) return false;
            for (int i = 0; i < 8; ++i)
            {
                float angle = ((i+1)/2) * (i%2 == 0 ? -45 : 45);
                Vector3 dir = Quaternion.Euler(0,angle,0) * Vector3.ProjectOnPlane(hero.forward, Vector3.up).normalized;
                var center = hero.position + Vector3.up;
                if (Physics.SphereCast(center, .23f, dir, out var wall, 2.65f, ~0, QueryTriggerInteraction.Ignore)
                    && (!_sparring || !wall.transform.IsChildOf(_sparring.transform))) continue;
                if (!Physics.Raycast(center + dir * 2.65f, Vector3.down, out var floor, 1.85f, ~0,
                    QueryTriggerInteraction.Ignore) || floor.normal.y < .8f) continue;
                var pos = floor.point + Vector3.up * .025f;
                if (Physics.CheckCapsule(pos + Vector3.up*.4f, pos + Vector3.up*1.55f, .32f, ~0,
                    QueryTriggerInteraction.Ignore)) continue;
                EndSparring();
                var go = Instantiate(entry.prefab, pos, Quaternion.LookRotation(-dir));
                go.name = "Enemy_Training_" + entry.characterId;
                if (go.TryGetComponent<PartyMemberAI>(out var ai)) ai.enabled = false;
                if (!go.TryGetComponent<Collider>(out var body) || !body.enabled)
                {
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.height = 1.7f;
                    capsule.radius = .33f;
                    capsule.center = Vector3.up * .85f;
                }
                _sparring = go.GetComponent<EnemyAIController>() ?? go.AddComponent<EnemyAIController>();
                _sparring.Sparring = true;
                _sparring.enemyId = entry.characterId;
                _sparring.displayNameVi = entry.displayNameVi;
                _sparring.tier = EnemyTier.ChuninScout;
                _sparring.element = entry.element;
                _sparring.maxHp = _sparring.currentHp = Mathf.Max(1300,entry.baseMaxHp);
                _sparring.attackPower = Mathf.Clamp(entry.baseAttack*.58f, 45, 75);
                _sparring.rewardRyo = _sparring.rewardXp = 0;
                go.SetActive(true);
                hero.rotation = Quaternion.LookRotation(dir);
                return true;
            }
            return false;
        }

        internal void OpenSparring()
        {
            if (!_roster) _roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");
            if (!_roster) return;
            OpenPauseMenu();
            _practiceError = null;
            _activeMenu = MenuPanel.Sparring;
        }

        void DrawPracticeStatus(Rect rect, float s)
        {
            var cast = _sparring.Counter;
            float remaining = cast ? cast.Cooldown : 0;
            bool ready = remaining <= 0;
            string state = cast && cast.Busy ? "Đang phản công" :
                ready ? "Sẵn sàng phản công" : $"Hồi phản chiêu  {remaining:0.0} s";
            DrawRoundedCard(rect, ColObsidianDeep, ColGoldSoft, .32f, s);
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.fontSize = Mathf.RoundToInt(16*s);
            _titleStyle.normal.textColor = ready ? ColGold : ColIvory;
            GUI.Label(rect, state + "    •    F6", _titleStyle);
        }

        void DrawSparring(float w, float h, float s)
        {
            const int size = 12;
            int pages = (_roster.entries.Count + size - 1) / size;
            s = Mathf.Min(s, w / 1180, h / 790);
            float x = (w - 1120*s)/2, y = (h - 720*s)/2;
            Rect Box(float a, float b, float width, float height) =>
                new Rect(x+a*s, y+b*s, width*s, height*s);
            void Label(Rect r, string value, Color color, float font, bool bold)
            {
                var style = bold ? _titleStyle : _bodyStyle;
                style.alignment = TextAnchor.MiddleCenter;
                style.fontSize = Mathf.RoundToInt(font*s);
                style.normal.textColor = color;
                GUI.Label(r,value,style);
            }

            DrawSolid(new Rect(0,0,w,h), new Color(.02f,.03f,.06f,.75f));
            DrawRoundedCard(Box(0,0,1120,720),ColObsidianDeep,ColGoldSoft,.75f,s);
            Label(Box(0,18,1120,48),"ĐẤU TẬP    /    CHỌN ĐỐI THỦ",ColGold,29,true);
            Label(Box(0,67,1120,36),_practiceError ??
                "Đánh trúng để đối thủ kết ấn phản công   •   Hồi chiêu 6 giây   •   Không thể bị hạ gục bởi đòn tập",
                ColIvory,19,false);
            for (int i = 0; i < size && i + size*_page < _roster.entries.Count; ++i)
            {
                var entry = _roster.entries[i + size*_page];
                var move = CounterTechnique.Find(entry.characterId);
                if (move == null) continue;
                var r = Box(32 + (i%3)*356,123 + (i/3)*116,344,102);
                bool hover = r.Contains(Event.current.mousePosition);
                DrawRoundedCard(r, hover ? new Color(.16f,.18f,.22f) : ColObsidianDeep,
                    hover ? ColGold : move.Tint,hover ? .98f : .47f,s);
                var line = new Rect(r.x,r.y + 9*s,r.width,41*s);
                Label(line,entry.displayNameVi,ColIvory,22,true);
                line.y += 40*s;
                Label(line,move.Name,Color.Lerp(move.Tint,Color.white,.38f),18,false);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    if (StartSparring(entry)) CloseAllMenus();
                    else _practiceError = "Hãy ra nơi bằng phẳng, thoáng hơn rồi thử lại.";
                    return;
                }
            }
            Label(Box(0,587,1120,38),$"Trang {_page+1} / {pages}    •    {_roster.entries.Count} nhân vật",ColGold,18,true);
            if (DrawAnimeButton(Box(32,637,196,52),"TRƯỚC",false,s)) _page = (_page+pages-1)%pages;
            if (DrawAnimeButton(Box(892,637,196,52),"SAU",false,s)) _page = (_page+1)%pages;
            if (_sparring && DrawAnimeButton(Box(271,637,290,52),"DỪNG ĐẤU TẬP",false,s))
            {
                EndSparring();
                CloseAllMenus();
            }
            if (DrawAnimeButton(Box(_sparring ? 581 : 425,637,270,52),"QUAY LẠI   [F6]",true,s)) CloseAllMenus();
        }
    }
}
