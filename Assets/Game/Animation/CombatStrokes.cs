using UnityEngine;
using static UnityEngine.Mathf;

namespace NarutoGame.Animation
{
    public sealed partial class ActionMotion
    {
        static readonly Color Gold = new Color(1f,.61f,.065f);
        static readonly Color Ice = new Color(.075f,.83f,1);
        static readonly Color Deep = new Color(.025f,.23f,.93f);
        static readonly Color Ember = new Color(1,.14f,.024f);
        float _defenseAt = -10;
        Vector3 _contact;
        Quaternion _contactFacing;
        bool _parry;

        static Color Opacity(Color c, float a) { c.a = Clamp01(a); return c; }

        public void PerfectDefense(Vector3 point, bool parry)
        {
            _defenseAt = Time.time;
            _contact = point;
            _contactFacing = transform.rotation;
            _parry = parry;
        }

        void DrawWard()
        {
            var shield = _hero.vfx ? _hero.vfx.GuardPlane : null;
            if (!shield || !shield.gameObject.activeSelf) return;
            Vector3 x = shield.right, y = shield.up;
            float radius = shield.localScale.x*.69f;
            float flash = _perfect ? 1-Smooth((Time.time-_impactAt)/.32f) : 0;
            Color tint = Color.Lerp(Ice,Gold,flash);
            for (int i=0;i<4;i++)
            {
                float a = i*PI*.5f;
                Vector3 d = x*Cos(a)+y*Sin(a);
                _ink.Current(shield.position,x,y,radius,radius*1.05f,a+.09f,1.36f,
                    -shield.forward*.045f,.065f,Opacity(Deep,.28f*_shield),Opacity(tint,_shield));
                _ink.Shard(shield.position+d*radius*.87f,shield.position+d*radius*1.22f,
                    .04f,Opacity(tint,_shield));
            }
        }

        void DefenseWave(float age)
        {
            float u = Clamp01(age/.47f);
            float expand = 1-Pow(1-u,3);
            Vector3 x = _contactFacing*Vector3.right;
            Vector3 y = _parry ? Vector3.up : _contactFacing*Vector3.forward;
            Vector3 axis = _parry ? _contactFacing*Vector3.forward : Vector3.up;
            Vector3 center = _contact + axis*(_parry ? .26f*expand : -.92f);
            float r = .18f + expand*(_parry ? 1.04f : 1.62f);
            float fade = 1-Smooth((u-.18f)/.82f);
            for (int i=0;i<5;i++)
            {
                float a = 2*PI*i/5 + expand*1.58f;
                _ink.Current(center,x,y,r*.75f,r,a,1.21f,axis*.11f,.18f,
                    Opacity(Ember,.39f*fade),Opacity(Gold,fade));
                _ink.Sweep(center,x,y,r*.87f,r*1.11f,a+.18f,1.01f,axis*.18f,
                    .024f,Opacity(Gold,fade),.94f);
                Vector3 p = center + (x*Cos(a)+y*Sin(a))*r + axis*.14f;
                _ink.Glint(p,.155f*fade,Opacity(Gold,fade));
            }
        }

        void StrikeArc(float t, float impact, bool jab, bool kick, bool heavy)
        {
            float age = t-impact;
            float power = Pulse(age,-.10f,-.02f,.018f,.24f);
            if (power<.01f) return;
            Vector3 x = transform.right, z = transform.forward;
            bool counter = heavy && _counter;
            if (kick && heavy)
            {
                // Follow the same angle as the kicking foot, then peel away at contact.
                float sweep = Smooth((age+.107f)/.207f);
                float a = Lerp(1.12f,-.89f,sweep);
                float span = 2.42f*Smooth((age+.1f)/.175f);
                Vector3 axis = x + Vector3.up*(counter ? -.31f : .13f);
                Vector3 center = transform.position + Vector3.up*(counter ? 1.18f : .99f);
                float r = .81f + .54f*Smooth((age+.015f)/.19f);
                _ink.Current(center,z,axis,r*1.4f,r,a+span,-span,Vector3.zero,
                    counter ? .34f : .24f,Opacity(Ember,power*.52f),Opacity(Gold,power));
                _ink.Sweep(center,z,axis,r*1.52f,r+.07f,a+span,-span,Vector3.up*.04f,
                    .049f,Opacity(Gold,power),.95f);
                if (counter)
                    _ink.Current(center,z,x+Vector3.up*.44f,r*1.57f,r,a+span,-span,Vector3.zero,
                        .22f,Opacity(Deep,power*.44f),Opacity(Ice,power));
            }
            else
            {
                Vector3 limb = (kick ? _heel : jab ? _left : _right).position;
                Vector3 stop = transform.TransformPoint(jab ? -.065f : .07f,kick ? 1.14f : jab ? 1.31f : 1.24f,.85f);
                Vector3 p = Vector3.Lerp(limb,stop,Smooth(age/.062f)) + z*Max(0,age)*1.8f;
                float radius = (kick ? .53f : .32f)*(.42f+.91f*Smooth((age+.06f)/.195f));
                Color tip = kick ? Gold : Ice;
                for (int i=0;i<3;i++)
                {
                    float a = i*PI*2/3 + (jab ? -1 : 1)*age*10;
                    _ink.Current(p-z*.26f,x,Vector3.up,radius*.94f,radius,a,1.97f,z*.35f,
                        .088f,Opacity(kick ? Ember : Deep,.21f*power),Opacity(tip,power));
                    Vector3 d = x*Cos(a)+Vector3.up*Sin(a);
                    _ink.Shard(p+d*radius-z*.37f,p+d*radius+z*.17f,.023f,Opacity(tip,power));
                }
            }
        }

        void DashWake(Vector3 end, Vector3 dir, float fade)
        {
            Vector3 axis = end-_points[0];
            float size = Mathf.Min(1,axis.magnitude)*fade;
            if (size<.02f) return;
            Vector3 x = Vector3.Cross(Vector3.up,dir).normalized;
            for (int i=0;i<3;i++)
            {
                float a = 2*PI*i/3-Time.time*8;
                _ink.Current(_points[0],x,Vector3.up,.66f,.23f,a,1.66f,axis,.13f*size,
                    Opacity(Deep,.23f*size),Opacity(Ice,.89f*size));
                var offset = x*Cos(a)*.39f+Vector3.up*Sin(a)*.39f;
                _ink.Trail(_points,_count,offset,.023f,Ice,.7f*size);
            }
        }
    }
}
