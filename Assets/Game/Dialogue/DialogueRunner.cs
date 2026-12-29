using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NarutoGame.Dialogue
{
    [Serializable]
    public sealed class DialogueLineData
    {
        public string lineId;            // Unique ID for future localization/subtitle timing (TODO_SUBTITLE)
        public string speakerId;         // Matches CharacterRosterDatabase.characterId
        public string speakerNameVi;     // Speaker metadata (NOT displayed as subtitle text!)
        public string questStateHook;    // Optional quest state trigger
        public string animationTrigger;  // e.g. "Talk", "Idle", "Rasengan"
        public string sfxCue;            // Non-verbal audio cue (e.g. "ui_confirm", "jutsu_whoosh")
        public float durationSeconds = 1.6f;
    }

    [Serializable]
    public sealed class DialogueSequenceData
    {
        public string sequenceId;
        public string relatedQuestId;
        public List<DialogueLineData> lines = new List<DialogueLineData>();
    }

    /// <summary>
    /// Gate 5 Dialogue Architecture — STRICTLY WITHOUT SUBTITLES (TODO_SUBTITLE).
    /// Maintains complete data schema, line IDs, speaker IDs, quest state hooks, camera/animation/SFX timing,
    /// while keeping the subtitle text UI completely DISABLED/EMPTY as required by project scope.
    /// </summary>
    public sealed class DialogueRunner : MonoBehaviour
    {
        public static DialogueRunner Instance { get; private set; }

        // TODO_SUBTITLE: Chưa bật giao diện phụ đề hội thoại ở giai đoạn hiện tại.
        // Khi sang giai đoạn chèn sub, đặt cờ này = true và nối bảng text theo line.lineId!
        public static readonly bool SubtitleUIEnabled = false; // TODO_SUBTITLE

        public bool IsPlayingDialogue { get; private set; }
        public string LastCompletedSequenceId { get; private set; }
        public string CurrentLineId { get; private set; }
        public string CurrentSpeakerId { get; private set; }

        public event Action<DialogueLineData> OnDialogueLineHook; // TODO_SUBTITLE: Hook cho bộ hiện sub tương lai
        public event Action<string> OnDialogueSequenceFinished;

        readonly Dictionary<string, DialogueSequenceData> _catalog = new Dictionary<string, DialogueSequenceData>(StringComparer.OrdinalIgnoreCase);

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            PopulateStructuredDialogueCatalog();
        }

        public DialogueSequenceData GetSequence(string sequenceId)
        {
            return _catalog.TryGetValue(sequenceId, out var seq) ? seq : null;
        }

        public int GetTotalSequenceCount() => _catalog.Count;

        public void PlaySequence(string sequenceId, Action onComplete = null, bool fastMode = false)
        {
            if (!_catalog.TryGetValue(sequenceId, out var seq))
            {
                onComplete?.Invoke();
                return;
            }
            StartCoroutine(RunSequenceRoutine(seq, onComplete, fastMode));
        }

        IEnumerator RunSequenceRoutine(DialogueSequenceData seq, Action onComplete, bool fastMode)
        {
            IsPlayingDialogue = true;
            for (int i = 0; i < seq.lines.Count; i++)
            {
                var line = seq.lines[i];
                CurrentLineId = line.lineId;
                CurrentSpeakerId = line.speakerId;

                // Fire technical hook for animation/SFX/future subtitle system (UI subtitle remains OFF/EMPTY!)
                // TODO_SUBTITLE: Không hiển thị text phụ đề trong giai đoạn này.
                OnDialogueLineHook?.Invoke(line);

                float wait = fastMode ? 0.05f : Mathf.Max(0.4f, line.durationSeconds);
                yield return new WaitForSeconds(wait);
            }

            IsPlayingDialogue = false;
            LastCompletedSequenceId = seq.sequenceId;
            CurrentLineId = "";
            CurrentSpeakerId = "";
            OnDialogueSequenceFinished?.Invoke(seq.sequenceId);
            onComplete?.Invoke();
        }

        void PopulateStructuredDialogueCatalog()
        {
            // Structured line IDs + speakers + animation/SFX hooks for all 7 Main Chapters & Village NPCs (NO subtitle strings!)
            Register("SEQ_MQ01_INTRO", "MQ_01",
                ("DLG_MQ01_001", "Tsunade", "Tsunade (Hokage V)", "Talk", "ui_scroll", 1.5f),
                ("DLG_MQ01_002", "Kakashi", "Hatake Kakashi",     "Talk", "ui_confirm", 1.4f),
                ("DLG_MQ01_003", "Naruto",  "Uzumaki Naruto",     "Rasengan", "jutsu_wind", 1.5f));

            Register("SEQ_MQ02_SUNA", "MQ_02",
                ("DLG_MQ02_001", "Gaara",   "Gaara (Kazekage V)", "Talk", "wind_gust", 1.6f),
                ("DLG_MQ02_002", "Deidara", "Deidara",            "Combo3", "boss_intro", 1.6f));

            Register("SEQ_MQ03_KIRI", "MQ_03",
                ("DLG_MQ03_001", "Mei",     "Mei Terumi (Mizukage)", "Talk", "water_wave", 1.5f),
                ("DLG_MQ03_002", "Kisame",  "Hoshigaki Kisame",      "Combo3", "boss_intro", 1.6f));

            Register("SEQ_MQ04_KUMO_IRON", "MQ_04",
                ("DLG_MQ04_001", "A",       "A (Raikage IV)",     "Talk", "lightning_crack", 1.5f),
                ("DLG_MQ04_002", "Obito",   "Uchiha Obito",       "ShadowClone", "boss_intro", 1.6f));

            Register("SEQ_MQ05_AME_PAIN", "MQ_05",
                ("DLG_MQ05_001", "Konan",   "Konan",              "Talk", "rain_thunder", 1.5f),
                ("DLG_MQ05_002", "Pain",    "Pain (Thiên Đạo)",   "Rasengan", "boss_intro", 1.7f));

            Register("SEQ_MQ06_VALLEY_CLIMAX", "MQ_06",
                ("DLG_MQ06_001", "Madara",  "Uchiha Madara",      "Combo3", "boss_intro", 1.8f),
                ("DLG_MQ06_002", "Sasuke",  "Uchiha Sasuke",      "Rasengan", "jutsu_lightning", 1.5f),
                ("DLG_MQ06_003", "Naruto",  "Uzumaki Naruto",     "ShadowClone", "jutsu_wind", 1.5f));

            Register("SEQ_MQ07_ENDING", "MQ_07",
                ("DLG_MQ07_001", "Tsunade", "Tsunade (Hokage V)", "Talk", "fanfare_victory", 1.8f),
                ("DLG_MQ07_002", "Sakura",  "Haruno Sakura",      "Smile", "ui_confirm", 1.4f),
                ("DLG_MQ07_003", "Kakashi", "Hatake Kakashi",     "Idle", "ui_confirm", 1.4f),
                ("DLG_MQ07_004", "Naruto",  "Uzumaki Naruto",     "Smile", "fanfare_victory", 2.0f));

            // Village NPC & Mentor technical hooks (TODO_SUBTITLE)
            Register("SEQ_NPC_SHOP",     "", ("DLG_SHOP_001",   "Iruka",   "Umino Iruka", "Talk", "ui_coin", 0.8f));
            Register("SEQ_RAMEN", "", ("DLG_RAMEN_001", "IchirakuCook", "Bếp trưởng Ichiraku", "Talk", "ui_coin", 0.8f));
            Register("SEQ_NPC_MENTOR",   "", ("DLG_MENTOR_001", "Jiraiya", "Jiraiya (Sư Phụ)",  "Talk", "ui_scroll", 1.0f));
            Register("SEQ_NPC_VILLAGER", "", ("DLG_TOWN_001",   "Konohamaru", "Dân Làng",       "Talk", "ui_confirm", 0.8f));
        }

        void Register(string seqId, string questId, params (string lineId, string spkId, string spkVi, string anim, string sfx, float dur)[] lines)
        {
            var seq = new DialogueSequenceData { sequenceId = seqId, relatedQuestId = questId };
            foreach (var l in lines)
            {
                seq.lines.Add(new DialogueLineData
                {
                    lineId = l.lineId,
                    speakerId = l.spkId,
                    speakerNameVi = l.spkVi,
                    animationTrigger = l.anim,
                    sfxCue = l.sfx,
                    durationSeconds = l.dur
                });
            }
            _catalog[seqId] = seq;
        }
    }
}
