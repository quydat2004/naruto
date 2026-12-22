using System.Collections;
using UnityEngine;

namespace NarutoGame.Characters
{
    public enum HeroSignatureType
    {
        NarutoRasenganClone,
        SasukeChidori,
        SakuraCherryBlossomHeal,
        KakashiRaikiriKamui
    }

    /// <summary>
    /// Unified procedural URP anime VFX controller for Team 7 signature skills:
    ///   - Naruto: Rasengan & Shadow Clone (delegates to NarutoHeroVFX)
    ///   - Sasuke: Chidori crackling lightning sphere + Kusanagi lightning slash
    ///   - Sakura: Cherry Blossom Impact shockwave + Mystical Palm green healing aura
    ///   - Kakashi: Raikiri lightning blade + Kamui swirling distortion vortex
    /// </summary>
    public sealed class HeroSignatureVFX : MonoBehaviour
    {
        public HeroSignatureType signatureType;
        public Material primaryVfxMaterial;
        public Material secondaryVfxMaterial;
        public Transform handSocket;

        GameObject _activeOrb;
        float _fxTimer;

        void Awake()
        {
            if (handSocket == null)
            {
                string target = signatureType == HeroSignatureType.SasukeChidori ? "LeftHandSocket" : "RightHandSocket";
                handSocket = FindDeep(transform, target);
            }
        }

        public void TriggerPrimarySkill()
        {
            if (signatureType == HeroSignatureType.NarutoRasenganClone)
            {
                var nvfx = GetComponent<NarutoHeroVFX>();
                if (nvfx != null) nvfx.SetRasenganActive(true, 0.5f);
                return;
            }

            if (signatureType == HeroSignatureType.SasukeChidori || signatureType == HeroSignatureType.KakashiRaikiriKamui)
            {
                StartCoroutine(PlayLightningBurst(signatureType == HeroSignatureType.SasukeChidori ? 1.15f : 1.25f));
            }
            else if (signatureType == HeroSignatureType.SakuraCherryBlossomHeal)
            {
                StartCoroutine(PlayGroundImpactRing());
            }
        }

        public void TriggerSecondarySkill()
        {
            if (signatureType == HeroSignatureType.NarutoRasenganClone)
            {
                var nvfx = GetComponent<NarutoHeroVFX>();
                if (nvfx != null) nvfx.TriggerShadowCloneBurst(2.5f);
            }
            else if (signatureType == HeroSignatureType.SakuraCherryBlossomHeal)
            {
                StartCoroutine(PlayHealAuraBurst());
            }
            else if (signatureType == HeroSignatureType.KakashiRaikiriKamui)
            {
                StartCoroutine(PlayKamuiVortex());
            }
            else if (signatureType == HeroSignatureType.SasukeChidori)
            {
                StartCoroutine(PlayLightningBurst(0.95f, wideStream: true));
            }
        }

        IEnumerator PlayLightningBurst(float duration, bool wideStream = false)
        {
            if (_activeOrb != null) Destroy(_activeOrb);
            _activeOrb = new GameObject("LightningJutsu_VFX");
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(_activeOrb.transform, false);
            core.transform.localScale = Vector3.one * (wideStream ? 0.38f : 0.22f);
            if (primaryVfxMaterial != null) core.GetComponent<Renderer>().sharedMaterial = primaryVfxMaterial;

            // 8 Jagged crackling lightning bolt arcs
            var lines = new LineRenderer[8];
            for (int i = 0; i < 8; i++)
            {
                var go = new GameObject($"Arc_{i}");
                go.transform.SetParent(_activeOrb.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = 7;
                lr.startWidth = wideStream ? 0.032f : 0.018f;
                lr.endWidth = 0.003f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (primaryVfxMaterial != null) lr.sharedMaterial = primaryVfxMaterial;
                lines[i] = lr;
            }

            float t = 0f;
            while (t < duration && _activeOrb != null)
            {
                t += Time.deltaTime;
                _activeOrb.transform.position = handSocket != null
                    ? handSocket.position
                    : transform.position + Vector3.up * 1.15f + transform.forward * 0.55f;

                float reach = wideStream ? 2.6f : 0.52f;
                for (int i = 0; i < lines.Length; i++)
                {
                    Vector3 dir = Quaternion.Euler(i * 45f, t * 420f + i * 67f, i * 29f) * Vector3.forward;
                    for (int k = 0; k < 7; k++)
                    {
                        float u = k / 6f;
                        Vector3 jitter = Random.insideUnitSphere * (0.09f * u * (wideStream ? 2.2f : 1f));
                        lines[i].SetPosition(k, dir * (reach * u) + jitter);
                    }
                }
                yield return null;
            }
            if (_activeOrb != null) Destroy(_activeOrb);
        }

        IEnumerator PlayGroundImpactRing()
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "CherryBlossomImpact_VFX";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = transform.position + transform.forward * 0.9f + Vector3.up * 0.08f;
            var r = ring.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (primaryVfxMaterial != null) r.sharedMaterial = primaryVfxMaterial;

            float t = 0f;
            while (t < 0.65f && ring != null)
            {
                t += Time.deltaTime;
                float u = t / 0.65f;
                float rad = Mathf.Lerp(0.4f, 4.6f, Mathf.Pow(u, 0.5f));
                ring.transform.localScale = new Vector3(rad, Mathf.Lerp(0.16f, 0.02f, u), rad);
                yield return null;
            }
            if (ring != null) Destroy(ring);
        }

        IEnumerator PlayHealAuraBurst()
        {
            var aura = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            aura.name = "MysticalPalmHeal_VFX";
            Destroy(aura.GetComponent<Collider>());
            var r = aura.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (secondaryVfxMaterial != null) r.sharedMaterial = secondaryVfxMaterial;

            float t = 0f;
            while (t < 1.35f && aura != null)
            {
                t += Time.deltaTime;
                float u = t / 1.35f;
                aura.transform.position = transform.position + Vector3.up * 0.95f;
                float rad = Mathf.Sin(u * Mathf.PI) * 3.8f;
                aura.transform.localScale = new Vector3(rad, rad * 0.6f, rad);
                yield return null;
            }
            if (aura != null) Destroy(aura);
        }

        IEnumerator PlayKamuiVortex()
        {
            var vortex = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            vortex.name = "KamuiVortex_VFX";
            Destroy(vortex.GetComponent<Collider>());
            vortex.transform.position = transform.position + transform.forward * 3.4f + Vector3.up * 1.15f;
            var r = vortex.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (secondaryVfxMaterial != null) r.sharedMaterial = secondaryVfxMaterial;

            float t = 0f;
            while (t < 1.4f && vortex != null)
            {
                t += Time.deltaTime;
                float u = t / 1.4f;
                float sc = Mathf.Sin(u * Mathf.PI) * 1.65f;
                vortex.transform.localScale = Vector3.one * sc;
                vortex.transform.Rotate(0f, 0f, 540f * Time.deltaTime);
                yield return null;
            }
            if (vortex != null) Destroy(vortex);
        }

        static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform c in parent)
            {
                if (c.name == name) return c;
                var f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
