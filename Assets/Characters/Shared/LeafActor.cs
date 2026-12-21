using System;
using System.Collections.Generic;
using UnityEngine;

namespace LeafVillage
{
    [RequireComponent(typeof(Animator))]
    [DisallowMultipleComponent]
    public class LeafActor : MonoBehaviour
    {
        [Header("Presentation")]
        public string hero;
        public float height;
        public string technique;
        public int techniqueId;
        public Material[] costumes;
        public Material chakra;
        public SkinnedMeshRenderer[] skins;
        public Transform leftHandSocket, rightHandSocket, backSocket;
        [Header("Performance")]
        public bool blink = true;
        [Range(0, 1)] public float smile, anger, surprise, speech;
        [Range(-1, 1)] public float gazeHorizontal, gazeVertical;
        [NonSerialized] public string action = "Idle";
        [NonSerialized] public int costume;
        [NonSerialized] public float actionTime;
        Animator rig;
        Transform special;
        Transform[] strands;
        struct FaceRig { public SkinnedMeshRenderer mesh; public int[] index; }
        readonly List<FaceRig> faces = new List<FaceRig>();
        static readonly string[] expressions = { "Smile", "Angry", "Surprise", "Blink", "Talk", "LookLeft", "LookRight", "LookUp", "LookDown" };
        public Animator Rig { get { if (!rig) rig = GetComponent<Animator>(); return rig; } }

        void Awake()
        {
            Bind();
            Play("Idle", 0);
        }

        public void Bind()
        {
            faces.Clear();
            if (skins == null) return;
            foreach (var r in skins)
            {
                if (!r || r.sharedMesh == null || r.sharedMesh.blendShapeCount < 9) continue;
                var lookups = new int[9];
                for (int i = 0; i < expressions.Length; i++)
                {
                    lookups[i] = -1;
                    for (int j = 0; j < r.sharedMesh.blendShapeCount; j++)
                    {
                        if (r.sharedMesh.GetBlendShapeName(j).EndsWith(expressions[i], StringComparison.Ordinal))
                        {
                            lookups[i] = j;
                            break;
                        }
                    }
                }
                faces.Add(new FaceRig { mesh = r, index = lookups });
            }
        }

        public bool ValidFaces()
        {
            if (faces.Count < 3) return false;
            foreach (var f in faces)
                foreach (int i in f.index)
                    if (i < 0) return false;
            return true;
        }

        public void ChangeCostume(int index)
        {
            if (costumes == null || costumes.Length == 0 || skins == null) return;
            costume = Mathf.Clamp(index, 0, costumes.Length - 1);
            Material mat = costumes[costume];
            foreach (var skin in skins)
            {
                if (!skin) continue;
                if (mat) skin.sharedMaterial = mat;
                if (skin.sharedMesh == null) continue;
                int shapeCount = skin.sharedMesh.blendShapeCount;
                for (int j = 0; j < shapeCount; j++)
                {
                    if (skin.sharedMesh.GetBlendShapeName(j).EndsWith("BandLift", StringComparison.Ordinal))
                        skin.SetBlendShapeWeight(j, costume > 0 ? 100f : 0f);
                }
            }
        }

        public void Play(string clip, float fade = .088f)
        {
            if (!Rig || !Rig.runtimeAnimatorController || string.IsNullOrEmpty(clip)) return;
            action = clip;
            actionTime = 0f;
            if (fade <= 0f) Rig.Play("Base Layer." + clip, 0, 0f);
            else Rig.CrossFadeInFixedTime("Base Layer." + clip, fade, 0, 0f);
        }

        public void Sample(string clip, float t)
        {
            if (!Rig || !Rig.runtimeAnimatorController || string.IsNullOrEmpty(clip)) return;
            action = clip;
            Rig.Play("Base Layer." + clip, 0, t);
            Rig.Update(0f);
            ApplyFace(0f);
            Special(t);
        }

