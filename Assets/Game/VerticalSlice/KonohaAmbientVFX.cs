using NarutoGame.Player;
using NarutoGame.VFX;
using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    /// <summary>
    /// Living Shinobi World Atmospheric VFX:
    ///   1. Warm rising ramen broth steam curling from Ichiraku Ramen's cauldron (Konoha)
    ///   2. Dynamic Regional Weather Emitter following Naruto across ALL 6 Villages:
    ///      - Konoha: Sunlit green/golden leaves drifting in the afternoon breeze
    ///      - Suna:   Warm golden desert sand motes sweeping across canyon plazas
    ///      - Kiri:   Silvery-teal coastal mist wisps hovering over harbor canals
    ///      - Kumo:   Luminous alpine cloud motes & subtle electric blue sparks
    ///      - Iwa:    Warm ochre highland rock-canyon dust motes
    ///      - Ame:    Crisp falling silver-blue rain streaks across Pain's metropolis!
    /// </summary>
    public sealed class KonohaAmbientVFX : MonoBehaviour
    {
        Transform _emitterTf;
        ParticleSystem _ambientPs;
        ParticleSystemRenderer _ambientRend;
        Material _leafMat;
        Material _cloudMat;
        Material _steamMat;
        string _activeRegionId = "";

        void Start()
        {
            VFXProceduralTextures.EnsureBuilt();
            BuildIchirakuBrothSteam();
            BuildRegionalAmbientEmitter();
            ApplyRegionPreset("Konoha");
        }

        void BuildIchirakuBrothSteam()
        {
            float gy = VerticalSliceSpawnAligner.SampleKonohaFloorY(10.85f, -33.84f, 0.5f);
            Vector3 steamPos = new Vector3(10.85f, gy + 1.48f, -33.84f);
            _steamMat = CreateBrothSteam(transform,steamPos);
        }

        public static Material CreateBrothSteam(Transform parent, Vector3 steamPos)
        {
            VFXProceduralTextures.EnsureBuilt();
            var go = new GameObject("VFX_IchirakuRamenSteam");
            go.transform.SetParent(parent, false);
            go.transform.position = steamPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(1.0f, 0.98f, 0.94f, 0.34f);
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 8.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.24f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.98f, 0.92f), 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.36f, 0.22f), new GradientAlphaKey(0.22f, 0.65f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.85f));

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.14f, 0.22f);
            vel.y = new ParticleSystem.MinMaxCurve(0.02f, 0.14f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.12f);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            var sh = Shader.Find("Naruto/AnimeVFXAlpha") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null)
            {
                var cloud = new Material(sh);
                cloud.SetTexture("_BaseMap", VFXProceduralTextures.CloudPuff);
                cloud.SetColor("_Color", new Color(1f, 0.98f, 0.95f, 0.55f));
                rend.sharedMaterial = cloud;
                return cloud;
            }
            return null;
        }

        void OnDestroy()
        {
            if (_steamMat) Destroy(_steamMat);
            if (_cloudMat) Destroy(_cloudMat);
            if (_leafMat) Destroy(_leafMat);
        }

        void BuildRegionalAmbientEmitter()
        {
            var go = new GameObject("VFX_ShinobiRegionalWeather");
            go.transform.SetParent(transform, false);
            _emitterTf = go.transform;

            _ambientPs = go.AddComponent<ParticleSystem>();
            var main = _ambientPs.main;
            main.loop = true;
            main.maxParticles = 430;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var shape = _ambientPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 10f, 28f);

            var col = _ambientPs.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.14f), new GradientAlphaKey(0.82f, 0.84f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            _ambientRend = go.GetComponent<ParticleSystemRenderer>();
            _ambientRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ambientRend.receiveShadows = false;
            var sh = Shader.Find("Naruto/AnimeVFXAlpha") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null)
            {
                _leafMat = new Material(sh);
                _leafMat.SetTexture("_BaseMap", VFXProceduralTextures.KonohaLeaf);
                _leafMat.SetColor("_Color", Color.white);
                _cloudMat = new Material(sh);
                _cloudMat.SetTexture("_BaseMap", VFXProceduralTextures.CloudPuff);
                _cloudMat.SetColor("_Color", Color.white);
            }
        }

        void ApplyRegionPreset(string regionId)
        {
            if (_ambientPs == null || _activeRegionId == regionId) return;
            _activeRegionId = regionId;

            var main = _ambientPs.main;
            var em = _ambientPs.emission;
            var vel = _ambientPs.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;

            var shape = _ambientPs.shape;
            shape.scale = regionId == "Ame" ? new Vector3(17,3,17) : new Vector3(28,10,28);
            if (regionId == "Ame")
            {
                // Pouring Amegakure Rain Streaks!
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.25f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(.018f, .039f);
                main.gravityModifier = 0.0f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.66f, 0.82f, 0.96f, .46f),
                    new Color(0.82f, 0.92f, 1.00f, .32f));
                em.rateOverTime = 365f;
                vel.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f);
                vel.y = new ParticleSystem.MinMaxCurve(-14.0f, -10.5f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                if (_ambientRend != null)
                {
                    _ambientRend.renderMode = ParticleSystemRenderMode.Stretch;
                    _ambientRend.lengthScale = 12f;
                    _ambientRend.sharedMaterial = _cloudMat;
                }
            }
            else if (regionId == "Suna")
            {
                // Golden Sunagakure Desert Sand Drift!
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.42f);
                main.gravityModifier = 0.01f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.96f, 0.78f, 0.48f, 0.48f),
                    new Color(0.90f, 0.66f, 0.36f, 0.36f));
                em.rateOverTime = 24f;
                vel.x = new ParticleSystem.MinMaxCurve(2.4f, 4.4f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.22f, 0.28f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
                if (_ambientRend != null)
                {
                    _ambientRend.renderMode = ParticleSystemRenderMode.Billboard;
                    _ambientRend.sharedMaterial = _cloudMat;
                }
            }
            else if (regionId == "Kiri")
            {
                // Serene Kirigakure Coastal Mist Wisps!
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 6.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.95f, 1.85f);
                main.gravityModifier = 0.0f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.76f, 0.90f, 0.94f, 0.22f),
                    new Color(0.88f, 0.96f, 0.98f, 0.16f));
                em.rateOverTime = 14f;
                vel.x = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.12f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
                if (_ambientRend != null)
                {
                    _ambientRend.renderMode = ParticleSystemRenderMode.Billboard;
                    _ambientRend.sharedMaterial = _cloudMat;
                }
            }
            else if (regionId == "Kumo")
            {
                // High-Altitude Kumogakure Crisp Alpine Snow Flurries & Luminous Mountain Mist!
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
                main.gravityModifier = 0.025f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.95f, 0.98f, 1.00f, 0.78f),
                    new Color(0.76f, 0.92f, 1.00f, 0.62f));
                em.rateOverTime = 26f;
                vel.x = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.55f, -0.18f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
                if (_ambientRend != null)
                {
                    _ambientRend.renderMode = ParticleSystemRenderMode.Billboard;
                    _ambientRend.sharedMaterial = _cloudMat;
                }
            }
            else if (regionId == "Iwa")
            {
                // Highland Iwagakure Canyon Dust Motes!
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 6.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
                main.gravityModifier = 0.02f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.86f, 0.62f, 0.44f, 0.52f),
                    new Color(0.94f, 0.78f, 0.56f, 0.42f));
                em.rateOverTime = 15f;
                vel.x = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.20f, 0.14f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                if (_ambientRend != null)
                {
                    _ambientRend.renderMode = ParticleSystemRenderMode.Billboard;
                    _ambientRend.sharedMaterial = _cloudMat;
                }
            }
            else
            {
                // Sunlit Konoha Drifting Sakura Blossom Petals & Warm Afternoon Leaves!
                main.startLifetime = new ParticleSystem.MinMaxCurve(5.2f, 8.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.19f);
                main.gravityModifier = 0.040f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.00f, 0.76f, 0.84f, 0.92f),
                    new Color(0.62f, 0.88f, 0.42f, 0.88f));
                em.rateOverTime = 9.5f;
                vel.x = new ParticleSystem.MinMaxCurve(0.65f, 1.50f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.34f, 0.10f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
                if (_ambientRend != null)
                {
                    _ambientRend.renderMode = ParticleSystemRenderMode.Billboard;
                    _ambientRend.sharedMaterial = _leafMat;
                }
            }
            _ambientPs.Clear();
            _ambientPs.Play();
        }

        void LateUpdate()
        {
            if (_emitterTf == null) return;
            string region = ShinobiWorldRegionManager.Instance != null
                ? ShinobiWorldRegionManager.Instance.ActiveVillageId : "Konoha";
            var cam = Camera.main;
            Transform anchor = (NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.ActiveActor != null)
                ? NinjaPlayerController.Instance.ActiveActor
                : (cam != null ? cam.transform : null);
            if (anchor != null)
                _emitterTf.position = anchor.position + new Vector3(-2f, region == "Ame" ? 11.5f : 6.2f, 2f);
            if (region != _activeRegionId)
            {
                ApplyRegionPreset(region);
                // Fill the new volume at the destination instead of dropping the
                // first raindrops over the previous village on a fast travel.
                _ambientPs.Simulate(1f,false,true,false);
                _ambientPs.Play();
            }
        }
    }
}
