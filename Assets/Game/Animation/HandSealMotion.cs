using System.IO;
using NarutoGame.Characters;
using UnityEngine;

namespace NarutoGame.Animation
{
    // Upper-body takes from Tools/HeroAuthoring/bake_hand_seals.py. Sample after
    // humanoid IK so the two hands meet even when the underlying clip twists.
    internal sealed class HandSealMotion
    {
        const int Fps = 60, HandBones = 18, FrameBones = HandBones * 2;
        const int LeadFrames = 16;
        public const float LeadTime = (float)LeadFrames / Fps;
        static Clip[] _bank;
        readonly Transform[] _bones = new Transform[FrameBones];
        readonly Quaternion[] _previous = new Quaternion[2];
        readonly Transform _root;
        readonly int _firstClip;

        sealed class Clip
        {
            public readonly float[] Weight;
            public readonly Vector3[] Wrist;
            public readonly Quaternion[] Rotation;

            Clip(int count)
            {
                Weight = new float[count];
                Wrist = new Vector3[count * 2];
                Rotation = new Quaternion[count * FrameBones];
            }

            public Clip(BinaryReader input) : this(input.ReadByte())
            {
                for (int i = 0; i < Weight.Length; i++)
                {
                    Weight[i] = input.ReadSingle();
                    for (int side = 0; side < 2; side++)
                    {
                        int hand = i * 2 + side;
                        Wrist[hand] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                        for (int j = 0; j < HandBones; j++)
                            Rotation[hand * HandBones + j] = new Quaternion(input.ReadInt16(), input.ReadInt16(),
                                input.ReadInt16(), input.ReadInt16()).normalized;
                    }
                }
            }

            // Join two held poses directly. Returning through the low ready
            // pose between them would make the hands fall apart for a frame.
            public Clip WithLead(Clip lead, int pose, int join)
            {
                var result = new Clip(LeadFrames + Weight.Length);
                for (int f = 0; f < result.Weight.Length; f++)
                {
                    int src = Mathf.Max(join, f - LeadFrames);
                    float mix = Mathf.SmoothStep(0, 1, (f - 14f) / (LeadFrames + join - 14f));
                    result.Weight[f] = Mathf.SmoothStep(0, 1, f / 8f) * Weight[src];
                    for (int s = 0; s < 2; s++)
                    {
                        int a = pose * 2 + s, b = src * 2 + s, dst = f * 2 + s;
                        result.Wrist[dst] = Vector3.Lerp(lead.Wrist[a], Wrist[b], mix);
                        // Clear the fingertips while changing the sign.
                        result.Wrist[dst].x += (s == 0 ? -1 : 1) * .043f * Mathf.Sin(mix * Mathf.PI);
                        for (int j = 0; j < HandBones; j++)
                            result.Rotation[dst * HandBones + j] = Quaternion.Slerp(
                                lead.Rotation[a * HandBones + j], Rotation[b * HandBones + j], mix);
                    }
                }
                return result;
            }
        }

        static Clip[] LoadBank()
        {
            var asset = Resources.Load<TextAsset>("HandSeals");
            if (!asset) return null;
            using var input = new BinaryReader(new MemoryStream(asset.bytes));
            if (input.ReadUInt32() != 0x314C5348) return null; // HSL1
            var clips = new Clip[10]; // E and Q for Team 7 and the second Naruto rig.
            for (int i = 0; i < clips.Length; i += 2)
            {
                var e = new Clip(input);
                var q = new Clip(input);
                // Keys in bake_hand_seals.py, paired within the same avatar.
                (int firstE, int firstQ) = i switch
                {
                    2 => (5, 8), // cross / spire
                    4 => (4, 6), // brace / prayer
                    6 => (5, 5), // pair, then cross or eye
                    _ => (6, 8)  // pair / cross
                };
                clips[i] = i == 6 ? e.WithLead(e, 14, firstE) : e.WithLead(q, firstQ, firstE);
                clips[i + 1] = q.WithLead(e, i == 6 ? 14 : firstE, firstQ);
            }
            return clips;
        }

        public HandSealMotion(Animator animator, HeroSignatureType kind, bool v2)
        {
            _bank ??= LoadBank();
            _root = animator.transform;
            _firstClip = v2 ? 8 : (int)kind * 2;
            Bind(animator, 0, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftThumbProximal);
            Bind(animator, HandBones, HumanBodyBones.RightUpperArm, HumanBodyBones.RightThumbProximal);
        }

