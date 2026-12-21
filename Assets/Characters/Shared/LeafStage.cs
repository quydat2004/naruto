using UnityEngine;
using UnityEngine.Rendering;

namespace LeafVillage
{
    [DefaultExecutionOrder(-100)]
    public sealed class LeafStage : MonoBehaviour
    {
        public LeafActor[] team;
        public Camera lens;
        public RenderPipelineAsset pipeline;
        public Vector3[] origins;
        public int selected;
        public bool groupView;
        public bool automaticCamera = true;
        RenderPipelineAsset previous;
        string last;
        float clock, locked;
        bool hasPipeline;
        Vector3 defaultCamera;
        Quaternion defaultRotation;

        public LeafActor Current => (team != null && team.Length > 0)
            ? team[Mathf.Clamp(selected, 0, team.Length - 1)]
            : null;

        void OnEnable()
        {
            // URP is configured globally in GraphicsSettings; only apply a temporary fallback if no SRP is active.
            if (pipeline && GraphicsSettings.currentRenderPipeline == null)
            {
                previous = QualitySettings.renderPipeline;
                QualitySettings.renderPipeline = pipeline;
                hasPipeline = true;
            }
            if (lens)
            {
                defaultCamera = lens.transform.position;
                defaultRotation = lens.transform.rotation;
            }
        }

        void OnDisable()
        {
            if (hasPipeline && QualitySettings.renderPipeline == pipeline)
                QualitySettings.renderPipeline = previous;
            hasPipeline = false;
        }

        static float Ground(Vector3 x)
        {
            if (Physics.Raycast(x + Vector3.up * 4f, Vector3.down, out RaycastHit h, 10f, 1 << 0, QueryTriggerInteraction.Ignore))
                return h.point.y + .005f;
            return x.y;
        }

        static Vector3 ResolveHorizontalCollision(Vector3 start, Vector3 delta, float actorHeight)
        {
            float dist = new Vector2(delta.x, delta.z).magnitude;
            if (dist < 1e-4f) return start;
            Vector3 dir = new Vector3(delta.x, 0f, delta.z) / dist;
            const float radius = 0.28f;
            float h = Mathf.Clamp(actorHeight > 0.2f ? actorHeight : 1.6f, 0.9f, 2.0f);
            Vector3 p1 = start + Vector3.up * (radius + 0.15f);
            Vector3 p2 = start + Vector3.up * (h - radius);

            if (Physics.CapsuleCast(p1, p2, radius, dir, out RaycastHit hit, dist + 0.05f, 1 << 0, QueryTriggerInteraction.Ignore))
            {
                // Ignore gentle floor slopes; block/slide on walls.
                if (hit.normal.y < 0.55f)
                {
                    float allowed = Mathf.Max(0f, hit.distance - 0.04f);
                    Vector3 remaining = dir * (dist - allowed);
                    Vector3 slide = Vector3.ProjectOnPlane(remaining, new Vector3(hit.normal.x, 0f, hit.normal.z).normalized);
                    Vector3 pos = start + dir * allowed;
                    float slideDist = slide.magnitude;
                    if (slideDist > 1e-4f && !Physics.CapsuleCast(pos + Vector3.up * (radius + 0.15f), pos + Vector3.up * (h - radius), radius, slide / slideDist, slideDist + 0.04f, 1 << 0, QueryTriggerInteraction.Ignore))
                        pos += slide;
                    return pos;
                }
            }
            return start + new Vector3(delta.x, 0f, delta.z);
        }

        Vector3 SafeOrigin(int index, Vector3 fallback)
        {
            if (origins != null && index >= 0 && index < origins.Length) return origins[index];
            return fallback;
        }

        public void ResetHomes()
        {
            if (team == null) return;
            for (int i = 0; i < team.Length; i++)
            {
                if (!team[i]) continue;
                var p = SafeOrigin(i, team[i].transform.position);
                p.y = Ground(p);
                team[i].transform.SetPositionAndRotation(p, Quaternion.identity);
                team[i].Play("Idle");
            }
            locked = 0f;
            clock = 0f;
            last = "Idle";
        }

        public void Trigger(string action, float duration)
        {
            var current = Current;
            if (!current) return;
            clock = 0f;
            locked = duration;
            last = action;
            current.Play(action, .05f);
        }

