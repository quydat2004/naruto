using System;
using System.Collections.Generic;
using NarutoGame.Combat;
using NarutoGame.Dialogue;
using NarutoGame.Enemies;
using NarutoGame.Player;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Audio
{
    /// <summary>
    /// Gate 6 100% Original Procedurally Synthesized Audio System (Zero copyrighted tracks/SFX!):
    ///   - Dynamic Japanese In-Sen Pentatonic BGM per village (Konoha / Suna / Ame / Combat-Boss)
    ///   - Surface-aware footsteps (stone / sand / grass / snow / water)
    ///   - Combat slash, Kunai throw, Rasengan/Chidori/Heal jutsu, Rain/Wind ambience & UI SFX
    ///   - STRICTLY NO voiced dialogue with subtitles (TODO_SUBTITLE respected)
    /// </summary>
    public sealed class GameAudioManager : MonoBehaviour
    {
        public static GameAudioManager Instance { get; private set; }

        public float musicVolume = 0.50f;
        public float sfxVolume = 0.75f;
        public string ActiveMusicTheme { get; private set; } = "KonohaPeace";

        AudioSource _musicSource;
        AudioSource _ambienceSource;
        AudioSource _sfxSource;

        readonly Dictionary<string, AudioClip> _bgmClips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> _sfxClips = new Dictionary<string, AudioClip>();

        float _themeCheckTimer;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _musicSource    = CreateSource("MusicSource", loop: true, vol: musicVolume);
            _ambienceSource = CreateSource("AmbienceSource", loop: true, vol: sfxVolume * 0.35f);
            _sfxSource      = CreateSource("SfxSource", loop: false, vol: sfxVolume);

            SynthesizeOriginalAudioBank();
            PlayTheme("KonohaPeace");
        }

        void OnEnable()
        {
            HookGameplayEvents();
        }

        void Start()
        {
            HookGameplayEvents();
        }

        void HookGameplayEvents()
        {
            if (NinjaPlayerController.Instance != null)
            {
                NinjaPlayerController.Instance.OnFootstep -= PlayFootstep;
                NinjaPlayerController.Instance.OnFootstep += PlayFootstep;
                NinjaPlayerController.Instance.OnDashTriggered -= PlayDashSfx;
                NinjaPlayerController.Instance.OnDashTriggered += PlayDashSfx;
                NinjaPlayerController.Instance.OnJumpTriggered -= PlayJumpSfx;
                NinjaPlayerController.Instance.OnJumpTriggered += PlayJumpSfx;
            }
            if (CombatController.Instance != null)
            {
                CombatController.Instance.OnSkillUsed -= PlaySkillSfx;
                CombatController.Instance.OnSkillUsed += PlaySkillSfx;
            }
            if (DialogueRunner.Instance != null)
            {
                DialogueRunner.Instance.OnDialogueLineHook -= HandleDialogueCue;
                DialogueRunner.Instance.OnDialogueLineHook += HandleDialogueCue;
            }
        }

        void Update()
        {
            _themeCheckTimer -= Time.unscaledDeltaTime;
            if (_themeCheckTimer > 0f) return;
            _themeCheckTimer = 1.5f;

            // Check if fighting an active Boss or hostile combat
            bool bossNear = false;
            var enemies = FindObjectsOfType<EnemyAIController>();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i].IsAlive && (enemies[i].aiState == EnemyAIState.Chase || enemies[i].aiState == EnemyAIState.Attack))
                {
                    if (enemies[i].tier == EnemyTier.StoryBoss) { bossNear = true; break; }
                }
            }

            if (bossNear)
                PlayTheme("BossBattle");
            else if (WeatherAndDayNightManager.Instance != null)
            {
                var w = WeatherAndDayNightManager.Instance.ActiveWeather;
                if (w == RegionWeatherType.Sand) PlayTheme("SunaDesert");
                else if (w == RegionWeatherType.Rain || w == RegionWeatherType.DenseFog) PlayTheme("AmeRain");
                else PlayTheme("KonohaPeace");

                // Weather ambience
                if (w == RegionWeatherType.Rain && _ambienceSource.clip != _sfxClips["amb_rain"])
                {
                    _ambienceSource.clip = _sfxClips["amb_rain"];
                    _ambienceSource.Play();
                }
                else if (w != RegionWeatherType.Rain && _ambienceSource.clip != _sfxClips["amb_wind"])
                {
                    _ambienceSource.clip = _sfxClips["amb_wind"];
                    _ambienceSource.Play();
                }
            }
        }

        public void SetVolumes(float music, float sfx)
        {
            musicVolume = Mathf.Clamp01(music);
            sfxVolume = Mathf.Clamp01(sfx);
            if (_musicSource != null) _musicSource.volume = musicVolume;
            if (_ambienceSource != null) _ambienceSource.volume = sfxVolume * 0.30f;
            if (_sfxSource != null) _sfxSource.volume = sfxVolume;
        }

        public void PlayTheme(string themeName)
        {
            if (ActiveMusicTheme == themeName && _musicSource.isPlaying) return;
            if (_bgmClips.TryGetValue(themeName, out var clip))
            {
                ActiveMusicTheme = themeName;
                _musicSource.clip = clip;
                _musicSource.volume = musicVolume;
                _musicSource.Play();
            }
        }

        public void PlaySfx(string key, float pitchJitter = 0.08f)
        {
            if (_sfxSource == null || !_sfxClips.TryGetValue(key, out var clip)) return;
            _sfxSource.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _sfxSource.PlayOneShot(clip, sfxVolume);
        }

        public void PlayFootstep(string surface)
        {
            string key = surface == "water" ? "step_water" : (surface == "sand" || surface == "grass" || surface == "snow" ? "step_soft" : "step_stone");
            PlaySfx(key, 0.14f);
        }

        void PlayDashSfx() => PlaySfx("whoosh", 0.10f);
        void PlayJumpSfx() => PlaySfx("whoosh", 0.14f);

        void PlaySkillSfx(string skillId)
        {
            if (skillId.Contains("Skill") || skillId.Contains("Ultimate")) PlaySfx("jutsu_burst", 0.06f);
            else if (skillId.Contains("Kunai")) PlaySfx("kunai", 0.12f);
            else PlaySfx("hit_slash", 0.12f);
        }

        void HandleDialogueCue(DialogueLineData line)
        {
            // Non-verbal SFX cues only — NO voiced-subtitle dialogue (TODO_SUBTITLE)
            if (line == null) return;
            if (line.sfxCue == "fanfare_victory") PlaySfx("fanfare", 0.0f);
            else if (line.sfxCue == "boss_intro") PlaySfx("jutsu_burst", 0.02f);
            else PlaySfx("ui_click", 0.05f);
        }

        AudioSource CreateSource(string name, bool loop, float vol)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.playOnAwake = false;
            src.volume = vol;
            src.spatialBlend = 0f;
            return src;
        }

        void SynthesizeOriginalAudioBank()
        {
            // Original Japanese Pentatonic (D4, Eb4, G4, A4, C5, D5) procedural music loops
            _bgmClips["KonohaPeace"] = BuildPentatonicLoop("BGM_Konoha", new[] { 293.66f, 329.63f, 392.00f, 440.00f, 523.25f, 587.33f }, tempo: 0.42f, taiko: false, duration: 8.0f);
            _bgmClips["SunaDesert"]  = BuildPentatonicLoop("BGM_Suna",   new[] { 220.00f, 233.08f, 293.66f, 329.63f, 392.00f, 440.00f }, tempo: 0.50f, taiko: true,  duration: 8.0f);
            _bgmClips["AmeRain"]     = BuildPentatonicLoop("BGM_Ame",    new[] { 196.00f, 207.65f, 261.63f, 293.66f, 349.23f, 392.00f }, tempo: 0.65f, taiko: false, duration: 8.0f);
            _bgmClips["BossBattle"]  = BuildPentatonicLoop("BGM_Boss",   new[] { 293.66f, 311.13f, 392.00f, 440.00f, 466.16f, 587.33f }, tempo: 0.22f, taiko: true,  duration: 6.0f);

            // Original procedural SFX clips
            _sfxClips["step_stone"]  = BuildNoiseBurst("SFX_StepStone", 0.08f, 280f, 0.35f);
            _sfxClips["step_soft"]   = BuildNoiseBurst("SFX_StepSoft",  0.10f, 160f, 0.25f);
            _sfxClips["step_water"]  = BuildNoiseBurst("SFX_StepWater", 0.14f, 520f, 0.38f);
            _sfxClips["whoosh"]      = BuildSweep("SFX_Whoosh", 0.18f, 480f, 160f, noiseMix: 0.55f);
            _sfxClips["hit_slash"]   = BuildSweep("SFX_Hit",    0.14f, 340f, 85f,  noiseMix: 0.45f);
            _sfxClips["kunai"]       = BuildSweep("SFX_Kunai",  0.15f, 1600f, 700f, noiseMix: 0.35f);
            _sfxClips["jutsu_burst"] = BuildSweep("SFX_Jutsu",  0.55f, 180f, 680f, noiseMix: 0.50f);
            _sfxClips["ui_click"]    = BuildTone("SFX_UiClick", 0.09f, 780f);
            _sfxClips["fanfare"]     = BuildFanfare("SFX_Fanfare");
            _sfxClips["amb_rain"]    = BuildAmbientLoop("AMB_Rain", 3.5f, brightRain: true);
            _sfxClips["amb_wind"]    = BuildAmbientLoop("AMB_Wind", 4.0f, brightRain: false);
        }

        static AudioClip BuildPentatonicLoop(string name, float[] scale, float tempo, bool taiko, float duration)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * duration);
            float[] buf = new float[n];
            int[] pattern = { 0, 2, 3, 5, 3, 2, 4, 1, 0, 3, 2, 4, 5, 3, 2, 0 };
            int stepSamples = Mathf.Max(1, Mathf.RoundToInt(sr * tempo));

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                int step = (i / stepSamples) % pattern.Length;
                float localT = (i % stepSamples) / (float)stepSamples;
                float freq = scale[pattern[step] % scale.Length];

                // Plucked koto + soft flute overtone
                float env = Mathf.Exp(-localT * 3.8f) * Mathf.Clamp01(localT * 28f);
                float melody = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.18f) * env;
                // Warm drone root
                float drone = Mathf.Sin(2f * Mathf.PI * (scale[0] * 0.5f) * t) * 0.14f;
                // Optional Taiko drum beat
                float drum = 0f;
                if (taiko && (step % 2 == 0))
                {
                    float dEnv = Mathf.Exp(-localT * 11f);
                    drum = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 48f, localT) * t) * dEnv * 0.36f;
                }
                buf[i] = Mathf.Clamp((melody + drone + drum) * 0.42f, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(buf, 0);
            return clip;
        }

        static AudioClip BuildNoiseBurst(string name, float dur, float toneHz, float amp)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * dur);
            float[] buf = new float[n];
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float env = Mathf.Exp(-u * 6.5f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float thump = Mathf.Sin(2f * Mathf.PI * toneHz * (i / (float)sr));
                buf[i] = (noise * 0.6f + thump * 0.4f) * env * amp;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(buf, 0);
            return clip;
        }

        static AudioClip BuildSweep(string name, float dur, float f0, float f1, float noiseMix)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * dur);
            float[] buf = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float f = Mathf.Lerp(f0, f1, u);
                phase += 2f * Mathf.PI * f / sr;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 2.2f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                buf[i] = (Mathf.Sin(phase) * (1f - noiseMix) + noise * noiseMix) * env * 0.55f;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(buf, 0);
            return clip;
        }

        static AudioClip BuildTone(string name, float dur, float hz)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * dur);
            float[] buf = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                buf[i] = Mathf.Sin(2f * Mathf.PI * hz * (i / (float)sr)) * Mathf.Exp(-u * 7f) * 0.4f;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(buf, 0);
            return clip;
        }

        static AudioClip BuildFanfare(string name)
        {
            const int sr = 22050;
            float dur = 1.4f;
            int n = Mathf.RoundToInt(sr * dur);
            float[] buf = new float[n];
            float[] notes = { 293.66f, 392.00f, 440.00f, 587.33f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                int k = Mathf.Clamp((int)(t / 0.25f), 0, notes.Length - 1);
                float env = Mathf.Exp(-Mathf.Max(0f, t - k * 0.25f) * 2.8f);
                buf[i] = (Mathf.Sin(2f * Mathf.PI * notes[k] * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * notes[k] * t)) * env * 0.42f;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(buf, 0);
            return clip;
        }

        static AudioClip BuildAmbientLoop(string name, float dur, bool brightRain)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * dur);
            float[] buf = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            float alpha = brightRain ? 0.22f : 0.035f;
            for (int i = 0; i < n; i++)
            {
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += alpha * (raw - lp);
                float loopFade = Mathf.Clamp01(Mathf.Min(i, n - i) / (sr * 0.15f));
                buf[i] = lp * (brightRain ? 0.24f : 0.32f) * loopFade;
            }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(buf, 0);
            return clip;
        }
    }
}