        void Bind(Animator animator, int offset, HumanBodyBones arm, HumanBodyBones thumb)
        {
            // Humanoid arm indices alternate sides. Each hand has 15 contiguous finger indices.
            for (int i = 0; i < 3; i++) _bones[offset + i] = animator.GetBoneTransform(arm + 2 * i);
            for (int i = 0; i < 15; i++) _bones[offset + 3 + i] = animator.GetBoneTransform(thumb + i);
        }

        public void Begin()
        {
            Quaternion inverse = Quaternion.Inverse(_root.rotation);
            for (int side = 0; side < 2; side++)
                _previous[side] = inverse * _bones[side * HandBones + 2].rotation;
        }

        public float Apply(bool ultimate, float age)
        {
            if (_bank == null) return 0f;
            Clip clip = _bank[_firstClip + (ultimate ? 1 : 0)];
            float frame = age * Fps;
            int i = Mathf.FloorToInt(frame);
            if (i < 0 || i >= clip.Weight.Length + 6) return 0f;
            float t = frame - i;
            float weight = i + 1 < clip.Weight.Length ? Mathf.Lerp(clip.Weight[i], clip.Weight[i + 1], t) : 0f;
            Vector3 center = (_bones[0].position + _bones[HandBones].position) * .5f;
            for (int side = 0; side < 2; side++)
            {
                int hand = i * 2 + side;
                int offset = side * HandBones;
                if (weight <= 0f)
                {
                    FollowWrist(side, _bones[offset + 2].rotation);
                    continue;
                }
                Vector3 point = Vector3.Lerp(clip.Wrist[hand], clip.Wrist[hand + 2], t);
                int start = hand * HandBones;
                Quaternion Sample(int j) => Quaternion.Slerp(clip.Rotation[start + j],
                    clip.Rotation[start + FrameBones + j], t);
                PoseArm(offset, center + _root.TransformVector(point), _root.rotation * Sample(0),
                    _root.rotation * Sample(1), _root.rotation * Sample(2), weight);
                for (int j = 3; j < HandBones; j++)
                {
                    Transform finger = _bones[offset + j];
                    if (finger) finger.localRotation = Quaternion.Slerp(finger.localRotation, Sample(j), weight);
                }
            }
            return weight;
        }

        // Humanoid IK can flip the wrist as the elbow straightens on a slam.
        // Limit the turn in actor space through the handoff back to the clip.
        void FollowWrist(int side, Quaternion goal)
        {
            var rotation = Quaternion.RotateTowards(_root.rotation * _previous[side], goal, 3300f * Time.deltaTime);
            _bones[side * HandBones + 2].rotation = rotation;
            _previous[side] = Quaternion.Inverse(_root.rotation) * rotation;
        }

        // Reproject the Blender elbow onto the current shoulder-wrist triangle.
        // Preserve the baked forearm twist and never stretch or translate bones.
        void PoseArm(int offset, Vector3 target, Quaternion upper, Quaternion lower, Quaternion palm, float weight)
        {
            Transform arm = _bones[offset], forearm = _bones[offset + 1], hand = _bones[offset + 2];
            Vector3 ray = Vector3.Lerp(hand.position, target, weight) - arm.position;
            float a = Vector3.Distance(arm.position, forearm.position);
            float b = Vector3.Distance(forearm.position, hand.position);
            float d = Mathf.Clamp(ray.magnitude, Mathf.Abs(a - b) + .0001f, a + b - .0001f);
            Vector3 axis = ray.normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            Vector3 elbowAxis = Vector3.Slerp(forearm.position - arm.position, upper * Vector3.up * a, weight);
            Vector3 pole = Vector3.ProjectOnPlane(elbowAxis, axis).normalized;
            Vector3 elbow = axis * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Quaternion wrist = Quaternion.Slerp(hand.rotation, palm, weight);
            upper = Quaternion.Slerp(arm.rotation, upper, weight);
            lower = Quaternion.Slerp(forearm.rotation, lower, weight);
            arm.rotation = Quaternion.FromToRotation(upper * Vector3.up, elbow) * upper;
            forearm.rotation = Quaternion.FromToRotation(lower * Vector3.up, axis * d - elbow) * lower;
            FollowWrist(offset / HandBones, wrist);
        }
    }
}