        public void Tick(float dt, Vector3 motion, bool sprint)
        {
            LeafActor a = Current;
            if (!a) return;
            clock += dt;
            if (locked > 0f && clock >= locked)
            {
                locked = 0f;
                last = "";
                clock = 0f;
            }

            Vector3 p = a.transform.position;
            Vector3 moveDelta = Vector3.zero;
            if (locked <= 0f)
            {
                string state = motion.sqrMagnitude > .01f ? (sprint ? "Run" : "Walk") : "Idle";
                if (last != state)
                {
                    a.Play(state);
                    last = state;
                }
                if (motion.sqrMagnitude > .01f)
                {
                    Vector3 norm = motion.normalized;
                    a.transform.rotation = Quaternion.LookRotation(norm);
                    moveDelta = norm * (sprint ? 5.36f : 1.85f) * dt;
                }
            }
            else if (last == "Dash")
            {
                moveDelta = a.transform.forward * (7.8f * dt);
            }

            float lift = 0f;
            if (locked > 0f && last == "Jump")
            {
                float u = clock / locked;
                if (motion.sqrMagnitude > .01f)
                    moveDelta += motion.normalized * (dt * 3.2f);
                lift = 1.25f * Mathf.Sin(Mathf.PI * u);
                if (u > .76f && a.action != "Land") a.Play("Land");
                else if (u > .46f && u <= .76f && a.action != "Fall") a.Play("Fall");
            }

            Vector3 origin = SafeOrigin(selected, p);
            p = ResolveHorizontalCollision(p, moveDelta, a.height);
            if ((new Vector2(p.x - origin.x, p.z - origin.z)).magnitude > 11.5f) p = origin;
            p.y = origin.y;
            p.y = Ground(p) + lift;
            a.transform.position = p;

            if (automaticCamera && !groupView && lens)
            {
                bool tall = a.hero == "Jiraiya" && a.action == "Special";
                var center = p + Vector3.up * a.height * (tall ? .601f : .503f);
                var cam = center + new Vector3(1.31f, .36f, 3.44f) * (tall ? 1.256f : 1f);
                lens.transform.position = Vector3.Lerp(lens.transform.position, cam, Mathf.Clamp01(dt * 9f));
                lens.transform.LookAt(center);
            }
        }

        void Update()
        {
            if (team == null || team.Length == 0) return;
            var v = Current;
            if (!v) return;

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                ResetHomes();
                selected = (selected + 1) % team.Length;
                groupView = false;
                v = Current;
                if (!v) return;
            }
            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetHomes();
                groupView = team.Length > 1;
                if (lens) lens.transform.SetPositionAndRotation(defaultCamera, defaultRotation);
            }
            if (Input.GetKeyDown(KeyCode.V) && v.costumes != null && v.costumes.Length > 0)
                v.ChangeCostume((v.costume + 1) % v.costumes.Length);

            if (Input.GetKeyDown(KeyCode.Space)) Trigger("Jump", 1.16f);
            if (Input.GetKeyDown(KeyCode.Q)) Trigger("Dash", .52f);
            if (Input.GetKeyDown(KeyCode.E)) Trigger("Special", 1.31f);
            if (Input.GetKeyDown(KeyCode.F)) Trigger("Attack", .73f);
            if (Input.GetKeyDown(KeyCode.C)) Trigger("Climb", 1.17f);
            if (Input.GetKeyDown(KeyCode.B)) Trigger("Swim", 1.35f);
            if (Input.GetKeyDown(KeyCode.H)) Trigger("Hit", .48f);
            if (Input.GetKeyDown(KeyCode.N)) Trigger("Knockdown", 2f);

            v.smile = Input.GetKey(KeyCode.Alpha1) ? 1f : 0f;
            v.anger = Input.GetKey(KeyCode.Alpha2) ? 1f : 0f;
            v.surprise = Input.GetKey(KeyCode.Alpha3) ? 1f : 0f;
            v.speech = Input.GetKey(KeyCode.Alpha4) ? Mathf.Abs(Mathf.Sin(Time.time * 10f)) : 0f;
            v.gazeHorizontal = (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            v.gazeVertical = (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);

            Vector3 direction = new Vector3(
                (Input.GetKey(KeyCode.A) ? 1f : 0f) - (Input.GetKey(KeyCode.D) ? 1f : 0f),
                0f,
                (Input.GetKey(KeyCode.S) ? 1f : 0f) - (Input.GetKey(KeyCode.W) ? 1f : 0f));
            if (direction.sqrMagnitude > .01f || locked > 0f) groupView = false;
            Tick(Time.deltaTime, direction, Input.GetKey(KeyCode.LeftShift));
        }
    }
}
