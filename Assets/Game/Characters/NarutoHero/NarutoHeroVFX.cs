using System.Collections;
using System.Collections.Generic;
using NarutoGame.Animation;
using NarutoGame.Audio;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VFX;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.Characters
{
    /// <summary>
    /// High-Craft Genshin-Inspired URP Anime VFX for Hero Naruto:
    ///   - Rasengan: multi-layer luminous core + counter-rotating chakra shell + 8 helical ribbons
    ///     + billboard wind-halo ring + dynamic cyan point light + ground shockwave reaction!
    ///   - Kage Bunshin no Jutsu: cel-shaded anime cloud puffs + swirling Konoha leaves + crisp pop flash,
    ///     cleanly stripped clones (ZERO copied Rasengan orbs!) with independent staggered poses!
    ///   - Kunai Throw: spinning kunai with luminous cyan-white ribbon trail!
    /// </summary>
    public sealed class NarutoHeroVFX : MonoBehaviour
    {
        public Transform rightHandSocket;
        public Material chakraMaterial;
        public Material smokeMaterial;

        Transform _rasenganRoot;
        Transform _rasenganHalo;
        Light _rasenganLight;
        readonly List<Transform> _rasenganRings = new List<Transform>();
        readonly List<GameObject> _activeClones = new List<GameObject>();
        bool _rasenganActive;
        bool _wasRasenganActive;
        float _rasenganSparkTimer;

        void Awake()
        {
            if (rightHandSocket == null)
                rightHandSocket = FindDeepChild(transform, "RightHandSocket");
            EnsureMaterials();
            BuildRasenganHierarchy();
        }

        void EnsureMaterials()
        {
            if (chakraMaterial == null)
            {
                var shader = Shader.Find("Naruto/ChakraVFX");
                if (shader != null)
                {
                    chakraMaterial = new Material(shader);
                    chakraMaterial.SetColor("_CoreColor", new Color(0.88f, 0.99f, 1.0f, 1.0f));
                    chakraMaterial.SetColor("_RimColor", new Color(0.14f, 0.74f, 1.0f, 1.0f));
                    chakraMaterial.SetFloat("_SwirlFreq", 16f);
                    chakraMaterial.SetFloat("_SwirlSpeed", 14f);
                    chakraMaterial.SetFloat("_Alpha", 0.92f);
                }
            }
        }

        void BuildRasenganHierarchy()
        {
            var rootGo = new GameObject("Rasengan_VFX");
            _rasenganRoot = rootGo.transform;
            _rasenganRoot.SetParent(transform, false);

            // Layer 1: Inner concentrated glowing chakra core
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(_rasenganRoot, false);
            core.transform.localScale = Vector3.one * 0.15f;
            var coreRend = core.GetComponent<Renderer>();
            coreRend.shadowCastingMode = ShadowCastingMode.Off;
            coreRend.receiveShadows = false;
            if (chakraMaterial != null) coreRend.sharedMaterial = chakraMaterial;

            // Layer 2: Outer swirling translucent wind-chakra shell
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "OuterShell";
            Destroy(shell.GetComponent<Collider>());
            shell.transform.SetParent(_rasenganRoot, false);
            shell.transform.localScale = Vector3.one * 0.27f;
            var shellRend = shell.GetComponent<Renderer>();
            shellRend.shadowCastingMode = ShadowCastingMode.Off;
            shellRend.receiveShadows = false;
            if (chakraMaterial != null) shellRend.sharedMaterial = chakraMaterial;

            // Layer 3: Crisp luminous billboard wind halo ring (adds unmistakable anime depth!)
            VFXProceduralTextures.EnsureBuilt();
            var haloGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            haloGo.name = "WindHalo";
            Destroy(haloGo.GetComponent<Collider>());
            haloGo.transform.SetParent(_rasenganRoot, false);
            haloGo.transform.localScale = Vector3.one * 0.62f;
            var haloRend = haloGo.GetComponent<MeshRenderer>();
            haloRend.shadowCastingMode = ShadowCastingMode.Off;
            haloRend.receiveShadows = false;
            var addSh = Shader.Find("Naruto/AnimeVFXAdditive");
            if (addSh != null)
            {
                var haloMat = new Material(addSh);
                haloMat.SetTexture("_BaseMap", VFXProceduralTextures.WindRing);
                haloMat.SetColor("_Color", new Color(0.26f, 0.86f, 1.0f, 0.88f));
                haloMat.SetFloat("_Intensity", 1.35f);
                haloRend.sharedMaterial = haloMat;
            }
            _rasenganHalo = haloGo.transform;

            // Layer 4: 8 High-speed orbiting helical wind-chakra ribbons
            _rasenganRings.Clear();
            var widthCurve = new AnimationCurve(new Keyframe(0f, 0.003f), new Keyframe(0.35f, 0.022f), new Keyframe(1f, 0.002f));
            for (int r = 0; r < 8; r++)
            {
                var lrGo = new GameObject($"ChakraRibbon_{r}");
                lrGo.transform.SetParent(_rasenganRoot, false);
                var lr = lrGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = false;
                lr.positionCount = 22;
                lr.widthCurve = widthCurve;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                if (chakraMaterial != null) lr.sharedMaterial = chakraMaterial;

                for (int i = 0; i < 22; i++)
                {
                    float u = i / 21f;
                    float ang = u * Mathf.PI * 2.6f + r * 0.785f;
                    float rad = 0.115f + 0.065f * Mathf.Sin(u * Mathf.PI);
                    lr.SetPosition(i, new Vector3(
                        Mathf.Cos(ang) * rad,
                        Mathf.Sin(ang) * rad,
                        0.068f * Mathf.Sin(ang * 2f)
                    ));
                }
                _rasenganRings.Add(lrGo.transform);
            }

            // Layer 5: Dynamic Cyan Reflection Light illuminating Naruto's face & surroundings!
            var lightGo = new GameObject("RasenganLight");
            lightGo.transform.SetParent(_rasenganRoot, false);
            _rasenganLight = lightGo.AddComponent<Light>();
            _rasenganLight.type = LightType.Point;
            _rasenganLight.color = new Color(0.24f, 0.84f, 1.0f, 1f);
            _rasenganLight.range = 6.2f;
            _rasenganLight.intensity = 3.2f;
            _rasenganLight.shadows = LightShadows.None;

            _rasenganRoot.gameObject.SetActive(false);
        }

        public void SetRasenganActive(bool active, float normalizedTime = 0.5f)
        {
            _rasenganActive = active;
            if (_rasenganRoot == null) return;

            if (active && !_wasRasenganActive)
            {
                // Subtle anime camera zoom-in punch on Rasengan charge!
                NinjaThirdPersonCamera.Instance?.PulseFov(-4.5f, 0.42f);
            }
            _wasRasenganActive = active;

            _rasenganRoot.gameObject.SetActive(active);
            if (!active) return;

            float scalePulse = Mathf.Sin(Mathf.Clamp01(normalizedTime) * Mathf.PI);
            float s = Mathf.Lerp(0.45f, 1.26f, Mathf.Pow(Mathf.Max(0.18f, scalePulse), 0.50f));
            _rasenganRoot.localScale = Vector3.one * s;

            if (rightHandSocket != null)
                _rasenganRoot.position = rightHandSocket.position + rightHandSocket.forward * 0.09f + Vector3.up * 0.06f;
            else
                _rasenganRoot.position = transform.position + transform.forward * 0.58f + Vector3.up * 1.12f;

            float t = Time.time * 15f + normalizedTime * 10f;
            for (int i = 0; i < _rasenganRings.Count; i++)
            {
                _rasenganRings[i].localRotation = Quaternion.Euler(
                    i * 45f + t * (i % 2 == 0 ? 54f : -48f),
                    t * (i % 2 == 0 ? 72f : -66f),
                    i * 33f
                );
            }

            if (_rasenganHalo != null && Camera.main != null)
            {
                _rasenganHalo.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, t * 28f);
            }

            if (_rasenganLight != null)
                _rasenganLight.intensity = 2.6f + 1.4f * Mathf.Sin(t * 2.5f);

            // Emit fine spiral chakra sparks while Rasengan spins!
            _rasenganSparkTimer -= Time.deltaTime;
            if (_rasenganSparkTimer <= 0f && AnimeVFXLibrary.Instance != null)
            {
                _rasenganSparkTimer = 0.08f;
                AnimeVFXLibrary.Instance.SpawnParticleBurst(
                    _rasenganRoot.position, VFXProceduralTextures.StarSpark,
                    new Color(0.32f, 0.90f, 1.0f, 0.95f), additive: true,
                    count: 3, speedMin: 1.4f, speedMax: 3.6f, sizeMin: 0.06f, sizeMax: 0.14f, life: 0.24f, gravity: -0.2f);
            }
        }

        public void TriggerShadowCloneBurst(float duration = 2.4f)
        {
            ClearClones();
            // Ensure Rasengan is turned OFF before cloning so clones NEVER inherit an active Rasengan sphere!
            SetRasenganActive(false);

            Vector3 leftPos  = transform.position - transform.right * 1.25f - transform.forward * 0.22f;
            Vector3 rightPos = transform.position + transform.right * 1.25f - transform.forward * 0.22f;

            // Layered anime cel smoke clouds + Konoha leaves + crisp pop SFX!
            SpawnSmokeBurst(leftPos + Vector3.up * 0.90f);
            SpawnSmokeBurst(rightPos + Vector3.up * 0.90f);
            GameAudioManager.Instance?.PlaySfx("smoke_pop", 0.08f);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pos = side < 0 ? leftPos : rightPos;
                Quaternion rot = transform.rotation * Quaternion.Euler(0f, side * -12f, 0f);
                var clone = Instantiate(gameObject, pos, rot);
                clone.name = side < 0 ? "ShadowClone_Left" : "ShadowClone_Right";

                // Cleanly strip player/party/VFX scripts & any copied Rasengan child from clone!
                var rasObj = clone.transform.Find("Rasengan_VFX");
                if (rasObj != null) Destroy(rasObj.gameObject);
                var cvfx = clone.GetComponent<NarutoHeroVFX>();
                if (cvfx != null) Destroy(cvfx);
                var sigVfx = clone.GetComponent<HeroSignatureVFX>();
                if (sigVfx != null) Destroy(sigVfx);
                var cc = clone.GetComponent<CharacterController>();
                if (cc != null) Destroy(cc);
                var compAi = clone.GetComponent<PartyMemberAI>();
                if (compAi != null) Destroy(compAi);
                var rigCtrl = clone.GetComponent<ShinobiAnimationRigController>();
                if (rigCtrl != null) Destroy(rigCtrl);

                // Independent staggered battle poses so clones never look like robotic duplicates!
                var cctrl = clone.GetComponent<NarutoHeroController>();
                if (cctrl != null)
                {
                    cctrl.isClone = true;
                    string pose = side < 0 ? "Combo1" : "Combo2";
                    cctrl.PlayAction(pose, 0.04f);
                    if (cctrl.Animator != null)
                        cctrl.Animator.speed = side < 0 ? 0.92f : 1.08f;
                }
                _activeClones.Add(clone);
            }

            if (duration > 0f && gameObject.activeInHierarchy)
                StartCoroutine(DespawnClonesAfter(duration));
        }

        public void ClearClones()
        {
            for (int i = 0; i < _activeClones.Count; i++)
            {
                if (_activeClones[i] != null)
                    Destroy(_activeClones[i]);
            }
            _activeClones.Clear();
        }

        IEnumerator DespawnClonesAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            bool anyDespawned = false;
            for (int i = 0; i < _activeClones.Count; i++)
            {
                if (_activeClones[i] != null)
                {
                    SpawnSmokeBurst(_activeClones[i].transform.position + Vector3.up * 0.85f);
                    Destroy(_activeClones[i]);
                    anyDespawned = true;
                }
            }
            if (anyDespawned) GameAudioManager.Instance?.PlaySfx("smoke_pop", 0.12f);
            _activeClones.Clear();
        }

        public void SpawnSmokeBurst(Vector3 worldPos)
        {
            if (AnimeVFXLibrary.Instance != null)
            {
                AnimeVFXLibrary.Instance.PlayKageBunshinSmoke(worldPos);
                return;
            }
            // Fallback only if AnimeVFXLibrary is not present in a minimal test scene
            var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(puff.GetComponent<Collider>());
            puff.transform.position = worldPos;
            puff.transform.localScale = Vector3.one * 0.55f;
            Destroy(puff, 0.35f);
        }

        public void SpawnKunaiProjectile()
        {
            Vector3 origin = rightHandSocket != null
                ? rightHandSocket.position
                : transform.position + Vector3.up * 1.25f + transform.forward * 0.45f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "ThrownKunai";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = origin;
            go.transform.rotation = Quaternion.LookRotation(transform.forward) * Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(0.028f, 0.14f, 0.028f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            if (chakraMaterial != null) mr.sharedMaterial = chakraMaterial;

            // Attach crisp luminous wind ribbon trail!
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.startWidth = 0.085f;
            tr.endWidth = 0.005f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var addSh = Shader.Find("Naruto/AnimeVFXAdditive");
            if (addSh != null)
            {
                var tm = new Material(addSh);
                tm.SetTexture("_BaseMap", VFXProceduralTextures.SoftGlow);
                tm.SetColor("_Color", new Color(0.55f, 0.94f, 1.0f, 0.85f));
                tr.sharedMaterial = tm;
            }

            if (gameObject.activeInHierarchy)
                StartCoroutine(FlyKunai(go, transform.forward));
            else
                Destroy(go, 0.9f);
        }

        IEnumerator FlyKunai(GameObject kunai, Vector3 dir)
        {
            float t = 0f;
            while (t < 0.75f && kunai != null)
            {
                t += Time.deltaTime;
                kunai.transform.position += dir * (24f * Time.deltaTime);
                kunai.transform.Rotate(0f, 840f * Time.deltaTime, 0f, Space.Self);
                yield return null;
            }
            if (kunai != null) Destroy(kunai);
        }

        void OnDestroy()
        {
            ClearClones();
        }

        static Transform FindDeepChild(Transform parent, string targetName)
        {
            foreach (Transform c in parent)
            {
                if (c.name == targetName) return c;
                var found = FindDeepChild(c, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
