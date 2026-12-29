using NarutoGame.Characters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NarutoGame.VFX
{
    internal sealed class SkillArt
    {
        const float Turn = 2f * PI;
        readonly SkillRibbons _ink = new SkillRibbons();
        HeroSignatureType _kind;
        bool _ultimate, _player;
        Vector3 _base, _x, _z, _hand, _right, _up, _releaseHand;
        float _time, _after, _charge, _power;
        Color _accent;
        public Color Tint { get; private set; }
        public int VertexCount => _ink.VertexCount;
        public void Dispose() => _ink.Dispose();
        public void Clear() => _ink.Clear();

        public void Start(HeroSignatureType kind, bool ultimate)
        {
            _kind = kind;
            _ultimate = ultimate;
            _ink.Clear();
            (Tint, _accent) = (kind, ultimate) switch
            {
                (HeroSignatureType.NarutoRasenganClone, false) => (new Color(0.03f, 0.76f, 1f), new Color(0.025f, 0.20f, 0.92f)),
                (HeroSignatureType.NarutoRasenganClone, true)  => (new Color(1f, 0.68f, 0.08f), new Color(1f, 0.19f, 0.015f)),
                (HeroSignatureType.SasukeChidori, false)       => (new Color(0.32f, 0.62f, 1f), new Color(0.38f, 0.07f, 1f)),
                (HeroSignatureType.SasukeChidori, true)        => (new Color(0.68f, 0.38f, 1f), new Color(0.19f, 0.035f, 0.72f)),
                (HeroSignatureType.SakuraCherryBlossomHeal, false) => (new Color(1f, 0.28f, 0.52f), new Color(1f, 0.60f, 0.16f)),
                (HeroSignatureType.SakuraCherryBlossomHeal, true)  => (new Color(0.07f, 1f, 0.62f), new Color(0.02f, 0.54f, 0.51f)),
                (HeroSignatureType.KakashiRaikiriKamui, false) => (new Color(0.12f, 1f, 1f), new Color(0.02f, 0.36f, 0.95f)),
                _ => (new Color(1f, 0.13f, 0.29f), new Color(0.31f, 0.05f, 0.62f))
            };
        }

        static float Ease(float t) => SmoothStep(0, 1, Clamp01(t));
        static float Out(float t) => 1f - Pow(1f - Clamp01(t), 3);
        Vector3 Radial(float angle) => _x * Cos(angle) + _z * Sin(angle);
        Color Fade(Color c, float a) { c.a = Clamp01(a) * _power; return c; }

        public void Draw(Transform view, Vector3 origin, Quaternion facing, Vector3 palm,
                         float time, float strike, bool player, float seal, Vector3[] summonPoints = null)
        {
            _ink.Begin(view);
            _right = view.right;
            _up = view.up;
            _base = origin + Vector3.up * 0.085f;
            _x = facing * Vector3.right;
            _z = facing * Vector3.forward;
            bool wind = _kind == HeroSignatureType.NarutoRasenganClone && !_ultimate;
            _hand = palm + _z * (wind ? 0.14f : 0.08f) + Vector3.up * (wind ? .048f : 0f);
            if (time - strike < 0.18f) _releaseHand = _hand;
            _player = player;
            _time = time;
            _after = time - strike;
            _charge = Clamp01(time / strike);
            _power = (player ? 1f : 0.62f) * Ease(time / 0.08f)
                   * (1f - Ease(_after / (_ultimate ? 1.26f : 0.78f)));
            if (_power < 0.005f) return;
            if (_after < 0.12f) Gather(seal);
            if (_after >= 0f)
            {
                switch (_kind)
                {
                    case HeroSignatureType.NarutoRasenganClone:
                        if (_ultimate) Seal(summonPoints); else Wind();
                        break;
                    case HeroSignatureType.SasukeChidori:
                        Lightning(false);
                        break;
                    case HeroSignatureType.SakuraCherryBlossomHeal:
                        Blossom();
                        break;
                    case HeroSignatureType.KakashiRaikiriKamui:
                        if (_ultimate) Vortex(); else Lightning(true);
                        break;
                }
            }
            _ink.Draw();
        }

        void Gather(float seal)
        {
            // Keep the fingers readable until the burst takes over.
            float fade = (1f - Ease(_after / 0.12f)) * (1f - .88f * seal * Ease(-_after / .04f));
            bool wind = _kind == HeroSignatureType.NarutoRasenganClone && !_ultimate;
            bool electric = _kind == HeroSignatureType.SasukeChidori ||
                            (_kind == HeroSignatureType.KakashiRaikiriKamui && !_ultimate);
            float reach = Lerp(0.91f, 0.30f, Ease(_charge));
            _ink.Glow(_hand, .22f+.52f*_charge, Fade(Tint, fade*.54f));
            if (wind && _player)
            {
                for (int i=0; i<4; ++i)
                {
                    float a = Turn*i/4 - _time*8;
                    Vector3 radial = Radial(a);
                    float r = .46f+.58f*(1-_charge);
                    _ink.Sweep(_hand,radial,Vector3.up,r,.098f,a*.5f,3.36f,-_z*.04f,
                        .046f,Fade(i%2==0 ? _accent : Tint,.78f*fade),.77f);
                }
            }
            for (int i = 0; i < 3; ++i)
            {
                float a = Turn * i / 3f + _time * 9f;
                Vector3 y = Vector3.Slerp(_z, Vector3.up, 0.25f + i * 0.30f);
                _ink.Sweep(_hand, _x, y, reach, wind ? .24f : .08f, a, 3.9f, Vector3.zero,
                    wind ? .049f : .085f, Fade(i == 0 ? _accent : Tint, fade), 0.72f);
                if (wind)
                    _ink.Sweep(_hand, _right, _up, .23f, .39f, -a, -2.6f, Vector3.zero,
                        .026f, Fade(Tint, fade * _charge), .86f);
                if (electric)
                    _ink.Bolt(_hand, _hand + Radial(a) * (0.42f + _charge * 0.32f) + Vector3.up * (i - 1) * 0.36f,
                        0.054f, Fade(Tint, fade), 8 + i, _time);
            }
            _ink.Glint(_hand, (wind ? .105f : .13f + _charge * .31f) * fade, Fade(Tint, fade));
            if (!_player) return;
            for (int i = 0; i < 12; i++)
            {
                float u = Repeat(i * 0.383f + _charge * 1.25f, 1f);
                float a = i * 2.4f + u * 1.8f;
                Vector3 p = _hand + (Radial(a) + Vector3.up * (0.65f * Sin(i * 1.7f))) * (1.45f * (1 - u));
                _ink.Shard(p, Vector3.Lerp(p, _hand, 0.27f), 0.04f, Fade(Tint, Sin(PI * u) * fade));
            }
        }

        void Ring(Vector3 center, float radius, float width, float angle, int count, Color c)
        {
            for (int i = 0; i < count; i++)
                _ink.Sweep(center, _x, _z, radius, radius * 1.012f, angle + Turn * i / count,
                    Turn * 0.96f / count, Vector3.zero, width, c);
        }

        void Wind()
        {
            float u = Out(_after / 0.72f);
            Vector3 hit = _base + _z * 1.35f + Vector3.up * 1.03f;
            if (_player)
            {
                // Travelling pressure fronts stay perpendicular to the strike.
                float flare = 1-Ease(_after/.36f);
                _ink.Glow(_hand, .87f, Fade(Tint,.74f*flare));
                for(int k=0; k<2; ++k)
                {
                    float t = (_after-.079f*k)/.49f;
                    if (t<0 || t>1) continue;
                    float r = .24f+Out(t)*(.91f-.16f*k);
                    Vector3 p = hit + _z*(.16f+1.63f*t);
                    for(int j=0; j<3; ++j)
                    {
                        float a = j*Turn/3 + k*1.24f - t*3.5f;
                        _ink.Sweep(p,_x,Vector3.up,r*.93f,r,a,1.95f,_z*.12f,
                            .119f*(1-t),Fade(Tint,1-t*t),.94f);
                        Vector3 d = _x*Cos(a) + Vector3.up*Sin(a);
                        _ink.Shard(p+d*(r*.84f)-_z*.57f,p+d*r+_z*.66f,.057f,Fade(Tint,1-t));
                    }
                }
                for (int i=0; i<10; ++i)
                {
                    float t = Clamp01((_after-i*.007f)/.58f);
                    Vector3 d = Radial(i*2.4f + .36f*t);
                    Vector3 p = _base + _z*1.15f + d*(.4f+2.33f*Out(t));
                    _ink.Smoke(p+Vector3.up*(t*.22f),.27f*Sin(PI*t),.38f*Sin(i),
                        Fade(new Color(.64f,.91f,1f),.54f*(1-t)));
                }
            }
            // Short leading blade and fine trailing stream separate as pressure falls.
            for (int i = 0; i < 3; i++)
            {
                float a = Turn * i / 3f + u * 3.8f;
                Vector3 localY = Vector3.Slerp(Vector3.up, _z, i * 0.09f);
                _ink.Sweep(hit - _z * 0.42f, _x, localY, 0.16f, 0.49f + 1.25f * u,
                    a, 2.82f, _z * (0.92f + 1.35f * u), 0.146f * (1f - u * 0.55f),
                    Fade(i % 2 == 0 ? Tint : _accent, 0.94f), i % 2 == 0 ? 0.82f : 0.12f);
                if (_player)
                    _ink.Sweep(hit - _z * .28f, _x, localY, .22f, .58f + 1.48f*u,
                        a+.27f, 2.51f, _z*(.86f+1.34f*u), .028f, Fade(Tint, .76f), .87f);
            }
            Ring(_base + _z * 1.15f, 0.46f + 2.45f * u, 0.095f, -u * 4f, 3, Fade(Tint, 0.9f));
            if (_player)
            {
                for (int i=0; i<16; i++)
                {
                    float t = Clamp01((_after - .009f*i) / .5f);
                    float a = i*2.4f + t*1.2f;
                    Vector3 p = hit + Radial(a)*(.35f + t*1.78f) + Vector3.up*(t*1.3f*Sin(i*4.1f));
                    _ink.Glint(p, .09f*Sin(PI*t), Fade(Tint, 1-t));
                }
            }
            Burst(hit, 2.6f, u);
        }

        void Seal(Vector3[] summonPoints)
        {
            float u = Out(_after / 0.86f);
            float radius = 0.58f + u * 2.36f;
            Ring(_base, radius, 0.14f, u * 2f, 3, Fade(Tint, 1f));
            Ring(_base, radius * 0.86f, 0.055f, -u * 3f, 6, Fade(_accent, 1f));
            // Three plumes open over the summoning marks, one for each clone.
            for (int i = 0; i < 3; ++i)
            {
                Vector3 center = _base + _x * (i == 1 ? .15f : (i - 1) * 1.65f) + _z * (i == 1 ? -1.15f : 0.45f);
                if (summonPoints != null)
                    center = summonPoints[i == 0 ? 0 : 3-i] + Vector3.up*.063f;
                float life = 1f - Ease((_after-.32f)/.53f);
                if (_player && life > .01f)
                {
                    float r = .33f + .32f*u;
                    float spin = .51f*i + u*1.38f;
                    _ink.Sigil(center,Radial(spin),Radial(spin+PI*.5f),r*1.32f,Fade(Tint,life));
                    _ink.Glow(center+Vector3.up*.76f,1.31f,Fade(Tint,.8f*(1-u)));
                    for (int k=0; k<10; ++k)
                    {
                        float t = (_after-.011f*(k%5)) / (.48f+.18f*Abs(Sin(k)));
                        if (t<=0 || t>=1) continue;
                        float a = k*2.4f + i + t*.96f;
                        float lift = .16f + (k%3)*.25f + t*(.43f+.39f*Sin(k*3.74f));
                        Vector3 p = center + Radial(a)*(.13f+Out(t)*.70f) + Vector3.up*lift;
                        float size = (.32f+.14f*Cos(k*4f))*(.57f+Out(t*2)*.66f)*(1-.48f*t);
                        _ink.Smoke(p,size,.44f*Sin(a)+.23f*t,
                            Fade(new Color(1f,.96f,.83f),.91f*(1-Ease((t-.13f)/.87f))));
                    }
                    for (int j=0; j<6; j++)
                    {
                        float a = j*Turn/6 + .48f*_time;
                        Vector3 dir = Radial(a);
                        _ink.Shard(center + dir*r*.66f, center + dir*r*1.22f,
                            .054f, Fade(_accent, life), .48f);
                        Vector3 spark = center + dir*(r+.12f*Sin(j)) +
                            Vector3.up*(_after*(1.5f+.76f*Cos(4*j)));
                        _ink.Glint(spark, .097f*life, Fade(Tint, life));
                        _ink.Petal(spark + dir*(_after*.55f), a+_time*6, .091f*life, Fade(_accent,life));
                    }
                }
                _ink.Sweep(center, _x, _z, 0.2f + u * 0.55f, 0.52f + u * 0.5f,
                    u * 4f + i, 5.9f, Vector3.up * (0.65f + u * 1.58f),
                    0.096f, Fade(i == 1 ? _accent : Tint, 0.94f));
            }
            for (int i = 0; i < 18; i++)
            {
                Vector3 d = Radial(Turn * i / 18f + _after);
                Vector3 p = _base + d * radius;
                _ink.Shard(p - d * 0.16f, p + d * 0.16f, 0.08f, Fade(Tint, 1f));
                if (i % 3 == 0) _ink.Glint(p + Vector3.up * (_after * 1.3f), 0.17f, Fade(Tint, 1f));
            }
            Burst(_base + Vector3.up * 0.68f, 3.55f, u);
        }

        void Lightning(bool blade)
        {
            float u = Out(_after / (_ultimate ? 0.84f : 0.48f));
            float fade = 1f - Ease((_after - 0.12f) / (_ultimate ? 0.82f : 0.40f));
            if (_ultimate)
            {
                // Radial discharge with a staggered crown of descending forks.
                for (int i = 0; i < 9; ++i)
                {
                    Vector3 dir = Radial(Turn * i / 9f);
                    Vector3 foot = _base + dir * (0.4f + u * 2.9f);
                    _ink.Bolt(_base + Vector3.up * 0.66f, foot, 0.078f, Fade(Tint, fade), i, _time);
                    float pulse = 0.55f + 0.45f * Sin(_time * 17f + i * 2.1f);
                    _ink.Bolt(foot + Vector3.up * (1.1f + 1.6f * pulse) - dir * 0.44f,
                        foot, 0.085f, Fade(i % 2 == 0 ? _accent : Tint, fade * (0.52f + 0.48f * pulse)), 20 + i, _time);
                    _ink.Glint(foot, 0.31f * fade, Fade(Tint, fade));
                }
                Ring(_base, 0.4f + u * 2.9f, 0.15f, -_time, 5, Fade(_accent, fade));
            }
            else
            {
                Vector3 start = _releaseHand;
                Vector3 tip = start + _z * (0.42f + u * (blade ? 2.3f : 1.1f)) + Vector3.up * (blade ? 0.38f : 0.1f);
                _ink.Shard(start - _z * 0.12f, tip, blade ? 0.24f : 0.16f, Fade(Tint, fade), 1f);
                if (blade)
                {
                    for (int i = 0; i < 2; i++)
                        _ink.Sweep(start, _x, Vector3.up, 0.36f, 0.02f, i * PI + 8f * _time,
                            5.2f, tip - start, 0.083f, Fade(_accent, fade));
                }
                for (int i = 0; i < 8; ++i)
                {
                    float a = i * Turn / 8f + _time * 1.6f;
                    Vector3 dir = _x * Cos(a) + Vector3.up * Sin(a);
                    Vector3 to = blade ? Vector3.Lerp(start, tip, 0.65f + 0.35f * Sin(2f * i)) + dir * 0.74f
                                       : start + _z * (0.8f + Sin(i)) + dir * (0.48f + u * 0.95f);
                    _ink.Bolt(start, to, 0.087f, Fade(i % 2 == 0 ? Tint : _accent, fade), i, _time);
                }
                _ink.Glint(start, 0.61f * fade, Fade(Tint, fade));
                Burst(start + _z * 0.63f, 2.46f, u);
            }
        }

        void Blossom()
        {
            float u = Out(_after / (_ultimate ? 0.86f : 0.43f));
            Vector3 root = _base + _z * (_ultimate ? 0 : 0.84f);
            float r = 0.22f + u * 2.16f;
            Ring(root, r, 0.09f, _after, 4, Fade(_accent, 1f));
            if (_ultimate)
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = Turn * i / 8f + _after * 0.48f;
                    Vector3 d = Radial(a);
                    Vector3 tangent = Radial(a + PI * 0.5f);
                    _ink.Sweep(root + d * r * 0.54f, tangent * 0.32f, d, r * 0.52f, r * 0.52f,
                        -PI / 2f, Turn, Vector3.up * 0.04f, 0.066f, Fade(Tint, 1f));
                    Vector3 p = root + d * r * 0.78f + Vector3.up * (_after * (1.24f + 0.6f * Sin(i * 1.7f)));
                    _ink.Glint(p, 0.13f + 0.07f * Sin(i + _time * 7f), Fade(Tint, 0.96f));
                }
            }
            else
            {
                for (int i = 0; i < 10; i++)
                {
                    Vector3 dir = Radial(i * Turn / 10f);
                    _ink.Shard(root + dir * (0.35f + u * 0.65f), root + dir * r +
                        Vector3.up * (0.24f + 1.33f * Abs(Sin(i * 4.2f))) * (1 - u * 0.68f),
                        0.23f, Fade(i % 2 == 0 ? Tint : _accent, 0.92f));
                }
            }
            for (int i = 0; i < 22; i++)
            {
                float a = i * 2.4f + _after * 1.7f;
                float h = _ultimate ? _after * (1.25f + 0.85f * Cos(i)) : _after * (6.4f - 8.5f * _after);
                Vector3 p = root + Radial(a) * (r * (0.73f + 0.33f * Sin(i * 5.7f))) + Vector3.up * Max(0.04f, h);
                _ink.Petal(p, a * 2f, 0.076f + 0.035f * Sin(i * 4.5f), Fade(new Color(1f, 0.24f, 0.51f), 0.89f));
            }
        }

        void Vortex()
        {
            Vector3 center = _base + _z * 2.15f + Vector3.up * 1.195f;
            float u = Ease(_after / 1.12f);
            float r = (1f - u) * (1.14f + 0.18f * Sin(_after * 8f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * Turn / 6f - _after * 4.3f;
                Color col = i % 2 == 0 ? new Color(0.065f, 0.008f, 0.16f) : Tint;
                _ink.Sweep(center, _right, _up, r, 0.05f, a, 3.9f, Vector3.zero,
                    (i % 2 == 0 ? 0.26f : 0.098f) * (1f - u), Fade(col, 1f), 0.08f);
            }
            for (int i = 0; i < 18; ++i)
            {
                float a = 2.4f * i - _after * 2.3f;
                Vector3 d = _right * Cos(a) + _up * Sin(a);
                Vector3 p = center + d * (r * (0.65f + Repeat(i * 0.38f - _after, 1f)));
                _ink.Shard(p, Vector3.Lerp(p, center, 0.18f), 0.067f, Fade(_accent, 0.88f));
            }
        }

        void Burst(Vector3 point, float length, float u)
        {
            int count = _player ? 21 : 10;
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.4f;
                Vector3 d = _right * Cos(a) + _up * Sin(a) + _z * Sin(i * 5.4f) * 0.45f;
                Vector3 p = point + d * length * (0.47f + 0.49f * Abs(Sin(i * 8f))) * u;
                if (i % 4 == 0) _ink.Glint(p, 0.16f * (1f - u * 0.55f), Fade(Tint, 0.9f));
                else _ink.Shard(Vector3.Lerp(point, p, u * 0.8f), p, 0.092f * (1f - u * 0.6f),
                    Fade(i % 3 == 0 ? _accent : Tint, 1f - Ease(u * 0.93f)));
            }
        }
    }
}
