using System.Collections.Generic;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.Dialogue;
using NarutoGame.Player;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.Audio
{
    public sealed class GameAudioManager : MonoBehaviour
    {
        public static GameAudioManager Instance { get; private set; }

        public const float DefaultSkillVolume = .82f;
        public float skillVolume = DefaultSkillVolume;
        public float sfxVolume = .75f;

        AudioSource _ambienceSource, _sfxSource, _skills, _charge;
        readonly Dictionary<string, AudioClip> _sfxClips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> _skillClips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> _villageAmbience = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);
        AudioClip _desiredAmbience;
        float _ambienceFade = 1f;
        HeroSignatureVFX _charging;
        internal bool Charging => _charging;
        internal int Releases { get; private set; }
        internal int CounterHits { get; private set; }
        internal string ActiveAmbienceName => _ambienceSource && _ambienceSource.clip ? _ambienceSource.clip.name : "";
        bool _paused;
        int _lastImpactFrame = -1;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _ambienceSource = CreateSource("AmbienceSource", true, sfxVolume * .30f);
            _sfxSource = CreateSource("SfxSource", false, sfxVolume);
            _skills = CreateSource("SkillSounds", false, skillVolume);
            _charge = CreateSource("ChakraCharge", false, skillVolume * .52f);
            LoadAudioBank();
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio/Skills"))
            {
                clip.LoadAudioData();
                _skillClips[clip.name] = clip;
            }
        }

        void OnEnable() { HookGameplayEvents(); }
        void Start() { HookGameplayEvents(); }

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
            if (_paused != (Time.timeScale == 0f))
            {
                _paused = Time.timeScale == 0f;
                if (_paused) { _skills.Pause(); _charge.Pause(); }
                else { _skills.UnPause(); _charge.UnPause(); }
            }
            AudioClip target = ResolveRegionalAmbience();
            if (target != null && target != _desiredAmbience)
                _desiredAmbience = target;

            if (_ambienceSource != null && _desiredAmbience != null)
            {
                bool indoor = !string.IsNullOrEmpty(NarutoGame.VerticalSlice.KonohaDoorManager.Instance?.CurrentInteriorNameVi);
                float baseVol = sfxVolume * (indoor ? 0.14f : 0.32f);
                float dt = Time.unscaledDeltaTime;
                if (_ambienceSource.clip != _desiredAmbience)
                {
                    _ambienceFade = Mathf.MoveTowards(_ambienceFade, 0f, dt * 1.8f);
                    if (_ambienceFade <= 0.01f || !_ambienceSource.isPlaying)
                    {
                        _ambienceSource.clip = _desiredAmbience;
                        _ambienceSource.Play();
                    }
                }
                else
                {
                    if (!_ambienceSource.isPlaying) _ambienceSource.Play();
                    _ambienceFade = Mathf.MoveTowards(_ambienceFade, 1f, dt * 1.4f);
                }
                _ambienceSource.volume = baseVol * _ambienceFade;
            }
        }

        internal void SnapAmbienceImmediate()
        {
            AudioClip target = ResolveRegionalAmbience();
            if (target == null || _ambienceSource == null) return;
            _desiredAmbience = target;
            _ambienceFade = 1f;
            if (_ambienceSource.clip != target)
            {
                _ambienceSource.clip = target;
                _ambienceSource.Play();
            }
            else if (!_ambienceSource.isPlaying)
            {
                _ambienceSource.Play();
            }
        }

        AudioClip ResolveRegionalAmbience()
        {
            var region = NarutoGame.VerticalSlice.ShinobiWorldRegionManager.Instance;
            if (region != null && !string.IsNullOrEmpty(region.ActiveVillageId) &&
                _villageAmbience.TryGetValue(region.ActiveVillageId, out var regional) && regional != null)
                return regional;

            var weather = WeatherAndDayNightManager.Instance;
            if (!weather) return _sfxClips.TryGetValue("amb_wind", out var fallback) ? fallback : null;
            string key = weather.ActiveWeather == RegionWeatherType.Rain ? "amb_rain" : "amb_wind";
            return _sfxClips.TryGetValue(key, out var clip) ? clip : null;
        }

        public void SetVolumes(float skill, float sfx)
        {
            skillVolume = Mathf.Clamp01(skill);
            sfxVolume = Mathf.Clamp01(sfx);
            if (_skills) _skills.volume = skillVolume;
            if (_charge) _charge.volume = skillVolume * .52f;
            if (_ambienceSource) _ambienceSource.volume = sfxVolume * .30f;
            if (_sfxSource) _sfxSource.volume = sfxVolume;
        }

        internal AudioClip SignatureSound(HeroSignatureType kind, bool ultimate)
        {
            string key = kind switch
            {
                HeroSignatureType.NarutoRasenganClone => ultimate ? "Clones" : "Rasengan",
                HeroSignatureType.SasukeChidori => ultimate ? "Discharge" : "Chidori",
                HeroSignatureType.SakuraCherryBlossomHeal => ultimate ? "Heal" : "Slam",
                _ => ultimate ? "Vortex" : "Blade"
            };
            return _skillClips[key];
        }

        // This short lead is cancellable and independent of the release transient.
        internal void StartCharge(HeroSignatureVFX owner)
        {
            _charging = owner;
            _charge.clip = _skillClips[owner.signatureType == HeroSignatureType.NarutoRasenganClone
                ? "WindUp" : "SparkUp"];
            _charge.Play();
        }

        internal void StopCharge(HeroSignatureVFX owner)
        {
            if (_charging != owner) return;
            _charging = null;
            _charge.Stop();
        }

        internal void PlaySignature(HeroSignatureVFX owner, bool ultimate, bool player)
        {
            StopCharge(owner);
            _skills.PlayOneShot(SignatureSound(owner.signatureType, ultimate), player ? .89f : .48f);
            Releases++;
        }

        // The first sound follows the cast. The second belongs to confirmed
        // contact, so a dodge or a wall never produces an impact sound.
        internal (AudioClip flight, AudioClip contact) CounterSounds(CounterTechnique move)
        {
            var (flight, hit) = move.Shape switch
            {
                Pattern.Shuriken or Pattern.Slash or Pattern.Drill => ("Wind","CutHit"),
                Pattern.Sphere => ("Rasengan","WaveHit"),
                Pattern.Flame or Pattern.Lava or Pattern.BlackFire => ("Flame","WaveHit"),
                Pattern.Lightning or Pattern.Lariat => ("Chidori","ArcHit"),
                Pattern.Snake when move.Element == ChakraElement.Lightning => ("Blade","ArcHit"),
                Pattern.Blades or Pattern.Chain or Pattern.Thread => ("Blades","SteelHit"),
                Pattern.Sand or Pattern.Wood or Pattern.Tree or Pattern.Snake => ("Bind","BindHit"),
                Pattern.Ink or Pattern.Paper or Pattern.Swarm => ("Swarm","CutHit"),
                Pattern.Jet or Pattern.Shark => ("Water","WaveHit"),
                Pattern.Mind or Pattern.Barrier or Pattern.Bind or Pattern.Cube => ("Phantom","BindHit"),
                Pattern.Flash or Pattern.Vanish => ("WindUp","ArcHit"),
                Pattern.Vortex => ("Vortex","WaveHit"),
                Pattern.Crater or Pattern.Roll or Pattern.Blast => ("Force","RockHit"),
                Pattern.Palm when move.Element == ChakraElement.Fire => ("Flame","CutHit"),
                Pattern.Kick => ("Wind","WaveHit"),
                _ => ("Force","WaveHit")
            };
            return (_skillClips[flight], _skillClips[hit]);
        }

        internal void PlayCounter(CounterTechnique move, bool contact)
        {
            var sound = CounterSounds(move);
            _skills.PlayOneShot(contact ? sound.contact : sound.flight, contact ? .68f : .57f);
            if (contact) CounterHits++;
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
            // One sound for a simultaneous group hit keeps the call audible.
            if (_lastImpactFrame == Time.frameCount) return;
            _lastImpactFrame = Time.frameCount;
            PlaySfx(isCrit || !string.IsNullOrEmpty(reactLabel) ? "heavy_impact" : "hit_slash", 0.10f);
        }

        void PlayPerfectDefenseSfx(bool isParry, Vector3 pos)
        {
            PlaySfx(isParry ? "parry_clang" : "perfect_dodge_chime", 0.04f);
        }

        void PlaySkillSfx(string skillId)
        {
            if (skillId.Contains("Kunai")) PlaySfx("kunai", 0.12f);
            else if (skillId.StartsWith("Combo") || skillId == "HeavyStrike") PlaySfx("miss_whoosh", 0.12f);
        }

        void HandleDialogueCue(DialogueLineData line)
        {
            // Non-verbal SFX cues only — NO voiced-subtitle dialogue (TODO_SUBTITLE)
            if (line == null) return;
            if (line.sfxCue == "fanfare_victory") PlaySfx("fanfare", 0.0f);
            else if (line.sfxCue == "boss_intro") PlaySfx("heavy_impact", 0.02f);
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

        void LoadAudioBank()
        {
            AudioClip LoadWav(string name) => Resources.Load<AudioClip>("Audio/" + name);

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
            _sfxClips["ui_click"]    = BuildTone("SFX_UiClick", 0.08f, 820f);
            _sfxClips["fanfare"]     = BuildFanfare("SFX_Fanfare");
            _sfxClips["door_slide"]  = LoadWav("SFX_DoorSlide")   ?? BuildNoiseBurst("SFX_DoorSlide", 0.30f, 240f, 0.32f);
            _sfxClips["door_open"]   = LoadWav("SFX_DoorOpen")    ?? BuildNoiseBurst("SFX_DoorOpen",  0.34f, 195f, 0.36f);
            _sfxClips["upgrade_forge"] = LoadWav("SFX_UpgradeForge") ?? _sfxClips["parry_clang"];
            _sfxClips["trial_gong"]    = LoadWav("SFX_TrialGong")    ?? _sfxClips["fanfare"];
            _sfxClips["stamp_chime"]   = LoadWav("SFX_StampChime")   ?? _sfxClips["perfect_dodge_chime"];
            _sfxClips["coin_ryo"]      = LoadWav("SFX_CoinRyo")      ?? _sfxClips["ui_click"];

            var ambKonoha = LoadWav("AMB_Konoha") ?? LoadWav("AMB_KonohaWind") ?? BuildAmbientLoop("AMB_Konoha", 4.0f, brightRain: false);
            var ambSuna   = LoadWav("AMB_Suna")   ?? ambKonoha;
            var ambKiri   = LoadWav("AMB_Kiri")   ?? ambKonoha;
            var ambKumo   = LoadWav("AMB_Kumo")   ?? ambKonoha;
            var ambIwa    = LoadWav("AMB_Iwa")    ?? ambKonoha;
            var ambAme    = LoadWav("AMB_Ame")    ?? BuildAmbientLoop("AMB_Rain", 4.0f, brightRain: true);

            _sfxClips["amb_wind"] = ambKonoha;
            _sfxClips["amb_rain"] = ambAme;
            _villageAmbience["Konoha"] = ambKonoha;
            _villageAmbience["Suna"]   = ambSuna;
            _villageAmbience["Kiri"]   = ambKiri;
            _villageAmbience["Kumo"]   = ambKumo;
            _villageAmbience["Iwa"]    = ambIwa;
            _villageAmbience["Ame"]    = ambAme;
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
