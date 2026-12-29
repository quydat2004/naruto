using NarutoGame.Core;
using NarutoGame.VFX;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.World
{
    /// <summary>
    /// Upgraded Real-Time Day/Night Cycle + Living Anime Environmental Weather System:
    ///   - Primary Weather ParticleSystem: Ame rain streaks, Iron snow, Suna sand, Kiri mist, Konoha leaves
    ///   - Secondary Ambient Life ParticleSystem: sunlit Konoha dust motes / evening glowing fireflies,
    ///     Ame ground-level raindrop splash rings, Kiri floating mist sparkles — strictly Quality-scaled!
    ///   - Warm Genshin-style anime sky/sun/fog color grading (vivid, crisp, never muddy or washed out!)
    /// </summary>
    public sealed class WeatherAndDayNightManager : MonoBehaviour
    {
        public static WeatherAndDayNightManager Instance { get; private set; }

        [Header("Day / Night Cycle")]
        [Range(0f, 24f)] public float timeOfDayHours = 14.5f;
        public float daySpeedHoursPerMinute = 0.65f;
        public bool autoAdvanceTime = true;
        public bool preserveSceneLighting = false;

        [Header("References")]
        public Light sunLight;
        public Camera mainCamera;
        public Material weatherParticleMaterial;

        public RegionWeatherType ActiveWeather { get; private set; } = RegionWeatherType.Sun;
        public string ActiveWeatherNameVi { get; private set; } = "Nắng ấm";

        ParticleSystem _weatherPs;
        ParticleSystem.MainModule _psMain;
        ParticleSystem.EmissionModule _psEmit;
        ParticleSystem.VelocityOverLifetimeModule _psVel;
        ParticleSystemRenderer _psRend;

        // Secondary living ambient layer (leaves / fireflies / rain splashes)
        ParticleSystem _lifePs;
        ParticleSystem.MainModule _lifeMain;
        ParticleSystem.EmissionModule _lifeEmit;
        ParticleSystem.VelocityOverLifetimeModule _lifeVel;
        ParticleSystemRenderer _lifeRend;
        Material _lifeMatAlpha;
        Material _lifeMatAdd;

        RegionWeatherType _lastAppliedWeather = (RegionWeatherType)(-1);
        RegionWeatherType? _weatherOverride;
        bool _lastWasNight;

        public void SetRegionWeather(RegionWeatherType weather)
        {
            _weatherOverride = weather;
            ActiveWeather = weather;
            ApplyLightingAndWeather(force: true);
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            if (sunLight == null) sunLight = RenderSettings.sun;
            if (mainCamera == null) mainCamera = Camera.main;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            VFXProceduralTextures.EnsureBuilt();
            CreateWeatherParticles();
            CreateAmbientLifeParticles();
            ApplyLightingAndWeather(force: true);
        }

        void Update()
        {
            if (autoAdvanceTime)
            {
                timeOfDayHours += (daySpeedHoursPerMinute / 60f) * Time.deltaTime;
                if (timeOfDayHours >= 24f) timeOfDayHours -= 24f;
            }

            if (mainCamera == null) mainCamera = Camera.main;
            Vector3 anchor = mainCamera != null ? mainCamera.transform.position : Vector3.zero;
            if (WorldChunkStreamer.Instance != null && WorldChunkStreamer.Instance.focusTarget != null)
                anchor = WorldChunkStreamer.Instance.focusTarget.position;

            if (_weatherPs != null && mainCamera != null)
                _weatherPs.transform.position = mainCamera.transform.position + Vector3.up * 12f + mainCamera.transform.forward * 10f;

            if (_lifePs != null)
                _lifePs.transform.position = anchor + Vector3.up * (ActiveWeather == RegionWeatherType.Rain ? 0.15f : 3.2f);

            ApplyLightingAndWeather(force: false);
        }

        public void SetTimeOfDay(float hours, bool pauseCycle = false)
        {
            timeOfDayHours = Mathf.Repeat(hours, 24f);
            autoAdvanceTime = !pauseCycle;
            ApplyLightingAndWeather(force: true);
        }

        public void ApplyLightingAndWeather(bool force)
        {
            Vector3 refPos = mainCamera != null ? mainCamera.transform.position : Vector3.zero;
            if (WorldChunkStreamer.Instance != null && WorldChunkStreamer.Instance.focusTarget != null)
                refPos = WorldChunkStreamer.Instance.focusTarget.position;

            var region = WorldRegionCatalog.FindNearestRegion(refPos);
            float distToCenter = Vector2.Distance(new Vector2(refPos.x, refPos.z), new Vector2(region.unityCenter.x, region.unityCenter.z));
            RegionWeatherType weather = _weatherOverride.HasValue
                ? _weatherOverride.Value
                : (distToCenter <= region.regionRadius * 1.45f ? region.weather : RegionWeatherType.Sun);
            ActiveWeather = weather;

            float sunAngle = (timeOfDayHours / 24f) * 360f - 90f;
            float dayFactor = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01((timeOfDayHours - 5.5f) / 13.0f) * Mathf.PI));
            float sunsetFactor = Mathf.Exp(-Mathf.Pow((timeOfDayHours - 17.8f) / 1.4f, 2f))
                               + Mathf.Exp(-Mathf.Pow((timeOfDayHours - 6.2f) / 1.3f, 2f));
            bool isNight = (timeOfDayHours < 6.5f || timeOfDayHours > 18.2f);

            // Crisp luminous Genshin-inspired anime sky & warm sunlight!
            Color skyDay    = new Color(0.50f, 0.77f, 0.97f);
            Color skySunset = new Color(0.97f, 0.56f, 0.36f);
            Color skyNight  = new Color(0.07f, 0.11f, 0.24f);
            Color skyCol = Color.Lerp(skyNight, skyDay, dayFactor);
            skyCol = Color.Lerp(skyCol, skySunset, Mathf.Clamp01(sunsetFactor) * 0.78f);

            Color sunCol = Color.Lerp(new Color(0.56f, 0.68f, 0.95f), new Color(1.0f, 0.95f, 0.85f), dayFactor);
            sunCol = Color.Lerp(sunCol, new Color(1.0f, 0.66f, 0.38f), Mathf.Clamp01(sunsetFactor) * 0.78f);
            float sunIntensity = Mathf.Lerp(0.32f, 1.18f, dayFactor);
            float fogStart = 125f;
            float fogEnd = 680f;

            switch (weather)
            {
                case RegionWeatherType.Rain:
                    ActiveWeatherNameVi = "Mưa Amegakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.24f, 0.31f, 0.43f), 0.78f);
                    sunIntensity *= 0.62f;
                    fogStart = 55f; fogEnd = 330f;
                    break;
                case RegionWeatherType.DenseFog:
                    ActiveWeatherNameVi = "Sương mù Kirigakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.56f, 0.72f, 0.77f), 0.82f);
                    sunIntensity *= 0.76f;
                    fogStart = 35f; fogEnd = 240f;
                    break;
                case RegionWeatherType.Sand:
                    ActiveWeatherNameVi = "Bão cát Sunagakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.92f, 0.76f, 0.52f), 0.68f);
                    sunCol = Color.Lerp(sunCol, new Color(1.0f, 0.87f, 0.66f), 0.5f);
                    fogStart = 70f; fogEnd = 380f;
                    break;
                case RegionWeatherType.Snow:
                    ActiveWeatherNameVi = "Tuyết Thiết Quốc";
                    skyCol = Color.Lerp(skyCol, new Color(0.76f, 0.86f, 0.95f), 0.65f);
                    fogStart = 65f; fogEnd = 360f;
                    break;
                case RegionWeatherType.CloudPeak:
                    ActiveWeatherNameVi = "Biển mây Kumogakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.74f, 0.86f, 0.98f), 0.55f);
                    fogStart = 95f; fogEnd = 520f;
                    break;
                case RegionWeatherType.DarkOvercast:
                    ActiveWeatherNameVi = "U ám Otogakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.32f, 0.30f, 0.42f), 0.68f);
                    sunIntensity *= 0.70f;
                    fogStart = 65f; fogEnd = 360f;
                    break;
                case RegionWeatherType.WaterfallMist:
                case RegionWeatherType.HotSpringSteam:
                    ActiveWeatherNameVi = weather == RegionWeatherType.HotSpringSteam ? "Hơi suối nước nóng" : "Hơi thác nước";
                    skyCol = Color.Lerp(skyCol, new Color(0.72f, 0.84f, 0.88f), 0.40f);
                    fogStart = 85f; fogEnd = 460f;
                    break;
                default:
                    ActiveWeatherNameVi = dayFactor > 0.25f ? "Nắng ấm" : "Đêm quang đãng";
                    break;
            }

            if (!preserveSceneLighting)
            {
                if (sunLight != null)
                {
                    float pitch = Mathf.Clamp(Mathf.Lerp(16f, 52f, dayFactor), 14f, 62f);
                    sunLight.transform.rotation = Quaternion.Euler(pitch, 138f + sunAngle * 0.22f, 0f);
                    sunLight.color = sunCol;
                    sunLight.intensity = sunIntensity;
                }

                RenderSettings.fogColor = skyCol;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
                RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.18f, 0.23f, 0.36f), skyCol * 1.04f, 0.75f);
                RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.16f, 0.18f, 0.25f), skyCol * 0.76f, 0.70f);
                RenderSettings.ambientGroundColor = new Color(0.28f, 0.26f, 0.24f);

                if (mainCamera != null)
                {
                    if (RenderSettings.skybox != null)
                        mainCamera.clearFlags = CameraClearFlags.Skybox;
                    else
                    {
                        mainCamera.clearFlags = CameraClearFlags.SolidColor;
                        mainCamera.backgroundColor = skyCol;
                    }
                }
            }

            if (force || _lastAppliedWeather != weather || _lastWasNight != isNight)
            {
                _lastAppliedWeather = weather;
                _lastWasNight = isNight;
                ConfigureWeatherParticles(weather);
                ConfigureAmbientLifeParticles(weather, isNight);
            }
        }

        float GetTierRateScale()
        {
            var tier = GraphicsQualityManager.Instance != null ? GraphicsQualityManager.Instance.CurrentTier : GraphicsQualityTier.Low;
            return tier == GraphicsQualityTier.High ? 1.0f : (tier == GraphicsQualityTier.Medium ? 0.75f : 0.55f);
        }

        void CreateWeatherParticles()
        {
            var go = new GameObject("WeatherParticles");
            go.transform.SetParent(transform, false);
            _weatherPs = go.AddComponent<ParticleSystem>();
            _psMain = _weatherPs.main;
            _psEmit = _weatherPs.emission;
            _psVel  = _weatherPs.velocityOverLifetime;
            _psRend = go.GetComponent<ParticleSystemRenderer>();

            _psMain.simulationSpace = ParticleSystemSimulationSpace.World;
            _psMain.maxParticles = 280;
            _psMain.startLifetime = 2.6f;

            var shape = _weatherPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 6f, 36f);

            _psVel.enabled = true;
            _psRend.shadowCastingMode = ShadowCastingMode.Off;
            _psRend.receiveShadows = false;
            Shader alphaSh = Shader.Find("Naruto/AnimeVFXAlpha");
            if (alphaSh != null)
            {
                var matInst = new Material(alphaSh);
                matInst.SetTexture("_BaseMap", VFXProceduralTextures.KonohaLeaf);
                matInst.SetColor("_Color", Color.white);
                _psRend.sharedMaterial = matInst;
            }
            else if (weatherParticleMaterial != null)
            {
                var matInst = new Material(weatherParticleMaterial);
                matInst.mainTexture = VFXProceduralTextures.SoftGlow;
                _psRend.sharedMaterial = matInst;
            }
        }

        void CreateAmbientLifeParticles()
        {
            var go = new GameObject("AmbientLifeParticles");
            go.transform.SetParent(transform, false);
            _lifePs = go.AddComponent<ParticleSystem>();
            _lifeMain = _lifePs.main;
            _lifeEmit = _lifePs.emission;
            _lifeVel  = _lifePs.velocityOverLifetime;
            _lifeRend = go.GetComponent<ParticleSystemRenderer>();

            _lifeMain.simulationSpace = ParticleSystemSimulationSpace.World;
            _lifeMain.maxParticles = 96;
            _lifeMain.startLifetime = 3.2f;

            var shape = _lifePs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 4.5f, 22f);

            var colLife = _lifePs.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            _lifeVel.enabled = true;
            _lifeRend.shadowCastingMode = ShadowCastingMode.Off;
            _lifeRend.receiveShadows = false;

            Shader alphaSh = Shader.Find("Naruto/AnimeVFXAlpha") ?? (weatherParticleMaterial != null ? weatherParticleMaterial.shader : null);
            Shader addSh   = Shader.Find("Naruto/AnimeVFXAdditive") ?? alphaSh;
            if (alphaSh != null) _lifeMatAlpha = new Material(alphaSh);
            if (addSh != null)   _lifeMatAdd   = new Material(addSh);
        }

        void ConfigureWeatherParticles(RegionWeatherType w)
        {
            if (_weatherPs == null) return;
            float qScale = GetTierRateScale();
            switch (w)
            {
                case RegionWeatherType.Rain:
                    _psMain.startColor = new Color(0.76f, 0.88f, 1.0f, 0.65f);
                    _psMain.startSize = 0.08f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = -2.4f; _psVel.y = -24f; _psVel.z = -1.6f;
                    _psEmit.rateOverTime = 160f * qScale;
                    _psRend.renderMode = ParticleSystemRenderMode.Stretch;
                    _psRend.lengthScale = 6.5f;
                    break;
                case RegionWeatherType.Snow:
                    _psMain.startColor = new Color(0.95f, 0.98f, 1.0f, 0.85f);
                    _psMain.startSize = 0.14f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 1.4f; _psVel.y = -3.2f; _psVel.z = 0.8f;
                    _psEmit.rateOverTime = 110f * qScale;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                case RegionWeatherType.Sand:
                    _psMain.startColor = new Color(0.92f, 0.76f, 0.46f, 0.50f);
                    _psMain.startSize = 0.22f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 12f; _psVel.y = -1.2f; _psVel.z = 3.5f;
                    _psEmit.rateOverTime = 95f * qScale;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                case RegionWeatherType.DenseFog:
                case RegionWeatherType.CloudPeak:
                case RegionWeatherType.WaterfallMist:
                case RegionWeatherType.HotSpringSteam:
                    _psMain.startColor = new Color(0.92f, 0.96f, 1.0f, 0.24f);
                    _psMain.startSize = 1.8f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 1.2f; _psVel.y = w == RegionWeatherType.HotSpringSteam ? 1.8f : -0.3f; _psVel.z = 0.6f;
                    _psEmit.rateOverTime = 24f * qScale;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                default: // Konoha drifting green leaves in wind (soft alpha cutout, NEVER green squares!)
                    _psMain.startColor = new Color(0.68f, 0.94f, 0.52f, 0.85f);
                    _psMain.startSize = 0.14f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 1.6f; _psVel.y = -0.95f; _psVel.z = 0.85f;
                    _psEmit.rateOverTime = 18f * qScale;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    if (_psRend.sharedMaterial != null)
                    {
                        _psRend.sharedMaterial.SetTexture("_BaseMap", VFXProceduralTextures.KonohaLeaf);
                        _psRend.sharedMaterial.mainTexture = VFXProceduralTextures.KonohaLeaf;
                    }
                    break;
            }

            if (w != RegionWeatherType.Sun && _psRend.sharedMaterial != null)
            {
                _psRend.sharedMaterial.SetTexture("_BaseMap", VFXProceduralTextures.SoftGlow);
                _psRend.sharedMaterial.mainTexture = VFXProceduralTextures.SoftGlow;
            }
        }

        void ConfigureAmbientLifeParticles(RegionWeatherType w, bool isNight)
        {
            if (_lifePs == null) return;
            float qScale = GetTierRateScale();
            var shape = _lifePs.shape;

            if (w == RegionWeatherType.Rain)
            {
                // Ground-level Ame raindrop splash sprays!
                shape.scale = new Vector3(16f, 0.3f, 16f);
                _lifeMain.startLifetime = 0.42f;
                _lifeMain.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
                _lifeMain.startColor = new Color(0.75f, 0.90f, 1.0f, 0.65f);
                _lifeVel.x = 0f; _lifeVel.y = 0.8f; _lifeVel.z = 0f;
                _lifeEmit.rateOverTime = 42f * qScale;
                if (_lifeMatAdd != null)
                {
                    _lifeMatAdd.SetTexture("_BaseMap", VFXProceduralTextures.WindRing);
                    _lifeMatAdd.SetColor("_Color", Color.white);
                    _lifeRend.sharedMaterial = _lifeMatAdd;
                }
            }
            else if (isNight)
            {
                // Luminous gently bobbing golden-green anime fireflies at dusk/night!
                shape.scale = new Vector3(22f, 3.6f, 22f);
                _lifeMain.startLifetime = 4.2f;
                _lifeMain.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
                _lifeMain.startColor = new Color(0.95f, 1.0f, 0.48f, 0.92f);
                _lifeVel.x = 0.35f; _lifeVel.y = 0.28f; _lifeVel.z = 0.25f;
                _lifeEmit.rateOverTime = 18f * qScale;
                if (_lifeMatAdd != null)
                {
                    _lifeMatAdd.SetTexture("_BaseMap", VFXProceduralTextures.SoftGlow);
                    _lifeMatAdd.SetColor("_Color", Color.white);
                    _lifeRend.sharedMaterial = _lifeMatAdd;
                }
            }
            else
            {
                // Warm sunlit floating dust motes / cherry pollen in Konoha daylight!
                shape.scale = new Vector3(22f, 4.5f, 22f);
                _lifeMain.startLifetime = 3.8f;
                _lifeMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                _lifeMain.startColor = w == RegionWeatherType.Sand
                    ? new Color(1.0f, 0.84f, 0.54f, 0.48f)
                    : new Color(1.0f, 0.96f, 0.78f, 0.62f);
                _lifeVel.x = 0.75f; _lifeVel.y = 0.18f; _lifeVel.z = 0.42f;
                _lifeEmit.rateOverTime = 16f * qScale;
                if (_lifeMatAdd != null)
                {
                    _lifeMatAdd.SetTexture("_BaseMap", VFXProceduralTextures.SoftGlow);
                    _lifeMatAdd.SetColor("_Color", Color.white);
                    _lifeRend.sharedMaterial = _lifeMatAdd;
                }
            }
        }
    }
}