        public void ApplyFace(float lids)
        {
            if (faces.Count == 0) Bind();
            lids = Mathf.Clamp01(lids);
            foreach (var f in faces)
            {
                if (!f.mesh) continue;
                var ix = f.index;
                float angry = Mathf.Max(anger, (action == "Special" || action == "Attack") ? .72f : 0f);
                for (int j = 0; j < ix.Length; j++)
                {
                    if (ix[j] < 0) continue;
                    float w = 0f;
                    switch (j)
                    {
                        case 0: w = smile; break;
                        case 1: w = angry; break;
                        case 2: w = surprise; break;
                        case 3: w = lids; break;
                        case 4: w = (hero == "MightGuy" && action == "Special") ? Mathf.Max(speech, .91f) : speech; break;
                        case 5: w = gazeHorizontal; break;
                        case 6: w = -gazeHorizontal; break;
                        case 7: w = gazeVertical; break;
                        case 8: w = -gazeVertical; break;
                    }
                    // Attenuate only eye gaze during blinks so speech, smile, anger, and surprise remain intact.
                    if (j >= 5) w *= 1f - lids;
                    f.mesh.SetBlendShapeWeight(ix[j], 100f * Mathf.Clamp01(w));
                }
            }
        }

        void LateUpdate()
        {
            actionTime += Time.deltaTime;
            float pulse = Mathf.Repeat(Time.time + techniqueId * .39f, 3.71f);
            ApplyFace(blink ? Mathf.Clamp01(1f - Mathf.Abs(pulse - .12f) * 11.7f) : 0f);

            if (action == "Special" || (special && special.gameObject.activeSelf))
            {
                float specialTime = 0f;
                if (action == "Special" && Rig && Rig.runtimeAnimatorController)
                {
                    if (Rig.IsInTransition(0) && Rig.GetNextAnimatorStateInfo(0).IsName("Special"))
                        specialTime = Rig.GetNextAnimatorStateInfo(0).normalizedTime;
                    else if (Rig.GetCurrentAnimatorStateInfo(0).IsName("Special"))
                        specialTime = Rig.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    else
                        specialTime = Mathf.Clamp01(actionTime / 1.31f);
                }
                Special(specialTime);
            }
        }

