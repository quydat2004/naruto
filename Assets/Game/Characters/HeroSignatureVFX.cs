using System.Collections;
using NarutoGame.Audio;
using NarutoGame.Player;
using NarutoGame.VFX;
using UnityEngine;
using UnityEngine.Rendering;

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
    /// High-Craft Genshin-Inspired URP Anime Signature Jutsu VFX Controller for Team 7:
    ///   - Naruto:  Rasengan multi-layer vortex & Shadow Clone cel smoke + Konoha leaves
    ///   - Sasuke:  Chidori crackling branching lightning arcs + electric flash light + Chidori Stream wide slash
    ///   - Sakura:  Cherry Blossom Impact (radial ground crack decal + flying 3D rocks + petals + pink shockwave)
    ///              & Mystical Palm Heal (rotating emerald lotus floor seal + rising motes — NEVER washes out Sakura!)
    ///   - Kakashi: Raikiri blazing concentrated lightning blade & focused Kamui Mangekyo spiral distortion vortex!
    /// </summary>
    public sealed class HeroSignatureVFX : MonoBehaviour
    {
        public HeroSignatureType signatureType;
        public Material primaryVfxMaterial;
        public Material secondaryVfxMaterial;
        public Transform handSocket;

        GameObject _activeOrb;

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

            if (signatureType == HeroSignatureType.SasukeChidori)
            {
                GameAudioManager.Instance?.PlaySfx("electric_chidori", 0.08f);
                StartCoroutine(PlayBranchingLightning(1.15f, wideStream: false, isRaikiri: false));
            }
            else if (signatureType == HeroSignatureType.KakashiRaikiriKamui)
            {
                GameAudioManager.Instance?.PlaySfx("electric_chidori", 0.05f);
                StartCoroutine(PlayBranchingLightning(1.22f, wideStream: false, isRaikiri: true));
            }
            else if (signatureType == HeroSignatureType.SakuraCherryBlossomHeal)
            {
                StartCoroutine(PlaySakuraGroundImpact());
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
                // Radiant rotating emerald floor lotus + rising motes — Sakura remains 100% readable!
                AnimeVFXLibrary.Instance?.PlaySakuraHealLotus(transform);
                GameAudioManager.Instance?.PlaySfx("jutsu_burst", 0.04f);
            }
            else if (signatureType == HeroSignatureType.KakashiRaikiriKamui)
            {
                // Compact focused Kamui spatial spiral distortion right in front of Kakashi — NEVER blocks screen!
                Vector3 kamuiPos = transform.position + transform.forward * 2.15f + Vector3.up * 1.28f;
                AnimeVFXLibrary.Instance?.PlayKamuiVortex(kamuiPos);
                GameAudioManager.Instance?.PlaySfx("kamui_warp", 0.05f);
                NinjaThirdPersonCamera.Instance?.PulseFov(-3.5f, 0.55f);
            }
            else if (signatureType == HeroSignatureType.SasukeChidori)
            {
                GameAudioManager.Instance?.PlaySfx("electric_chidori", 0.06f);
                StartCoroutine(PlayBranchingLightning(0.95f, wideStream: true, isRaikiri: false));
            }
        }

        IEnumerator PlayBranchingLightning(float duration, bool wideStream, bool isRaikiri)
        {
            if (_activeOrb != null) Destroy(_activeOrb);
            _activeOrb = new GameObject(isRaikiri ? "Raikiri_VFX" : "Chidori_VFX");

            // Layer 1: Crisp electric cyan-white core orb
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(_activeOrb.transform, false);
            core.transform.localScale = Vector3.one * (wideStream ? 0.34f : (isRaikiri ? 0.25f : 0.21f));
            var coreRend = core.GetComponent<Renderer>();
            coreRend.shadowCastingMode = ShadowCastingMode.Off;
            coreRend.receiveShadows = false;
            if (primaryVfxMaterial != null) coreRend.sharedMaterial = primaryVfxMaterial;

            // Layer 2: Dynamic electric blue-white flash light!
            var lGo = new GameObject("LightningLight");
            lGo.transform.SetParent(_activeOrb.transform, false);
            var pt = lGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = isRaikiri ? new Color(0.28f, 0.78f, 1.0f) : new Color(0.50f, 0.90f, 1.0f);
            pt.range = wideStream ? 9.0f : 6.5f;
            pt.intensity = 4.2f;
            pt.shadows = LightShadows.None;

            // Layer 3: 10 Primary & Forked Secondary Jagged Lightning Arcs (razor-crisp tapers!)
            var widthCurve = new AnimationCurve(
                new Keyframe(0f, wideStream ? 0.036f : 0.022f),
                new Keyframe(0.55f, wideStream ? 0.018f : 0.011f),
                new Keyframe(1f, 0.002f)
            );
            const int arcCount = 10;
            var lines = new LineRenderer[arcCount];
            for (int i = 0; i < arcCount; i++)
            {
                var go = new GameObject($"Arc_{i}");
                go.transform.SetParent(_activeOrb.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = 8;
                lr.widthCurve = widthCurve;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                if (primaryVfxMaterial != null) lr.sharedMaterial = primaryVfxMaterial;
                lines[i] = lr;
            }

            if (wideStream)
            {
                AnimeVFXLibrary.Instance?.PlaySlashArc(transform.position + Vector3.up * 1.05f, transform.rotation, 3.8f, AnimeVFXTheme.Lightning, false);
                AnimeVFXLibrary.Instance?.PlayHitImpact(transform.position + transform.forward * 1.4f + Vector3.up * 1.0f, AnimeVFXTheme.Lightning, heavy: true);
            }

            float t = 0f;
            float sparkTimer = 0f;
            while (t < duration && _activeOrb != null)
            {
                t += Time.deltaTime;
                sparkTimer -= Time.deltaTime;
                Vector3 anchor = handSocket != null
                    ? handSocket.position + handSocket.forward * 0.06f
                    : transform.position + Vector3.up * 1.15f + transform.forward * 0.52f;
                _activeOrb.transform.position = anchor;

                pt.intensity = (wideStream ? 5.2f : 3.8f) * (0.75f + 0.45f * Mathf.PerlinNoise(t * 28f, 1.7f));
                float reach = wideStream ? 2.85f : (isRaikiri ? 0.72f : 0.56f);

                for (int i = 0; i < arcCount; i++)
                {
                    bool isBranch = (i >= 6);
                    Vector3 dir = Quaternion.Euler(i * 38f + Mathf.Sin(t * 24f + i) * 24f, t * 480f + i * 71f, i * 31f) * Vector3.forward;
                    if (isRaikiri && i < 4)
                        dir = Vector3.Slerp(dir, transform.forward, 0.58f); // Concentrated forward lightning blade!

                    Vector3 startOff = isBranch ? (dir * (reach * 0.35f)) : Vector3.zero;
                    for (int k = 0; k < 8; k++)
                    {
                        float u = k / 7f;
                        float zig = Mathf.Sin(u * Mathf.PI) * (wideStream ? 0.22f : 0.11f);
                        Vector3 jitter = Random.insideUnitSphere * zig;
                        lines[i].SetPosition(k, startOff + dir * (reach * u * (isBranch ? 0.65f : 1f)) + jitter);
                    }
                }

                if (sparkTimer <= 0f && AnimeVFXLibrary.Instance != null)
                {
                    sparkTimer = 0.09f;
                    AnimeVFXLibrary.Instance.SpawnParticleBurst(anchor, VFXProceduralTextures.StarSpark,
                        new Color(0.45f, 0.92f, 1.0f, 0.95f), true, 4, 2.2f, 5.5f, 0.07f, 0.16f, 0.22f, 0.3f);
                }
                yield return null;
            }
            if (_activeOrb != null) Destroy(_activeOrb);
        }

        IEnumerator PlaySakuraGroundImpact()
        {
            // Short wind-up anticipation synced to Sakura's fist slam!
            yield return new WaitForSeconds(0.14f);
            Vector3 impactPos = transform.position + transform.forward * 1.05f;
            AnimeVFXLibrary.Instance?.PlaySakuraGroundSlam(impactPos);
            GameAudioManager.Instance?.PlaySfx("earth_shatter", 0.07f);
            NinjaThirdPersonCamera.Instance?.TriggerShake(0.28f, 0.26f);
            NinjaThirdPersonCamera.Instance?.PulseFov(+3.8f, 0.28f);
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
