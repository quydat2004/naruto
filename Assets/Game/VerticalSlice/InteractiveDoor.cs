using System;
using NarutoGame.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.VerticalSlice
{
    [Serializable]
    public sealed class KonohaDoorRecord
    {
        public string id;
        public string nameVi;
        public string style; // SlidingDouble, SlidingSingle, HingedDouble, HingedSingle
        public string district;
        public float x, y, z;
        public float yaw;
        public float width;
        public float height;
        public float roomCenterX, roomCenterY, roomCenterZ;
        public float roomRadius;
    }

    [Serializable]
    public sealed class KonohaDoorManifest
    {
        public KonohaDoorRecord[] doors;
    }

    /// <summary>
    /// Individual Openable & Closable Japanese Door (Sliding Shoji/Fusuma or Hinged Cedar Double/Single):
    ///   - Uses a single shared 3-submesh GPU-Instanced DoorLeaf Mesh (Wood + Shoji + Brass = 1 MeshRenderer/leaf!)
    ///   - Smooth cubic ease-in-out sliding or swinging animation (0.38s)
    ///   - Physical BoxCollider on each door leaf: blocks passage when CLOSED, clears once >55% open!
    ///   - Authentic wooden door slide/creak SFX via GameAudioManager!
    /// </summary>
    public sealed class InteractiveDoor : MonoBehaviour
    {
        public KonohaDoorRecord record;
        public string ShortName { get; private set; }
        public bool isOpen;
        public float openProgress; // 0 = closed, 1 = fully open

        Transform _leftLeaf;
        Transform _rightLeaf;
        MeshRenderer _leftMr;
        MeshRenderer _rightMr;
        BoxCollider _leftCol;
        BoxCollider _rightCol;
        BoxCollider _closedBarrier; // Thick 0.54m anti-tunneling full-frame barrier when CLOSED!
        bool _visible = true;

        Vector3 _leftClosedPos;
        Vector3 _rightClosedPos;
        Vector3 _leftOpenPos;
        Vector3 _rightOpenPos;
        Quaternion _leftClosedRot;
        Quaternion _rightClosedRot;
        Quaternion _leftOpenRot;
        Quaternion _rightOpenRot;

        bool _isSliding;
        bool _isDouble;
        bool _animating;

        public Vector3 DoorWorldCenter => transform.position + Vector3.up * (record != null ? record.height * 0.5f : 1.2f);

        public void Initialize(
            KonohaDoorRecord rec,
            Mesh centerLeafMesh, Mesh leftHingeLeafMesh, Mesh rightHingeLeafMesh,
            Material[] sharedLeafMats)
        {
            record = rec;
            ShortName = rec.nameVi.Split('•', '(')[0].Trim();
            name = $"Door_{rec.id}";
            transform.position = new Vector3(rec.x, rec.y, rec.z);
            transform.rotation = Quaternion.Euler(0f, rec.yaw, 0f);

            string st = rec.style ?? "SlidingDouble";
            _isSliding = st.StartsWith("Sliding", StringComparison.OrdinalIgnoreCase);
            _isDouble  = st.EndsWith("Double", StringComparison.OrdinalIgnoreCase);

            float w = Mathf.Max(1.1f, rec.width);
            float h = Mathf.Max(2.0f, rec.height);

            if (_isDouble)
            {
                float lw = w * 0.5f - 0.015f;
                if (_isSliding)
                {
                    _leftLeaf  = BuildLeaf("Leaf_Left",  lw, h, 0,  centerLeafMesh, sharedLeafMats, out _leftCol, out _leftMr);
                    _rightLeaf = BuildLeaf("Leaf_Right", lw, h, 0,  centerLeafMesh, sharedLeafMats, out _rightCol, out _rightMr);
                    _leftClosedPos  = new Vector3(-w * 0.25f, 0f, -0.02f);
                    _rightClosedPos = new Vector3( w * 0.25f, 0f,  0.03f);
                    _leftOpenPos    = new Vector3(-w * 0.72f, 0f, -0.02f);
                    _rightOpenPos   = new Vector3( w * 0.72f, 0f,  0.03f);
                    _leftClosedRot = _leftOpenRot = _rightClosedRot = _rightOpenRot = Quaternion.identity;
                }
                else
                {
                    _leftLeaf  = BuildLeaf("Leaf_Left",  lw, h, -1, leftHingeLeafMesh,  sharedLeafMats, out _leftCol, out _leftMr);
                    _rightLeaf = BuildLeaf("Leaf_Right", lw, h, +1, rightHingeLeafMesh, sharedLeafMats, out _rightCol, out _rightMr);
                    _leftClosedPos  = _leftOpenPos  = new Vector3(-w * 0.5f, 0f, 0f);
                    _rightClosedPos = _rightOpenPos = new Vector3( w * 0.5f, 0f, 0f);
                    _leftClosedRot  = Quaternion.identity;
                    _rightClosedRot = Quaternion.identity;
                    _leftOpenRot    = Quaternion.Euler(0f,  98f, 0f);
                    _rightOpenRot   = Quaternion.Euler(0f, -98f, 0f);
                }
            }
            else
            {
                float lw = w - 0.02f;
                if (_isSliding)
                {
                    _leftLeaf = BuildLeaf("Leaf_Single", lw, h, 0, centerLeafMesh, sharedLeafMats, out _leftCol, out _leftMr);
                    _leftClosedPos = Vector3.zero;
                    _leftOpenPos   = new Vector3(w * 0.92f, 0f, -0.03f);
                    _leftClosedRot = _leftOpenRot = Quaternion.identity;
                }
                else
                {
                    _leftLeaf = BuildLeaf("Leaf_Single", lw, h, -1, leftHingeLeafMesh, sharedLeafMats, out _leftCol, out _leftMr);
                    _leftClosedPos = _leftOpenPos = new Vector3(-w * 0.5f, 0f, 0f);
                    _leftClosedRot = Quaternion.identity;
                    _leftOpenRot   = Quaternion.Euler(0f, 98f, 0f);
                }
            }

            // Dedicated thick (0.54m) full-frame solid barrier when CLOSED:
            //   - Overlaps jambs (+0.34m width) & extends -0.35m below sill -> IMPOSSIBLE to step under, squeeze past, or Dash-tunnel through!
            _closedBarrier = gameObject.AddComponent<BoxCollider>();
            _closedBarrier.center = new Vector3(0f, (h - 0.20f) * 0.5f, 0f);
            _closedBarrier.size   = new Vector3(w + 0.34f, h + 0.50f, 0.54f);

            ApplyPose(0f);
        }

        Transform BuildLeaf(string leafName, float w, float h, int pivotAtEdge, Mesh unitLeafMesh, Material[] sharedMats, out BoxCollider col, out MeshRenderer mr)
        {
            var go = new GameObject(leafName);
            var t = go.transform;
            t.SetParent(transform, false);
            t.localScale = new Vector3(w, h, 1f);

            go.AddComponent<MeshFilter>().sharedMesh = unitLeafMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = sharedMats;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            float cx = pivotAtEdge == -1 ? 0.5f : (pivotAtEdge == +1 ? -0.5f : 0f);
            col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(cx, 0.5f, 0f);
            col.size   = new Vector3(1.0f, 1.0f, 0.16f);

            return t;
        }

        public void SetRenderVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            if (_leftMr != null)  _leftMr.enabled = visible;
            if (_rightMr != null) _rightMr.enabled = visible;
        }

        public void Toggle() => SetOpen(!isOpen, playAudio: true);

        public void SetOpen(bool open, bool playAudio = true)
        {
            if (isOpen == open && !_animating) return;
            isOpen = open;
            _animating = true;

            // If closing the door while the player stands inside the threshold, gently nudge them clear so they NEVER clip inside the door!
            if (!open && NarutoGame.Player.NinjaPlayerController.Instance != null && NarutoGame.Player.NinjaPlayerController.Instance.ActiveActor != null)
            {
                Transform actor = NarutoGame.Player.NinjaPlayerController.Instance.ActiveActor;
                Vector3 localP = transform.InverseTransformPoint(actor.position);
                float hw = (record != null ? record.width * 0.5f : 1.0f) + 0.35f;
                if (Mathf.Abs(localP.x) < hw && Mathf.Abs(localP.z) < 0.58f && localP.y > -0.5f && localP.y < 2.8f)
                {
                    float pushSign = localP.z >= 0f ? 1f : -1f;
                    float pushDist = 0.62f - Mathf.Abs(localP.z);
                    Vector3 worldNudge = transform.forward * (pushSign * pushDist);
                    var cc = actor.GetComponent<CharacterController>();
                    if (cc != null && cc.enabled) cc.Move(worldNudge);
                }
            }

            if (playAudio)
                GameAudioManager.Instance?.PlaySfx(_isSliding ? "door_slide" : "door_open", 0.08f);
        }

        public void SetOpenImmediate(bool open)
        {
            isOpen = open;
            _animating = false;
            openProgress = open ? 1f : 0f;
            ApplyPose(openProgress);
        }

        public bool TickAnimation(float dt)
        {
            if (!_animating) return false;
            float target = isOpen ? 1f : 0f;
            openProgress = Mathf.MoveTowards(openProgress, target, dt / 0.38f);
            float eased = openProgress * openProgress * (3f - 2f * openProgress);
            ApplyPose(eased);
            if (Mathf.Abs(openProgress - target) < 0.001f)
            {
                openProgress = target;
                ApplyPose(target);
                _animating = false;
            }
            return _animating;
        }

        void ApplyPose(float t)
        {
            // Full-frame anti-tunneling barrier stays solid until doorway is >= 72% open!
            bool barrierSolid = !isOpen || t < 0.72f;
            if (_closedBarrier != null) _closedBarrier.enabled = barrierSolid;

            // Physical wooden door leaves stay solid even when swung open (hinged) so you never walk through open wood panels;
            // disable sliding-leaf collider when retracted into wall pocket to avoid snagging the jamb!
            bool leafSolid = _isSliding ? (t < 0.55f) : true;
            if (_leftLeaf != null)
            {
                _leftLeaf.localPosition = Vector3.Lerp(_leftClosedPos, _leftOpenPos, t);
                _leftLeaf.localRotation = Quaternion.Slerp(_leftClosedRot, _leftOpenRot, t);
                if (_leftCol != null) _leftCol.enabled = leafSolid;
            }
            if (_rightLeaf != null)
            {
                _rightLeaf.localPosition = Vector3.Lerp(_rightClosedPos, _rightOpenPos, t);
                _rightLeaf.localRotation = Quaternion.Slerp(_rightClosedRot, _rightOpenRot, t);
                if (_rightCol != null) _rightCol.enabled = leafSolid;
            }
        }
    }
}
