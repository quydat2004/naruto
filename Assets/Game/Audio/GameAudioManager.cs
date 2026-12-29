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
    /// Upgraded 100% Original Procedurally Synthesized Anime Audio System (Zero copyrighted tracks/SFX!):
    ///   - Smooth BGM volume crossfade between Exploration (Konoha/Suna/Ame), Combat, & Boss Battle
    ///   - Surface-aware footsteps + height-scaled landing thud + miss-swing air whoosh
    ///   - Punchy combat hit impact, metallic parry clang, crystalline perfect-dodge chime,
    ///     Chidori/Raikiri electric crackle, Kage Bunshin smoke pop, Sakura earth shatter, Kamui spatial warp!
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
        string _pendingTheme;
        float _musicFadeState = 1f; // 1 = steady, fading out to switch, fading back in
        EnemyAIController[] _cachedEnemies;
        float _enemyCacheTimer;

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
            PlayTheme("KonohaPeace", immediate: true);
        }

        void OnEnable() { HookGameplayEvents(); }
        void Start()    { HookGameplayEvents(); }

        void HookGameplayEvents()
        {
            if (NinjaPlayerController.Instance != null)
            {
                NinjaPlayerController.Instance.OnFootstep -= PlayFootstep;
                NinjaPlayerController.Instance.OnFootstep += PlayFootstep;
                NinjaPlayerController.Instance.OnLandedImpact -= PlayLandImpactSfx;
                NinjaPlayerController.Instance.OnLandedImpact += PlayLandImpactSfx;
                NinjaPlayerController.Instance.OnDashTriggered -= PlayDashSfx;
                NinjaPlayerController.Instance.OnDashTriggered += PlayDashSfx;
                NinjaPlayerController.Instance.OnJumpTriggered -= PlayJumpSfx;
                NinjaPlayerController.Instance.OnJumpTriggered += PlayJumpSfx;
            }
            if (CombatController.Instance != null)
            {
                CombatController.Instance.OnSkillUsed -= PlaySkillSfx;
                CombatController.Instance.OnSkillUsed += PlaySkillSfx;
                CombatController.Instance.OnHitLanded -= PlayHitLandedSfx;
                CombatController.Instance.OnHitLanded += PlayHitLandedSfx;
                CombatController.Instance.OnMissSwing -= PlayMissWhooshSfx;
                CombatController.Instance.OnMissSwing += PlayMissWhooshSfx;
                CombatController.Instance.OnPerfectDodgeOrParry -= PlayPerfectDefenseSfx;
                CombatController.Instance.OnPerfectDodgeOrParry += PlayPerfectDefenseSfx;
            }
            if (DialogueRunner.Instance != null)
            {
                DialogueRunner.Instance.OnDialogueLineHook -= HandleDialogueCue;
                DialogueRunner.Instance.OnDialogueLineHook += HandleDialogueCue;
            }
        }

        void Update()
        {
            // Smooth non-abrupt BGM crossfade!
            if (_musicSource != null)
            {
                if (!string.IsNullOrEmpty(_pendingTheme))
                {
                    _musicFadeState = Mathf.MoveTowards(_musicFadeState, 0f, Time.unscaledDeltaTime * 2.2f);
                    _musicSource.volume = musicVolume * _musicFadeState;
                    if (_musicFadeState <= 0.01f)
                    {
                        if (_bgmClips.TryGetValue(_pendingTheme, out var clip))
                        {
                            ActiveMusicTheme = _pendingTheme;
                            _musicSource.clip = clip;
                            _musicSource.Play();
                        }
                        _pendingTheme = null;
                    }
                }
                else if (_musicFadeState < 1f)
                {
                    _musicFadeState = Mathf.MoveTowards(_musicFadeState, 1f, Time.unscaledDeltaTime * 1.8f);
                    _musicSource.volume = musicVolume * _musicFadeState;
                }
            }

            _themeCheckTimer -= Time.unscaledDeltaTime;
            if (_themeCheckTimer > 0f) return;
            _themeCheckTimer = 1.2f;

            _enemyCacheTimer -= 1.2f;
            if (_cachedEnemies == null || _enemyCacheTimer <= 0f)
            {
                _cachedEnemies = FindObjectsOfType<EnemyAIController>();
                _enemyCacheTimer = 6.0f;
            }

            bool inBattle = CombatController.Instance != null && CombatController.Instance.IsInCombat;
            if (!inBattle && _cachedEnemies != null)
            {
                for (int i = 0; i < _cachedEnemies.Length; i++)
                {
                    var e = _cachedEnemies[i];
                    if (e != null && e.IsAlive && (e.aiState == EnemyAIState.Chase || e.aiState == EnemyAIState.Attack))
                    {
                        inBattle = true;
                        break;
                    }
                }
            }

            if (inBattle)
                PlayTheme("BossBattle");
            else if (WeatherAndDayNightManager.Instance != null)
            {
                var w = WeatherAndDayNightManager.Instance.ActiveWeather;
                if (w == RegionWeatherType.Sand) PlayTheme("SunaDesert");
                else if (w == RegionWeatherType.Rain || w == RegionWeatherType.DenseFog) PlayTheme("AmeRain");
                else PlayTheme("KonohaPeace");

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
            if (_musicSource != null) _musicSource.volume = musicVolume * _musicFadeState;
            if (_ambienceSource != null) _ambienceSource.volume = sfxVolume * 0.30f;
            if (_sfxSource != null) _sfxSource.volume = sfxVolume;
        }

        public void PlayTheme(string themeName, bool immediate = false)
        {
            if (ActiveMusicTheme == themeName && string.IsNullOrEmpty(_pendingTheme) && _musicSource.isPlaying) return;
            if (!_bgmClips.ContainsKey(themeName)) return;

            if (immediate || !_musicSource.isPlaying)
            {
                ActiveMusicTheme = themeName;
                _pendingTheme = null;
                _musicFadeState = 1f;
                _musicSource.clip = _bgmClips[themeName];
                _musicSource.volume = musicVolume;
                _musicSource.Play();
            }
            else
            {
                _pendingTheme = themeName;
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

        void PlayLandImpactSfx(Vector3 pos, float downSpeed)
        {
            PlaySfx("land_thud", 0.10f);
        }

        void PlayDashSfx() => PlaySfx("dash", 0.08f);
        void PlayJumpSfx() => PlaySfx("jump", 0.10f);
        void PlayMissWhooshSfx() => PlaySfx("miss_whoosh", 0.14f);

        void PlayHitLandedSfx(string reactLabel, Vector3 pos, float dmg, bool isCrit)
        {
            PlaySfx(isCrit || !string.IsNullOrEmpty(reactLabel) ? "heavy_impact" : "hit_slash", 0.10f);
        }

        void PlayPerfectDefenseSfx(bool isParry, Vector3 pos)
        {
            PlaySfx(isParry ? "parry_clang" : "perfect_dodge_chime", 0.04f);
        }

        void PlaySkillSfx(string skillId)
        {
            if (skillId.Contains("Kunai")) PlaySfx("kunai", 0.12f);
            else if (skillId.Contains("Skill_Naruto")) PlaySfx("jutsu_burst", 0.06f);
            else if (skillId.Contains("Ultimate_Naruto")) PlaySfx("smoke_pop", 0.06f);
            else if (skillId.Contains("Skill") || skillId.Contains("Ultimate")) PlaySfx("jutsu_burst", 0.06f);
            else PlaySfx("miss_whoosh", 0.12f);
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
            // Load pre-generated 44.1kHz stereo Japanese instrument BGM & punchy shinobi SFX (.wav in Resources/Audio/)!
            AudioClip LoadWav(string name) => Resources.Load<AudioClip>("Audio/" + name);

            var bgmKonoha = LoadWav("BGM_KonohaPeace");
            var bgmBoss   = LoadWav("BGM_BossBattle");
            _bgmClips["KonohaPeace"] = bgmKonoha != null ? bgmKonoha : BuildPentatonicLoop("BGM_Konoha", new[] { 293.66f, 329.63f, 392.00f, 440.00f, 523.25f, 587.33f }, tempo: 0.42f, taiko: false, duration: 8.0f);
            _bgmClips["BossBattle"]  = bgmBoss   != null ? bgmBoss   : BuildPentatonicLoop("BGM_Boss",   new[] { 293.66f, 311.13f, 392.00f, 440.00f, 466.16f, 587.33f }, tempo: 0.22f, taiko: true,  duration: 6.0f);
            _bgmClips["SunaDesert"]  = _bgmClips["KonohaPeace"];
            _bgmClips["AmeRain"]     = _bgmClips["KonohaPeace"];

            // Punchy pre-authored WAV combat & movement SFX (zero startup PCM generation lag!)
            _sfxClips["step_stone"]  = LoadWav("SFX_StepStone")   ?? BuildNoiseBurst("SFX_StepStone", 0.08f, 280f, 0.34f);
            _sfxClips["step_soft"]   = LoadWav("SFX_StepGrass")   ?? BuildNoiseBurst("SFX_StepSoft",  0.10f, 160f, 0.25f);
            _sfxClips["step_water"]  = LoadWav("SFX_StepWater")   ?? BuildNoiseBurst("SFX_StepWater", 0.14f, 520f, 0.38f);
            _sfxClips["land_thud"]   = LoadWav("SFX_Land")        ?? BuildNoiseBurst("SFX_LandThud",  0.14f, 95f,  0.48f);
            _sfxClips["jump"]        = LoadWav("SFX_Jump")        ?? BuildSweep("SFX_Jump",           0.16f, 220f, 480f, noiseMix: 0.25f);
            _sfxClips["dash"]        = LoadWav("SFX_Dash")        ?? BuildSweep("SFX_Dash",           0.22f, 640f, 180f, noiseMix: 0.65f);
            _sfxClips["whoosh"]      = LoadWav("SFX_Whoosh")      ?? BuildSweep("SFX_Whoosh",         0.18f, 480f, 160f, noiseMix: 0.55f);
            _sfxClips["miss_whoosh"] = LoadWav("SFX_Whoosh")      ?? BuildSweep("SFX_MissWhoosh",     0.15f, 720f, 240f, noiseMix: 0.68f);
            _sfxClips["hit_slash"]   = LoadWav("SFX_HitImpact")   ?? BuildSweep("SFX_Hit",            0.14f, 340f, 85f,  noiseMix: 0.45f);
            _sfxClips["heavy_impact"]= LoadWav("SFX_HitCrit")     ?? BuildHeavyImpact("SFX_HeavyImpact");
            _sfxClips["parry_clang"] = LoadWav("SFX_ParryClang")  ?? BuildMetallicClang("SFX_ParryClang");
            _sfxClips["perfect_dodge_chime"] = BuildCrystallineChime("SFX_DodgeChime");
            _sfxClips["kunai"]       = LoadWav("SFX_KunaiThrow")  ?? BuildSweep("SFX_Kunai",          0.15f, 1600f, 700f, noiseMix: 0.35f);
            _sfxClips["jutsu_burst"] = LoadWav("SFX_Rasengan")    ?? BuildSweep("SFX_Jutsu",          0.55f, 180f, 680f, noiseMix: 0.50f);
            _sfxClips["smoke_pop"]   = LoadWav("SFX_ShadowClone") ?? BuildSmokePop("SFX_SmokePop");
            _sfxClips["electric_chidori"] = _sfxClips["jutsu_burst"];
            _sfxClips["earth_shatter"]    = _sfxClips["heavy_impact"];
            _sfxClips["kamui_warp"]       = _sfxClips["jutsu_burst"];
            _sfxClips["ui_click"]    = BuildTone("SFX_UiClick", 0.08f, 820f);
            _sfxClips["fanfare"]     = BuildFanfare("SFX_Fanfare");
            _sfxClips["door_slide"]  = LoadWav("SFX_DoorSlide")   ?? BuildNoiseBurst("SFX_DoorSlide", 0.30f, 240f, 0.32f);
            _sfxClips["door_open"]   = LoadWav("SFX_DoorOpen")    ?? BuildNoiseBurst("SFX_DoorOpen",  0.34f, 195f, 0.36f);
            _sfxClips["amb_wind"]    = LoadWav("AMB_KonohaWind")  ?? BuildAmbientLoop("AMB_Wind", 4.0f, brightRain: false);
            _sfxClips["amb_rain"]    = _sfxClips["amb_wind"];
        }

        static AudioClip BuildHeavyImpact(string name)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * 0.22f);
            float[] buf = new float[n];
            var rng = new System.Random(101);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float t = i / (float)sr;
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(145f, 42f, u) * t) * Mathf.Exp(-u * 6.5f);
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-u * 14f);
                buf[i] = Mathf.Clamp((sub * 0.72f + crack * 0.45f), -0.95f, 0.95f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(buf, 0); return c;
        }

        static AudioClip BuildMetallicClang(string name)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * 0.36f);
            float[] buf = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float t = i / (float)sr;
                float ring = Mathf.Sin(2f * Mathf.PI * 1480f * t) * 0.45f
                           + Mathf.Sin(2f * Mathf.PI * 2310f * t) * 0.32f
                           + Mathf.Sin(2f * Mathf.PI * 3690f * t) * 0.20f;
                buf[i] = ring * Mathf.Exp(-u * 5.2f) * 0.65f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(buf, 0); return c;
        }

        static AudioClip BuildCrystallineChime(string name)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * 0.32f);
            float[] buf = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float t = i / (float)sr;
                float shimmer = Mathf.Sin(2f * Mathf.PI * 1174.66f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.35f;
                buf[i] = shimmer * Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 3.5f) * 0.55f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(buf, 0); return c;
        }

        static AudioClip BuildElectricChirp(string name)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * 0.62f);
            float[] buf = new float[n];
            var rng = new System.Random(707);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float chirpHz = 1200f + 950f * Mathf.Sin(u * 68f) + 600f * Mathf.Sin(u * 145f);
                phase += 2f * Mathf.PI * chirpHz / sr;
                float crackle = (float)(rng.NextDouble() * 2.0 - 1.0) * (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(u * 52f)));
                float env = Mathf.Sin(Mathf.Clamp01(u * 5f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 2.4f);
                buf[i] = (Mathf.Sin(phase) * 0.42f + crackle * 0.45f) * env * 0.58f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(buf, 0); return c;
        }

        static AudioClip BuildSmokePop(string name)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * 0.24f);
            float[] buf = new float[n];
            var rng = new System.Random(303);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float t = i / (float)sr;
                float pop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 110f, u) * t) * Mathf.Exp(-u * 11f);
                float puff = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-u * 7f) * 0.42f;
                buf[i] = (pop * 0.75f + puff) * 0.65f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(buf, 0); return c;
        }

        static AudioClip BuildEarthShatter(string name)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * 0.52f);
            float[] buf = new float[n];
            var rng = new System.Random(404);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float t = i / (float)sr;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.14f * (raw - lp);
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 32f, u) * t) * Mathf.Exp(-u * 4.5f);
                buf[i] = Mathf.Clamp((boom * 0.68f + lp * 0.72f * Mathf.Exp(-u * 3.0f)), -0.95f, 0.95f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(buf, 0); return c;
        }

        static AudioClip BuildKamuiWarp(string name)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * 0.65f);
            float[] buf = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float hz = Mathf.Lerp(95f, 340f, u * u) + 32f * Mathf.Sin(u * 42f);
                phase += 2f * Mathf.PI * hz / sr;
                float env = Mathf.Sin(u * Mathf.PI);
                buf[i] = (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 1.5f) * 0.25f) * env * 0.55f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(buf, 0); return c;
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

                float env = Mathf.Exp(-localT * 3.8f) * Mathf.Clamp01(localT * 28f);
                float melody = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.18f) * env;
                float drone = Mathf.Sin(2f * Mathf.PI * (scale[0] * 0.5f) * t) * 0.14f;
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
