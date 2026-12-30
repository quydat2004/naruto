using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.VFX
{
    // One world-space mesh per caster. Strips share a shader and their buffers
    // survive across casts. No particle objects or temporary materials per stroke.
    internal sealed class SkillRibbons
    {
        readonly List<Vector3> _vertices = new List<Vector3>(3072);
        readonly List<Color> _colors = new List<Color>(3072);
        readonly List<Vector2> _uv = new List<Vector2>(3072);
        readonly List<int> _indices = new List<int>(9216);
        readonly Mesh _mesh;
        readonly Material _material;
        readonly MeshRenderer _renderer;
        Vector3 _eye, _right, _up;
        public int VertexCount => _vertices.Count;

        public SkillRibbons()
        {
            var go = new GameObject("Skill strokes");
            _mesh = new Mesh { name = "Dynamic skill ribbons" };
            _mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _material = new Material(Resources.Load<Shader>("SkillInk"));
            _renderer.sharedMaterial = _material;
        }

        public void Dispose()
        {
            if (_renderer != null) Object.Destroy(_renderer.gameObject);
            Object.Destroy(_mesh);
            Object.Destroy(_material);
        }

        public void Clear()
        {
            if (_renderer != null) _renderer.enabled = false;
            _vertices.Clear();
            _colors.Clear();
            _uv.Clear();
            _indices.Clear();
        }

        public void Begin(Transform view)
        {
            Clear();
            _eye = view.position;
            _up = view.up;
            _right = view.right;
        }

        public void Draw()
        {
            if (_vertices.Count == 0) return;
            _mesh.Clear(false);
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_indices, 0);
            _renderer.enabled = true;
        }

        void Pair(Vector3 pos, Vector3 offset, Color color, float white, bool connect)
        {
            int n = _vertices.Count;
            _vertices.Add(pos - offset);
            _vertices.Add(pos + offset);
            _colors.Add(color);
            _colors.Add(color);
            float edge = offset.sqrMagnitude < 0.00000001f ? 0f : 1f;
            _uv.Add(new Vector2(-edge, white));
            _uv.Add(new Vector2(edge, white));
            if (!connect) return;
            _indices.Add(n - 2); _indices.Add(n); _indices.Add(n - 1);
            _indices.Add(n - 1); _indices.Add(n); _indices.Add(n + 1);
        }

        Vector3 WidthAxis(Vector3 p, Vector3 tangent)
        {
            Vector3 side = Vector3.Cross(tangent, _eye - p);
            return side.sqrMagnitude > 0.00001f ? side.normalized : _right;
        }

        // Variable radius and offset allow spirals, helixes and straight circular sweeps.
        public void Sweep(Vector3 center, Vector3 x, Vector3 y, float radius, float endRadius,
            float angle, float span, Vector3 drift, float width, Color color, float white = 0.55f)
        {
            if (color.a <= 0.008f || width <= 0f) return;
            int segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(span) * 10f), 14, 96);
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float a = angle + span * u;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Vector3 radial = x * c + y * s;
                float r = Mathf.Lerp(radius, endRadius, u);
                Vector3 p = center + radial * r + drift * u;
                Vector3 tangent = drift + radial * (endRadius - radius) + (y * c - x * s) * (span * r);
                float taper = Mathf.Sin(u * Mathf.PI) * (0.48f + u);
                Pair(p, WidthAxis(p, tangent) * (width * taper), color, white, i > 0);
            }
        }

        // A sheet cut along the radial direction. Unlike a billboard stroke its
        // width foreshortens as the camera orbits the spell. UV.y is arc progress.
        public void Current(Vector3 center, Vector3 x, Vector3 y, float start, float end,
            float angle, float span, Vector3 travel, float width, Color tail, Color tip)
        {
            if (width < .002f || tip.a <= .008f) return;
            int segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(span)*12), 18, 80);
            for (int i=0; i<=segments; ++i)
            {
                float u = i/(float)segments;
                float a = angle + span*u;
                Vector3 d = x*Mathf.Cos(a) + y*Mathf.Sin(a);
                float envelope = Mathf.Sin(u*Mathf.PI)*(.42f+1.13f*u);
                float r = Mathf.Lerp(start,end,u);
                Vector3 p = center + d*r + travel*u;
                Pair(p, d*Mathf.Min(width*envelope, r*.85f), Color.Lerp(tail,tip,u), 16+u, i>0);
            }
        }

        public void Trail(Vector3[] points, int count, Vector3 offset, float width, Color tint, float alpha)
        {
            if (count < 2 || alpha <= .01f) return;
            Vector3 last = Vector3.zero;
            int steps = Mathf.Max(2, 16 / (count - 1));
            for (int i=0; i<(count-1)*steps+1; i++)
            {
                int segment = Mathf.Min(i / steps, count-2);
                float t = (float)i / steps - segment;
                var a = points[segment];
                var b = points[segment+1];
                var tanA = .5f * (b - points[Mathf.Max(0,segment-1)]);
                var tanB = .5f * (points[Mathf.Min(count-1,segment+2)] - a);
                Vector3 p = Vector3.Lerp(a,b,t*t*(3-2*t)) + t*(1-t)*((1-t)*tanA-t*tanB) + offset;
                float u = (float)i / ((count-1)*steps);
                tint.a = alpha * Mathf.SmoothStep(.08f,.98f,u);
                var side = WidthAxis(p,i==0 ? b-a : p-last);
                Pair(p,side*(width*Mathf.Sin(Mathf.PI*u)),tint,.88f,i>0);
                last=p;
            }
        }

        public void Shard(Vector3 from, Vector3 to, float width, Color color, float white = 0.75f)
        {
            Vector3 p = Vector3.Lerp(from, to, 0.62f);
            Pair(from, Vector3.zero, color, white, false);
            Pair(p, WidthAxis(p, to - from) * width, color, white, true);
            Pair(to, Vector3.zero, color, white, true);
        }

        // UV.y in [0,1] describes brush strokes. Disjoint two-unit bands
        // let these quads share the same buffers, blend mode and draw call.
        void Stamp(Vector3 p, Vector3 x, Vector3 y, float band, Color color)
        {
            if (color.a < .005f) return;
            Pair(p-y, x, color, band-1, false);
            Pair(p+y, x, color, band+1, true);
        }

        public void Glow(Vector3 p, float radius, Color color) =>
            Stamp(p, _right*radius, _up*radius, 4, color);

        public void Smoke(Vector3 p, float radius, float tilt, Color color)
        {
            Vector3 x = _right*Mathf.Cos(tilt) + _up*Mathf.Sin(tilt);
            Vector3 y = _up*Mathf.Cos(tilt) - _right*Mathf.Sin(tilt);
            Stamp(p, x*radius, y*(radius*.89f), 8, color);
        }

        public void Sigil(Vector3 p, Vector3 x, Vector3 z, float radius, Color color) =>
            Stamp(p, x*radius, z*radius, 12, color);

        public void Danger(Vector3 p, float radius, float progress) =>
            Stamp(p,Vector3.right*radius,Vector3.forward*radius,20,new Color(progress,0,0,1));

        public void Ember(Vector3 p, float radius, float spin, Color color, bool dark)
        {
            Vector3 x = _right * Mathf.Cos(spin) + _up * Mathf.Sin(spin);
            Vector3 y = _up * Mathf.Cos(spin) - _right * Mathf.Sin(spin);
            Stamp(p, x * radius, y * radius, dark ? 28 : 24, color);
        }

        public void Pulse(Vector3 p, float radius, Color color) =>
            Stamp(p, Vector3.right * radius, Vector3.forward * radius, 32, color);

        public void Reflection(Vector3 p, float radius, Color color) =>
            Stamp(p, Vector3.right*radius, Vector3.forward*radius, 36, color);

        public void BlackFlame(Vector3 foot, float height, float width, float lean, Color color)
        {
            var rise = (Vector3.up * height + _right * lean) * .5f;
            Stamp(foot + rise, _right * width, rise, 40, color);
        }

        // Follow a rising helix. The band is angled up so it is visible
        // both at eye level and from the overhead combat camera.
        public void Sand(Vector3 foot, Vector3 x, Vector3 z, float angle, float progress, Color tint)
        {
            for (int i=0; i<=28; ++i)
            {
                float u = i/28f;
                float t = progress*u;
                float a = angle + t*4.45f;
                Vector3 dir = x*Mathf.Cos(a) + z*Mathf.Sin(a);
                Vector3 p = foot + dir*Mathf.Lerp(1.32f,.4f,t) + Vector3.up*(t*1.51f);
                float w = .215f*Mathf.Sin(u*Mathf.PI);
                Pair(p, (Vector3.up-dir*.64f)*w, tint, 44+u, i>0);
            }
        }

        public void Glint(Vector3 p, float size, Color color)
        {
            if (size < 0.002f) return;
            Vector3 x = _right * size;
            Vector3 y = _up * size;
            Pair(p - y, Vector3.zero, color, 1f, false);
            Pair(p - y * 0.19f, x * 0.14f, color, 1f, true);
            Pair(p, x * 0.50f, color, 1f, true);
            Pair(p + y * 0.19f, x * 0.14f, color, 1f, true);
            Pair(p + y, Vector3.zero, color, 1f, true);
            Pair(p - x * 0.72f, Vector3.zero, color, 1f, false);
            Pair(p, y * 0.12f, color, 1f, true);
            Pair(p + x * 0.72f, Vector3.zero, color, 1f, true);
        }

        public void Petal(Vector3 p, float angle, float length, Color color)
        {
            Vector3 y = (_right * Mathf.Sin(angle) + _up * Mathf.Cos(angle)) * length;
            Vector3 x = (_right * Mathf.Cos(angle) - _up * Mathf.Sin(angle)) * length;
            float roll = 0.34f + 0.55f * Mathf.Abs(Mathf.Cos(angle * 1.7f));
            Pair(p - y, Vector3.zero, color, 0.07f, false);
            Pair(p - y * 0.16f, x * roll, color, 0.26f, true);
            Pair(p + y * 0.45f + x * 0.13f, x * roll * 1.18f, color, 0.45f, true);
            Pair(p + y * 0.8f + x * 0.24f, x * roll * 0.86f, color, 0.65f, true);
            Pair(p + y + x * 0.32f, Vector3.zero, color, 0.88f, true);
        }

        public void Bolt(Vector3 start, Vector3 end, float width, Color color, float seed, float clock)
        {
            Vector3 axis = end - start;
            Vector3 side = WidthAxis(start, axis);
            Vector3 bend = Vector3.Cross(axis, side);
            float length = axis.magnitude;
            // Coherent noise keeps forks anchored when the render rate varies.
            Vector3 fork = start;
            for (int i = 0; i <= 12; i++)
            {
                float u = i / 12f;
                float k = seed + i * 9.72f;
                float falloff = Mathf.Sin(u * Mathf.PI);
                float jitter = (Mathf.PerlinNoise(k, clock * 19f) - 0.5f) * 0.52f;
                Vector3 p = start + axis * u + (side * (jitter * length)
                    + bend * (0.08f * Mathf.Sin(k * 1.8f + clock * 14f))) * falloff;
                if (i == 6) fork = p;
                float taper = Mathf.Min(1f, u * 6f) * (1f - u * u);
                Pair(p, side * (width * taper), color, 0.94f, i > 0);
            }
            Shard(fork, fork + axis * 0.26f + side * (length * 0.18f), width * 0.55f, color);
        }
    }
}
