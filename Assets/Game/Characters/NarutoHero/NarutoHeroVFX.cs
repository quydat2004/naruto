using System;
using System.Collections;
using System.Collections.Generic;
using NarutoGame.Animation;
using NarutoGame.Audio;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using NarutoGame.VFX;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.Characters
{
    /// <summary>Hand-bound wind sphere, guard, shadow clones and thrown weapons.</summary>
    public sealed class NarutoHeroVFX : MonoBehaviour
    {
        public Transform rightHandSocket;
        public Material chakraMaterial;
        public Material smokeMaterial;

        readonly List<Material> _ownedMaterials = new List<Material>(8);
        Material _kunaiMaterial;
        Material _rasenganShellMat;
        Material _weaponTrailMat;
        Transform _rasenganRoot;
        Transform _rasenganHalo;
        Transform _rasenganOuterHalo;
        Transform _rasenganGroundVortex;
        Transform _guardBarrierRoot;
        internal Transform GuardPlane => _guardBarrierRoot;
        Light _rasenganLight;
        readonly List<GameObject> _activeClones = new List<GameObject>();
        readonly Vector3[] _summonPoints = new Vector3[3];
        internal Vector3[] SummonPoints => _activeClones.Count == 3 ? _summonPoints : null;
        Coroutine _despawnClonesRoutine;
        Coroutine _delayedBurstRoutine;
        bool _wasRasenganActive;
        float _rasenganSparkTimer;
        static Mesh _kunaiMesh;

        void Awake()
        {
            // Instantiate copies the already built children before the clone scripts are removed.
            if (transform.Find("Rasengan_VFX") != null) return;
            if (rightHandSocket == null)
                rightHandSocket = FindDeepChild(transform, "RightHandSocket");
            EnsureMaterials();
            BuildRasenganHierarchy();
            BuildGuardBarrierHierarchy();
        }

        Material OwnMaterial(Shader shader)
        {
            var material = new Material(shader);
            _ownedMaterials.Add(material);
            return material;
        }

        void OnDestroy()
        {
            DropHeldKunai();
            foreach (var material in _ownedMaterials) Destroy(material);
        }

        void BuildGuardBarrierHierarchy()
        {
            VFXProceduralTextures.EnsureBuilt();
            var go = new GameObject("GuardBarrier_VFX");
            _guardBarrierRoot = go.transform;
            _guardBarrierRoot.SetParent(transform, false);

            var alphaSh = Shader.Find("Naruto/AnimeVFXAlpha");
            var addSh   = Shader.Find("Naruto/AnimeVFXAdditive");

            var qBack = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(qBack.GetComponent<Collider>());
            qBack.transform.SetParent(_guardBarrierRoot, false);
            qBack.transform.localScale = Vector3.one * 1.18f;
            var rb = qBack.GetComponent<MeshRenderer>();
            rb.shadowCastingMode = ShadowCastingMode.Off; rb.receiveShadows = false;
            if (alphaSh != null)
            {
                var m = OwnMaterial(alphaSh);
                m.SetTexture("_BaseMap", VFXProceduralTextures.GuardSeal);
                m.SetColor("_Color", new Color(0.08f, 0.42f, 0.82f, 0.56f));
                rb.sharedMaterial = m;
            }

            var qAdd = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(qAdd.GetComponent<Collider>());
            qAdd.transform.SetParent(_guardBarrierRoot, false);
            qAdd.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            qAdd.transform.localScale = Vector3.one * 1.12f;
            var ra = qAdd.GetComponent<MeshRenderer>();
            ra.shadowCastingMode = ShadowCastingMode.Off; ra.receiveShadows = false;
            if (addSh != null)
            {
                var m = OwnMaterial(addSh);
                m.SetTexture("_BaseMap", VFXProceduralTextures.GuardSeal);
                m.SetColor("_Color", new Color(0.28f, 0.88f, 1.0f, 0.85f));
                m.SetFloat("_Intensity", 1.35f);
                _guardLight = m;
                ra.sharedMaterial = m;
            }
            _guardBarrierRoot.gameObject.SetActive(false);
        }

        Material _guardLight;
        float _guardAmount, _guardContact = -10f;
        bool _parryFlash;

        public void PulseGuard(bool perfect)
        {
            _guardContact = Time.time;
            _parryFlash = perfect;
        }

        public void SetGuardBarrierActive(bool active)
        {
            if (_guardBarrierRoot == null) return;
            _guardAmount = Mathf.MoveTowards(_guardAmount, active ? 1f : 0f, Time.deltaTime * 10f);
            bool visible = _guardAmount > .001f;
            if (_guardBarrierRoot.gameObject.activeSelf != visible) _guardBarrierRoot.gameObject.SetActive(visible);
            if (!visible)
            {
                _guardContact = -10f;
                return;
            }
            float t = Time.time - _guardContact;
            float flash = 1f - Mathf.SmoothStep(0f, 1f, t / .24f);
            float recoil = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .132f));
            float push = _parryFlash ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .065f) / .22f)) : 0;
            _guardBarrierRoot.position = transform.position + Vector3.up * 1.16f
                + transform.forward * (.49f - .085f * recoil + .16f * push);
            _guardBarrierRoot.rotation = transform.rotation * Quaternion.Euler(-6f * recoil, 0f, Time.time * 75f);
            float pulse = 1f + .028f * Mathf.Sin(Time.time * 7f) - .09f * recoil + .13f * push;
            _guardBarrierRoot.localScale = Vector3.one * (pulse * Mathf.SmoothStep(0f, .81f, _guardAmount));
            if (_guardLight != null)
            {
                var accent = _parryFlash ? new Color(1f, .63f, .14f) : new Color(.65f, .95f, 1f);
                _guardLight.SetColor("_Color", Color.Lerp(new Color(.28f, .88f, 1f, .85f), accent, flash));
                _guardLight.SetFloat("_Intensity", 1.35f + 1.45f * flash);
            }
        }

        void EnsureMaterials()
        {
            Shader shader = chakraMaterial != null ? chakraMaterial.shader : Shader.Find("Naruto/ChakraVFX");
            if (shader == null) return;

            var wind = Resources.Load<Shader>("WindCore");
            _rasenganShellMat = OwnMaterial(wind != null && wind.isSupported ? wind : shader);
            // The thrown blade still uses the original trail shader.
            _weaponTrailMat = OwnMaterial(shader);
            _weaponTrailMat.SetColor("_CoreColor", new Color(0.50f, 1.28f, 2.10f, 1.0f));
            _weaponTrailMat.SetColor("_RimColor", new Color(0.04f, 0.52f, 1.90f, 1.0f));
            _weaponTrailMat.SetFloat("_SwirlFreq", 10f);
            _weaponTrailMat.SetFloat("_SwirlSpeed", 28f);
            _weaponTrailMat.SetFloat("_Alpha", 0.88f);


        }

        void BuildRasenganHierarchy()
        {
            var rootGo = new GameObject("Rasengan_VFX");
            _rasenganRoot = rootGo.transform;
            _rasenganRoot.SetParent(transform, false);

            // A single sphere provides the tinted edge, white center and flowing filaments.
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "OuterShell";
            Destroy(shell.GetComponent<Collider>());
            shell.transform.SetParent(_rasenganRoot, false);
            shell.transform.localScale = Vector3.one * 0.395f;
            var shellRend = shell.GetComponent<Renderer>();
            shellRend.shadowCastingMode = ShadowCastingMode.Off;
            shellRend.receiveShadows = false;
            if (_rasenganShellMat != null) shellRend.sharedMaterial = _rasenganShellMat;

            // Layer 3: Dual Counter-Rotating Crisp Electric-Blue Hurricane Halo Rings!
            VFXProceduralTextures.EnsureBuilt();
            var haloGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            haloGo.name = "WindHalo";
            Destroy(haloGo.GetComponent<Collider>());
            haloGo.transform.SetParent(_rasenganRoot, false);
            haloGo.transform.localScale = Vector3.one * 0.72f;
            var haloRend = haloGo.GetComponent<MeshRenderer>();
            haloRend.shadowCastingMode = ShadowCastingMode.Off;
            haloRend.receiveShadows = false;

            var outerHaloGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            outerHaloGo.name = "WindHaloOuter";
            Destroy(outerHaloGo.GetComponent<Collider>());
            outerHaloGo.transform.SetParent(_rasenganRoot, false);
            outerHaloGo.transform.localScale = Vector3.one * 1.05f;
            var outerHaloRend = outerHaloGo.GetComponent<MeshRenderer>();
            outerHaloRend.shadowCastingMode = ShadowCastingMode.Off;
            outerHaloRend.receiveShadows = false;

            var addSh   = Shader.Find("Naruto/AnimeVFXAdditive");
            var alphaSh = Shader.Find("Naruto/AnimeVFXAlpha");
            if (addSh != null)
            {
                // Outer ring uses daylight-readable deep cobalt Alpha WindRing so Rasengan pops crisply against yellow cobblestones!
                var outerMat = alphaSh != null ? OwnMaterial(alphaSh) : OwnMaterial(addSh);
                outerMat.SetTexture("_BaseMap", VFXProceduralTextures.WindRing);
                outerMat.SetColor("_Color", new Color(0.04f, 0.38f, 0.92f, 0.78f));
                if (alphaSh == null) outerMat.SetFloat("_Intensity", 1.25f);
                outerHaloRend.sharedMaterial = outerMat;

                var haloMat = OwnMaterial(addSh);
                haloMat.SetTexture("_BaseMap", VFXProceduralTextures.WindRing);
                haloMat.SetColor("_Color", new Color(0.18f, 0.84f, 1.0f, 0.92f));
                haloMat.SetFloat("_Intensity", 1.45f);
                haloRend.sharedMaterial = haloMat;

                // Layer 3b: Swirling Ground Wind-Vortex Aura under Naruto's feet during charge (daylight-readable deep cobalt!)
                var gVort = GameObject.CreatePrimitive(PrimitiveType.Quad);
                gVort.name = "GroundWindVortex";
                Destroy(gVort.GetComponent<Collider>());
                gVort.transform.SetParent(_rasenganRoot, false);
                gVort.transform.localScale = Vector3.one * 2.4f;
                var gvRend = gVort.GetComponent<MeshRenderer>();
                gvRend.shadowCastingMode = ShadowCastingMode.Off;
                gvRend.receiveShadows = false;
                var gvMat = alphaSh != null ? OwnMaterial(alphaSh) : OwnMaterial(addSh);
                gvMat.SetTexture("_BaseMap", VFXProceduralTextures.WindRing);
                gvMat.SetColor("_Color", new Color(0.08f, 0.52f, 0.96f, 0.72f));
                gvRend.sharedMaterial = gvMat;
                _rasenganGroundVortex = gVort.transform;
            }
            _rasenganHalo = haloGo.transform;
            _rasenganOuterHalo = outerHaloGo.transform;

            var lightGo = new GameObject("RasenganLight");
            lightGo.transform.SetParent(_rasenganRoot, false);
            _rasenganLight = lightGo.AddComponent<Light>();
            _rasenganLight.type = LightType.Point;
            _rasenganLight.color = new Color(0.14f, 0.72f, 1.0f, 1f);
            _rasenganLight.range = 2.6f;
            _rasenganLight.intensity = .32f;
            _rasenganLight.shadows = LightShadows.None;

            _rasenganRoot.gameObject.SetActive(false);
        }

        public void SetRasenganActive(bool active, float normalizedTime = 0.5f)
        {
            if (_rasenganRoot == null) return;

            if (active && !_wasRasenganActive)
            {
                NinjaThirdPersonCamera.Instance?.PulseFov(-5.0f, 0.45f);
            }
            _wasRasenganActive = active;

            if (_rasenganRoot.gameObject.activeSelf != active) _rasenganRoot.gameObject.SetActive(active);
            if (!active) return;

            float charge = Mathf.Clamp01((normalizedTime - 0.08f) / 0.34f);
            float thrustBoost = Mathf.Sin(Mathf.Clamp01((normalizedTime - 0.44f) / 0.44f) * Mathf.PI);
            float s = Mathf.Lerp(0.45f, 1.32f, Mathf.Pow(charge, 0.65f)) + thrustBoost * 0.32f;
            _rasenganRoot.localScale = Vector3.one * s;

            FollowRasenganHand();

            float t = Time.time * 22f + normalizedTime * 12f;
            var cam = Camera.main;
            if (cam != null)
            {
                Quaternion view = cam.transform.rotation;
                if (_rasenganHalo != null)
                    _rasenganHalo.rotation = view * Quaternion.Euler(0f, 0f, t * 18f);
                if (_rasenganOuterHalo != null)
                    _rasenganOuterHalo.rotation = view * Quaternion.Euler(0f, 0f, -t * 12f);
            }

            if (_rasenganGroundVortex != null)
            {
                _rasenganGroundVortex.position = transform.position + Vector3.up * 0.08f;
                _rasenganGroundVortex.rotation = Quaternion.Euler(90f, t * 28f, 0f);
            }

            if (_rasenganLight != null)
                _rasenganLight.intensity = .23f + .08f * Mathf.Sin(t * 1.1f);

            _rasenganSparkTimer -= Time.deltaTime;
            if (_rasenganSparkTimer <= 0f && AnimeVFXLibrary.Instance != null)
            {
                _rasenganSparkTimer = 0.045f;
                AnimeVFXLibrary.Instance.SpawnParticleBurst(
                    _rasenganRoot.position, VFXProceduralTextures.StarSpark,
                    new Color(0.38f, 0.94f, 1.0f, 0.98f), additive: true,
                    count: 3, speedMin: 1.4f, speedMax: 3.6f, sizeMin: 0.075f, sizeMax: 0.14f, life: 0.28f, gravity: -0.35f);
            }
        }

        public void TriggerShadowCloneBurstDelayed(float delaySeconds, float duration = 3.6f)
        {
            if (_delayedBurstRoutine != null) StopCoroutine(_delayedBurstRoutine);
            if (delaySeconds <= 0.01f || !gameObject.activeInHierarchy)
            {
                TriggerShadowCloneBurst(duration);
                return;
            }
            _delayedBurstRoutine = StartCoroutine(DelayedCloneBurstRoutine(delaySeconds, duration));
        }

        public void CancelPendingSkills()
        {
            DropHeldKunai();
            _guardAmount = 0;
            if (_guardBarrierRoot != null) _guardBarrierRoot.gameObject.SetActive(false);
            if (_delayedBurstRoutine != null) StopCoroutine(_delayedBurstRoutine);
            _delayedBurstRoutine = null;
            SetRasenganActive(false);
            ClearClones();
        }

        IEnumerator DelayedCloneBurstRoutine(float delaySeconds, float duration)
        {
            yield return new WaitForSeconds(delaySeconds);
            _delayedBurstRoutine = null;
            TriggerShadowCloneBurst(duration);
        }

        public void TriggerShadowCloneBurst(float duration = 3.6f)
        {
            ClearClones();
            SetRasenganActive(false);

            Vector3[] offsets =
            {
                -transform.right * 1.65f + transform.forward * 0.45f,
                 transform.right * 1.65f + transform.forward * 0.45f,
                 transform.right * 0.15f - transform.forward * 1.15f,
            };
            float[] yaws = { 16f, -16f, 4f };
            string[] combos = { "Combo1", "Combo2", "Combo3" };

            var signature = GetComponent<HeroSignatureVFX>();

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 desiredOff = offsets[i];
                // Full-body CapsuleCast spawn safety so clones NEVER spawn partially inside a Konoha wall or corner!
                Vector3 p1 = transform.position + Vector3.up * 0.48f;
                Vector3 p2 = transform.position + Vector3.up * 1.38f;
                if (Physics.CapsuleCast(p1, p2, 0.42f, desiredOff.normalized, out RaycastHit wHit, desiredOff.magnitude + 0.16f, ~0, QueryTriggerInteraction.Ignore)
                    && wHit.transform != transform && !wHit.transform.IsChildOf(transform) && Mathf.Abs(wHit.normal.y) < 0.45f)
                {
                    desiredOff = desiredOff.normalized * Mathf.Max(0.45f, wHit.distance - 0.12f);
                }
                Vector3 pos = transform.position + desiredOff;
                pos.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(pos.x, pos.z, transform.position.y, refY: transform.position.y) + 0.02f;
                _summonPoints[i] = pos;
                if (signature && signature.Casting && NinjaPlayerController.Instance &&
                    NinjaPlayerController.Instance.ActiveActor == transform && AnimeVFXLibrary.Instance)
                    AnimeVFXLibrary.Instance.PlayKageBunshinSmoke(pos + Vector3.up * .95f, false);
                else SpawnSmokeBurst(pos + Vector3.up * 0.95f);

                Quaternion rot = transform.rotation * Quaternion.Euler(0f, yaws[i], 0f);
                var clone = Instantiate(gameObject, pos, rot);
                if (clone.TryGetComponent<Animator>(out var animator))
                    animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                clone.name = $"ShadowClone_{i + 1}";

                // Strip player/camera/VFX scripts cleanly from clone (KEEP ShinobiAnimationRigController so clones stride & plant feet naturally!)
                var rasObj = clone.transform.Find("Rasengan_VFX");
                if (rasObj != null) Destroy(rasObj.gameObject);
                var guardObj = clone.transform.Find("GuardBarrier_VFX");
                if (guardObj != null) Destroy(guardObj.gameObject);
                var cvfx = clone.GetComponent<NarutoHeroVFX>();
                if (cvfx != null) Destroy(cvfx);
                var sigVfx = clone.GetComponent<HeroSignatureVFX>();
                if (sigVfx != null) Destroy(sigVfx);
                var cc = clone.GetComponent<CharacterController>();
                if (cc != null) Destroy(cc);
                var compAi = clone.GetComponent<PartyMemberAI>();
                if (compAi != null) Destroy(compAi);

                var cctrl = clone.GetComponent<NarutoHeroController>();
                if (cctrl != null)
                {
                    cctrl.SummonClone(duration, i * .032f);
                }

                // Attach Tactical Shadow Clone AI -> sprints toward nearby enemy, flanks & deals bonus strikes!
                var ai = clone.AddComponent<ShadowCloneTacticalAI>();
                ai.owner = transform;
                ai.assignedStrike = combos[i];
                ai.flankAngleDeg = (i == 0 ? -42f : (i == 1 ? 42f : 155f));
                ai.lifetime = duration;

                _activeClones.Add(clone);
            }

            if (duration > 0f && gameObject.activeInHierarchy)
                _despawnClonesRoutine = StartCoroutine(DespawnClonesAfter(duration));
        }

        public void ClearClones()
        {
            if (_despawnClonesRoutine != null)
            {
                StopCoroutine(_despawnClonesRoutine);
                _despawnClonesRoutine = null;
            }
            for (int i = 0; i < _activeClones.Count; i++)
            {
                if (_activeClones[i] != null)
                {
                    SpawnSmokeBurst(_activeClones[i].transform.position + Vector3.up * 0.9f);
                    Destroy(_activeClones[i]);
                }
            }
            _activeClones.Clear();
        }

        IEnumerator DespawnClonesAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            _despawnClonesRoutine = null;
            ClearClones();
        }

        public void SpawnSmokeBurst(Vector3 pos)
        {
            if (AnimeVFXLibrary.Instance != null)
            {
                // Lush billowing bright anime white-cloud puff + vibrant Konoha leaves!
                AnimeVFXLibrary.Instance.PlayKageBunshinSmoke(pos);
                return;
            }
        }

        static Mesh GetOrBuildKunaiMesh()
        {
            if (_kunaiMesh != null) return _kunaiMesh;
            // Hand-crafted faceted diamond-blade Shinobi Kunai (aligned along +Z forward!)
            var m = new Mesh { name = "ShinobiKunaiMesh" };
            m.vertices = new[]
            {
                new Vector3( 0.000f,  0.000f,  0.24f), // 0: razor tip
                new Vector3( 0.038f,  0.000f,  0.05f), // 1: blade right
                new Vector3( 0.000f,  0.016f,  0.05f), // 2: blade top ridge
                new Vector3(-0.038f,  0.000f,  0.05f), // 3: blade left
                new Vector3( 0.000f, -0.016f,  0.05f), // 4: blade bottom ridge
                new Vector3( 0.012f,  0.012f, -0.04f), // 5: guard collar
                new Vector3(-0.012f,  0.012f, -0.04f), // 6
                new Vector3(-0.012f, -0.012f, -0.04f), // 7
                new Vector3( 0.012f, -0.012f, -0.04f), // 8
                new Vector3( 0.010f,  0.010f, -0.17f), // 9: pommel end
                new Vector3(-0.010f,  0.010f, -0.17f), // 10
                new Vector3(-0.010f, -0.010f, -0.17f), // 11
                new Vector3( 0.010f, -0.010f, -0.17f), // 12
                new Vector3( 0.000f,  0.000f, -0.22f), // 13: ring tail
            };
            m.triangles = new[]
            {
                0,2,1, 0,3,2, 0,4,3, 0,1,4,
                1,2,5, 2,6,5, 2,3,6, 3,7,6, 3,4,7, 4,8,7, 4,1,8, 1,5,8,
                5,6,10, 5,10,9, 6,7,11, 6,11,10, 7,8,12, 7,12,11, 8,5,9, 8,9,12,
                9,10,13, 10,11,13, 11,12,13, 12,9,13
            };
            var shades = new Color[m.vertexCount];
            for (int n = 0; n < shades.Length; n++)
                shades[n] = n < 5 ? (n == 2 || n == 4 ? Color.white : new Color(.47f,.58f,.73f))
                                  : new Color(.12f,.14f,.22f);
            m.colors = shades;
            m.RecalculateNormals();
            _kunaiMesh = m;
            return _kunaiMesh;
        }

        public void SpawnKunaiProjectile()
        {
            SpawnKunaiProjectile(transform.forward, 26f, null);
        }

        GameObject _heldKunai;
        Transform _wrist;
        NarutoHeroController _owner;
        Vector3 _aim;

        GameObject CreateKunai()
        {
            var kunai = new GameObject("Naruto_Kunai");
            kunai.AddComponent<MeshFilter>().sharedMesh = GetOrBuildKunaiMesh();
            var rend = kunai.AddComponent<MeshRenderer>();
            rend.shadowCastingMode = ShadowCastingMode.Off;
            if (!_kunaiMaterial)
            {
                var shader = Shader.Find("Naruto/WorldCel") ?? Shader.Find("Universal Render Pipeline/Lit");
                if (shader)
                {
                    _kunaiMaterial = OwnMaterial(shader);
                    _kunaiMaterial.SetColor(_kunaiMaterial.HasProperty("_Tint") ? "_Tint" : "_BaseColor",
                        new Color(.48f,.61f,.76f));
                }
            }
            rend.sharedMaterial = _kunaiMaterial;
            return kunai;
        }

        public void DrawKunai(Vector3 aim)
        {
            DropHeldKunai();
            _owner = GetComponent<NarutoHeroController>();
            _wrist = _owner.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!_wrist) return;
            _aim = aim.normalized;
            _heldKunai = CreateKunai();
            PoseBlade(_heldKunai.transform, _wrist.position, _aim);
        }

        void DropHeldKunai()
        {
            if (_heldKunai) Destroy(_heldKunai);
            _heldKunai = null;
        }

        void OnDisable() => DropHeldKunai();

        internal void FollowRasenganHand()
        {
            if (!_rasenganRoot || !_rasenganRoot.gameObject.activeSelf) return;
            _rasenganRoot.position = rightHandSocket
                ? rightHandSocket.position + transform.forward * .14f + Vector3.up * .048f
                : transform.position + transform.forward * .62f + Vector3.up * 1.16f;
        }

        void LateUpdate()
        {
            if (!_heldKunai) return;
            if (!_owner || _owner.currentAction != "KunaiThrow") { DropHeldKunai(); return; }
            float lift = 1f - Mathf.SmoothStep(0,1,_owner.actionElapsed / ActionMotion.Contact(2));
            Vector3 dir = (_aim + Vector3.up * (1.1f*lift) + transform.right * (.5f*lift)).normalized;
            PoseBlade(_heldKunai.transform,_wrist.position,dir);
        }

        static void PoseBlade(Transform blade, Vector3 wrist, Vector3 dir)
        {
            blade.SetPositionAndRotation(wrist + dir*.177f, Quaternion.LookRotation(dir)*Quaternion.Euler(0,0,55));
        }

        public void SpawnKunaiProjectile(Vector3 aimDir, float maxRange, Action<IDamageable, Vector3, Vector3> onHitTarget)
        {
            Vector3 dir = aimDir.sqrMagnitude > 0.001f ? aimDir.normalized : transform.forward;
            var kunai = _heldKunai ? _heldKunai : CreateKunai();
            _heldKunai = null;
            Vector3 grip = _wrist ? _wrist.position : rightHandSocket ? rightHandSocket.position :
                transform.position + transform.forward*.5f + Vector3.up*1.26f;
            PoseBlade(kunai.transform,grip,dir);
            Vector3 startPos = kunai.transform.position;
            var tr = kunai.AddComponent<TrailRenderer>();
            tr.time = 0.13f;
            tr.startWidth = 0.055f;
            tr.endWidth = 0.01f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            if (_weaponTrailMat != null) tr.sharedMaterial = _weaponTrailMat;

            AnimeVFXLibrary.Instance?.SpawnParticleBurst(startPos, VFXProceduralTextures.StarSpark,
                new Color(.57f,.91f,1f,.85f), true, 4, .6f, 2f, .04f, .11f, .14f, .12f);
            StartCoroutine(FlyKunaiPhysical(kunai, dir, maxRange, onHitTarget));
        }

        IEnumerator FlyKunaiPhysical(GameObject kunai, Vector3 dir, float maxRange, Action<IDamageable, Vector3, Vector3> onHitTarget)
        {
            const float speed = 40f;
            float traveled = 0f;
            var hitBuf = new RaycastHit[12];
            // Let the release pose render at the wrist before the first flight step.
            yield return null;
            while (traveled < maxRange && kunai != null)
            {
                float step = speed * Time.deltaTime;
                Vector3 curPos = kunai.transform.position;
                int cnt = Physics.SphereCastNonAlloc(curPos, 0.22f, dir, hitBuf, step + 0.15f, ~0, QueryTriggerInteraction.Ignore);
                float bestDist = float.MaxValue;
                RaycastHit bestHit = default;
                IDamageable hitDmg = null;

                for (int i = 0; i < cnt; i++)
                {
                    var h = hitBuf[i];
                    if (h.collider == null) continue;
                    if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
                    if (h.transform.GetComponentInParent<ShadowCloneTacticalAI>() != null) continue;
                    var dmg = h.transform.GetComponentInParent<IDamageable>();
                    if (dmg != null && !dmg.IsAlive) continue;
                    if (h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestHit = h;
                        hitDmg = dmg;
                    }
                }

                if (bestDist < float.MaxValue)
                {
                    Vector3 impactPt = bestHit.point;
                    if (hitDmg != null)
                    {
                        onHitTarget?.Invoke(hitDmg, impactPt, dir);
                    }
                    else
                    {
                        AnimeVFXLibrary.Instance?.PlayParrySpark(impactPt, perfect: false);
                        GameAudioManager.Instance?.PlaySfx("hit_slash", 0.22f);
                    }
                    Destroy(kunai);
                    yield break;
                }

                kunai.transform.position = curPos + dir * step;
                kunai.transform.Rotate(0f, 0f, 1280f * Time.deltaTime, Space.Self);
                traveled += step;
                yield return null;
            }
            if (kunai != null) Destroy(kunai);
        }

        static Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform c in parent)
            {
                if (c.name == name) return c;
                var found = FindDeepChild(c, name);
                if (found != null) return found;
            }
            return null;
        }
    }

    /// <summary>
    /// Tactical AI for Naruto's Shadow Clones: actively sprints to flank nearby enemies,
    /// performs staggered Taijutsu strikes with anime hit sparks & bonus damage!
    /// </summary>
    public sealed class ShadowCloneTacticalAI : MonoBehaviour
    {
        public Transform owner;
        public string assignedStrike = "Combo1";
        public float flankAngleDeg = 35f;
        public float lifetime = 3.6f;

        NarutoHeroController _hero;
        ShinobiAnimationRigController _rig;
        EnemyAIController _target;
        float _attackTimer;
        float _spawned, _contactAt, _nextSearch;
        int _strikeSerial;
        bool _isRunning;

        void Start()
        {
            _hero = GetComponent<NarutoHeroController>();
            _rig = GetComponent<ShinobiAnimationRigController>();
            _spawned = Time.time;
            _attackTimer = assignedStrike == "Combo1" ? .23f : assignedStrike == "Combo2" ? .32f : .41f;
            FindNearestEnemy();
        }

        // Settle into a low guard as the smoke rolls past, then hand off to locomotion.
        void OnAnimatorIK(int layer)
        {
            if (layer != 0 || !_hero || _hero.currentAction != "Idle") return;
            float w = Mathf.SmoothStep(1, 0, (Time.time - _spawned - .12f) / .35f);
            if (w <= 0) return;
            Animator anim = _hero.Animator;
            float side = Mathf.Sign(flankAngleDeg);
            anim.bodyPosition -= Vector3.up * (.093f * w);
            anim.bodyRotation = Quaternion.AngleAxis(14*w,transform.right)
                              * Quaternion.AngleAxis(side*13*w,transform.up) * anim.bodyRotation;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, transform.TransformPoint(-.27f, 1.02f+.15f*side, .36f));
            anim.SetIKPosition(AvatarIKGoal.RightHand, transform.TransformPoint(.27f, 1.02f-.15f*side, .36f));
        }

        void FindNearestEnemy()
        {
            _target = CombatController.Instance?.FindBestTarget(transform.position, 24f) as EnemyAIController;
            _nextSearch = Time.time + .45f;
        }

        bool CanReachTarget()
        {
            Vector3 a = transform.position + Vector3.up;
            Vector3 b = _target.transform.position + Vector3.up;
            if (Mathf.Abs(b.y-a.y) >= 1.6f) return false;
            if (!Physics.Linecast(a,b,out var hit,~0,QueryTriggerInteraction.Ignore)) return true;
            return hit.transform.IsChildOf(_target.transform) || hit.transform.IsChildOf(transform);
        }

        void Update()
        {
            if (Time.deltaTime <= 0 || !_hero) return;
            if (_target == null || !_target.IsAlive)
            {
                _contactAt = 0;
                if (Time.time >= _nextSearch) FindNearestEnemy();
                if (_isRunning)
                {
                    _isRunning = false;
                    _hero?.PlayAction("Idle", 0.08f, skipDefaultVfx: true);
                }
                _rig?.FeedLocomotionTelemetry(0f, 0f, true, 0f);
                return;
            }

            float dt = Time.deltaTime;
            Vector3 toEnemy = _target.transform.position - transform.position;
            toEnemy.y = 0f;
            float dist = toEnemy.magnitude;

            if (_contactAt > 0)
            {
                if (Time.time < _contactAt) return;
                _contactAt = 0;
                if (_hero.ActionSerial == _strikeSerial && dist <= 2.6f && CanReachTarget())
                {
                    var point = _target.transform.position + Vector3.up * 1.15f;
                    var summoner = NarutoGame.Party.PartyManager.Instance?.members.Find(m =>
                        m.actorObject && m.actorObject.transform == owner);
                    _target.ReceiveAttack(summoner, 48f, ChakraElement.Wind, toEnemy.normalized, false);
                    AnimeVFXLibrary.Instance?.PlayHitImpact(point, AnimeVFXTheme.Wind, false);
                    GameAudioManager.Instance?.PlaySfx("hit_slash", .14f);
                }
                return;
            }
            if (Time.time - _spawned < .18f) return;

            // Desired flanking slot around enemy
            Vector3 dirToOwner = owner != null ? (owner.position - _target.transform.position) : -toEnemy;
            dirToOwner.y = 0f;
            if (dirToOwner.sqrMagnitude < 0.01f) dirToOwner = Vector3.back;
            Vector3 flankOffset = Quaternion.Euler(0f, flankAngleDeg, 0f) * dirToOwner.normalized * 1.9f;
            Vector3 dest = _target.transform.position + flankOffset;
            Vector3 toDest = dest - transform.position;
            toDest.y = 0f;

            if (dist > 2.35f && toDest.magnitude > 0.65f)
            {
                Vector3 stepDir = toDest.normalized;
                float step = 6.8f * dt;
                float moved = 0f;
                // Full-body CapsuleCast wall safety so Shadow Clones NEVER sink shoulders/arms into Konoha walls!
                Vector3 cp1 = transform.position + Vector3.up * 0.48f;
                Vector3 cp2 = transform.position + Vector3.up * 1.38f;
                bool hitWall = Physics.CapsuleCast(cp1, cp2, 0.42f, stepDir, out RaycastHit cHit, step + 0.14f, ~0, QueryTriggerInteraction.Ignore)
                            && cHit.transform != transform && !cHit.transform.IsChildOf(transform)
                            && cHit.transform.GetComponentInParent<NarutoHeroController>() == null
                            && Mathf.Abs(cHit.normal.y) < 0.45f;
                if (!hitWall)
                {
                    Vector3 next = transform.position + stepDir * step;
                    next.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(next.x, next.z, transform.position.y, refY: transform.position.y) + 0.02f;
                    transform.position = next;
                    moved = step;
                }
                else
                {
                    Vector3 slide = Vector3.ProjectOnPlane(stepDir, new Vector3(cHit.normal.x, 0f, cHit.normal.z).normalized);
                    if (slide.sqrMagnitude > 0.05f && !Physics.CapsuleCast(cp1, cp2, 0.42f, slide.normalized, step * 0.65f + 0.10f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        Vector3 next = transform.position + slide.normalized * (step * 0.65f);
                        next.y = VerticalSliceSpawnAligner.SampleKonohaFloorY(next.x, next.z, transform.position.y, refY: transform.position.y) + 0.02f;
                        transform.position = next;
                        moved = step * 0.65f;
                    }
                }
                float prevYaw = transform.eulerAngles.y;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(stepDir), 1f - Mathf.Exp(-14f * dt));
                float turnRate = Mathf.DeltaAngle(prevYaw, transform.eulerAngles.y) / Mathf.Max(0.0001f, dt);
                _rig?.FeedLocomotionTelemetry(moved / Mathf.Max(0.0001f, dt), 0f, true, turnRate);
                if (!_isRunning)
                {
                    _isRunning = true;
                    _hero?.ReturnToLocomotionSmooth(0.06f);
                }
            }
            else
            {
                if (_isRunning) _isRunning = false;
                _rig?.FeedLocomotionTelemetry(0f, 0f, true, 0f);
                if (dist > 0.1f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toEnemy.normalized), 1f - Mathf.Exp(-16f * dt));

                _attackTimer -= dt;
                if (_attackTimer <= 0f)
                {
                    _attackTimer = 0.88f;
                    _hero.PlayAction(assignedStrike, .05f, skipDefaultVfx: true);
                    _strikeSerial = _hero.ActionSerial;
                    int step = assignedStrike == "Combo1" ? 1 : assignedStrike == "Combo2" ? 2 : 3;
                    _contactAt = Time.time + ActionMotion.Contact(step);
                }
            }
        }
    }
}
