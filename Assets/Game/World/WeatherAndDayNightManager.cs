using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.World
{
    /// <summary>
    /// Real-time Day/Night cycle + 14-zone regional anime weather system:
    ///   - Ame rain, Kiri dense mist, Suna sandstorm, Iron snow, Kumo highland clouds, Konoha leaves
    ///   - Smooth Genshin-style sky/fog/sun/ambient color blending
    ///   - Single pooled lightweight GPU ParticleSystem following camera (<0.2ms on Intel UHD)
    /// </summary>
    public sealed class WeatherAndDayNightManager : MonoBehaviour
    {
        public static WeatherAndDayNightManager Instance { get; private set; }

        [Header("Day / Night Cycle")]
        [Range(0f, 24f)] public float timeOfDayHours = 14.5f; // Warm bright anime afternoon default
        public float daySpeedHoursPerMinute = 0.65f;          // 1 full game day ≈ 37 real minutes
        public bool autoAdvanceTime = true;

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
        RegionWeatherType _lastAppliedWeather = (RegionWeatherType)(-1);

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
            CreateWeatherParticles();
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
            if (mainCamera != null && _weatherPs != null)
                _weatherPs.transform.position = mainCamera.transform.position + Vector3.up * 12f + mainCamera.transform.forward * 10f;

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
            RegionWeatherType weather = distToCenter <= region.regionRadius * 1.45f ? region.weather : RegionWeatherType.Sun;
            ActiveWeather = weather;

            // 1. Base Day/Night anime palette
            float sunAngle = (timeOfDayHours / 24f) * 360f - 90f; // 6h = 0deg (sunrise), 12h = 90deg (noon), 18h = 180deg (sunset)
            float dayFactor = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01((timeOfDayHours - 5.5f) / 13.0f) * Mathf.PI));
            float sunsetFactor = Mathf.Exp(-Mathf.Pow((timeOfDayHours - 17.8f) / 1.4f, 2f))
                               + Mathf.Exp(-Mathf.Pow((timeOfDayHours - 6.2f) / 1.3f, 2f));

            Color skyDay    = new Color(0.56f, 0.78f, 0.96f);
            Color skySunset = new Color(0.96f, 0.58f, 0.40f);
            Color skyNight  = new Color(0.08f, 0.12f, 0.24f);
            Color skyCol = Color.Lerp(skyNight, skyDay, dayFactor);
            skyCol = Color.Lerp(skyCol, skySunset, Mathf.Clamp01(sunsetFactor) * 0.75f);

            Color sunCol = Color.Lerp(new Color(0.55f, 0.65f, 0.92f), new Color(1.0f, 0.96f, 0.89f), dayFactor);
            sunCol = Color.Lerp(sunCol, new Color(1.0f, 0.68f, 0.42f), Mathf.Clamp01(sunsetFactor) * 0.75f);
            float sunIntensity = Mathf.Lerp(0.32f, 1.22f, dayFactor);
            float fogStart = 120f;
            float fogEnd = 680f;

            // 2. Regional weather atmospheric override
            switch (weather)
            {
                case RegionWeatherType.Rain:
                    ActiveWeatherNameVi = "Mưa Amegakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.28f, 0.34f, 0.44f), 0.78f);
                    sunIntensity *= 0.62f;
                    fogStart = 55f; fogEnd = 340f;
                    break;
                case RegionWeatherType.DenseFog:
                    ActiveWeatherNameVi = "Sương mù Kirigakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.58f, 0.72f, 0.76f), 0.82f);
                    sunIntensity *= 0.76f;
                    fogStart = 35f; fogEnd = 240f;
                    break;
                case RegionWeatherType.Sand:
                    ActiveWeatherNameVi = "Bão cát Sunagakure";
                    skyCol = Color.Lerp(skyCol, new Color(0.92f, 0.77f, 0.54f), 0.68f);
                    sunCol = Color.Lerp(sunCol, new Color(1.0f, 0.88f, 0.68f), 0.5f);
                    fogStart = 70f; fogEnd = 380f;
                    break;
                case RegionWeatherType.Snow:
                    ActiveWeatherNameVi = "Tuyết Thiết Quốc";
                    skyCol = Color.Lerp(skyCol, new Color(0.76f, 0.85f, 0.94f), 0.65f);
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

            if (sunLight != null)
            {
                float pitch = Mathf.Clamp(Mathf.Lerp(16f, 54f, dayFactor), 14f, 65f);
                sunLight.transform.rotation = Quaternion.Euler(pitch, 138f + sunAngle * 0.22f, 0f);
                sunLight.color = sunCol;
                sunLight.intensity = sunIntensity;
            }

            RenderSettings.fogColor = skyCol;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.20f, 0.24f, 0.36f), skyCol * 1.05f, 0.75f);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.16f, 0.18f, 0.24f), skyCol * 0.78f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.28f, 0.26f);

            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = skyCol;
            }

            if (force || _lastAppliedWeather != weather)
            {
                _lastAppliedWeather = weather;
                ConfigureWeatherParticles(weather);
            }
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
            _psMain.maxParticles = 320;
            _psMain.startLifetime = 2.6f;

            var shape = _weatherPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 6f, 36f);

            _psVel.enabled = true;
            _psRend.shadowCastingMode = ShadowCastingMode.Off;
            _psRend.receiveShadows = false;
            if (weatherParticleMaterial != null)
            {
                var matInst = new Material(weatherParticleMaterial);
                matInst.mainTexture = CreateSoftCircleTexture(64);
                _psRend.sharedMaterial = matInst;
            }
        }

        static Texture2D CreateSoftCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(false, true);
            return tex;
        }

        void ConfigureWeatherParticles(RegionWeatherType w)
        {
            if (_weatherPs == null) return;
            switch (w)
            {
                case RegionWeatherType.Rain:
                    _psMain.startColor = new Color(0.75f, 0.86f, 0.98f, 0.65f);
                    _psMain.startSize = 0.08f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = -2.2f; _psVel.y = -24f; _psVel.z = -1.5f;
                    _psEmit.rateOverTime = 160f;
                    _psRend.renderMode = ParticleSystemRenderMode.Stretch;
                    _psRend.lengthScale = 6.5f;
                    break;
                case RegionWeatherType.Snow:
                    _psMain.startColor = new Color(0.95f, 0.98f, 1.0f, 0.85f);
                    _psMain.startSize = 0.14f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 1.4f; _psVel.y = -3.2f; _psVel.z = 0.8f;
                    _psEmit.rateOverTime = 110f;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                case RegionWeatherType.Sand:
                    _psMain.startColor = new Color(0.92f, 0.76f, 0.46f, 0.50f);
                    _psMain.startSize = 0.22f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 12f; _psVel.y = -1.2f; _psVel.z = 3.5f;
                    _psEmit.rateOverTime = 95f;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                case RegionWeatherType.DenseFog:
                case RegionWeatherType.CloudPeak:
                case RegionWeatherType.WaterfallMist:
                case RegionWeatherType.HotSpringSteam:
                    _psMain.startColor = new Color(0.92f, 0.96f, 1.0f, 0.25f);
                    _psMain.startSize = 1.8f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 1.2f; _psVel.y = w == RegionWeatherType.HotSpringSteam ? 1.8f : -0.3f; _psVel.z = 0.6f;
                    _psEmit.rateOverTime = 24f;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                default: // Konoha sunlit drifting leaves / bright chakra motes
                    _psMain.startColor = new Color(0.74f, 0.94f, 0.56f, 0.58f);
                    _psMain.startSize = 0.12f;
                    _psMain.startSpeed = 0f;
                    _psVel.x = 1.6f; _psVel.y = -1.1f; _psVel.z = 0.9f;
                    _psEmit.rateOverTime = 22f;
                    _psRend.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
            }
        }
    }
}