        public void Special(float t)
        {
            if (techniqueId < 1 || action != "Special" || t < .11f || t > .94f || !chakra || !Rig || !Rig.isHuman)
            {
                if (special) special.gameObject.SetActive(false);
                return;
            }
            Transform hand = Rig.GetBoneTransform(techniqueId == 2 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform elbow = Rig.GetBoneTransform(techniqueId == 2 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            if (!hand || !elbow)
            {
                if (special) special.gameObject.SetActive(false);
                return;
            }
            if (!special) CreateEffect();
            if (!special || strands == null) return;

            special.gameObject.SetActive(true);
            float phase = Mathf.Clamp01((t - .11f) / .83f);
            float radius = Mathf.Pow(Mathf.Sin(Mathf.PI * phase), .57f);
            float refHeight = height > 0.01f ? height : 1.64f;
            special.localScale = Vector3.one * (.121f * refHeight / 1.64f * radius);

            Vector3 dir = (hand.position - elbow.position).normalized;
            special.position = hand.position + dir * (techniqueId == 3 ? .079f : .146f) + Vector3.up * (techniqueId == 3 ? .015f : .033f);
            if (techniqueId == 6 || techniqueId == 7)
                special.position = transform.position + Vector3.up * .038f;
            if (techniqueId == 8)
            {
                Transform head = Rig.GetBoneTransform(HumanBodyBones.Head);
                special.position = (head ? head.position : transform.position + Vector3.up * (refHeight * 0.85f)) + transform.forward * .22f;
            }
            special.rotation = techniqueId <= 5 ? Quaternion.Euler(0f, phase * 360f, phase * 417f) : transform.rotation;

            Transform leftHand = techniqueId == 5 ? Rig.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            for (int i = 0; i < strands.Length; i++)
            {
                var r = strands[i];
                if (!r) continue;
                r.localRotation = Quaternion.Euler(i * 43f, phase * (i % 2 == 0 ? 840f : -840f), i * 71f);
                if (techniqueId == 3) r.localRotation = Quaternion.Euler(i * 47f, phase * 216f, i * 41f);
                if (techniqueId == 5 && i % 2 == 0 && leftHand) r.position = leftHand.position;
                if (techniqueId == 6) r.localRotation = Quaternion.Euler(0f, (i - 3) * 13f + 12f * Mathf.Sin(phase * 5f + i), 0f);
                if (techniqueId == 7) r.localRotation = Quaternion.Euler(0f, phase * 265f + i * 54f, 0f);
                if (techniqueId == 8)
                {
                    r.localRotation = Quaternion.Euler(18f + Mathf.Sin(phase * 6f + i) * 24f, i * 18f - 68f, Mathf.Cos(phase * 17f + i) * 39f);
                    r.localPosition = new Vector3((i - 3) * 1.84f, -2.1f + Mathf.Sin(i * 8f + phase * 5f) * 4.4f, phase * 8f + Mathf.Cos(i * 5f) * 2.3f);
                }
            }
        }

        static Mesh silhouette;
        static Mesh WingMesh()
        {
            if (silhouette) return silhouette;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (int s in new[] { -1, 1 })
            {
                int start = verts.Count;
                foreach (var q in new Vector3[]
                {
                    new Vector3(.16f, 0, 0), new Vector3(0, 0, .89f),
                    new Vector3(.16f, .09f, .52f), new Vector3(.17f, .06f, .29f),
                    new Vector3(.74f, .44f, .39f), new Vector3(1.61f, .77f, .12f),
                    new Vector3(1.33f, .51f, -.06f), new Vector3(1.54f, .66f, -.16f),
                    new Vector3(1.21f, .41f, -.25f), new Vector3(1.29f, .47f, -.46f),
                    new Vector3(.69f, .23f, -.32f), new Vector3(.11f, 0, -.23f),
                    new Vector3(.31f, .06f, -.93f), new Vector3(0, 0, -.81f)
                })
                {
                    verts.Add(new Vector3(q.x * s, q.y, q.z));
                }
                for (int j = 1; j < 13; j++) tris.AddRange(new[] { start, start + j, start + j + 1 });
                tris.AddRange(new[] { start, start + 13, start + 1 });
            }
            silhouette = new Mesh { name = "Wing silhouette", hideFlags = HideFlags.HideAndDontSave };
            silhouette.SetVertices(verts);
            silhouette.SetTriangles(tris, 0);
            silhouette.RecalculateNormals();
            return silhouette;
        }

        void CreateEffect()
        {
            special = new GameObject(string.IsNullOrEmpty(technique) ? "Special" : technique).transform;
            special.SetParent(transform, false);
            bool thunder = techniqueId == 2 || techniqueId == 4;
            if (thunder || techniqueId == 1)
            {
                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "Core";
                orb.transform.SetParent(special, false);
                orb.transform.localScale = Vector3.one * (thunder ? .82f : 1.63f);
                var col = orb.GetComponent<Collider>();
                if (col) col.enabled = false;
                orb.GetComponent<Renderer>().sharedMaterial = chakra;
            }
            strands = new Transform[thunder ? 12 : 7];
            for (int j = 0; j < strands.Length; j++)
            {
                if (techniqueId == 8)
                {
                    var bird = new GameObject("Crow", typeof(MeshFilter), typeof(MeshRenderer));
                    strands[j] = bird.transform;
                    strands[j].SetParent(special, false);
                    bird.GetComponent<MeshFilter>().sharedMesh = WingMesh();
                    bird.GetComponent<MeshRenderer>().sharedMaterial = chakra;
                    continue;
                }
                var trail = new GameObject("Arc").AddComponent<LineRenderer>();
                strands[j] = trail.transform;
                strands[j].SetParent(special, false);
                trail.useWorldSpace = false;
                trail.positionCount = thunder ? 6 : 36;
                trail.sharedMaterial = chakra;
                trail.startWidth = techniqueId >= 6 ? .086f : .012f;
                trail.endWidth = .001f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                for (int i = 0; i < trail.positionCount; i++)
                {
                    float a = i / (float)(trail.positionCount - 1), u = a * 5.57f + j, r = .94f + a * .38f;
                    Vector3 p = new Vector3(r * Mathf.Cos(u), r * Mathf.Sin(u), .43f * Mathf.Sin(2f * u));
                    if (thunder) p = new Vector3(a * 2.21f, .39f * Mathf.Sin(i * 4.7f + j), Mathf.Cos(j + i) * .28f);
                    if (techniqueId == 3) p = new Vector3(Mathf.Sin(u), Mathf.Cos(u), .12f) * (1.02f + a * .42f);
                    if (techniqueId == 5) p *= .85f;
                    if (techniqueId == 6) p = new Vector3(Mathf.Sin(2f * u) * .88f, .06f, 18f * a);
                    if (techniqueId == 7) p = new Vector3(Mathf.Sin(u) * 4f * r, a * 7.31f + j * .24f, Mathf.Cos(u) * 4f * r);
                    trail.SetPosition(i, p);
                }
            }
        }
    }
}
