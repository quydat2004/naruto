using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    /// <summary>
    /// Grounds Hero Naruto V2 and the Konoha Plaza Rival cleanly onto the exact Konoha cobblestone surface
    /// on frame 1 using multi-hit upward-normal floor filtering (NEVER snaps onto overhead wires, lanterns, or arch roofs!).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class VerticalSliceSpawnAligner : MonoBehaviour
    {
        public static float SampleKonohaFloorY(float x, float z, float fallback = 1.0f)
        {
            var hits = Physics.RaycastAll(new Vector3(x, 12f, z), Vector3.down, 22f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.normal.y < 0.65f) continue;
                if (h.point.y < -3.2f || h.point.y > 5.5f) continue;
                string n = h.collider != null ? h.collider.name : "";
                // Strictly prefer cobblestone road / terrain / arched bridge deck over roof eaves or street lamps!
                bool isWalkable = n.Contains("Terrain") || n.Contains("Road") || n.Contains("ArchSouth") || n.Contains("ArchNorth");
                if (!isWalkable) continue;
                // On the river bridge (-58 <= z <= -36, |x| < 4.5), take highest bridge deck; elsewhere take lowest ground surface!
                bool onBridge = (z >= -58.5f && z <= -36.0f && Mathf.Abs(x) < 4.8f);
                if (!found)
                {
                    bestY = h.point.y;
                    found = true;
                }
                else if (onBridge ? (h.point.y > bestY) : (h.point.y < bestY))
                {
                    bestY = h.point.y;
                }
            }
            return found ? bestY : fallback;
        }

        void Start()
        {
            Physics.SyncTransforms();
            SnapActor("Hero_Naruto_V2", new Vector3(0f, 0f, -142f));
            SnapActor("Rival_SoundJonin_Captain", new Vector3(0f, 0f, 3.5f));
            Debug.Log($"[VS_ALIGN] Floor samples: Gate(-142)={SampleKonohaFloorY(0,-142):F2}, Street(-110)={SampleKonohaFloorY(0,-110):F2}, Bridge(-47)={SampleKonohaFloorY(0,-47):F2}, Ichiraku(11,-36)={SampleKonohaFloorY(11,-36f):F2}, Plaza(0,4)={SampleKonohaFloorY(0,4):F2}");
        }

        static void SnapActor(string objName, Vector3 targetXZ)
        {
            var go = GameObject.Find(objName);
            if (go == null) return;
            float y = SampleKonohaFloorY(targetXZ.x, targetXZ.z, 1.2f);
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            go.transform.position = new Vector3(targetXZ.x, y + 0.04f, targetXZ.z);
            if (cc != null) cc.enabled = true;
            Debug.Log($"[VS_ALIGN] Grounded {objName} at {go.transform.position}");
        }
    }
}
