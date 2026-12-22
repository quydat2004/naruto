using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NarutoGame.Characters
{
    /// <summary>
    /// Procedural URP anime VFX for Hero Naruto:
    ///   - Rasengan (multi-layer swirling chakra sphere + orbiting ribbons + glow)
    ///   - Kage Bunshin no Jutsu (Shadow Clone smoke bursts + 2 real animated Naruto clones)
    ///   - Kunai Throw (spinning projectile with wind trail)
    /// </summary>
    public sealed class NarutoHeroVFX : MonoBehaviour
    {
        public Transform rightHandSocket;
        public Material chakraMaterial;
        public Material smokeMaterial;

        Transform _rasenganRoot;
        readonly List<Transform> _rasenganRings = new List<Transform>();
        readonly List<GameObject> _activeClones = new List<GameObject>();
        bool _rasenganActive;
        float _rasenganTimer;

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
                    chakraMaterial.SetColor("_CoreColor", new Color(0.88f, 0.98f, 1.0f, 1.0f));
                    chakraMaterial.SetColor("_RimColor", new Color(0.16f, 0.72f, 1.0f, 1.0f));
                    chakraMaterial.SetFloat("_SwirlFreq", 14f);
                    chakraMaterial.SetFloat("_SwirlSpeed", 11f);
                    chakraMaterial.SetFloat("_Alpha", 0.90f);
                }
            }

            if (smokeMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    smokeMaterial = new Material(shader);
                    smokeMaterial.color = new Color(0.94f, 0.96f, 0.99f, 1f);
                }
            }
        }

        void BuildRasenganHierarchy()
        {
            var rootGo = new GameObject("Rasengan_VFX");
            _rasenganRoot = rootGo.transform;
            _rasenganRoot.SetParent(transform, false);

            // Inner glowing core
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Core";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(_rasenganRoot, false);
            core.transform.localScale = Vector3.one * 0.14f;
            if (chakraMaterial != null) core.GetComponent<Renderer>().sharedMaterial = chakraMaterial;

            // Outer translucent chakra shell
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "OuterShell";
            Destroy(shell.GetComponent<Collider>());
            shell.transform.SetParent(_rasenganRoot, false);
            shell.transform.localScale = Vector3.one * 0.24f;
            if (chakraMaterial != null) shell.GetComponent<Renderer>().sharedMaterial = chakraMaterial;

            // 6 Orbiting swirling wind-chakra ribbons
            _rasenganRings.Clear();
            for (int r = 0; r < 6; r++)
            {
                var lrGo = new GameObject($"ChakraRibbon_{r}");
                lrGo.transform.SetParent(_rasenganRoot, false);
                var lr = lrGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = false;
                lr.positionCount = 24;
                lr.startWidth = 0.018f;
                lr.endWidth = 0.002f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                if (chakraMaterial != null) lr.sharedMaterial = chakraMaterial;

                for (int i = 0; i < 24; i++)
                {
                    float u = i / 23f;
                    float ang = u * Mathf.PI * 2.4f + r * 1.05f;
                    float rad = 0.105f + 0.045f * Mathf.Sin(u * Mathf.PI);
                    lr.SetPosition(i, new Vector3(
                        Mathf.Cos(ang) * rad,
                        Mathf.Sin(ang) * rad,
                        0.055f * Mathf.Sin(ang * 2f)
                    ));
                }
                _rasenganRings.Add(lrGo.transform);
            }

            _rasenganRoot.gameObject.SetActive(false);
        }

        public void SetRasenganActive(bool active, float normalizedTime = 0.5f)
        {
            _rasenganActive = active;
            if (_rasenganRoot == null) return;

            _rasenganRoot.gameObject.SetActive(active);
            if (!active) return;

            _rasenganTimer += Time.deltaTime;
            float scalePulse = Mathf.Sin(Mathf.Clamp01(normalizedTime) * Mathf.PI);
            float s = Mathf.Lerp(0.35f, 1.18f, Mathf.Pow(Mathf.Max(0.15f, scalePulse), 0.55f));
            _rasenganRoot.localScale = Vector3.one * s;

            if (rightHandSocket != null)
                _rasenganRoot.position = rightHandSocket.position + rightHandSocket.forward * 0.08f + Vector3.up * 0.06f;
            else
                _rasenganRoot.position = transform.position + transform.forward * 0.55f + Vector3.up * 1.12f;

            float t = Time.time * 12f + normalizedTime * 8f;
            for (int i = 0; i < _rasenganRings.Count; i++)
            {
                _rasenganRings[i].localRotation = Quaternion.Euler(
                    i * 55f + t * (i % 2 == 0 ? 48f : -42f),
                    t * (i % 2 == 0 ? 64f : -58f),
                    i * 37f
                );
            }
        }

        public void TriggerShadowCloneBurst(float duration = 2.4f)
        {
            ClearClones();
            SpawnSmokeBurst(transform.position + transform.right * 1.15f + Vector3.up * 0.85f);
            SpawnSmokeBurst(transform.position - transform.right * 1.15f + Vector3.up * 0.85f);

            // Spawn 2 stylized Kage Bunshin clones flanking left & right
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pos = transform.position + transform.right * (1.15f * side) - transform.forward * 0.25f;
                var clone = Instantiate(gameObject, pos, transform.rotation);
                clone.name = side < 0 ? "ShadowClone_Left" : "ShadowClone_Right";
                // Prevent recursive clone VFX scripts on clones
                var cvfx = clone.GetComponent<NarutoHeroVFX>();
                if (cvfx != null) Destroy(cvfx);
                var cctrl = clone.GetComponent<NarutoHeroController>();
                if (cctrl != null)
                {
                    cctrl.isClone = true;
                    cctrl.PlayAction("Combo1", 0.05f);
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
            for (int i = 0; i < _activeClones.Count; i++)
            {
                if (_activeClones[i] != null)
                {
                    SpawnSmokeBurst(_activeClones[i].transform.position + Vector3.up * 0.85f);
                    Destroy(_activeClones[i]);
                }
            }
            _activeClones.Clear();
        }

        public void SpawnSmokeBurst(Vector3 worldPos)
        {
            var puffRoot = new GameObject("KageBunshin_Smoke");
            puffRoot.transform.position = worldPos;
            for (int i = 0; i < 9; i++)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(sp.GetComponent<Collider>());
                sp.transform.SetParent(puffRoot.transform, false);
                sp.transform.localPosition = Random.insideUnitSphere * 0.32f;
                sp.transform.localScale = Vector3.one * Random.Range(0.24f, 0.46f);
                var rend = sp.GetComponent<Renderer>();
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (smokeMaterial != null) rend.sharedMaterial = smokeMaterial;
            }
            if (gameObject.activeInHierarchy)
                StartCoroutine(AnimateSmokePuff(puffRoot));
            else
                Destroy(puffRoot, 0.6f);
        }

        IEnumerator AnimateSmokePuff(GameObject puffRoot)
        {
            float t = 0f;
            const float dur = 0.55f;
            Vector3 startPos = puffRoot.transform.position;
            while (t < dur && puffRoot != null)
            {
                t += Time.deltaTime;
                float u = t / dur;
                puffRoot.transform.position = startPos + Vector3.up * (u * 0.45f);
                float sc = u < 0.35f ? Mathf.Lerp(0.45f, 1.35f, u / 0.35f) : Mathf.Lerp(1.35f, 0.05f, (u - 0.35f) / 0.65f);
                puffRoot.transform.localScale = Vector3.one * sc;
                yield return null;
            }
            if (puffRoot != null) Destroy(puffRoot);
        }

        public void SpawnKunaiProjectile()
        {
            Vector3 origin = rightHandSocket != null
                ? rightHandSocket.position
                : transform.position + Vector3.up * 1.25f + transform.forward * 0.4f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "ThrownKunai";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = origin;
            go.transform.rotation = Quaternion.LookRotation(transform.forward) * Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(0.03f, 0.14f, 0.03f);
            if (chakraMaterial != null) go.GetComponent<Renderer>().sharedMaterial = chakraMaterial;
            if (gameObject.activeInHierarchy)
                StartCoroutine(FlyKunai(go, transform.forward));
            else
                Destroy(go, 1.0f);
        }

        IEnumerator FlyKunai(GameObject kunai, Vector3 dir)
        {
            float t = 0f;
            while (t < 0.85f && kunai != null)
            {
                t += Time.deltaTime;
                kunai.transform.position += dir * (22f * Time.deltaTime);
                kunai.transform.Rotate(0f, 720f * Time.deltaTime, 0f, Space.Self);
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
