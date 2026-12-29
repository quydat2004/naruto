using UnityEngine;

namespace NarutoGame.VerticalSlice
{
    /// <summary>
    /// Grounds Hero Naruto V2, Rivals & Fast-Travel destinations cleanly across ALL 6 Shinobi Villages
    /// (Konoha Y=0..3m, Suna Y=2.5m, Kiri Y=1.4m, Ame Y=2.0m, Iwa Y=8.0m, Kumo Y=14.0m) + Highways!
    /// Uses multi-hit upward-normal floor filtering so actors NEVER snap onto overhead wires, lanterns, or arch roofs.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class VerticalSliceSpawnAligner : MonoBehaviour
    {
        public static float SampleKonohaFloorY(float x, float z, float fallback = 1.0f, float refY = -999f)
        {
            float castTop = refY > -500f ? Mathf.Max(26f, refY + 14f) : 34f;
            var hits = Physics.RaycastAll(new Vector3(x, castTop, z), Vector3.down, castTop + 20f, ~0, QueryTriggerInteraction.Ignore);

            // Determine whether point is in Konoha core vs elevated outer villages (Iwa Y~8, Kumo Y~14)
            // Keep maxAllowedY <= refY + 1.80f so outer-village actors NEVER snap onto +2.8m..+4.4m doorway awnings/roofs!
            bool inKonohaCore = Mathf.Abs(x) < 165f && z > -175f && z < 110f;
            float maxAllowedY = inKonohaCore ? 5.5f : (refY > -500f ? refY + 1.80f : 26f);

            float bestY = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.normal.y < 0.65f) continue;
                if (h.point.y < -3.5f || h.point.y > maxAllowedY) continue;
                string n = h.collider != null ? h.collider.name : "";
                bool isWalkable = n.Contains("Terrain") || n.Contains("Road") || n.Contains("Arch")
                               || n.Contains("Landmark") || n.Contains("District")
                               || n.Contains("Highway") || n.Contains("Village_");
                if (!isWalkable) continue;

                // On Konoha's 3 river bridges or outer village elevated bridges/plateaus, prefer highest surface below roof cap!
                bool onKonohaBridge = inKonohaCore && (z >= -59.0f && z <= -35.5f && (Mathf.Abs(x) < 4.8f || Mathf.Abs(x + 64f) < 4.0f || Mathf.Abs(x - 66f) < 4.0f));
                bool takeHighest = onKonohaBridge || !inKonohaCore;

                if (!found)
                {
                    bestY = h.point.y;
                    found = true;
                }
                else if (takeHighest ? (h.point.y > bestY) : (h.point.y < bestY))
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
