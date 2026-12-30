using NarutoGame.Characters;
using NarutoGame.Combat;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NarutoGame.VFX
{
    // All marks for one response share the caster's dynamic mesh, including the warning.
    internal sealed class CounterArt
    {
        const float Tau = 2 * PI;
        readonly SkillRibbons _ink = new SkillRibbons();
        static readonly Vector3 Y = Vector3.up;
        Vector3 _side, _forward, _ground;
        Color _color;
        float _time, _fade;
        public int Vertices => _ink.VertexCount;
        public void Clear() => _ink.Clear();
        public void Dispose() => _ink.Dispose();
        Color Tint(float alpha) => new Color(_color.r, _color.g, _color.b, alpha * _fade);
        Vector3 Around(float a) => _side * Cos(a) + _forward * Sin(a);
        void Line(Vector3 a, Vector3 b, float width) => _ink.Shard(a, b, width, Tint(.94f));

        public void Draw(Transform view, CounterTechnique move, Vector3 origin, Vector3 from, Vector3 aim, float age, float flight,
            bool landed, Vector3 contact)
        {
            _ink.Begin(view);
            _time = age;
            _color = move.Tint;
            _fade = SmoothStep(0, 1, age / .12f) * SmoothStep(1, 0, (flight - 1) * move.Travel / .36f);
            // Preserve the committed target for the warning and trajectory.
            // Only a confirmed hit can draw the impact, binding and debris.
            if (flight >= 1 && !landed) { _ink.Clear(); return; }
            float reach = move.WarningRadius(origin, aim);
            _ground = aim - Y * .93f;
            var warning = move.Radial ? origin + Y*.07f : _ground;
            _forward = Vector3.ProjectOnPlane(aim - origin, Y).normalized;
            if (_forward.sqrMagnitude < .01f) _forward = Vector3.forward;
            _side = Vector3.Cross(Y, _forward);
            float t = Clamp01(flight);
            float after = Clamp01((flight - 1) * move.Travel / .36f);
            float spin = age * 12;
            int count = move.Count;
            if (flight < 1)
            {
                _ink.Sweep(warning, _side, _forward, reach, reach, spin, Tau,
                    Vector3.zero, .036f, Tint(.72f));
                _ink.Sweep(warning, _side, _forward, reach, reach, -PI*.5f,
                    Tau * Clamp01(age / HeroSignatureVFX.SealTime), Vector3.zero, .072f, Tint(.92f));
            }
            if (flight < 0)
            {
                // The sign remains clear in the centre. The ring closes at release.
                for (int i = 0; i < 3; i++)
                    _ink.Sweep(from + Y*.06f, _side, Y, .32f, .18f, spin + i*Tau/3,
                        1.85f, Vector3.zero, .024f, Tint(.95f));
                _ink.Sigil(origin + Y*.07f, Around(age), Around(age+PI*.5f), 1.28f, Tint(.76f));
                _ink.Draw();
                return;
            }
            var p = Vector3.Lerp(from, aim, t);
            float radius = .43f + .45f*t + after*.72f;
            if (move.Shape == Pattern.Vanish && t > .18f && t < .87f) { _ink.Draw(); return; }
            if (move.Shape == Pattern.Blast) p += Y * Sin(PI*t) * 1.36f;
            bool groundCast = move.Binds || move.Radial || move.Shape is Pattern.BlackFire or Pattern.Crater or Pattern.Cube;
            var light = groundCast ? warning : Vector3.Lerp(origin+Y*.07f, _ground, t);
            _ink.Reflection(light, move.Radial ? reach : 2.05f+after, Tint(.52f));
            if (!groundCast) _ink.Glow(p, radius*1.21f, Tint(.24f));
            switch (move.Shape)
            {
                case Pattern.Shuriken:
                case Pattern.Sphere:
                case Pattern.Vanish:
                    if (move.Shape == Pattern.Shuriken)
                    {
                        // Bank the disc in flight so its four blades still read in profile.
                        float bank = .76f + .19f*Sin(spin);
                        var axis = _side*Cos(bank) - Y*Sin(bank);
                        var plane = _forward;
                        float length = 1.46f + after;
                        for (int i=0; i<4; i++)
                        {
                            float a = spin*2 + i*PI*.5f;
                            var tip = axis*Cos(a) + plane*Sin(a);
                            _ink.Current(p, axis, plane, .16f, length, a-1.16f, 1.16f,
                                Vector3.zero, .44f, Tint(.54f), Tint(1));
                            _ink.Shard(p, p+tip*length, .116f, Tint(.98f));
                            _ink.Sweep(p, axis, plane, length*.88f, length, a-1.1f, 1.12f,
                                Vector3.zero, .045f, Tint(.88f));
                        }
                    }
                    for (int i=0; i<count; i++)
                        _ink.Sweep(p, _side, Y*Cos(i)+_forward*Sin(i), .07f, radius*(count==7 ? 1 : .63f),
                            spin+i, 5.3f, Vector3.zero, .065f, Tint(.86f));
                    _ink.Glint(p, radius*.68f, Tint(.94f));
                    for (int j=0; j<3; ++j)
                        _ink.Current(p, _side, Y, radius*.6f, radius*.16f,
                            spin+j*Tau/3, 3.85f, (from-p)*.66f, .18f, Tint(.38f), Tint(.97f));
                    break;
                case Pattern.BlackFire:
                    for (int i=0; i<count; i++)
                    {
                        float a = Tau*i/count + .55f*age;
                        var foot = _ground + Around(a)*(.93f-.35f*t+.31f*after);
                        float height = (.49f + 1.58f*t)*(.78f+.26f*Sin(5*i+age*8));
                        _ink.BlackFlame(foot, height, .36f+.12f*t, .21f*Cos(a+age*4), Tint(.98f));
                        float h = Repeat(age*1.47f+i*.39f,1);
                        var spark = foot + Y*(height*.68f+h*.72f) + Around(a+h)*.18f;
                        _ink.Shard(spark,spark+Y*.125f,.03f,Tint(1-h),.18f);
                    }
                    break;
                case Pattern.Flame:
                case Pattern.Lava:
                case Pattern.Blast:
                    var tail = move.Shape == Pattern.Lava ? Y*1.4f : (from-p)*.65f;
                    _ink.Ember(p, radius*1.07f, age*3, Tint(1), false);
                    for (int i=0; i<count; i++)
                    {
                        float a = Tau*i/count + age*2;
                        var outward = _side*Cos(a)+Y*Sin(a);
                        var q = p + outward * radius * .58f;
                        _ink.Current(q, _side, Y, radius*.42f, .06f, a+spin, 3.8f, tail,
                            .31f, Tint(.83f), Tint(.64f));
                        _ink.Ember(q+tail*.35f, radius*.56f, a, Tint(.94f), false);
                    }
                    for (int i=0; i<14; ++i)
                    {
                        float s = Repeat(i*.38f+age*2,1);
                        var q = p + Around(i*2.4f)*radius*(.5f+s) + tail*s + Y*s*s;
                        _ink.Shard(q, q+Y*.24f+tail*.08f, .045f, Tint(1-s));
                    }
                    if (move.Shape==Pattern.Blast && t==1) _ink.Glint(aim, 2.2f*after, Tint(1));
                    if (move.Shape==Pattern.Lava) _ink.Sigil(_ground,_side,_forward,1.38f*t,Tint(.78f));
                    break;
                case Pattern.Push:
                case Pattern.Dome:
                case Pattern.Crater:
                    Vector3 center = move.Shape==Pattern.Crater ? _ground : origin + Y*.14f;
                    float r = Max(.06f, reach*t);
                    _ink.Pulse(center,r,Tint(.91f));
                    for (int i=0; i<count; ++i)
                    {
                        float a = Tau*i/count;
                        if (move.Shape==Pattern.Crater)
                        {
                            Fracture(center, a, r, i, t, after);
                        }
                        else if (move.Shape==Pattern.Dome)
                            _ink.Sweep(center,Around(a+spin),Y, r,r,0,PI,Vector3.zero,.19f,Tint(.78f));
                        else
                            _ink.Sweep(center + Y*(.19f*i),_side,_forward,r,r,spin+a,Tau,Vector3.zero,.068f,Tint(.84f));
                    }
                    if (move.Shape!=Pattern.Crater)
                        _ink.Sweep(center,_side,_forward,r,r+.12f,spin,Tau,Vector3.zero,.095f,Tint(.92f));
                    break;
                case Pattern.Lightning:
                case Pattern.Lariat:
                case Pattern.Jet:
                case Pattern.Flash:
                    for (int i=0;i<count;i++)
                    {
                        var offset = Around(i*Tau/count)*radius;
                        if (move.Shape==Pattern.Jet || move.Shape==Pattern.Flash)
                            Line(from+offset, p+offset*.22f, move.Shape==Pattern.Flash ? .115f : .048f);
                        else
                        {
                            var fork = Vector3.Lerp(from+offset, p+offset*.4f, .61f);
                            _ink.Bolt(from+offset, fork, .084f, Tint(1), i*8+1, age);
                            _ink.Bolt(fork, p+offset*.4f, .095f, Tint(1), i*8+2, age);
                            _ink.Bolt(fork, p+offset*1.15f+Y*Sin(i*3+age*9)*.89f, .042f, Tint(.8f), i+4, age);
                        }
                    }
                    if (move.Shape==Pattern.Lariat) _ink.Sweep(p,_side,Y,.7f,.4f,spin,5,_forward*.5f,.17f,Tint(1));
                    for (int i=0; i<3; ++i)
                    {
                        float a = i*Tau/3 + age*5;
                        _ink.Current(p, _side, Y, radius*.86f, radius*.44f, a, 2.45f,
                            (from-p)*.8f, .18f, Tint(.28f), Tint(.88f));
                    }
                    _ink.Glint(p,.38f,Tint(.94f));
                    break;
                case Pattern.Bind:
                case Pattern.Barrier:
                case Pattern.Wood:
                case Pattern.Tree:
                case Pattern.Chain:
                case Pattern.Sand:
                case Pattern.Thread:
                    Bind(move, from, aim, t);
                    break;
                case Pattern.Mind:
                case Pattern.Vortex:
                    for (int i=0; i<count; ++i)
                        _ink.Current(aim,view.right,view.up,1.91f*t,.04f,i*Tau/count-spin,4.26f,
                            _forward*.55f, .26f, Tint(.28f), Tint(1));
                    if (move.Shape==Pattern.Mind) _ink.Sigil(aim+Y*.4f,view.right,view.up,.45f,Tint(.97f));
                    break;
                case Pattern.Cube:
                    float size = 1.06f * t;
                    for (int i=0;i<4;++i)
                    {
                        Vector3 a = aim+Around(i*PI*.5f)*size, b=aim+Around((i+1)*PI*.5f)*size;
                        Line(a-Y*size, a+Y*size, .04f);
                        Line(a-Y*size, b-Y*size, .04f);
                        Line(a+Y*size, b+Y*size, .04f);
                    }
                    _ink.Glint(aim,1.3f*t,Tint(.91f));
                    break;
                case Pattern.Drill:
                case Pattern.Roll:
                case Pattern.Shark:
                    for (int i=0; i<count; i++)
                        _ink.Current(p, move.Shape==Pattern.Roll ? _forward : _side, Y, .07f, 1.05f,
                            spin+i*Tau/count, 5, (from-p)*.6f, .23f, Tint(.36f),Tint(.99f));
                    if (move.Shape==Pattern.Shark)
                        Line(p-_forward*.6f,p-_forward*.84f+Y*.95f,.30f);
                    break;
                case Pattern.Snake:
                    for (int i=0; i<count; i++)
                    {
                        var start = from;
                        for (int j=1;j<=10;j++)
                        {
                            float u=j*.1f;
                            var end=Vector3.Lerp(from,p,u)+(Y*Sin(10*u+spin+i)+_side*Cos(i*3+9*u))*.36f;
                            if (move.Element==ChakraElement.Lightning) _ink.Bolt(start,end,.035f,Tint(1),j+i,age);
                            else Line(start,end,.073f);
                            start=end;
                        }
                        _ink.Glint(start,.13f,Tint(.97f));
                    }
                    break;
                case Pattern.Palm:
                case Pattern.Slash:
                case Pattern.Kick:
                    for (int i=0;i<count;i++)
                    {
                        var offset = _side * ((i%2==0 ? -1 : 1)*.24f) + Y*(.25f*Sin(i*2));
                        if (move.Shape==Pattern.Palm)
                        {
                            Line(from+offset,p+offset,.12f);
                            _ink.Glow(p+offset,.34f,Tint(.8f));
                        }
                        else _ink.Sweep(p+offset,_side,move.Shape==Pattern.Kick ? _forward : Y, .5f,1.52f,
                            spin+i*Tau/count, 2.9f,_forward*.23f,.145f,Tint(.94f));
                    }
                    break;
                case Pattern.Swarm:
                case Pattern.Ink:
                case Pattern.Paper:
                case Pattern.Blades:
                    for (int i=0;i<count;i++)
                    {
                        float a = Tau*i/count+spin;
                        var q = p+(_side*Cos(a)+Y*Sin(a))*(.24f+1.08f*(1-t)+.23f*Sin(i*7)+after);
                        if (move.Shape==Pattern.Ink)
                            for (int s=-1;s<=1;s+=2)
                                _ink.Shard(q,q+_side*s*.41f+Y*(.31f*Sin(spin*2+i)),.11f,new Color(.02f,.02f,.04f,_fade),.02f);
                        else if (move.Shape==Pattern.Paper) _ink.Petal(q,a,.19f,Tint(1));
                        else if (move.Shape==Pattern.Swarm) _ink.Shard(q,q+Around(a)*.09f,.04f,Tint(1),.02f);
                        else Line(q-_forward*.64f, q+_forward*.13f,.056f);
                    }
                    break;
            }
            if (landed)
            {
                float spread = 1 - (1-after)*(1-after);
                _ink.Glint(contact,.89f*(1-after),Tint(.95f));
                _ground = contact - Y*.93f;
                // Binding techniques contract. Blunt impacts throw a wider spray.
                float size = move.Binds ? Lerp(1.96f,.46f,spread) :
                    Lerp(.32f,move.Pushes ? 3.18f : 2.28f,spread);
                _ink.Pulse(_ground, size, Tint(.84f));
                for (int i=0; i<12; i++)
                {
                    var d = Around(i*2.4f);
                    var q = _ground + d*size*(.68f+.27f*Sin(i*4)) + Y*(.1f+Sin(PI*after)*(.52f+.46f*Cos(i)));
                    if (move.Binds) _ink.Petal(q,spin+i,.11f,Tint(.98f));
                    else _ink.Shard(q, q+d*(.42f+.35f*Sin(i))+Y*.31f, .064f, Tint(.95f));
                }
            }
            _ink.Draw();
        }

        void Fracture(Vector3 center, float angle, float r, int index, float t, float after)
        {
            var dark = new Color(.091f,.036f,.048f,.97f*_fade);
            var last = center;
            float length = r*(.86f+.14f*Sin(index*17));
            for (int k=1; k<=5; ++k)
            {
                float u = k*.2f;
                float a = angle + .17f*Sin(index*9+k*4);
                var next = center + Around(a)*(length*u);
                var span = next-last;
                _ink.Shard(last-span*.17f,next+span*.2f,.142f-.07f*u,dark,0);
                _ink.Shard(last,next,.072f-.044f*u,Tint(.96f),.34f);
                if (k==3) _ink.Shard(next,next+Around(a+.69f)*(.31f*r),.052f,dark,0);
                last = next;
            }
            float loft = Sin(PI*(t*.52f+after*.48f));
            var shard = last + Y*(loft*(.52f+.31f*Cos(index*7))) + Around(angle)*after*.33f;
            var axis = (Y*Cos(index+_time*9)+Around(angle)*Sin(index+_time*9))*.19f;
            _ink.Shard(shard-axis,shard+axis,.17f,new Color(.36f,.22f,.15f,_fade),.04f);
            _ink.Shard(shard,shard+axis,.093f,Tint(.8f),.24f);
            _ink.Smoke(last + Y*.08f, .26f*t, angle, Tint(.46f));
        }

        void Bind(CounterTechnique move, Vector3 from, Vector3 aim, float t)
        {
            for (int i=0;i<move.Count;i++)
            {
                float a = Tau*i/move.Count;
                var basePoint = _ground + Around(a)*.86f;
                var top = basePoint + Y*(2.37f*t);
                switch (move.Shape)
                {
                    case Pattern.Chain:
                    case Pattern.Thread:
                        Vector3 end = Vector3.Lerp(from,aim+Around(a)*.46f,t);
                        Line(from,end,.021f);
                        if (move.Shape==Pattern.Chain)
                            for (int j=0;j<10;j++)
                                _ink.Sweep(Vector3.Lerp(from,end,j*.1f),_forward,j%2==0 ? Y : _side,
                                    .09f,.09f,0,Tau,Vector3.zero,.022f,Tint(.96f));
                        break;
                    case Pattern.Bind:
                        Line(new Vector3(from.x,_ground.y,from.z),basePoint,.062f);
                        Line(basePoint,Vector3.Lerp(basePoint,aim,t),.046f);
                        break;
                    case Pattern.Sand:
                        _ink.Sand(_ground,_side,_forward,a+_time*3,t,Tint(.97f));
                        for (int j=0; j<8; j++)
                        {
                            float u = Repeat(j*.127f+_time*.92f+i*.377f,1);
                            var outDir = Around(a+_time*3+u*4.45f);
                            var grain = _ground + outDir*(1.43f-u*.85f+.19f*Sin(j*5)) + Y*(1.67f*u*t);
                            _ink.Shard(grain,grain+Y*.055f+outDir*.025f,.029f,Tint(.93f),.06f);
                        }
                        break;
                    default:
                        bool barrier = move.Shape==Pattern.Barrier;
                        Line(basePoint,top,barrier ? .035f : .19f);
                        if (barrier || move.Shape==Pattern.Wood)
                            Line(top, top+(Around(a+Tau/move.Count)-Around(a))*.86f,.067f);
                        else _ink.Sweep(top,_side,_forward,.72f,.23f,a,4.1f,-Y*t,.14f,Tint(.96f));
                        break;
                }
            }
        }
    }
}
