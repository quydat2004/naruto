using NarutoGame.Player;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NarutoGame.NPC
{
    // Pivots are in resident space, with the origin at the hips and +Z facing the work.
    public sealed class VillageResident : MonoBehaviour
    {
        readonly Transform[] _upper = new Transform[2], _lower = new Transform[2], _hand = new Transform[2];
        Transform _body, _head, _eyes, _mouth, _tool, _noodles, _broth, _foot;
        Vector3 _food;
        string _role;
        bool _seated, _slice;
        float _time, _top, _look, _turn, _greet, _interval;
        public int Cycles { get; private set; }

        public void Build(VillageLife shop, string role, float phase, bool slice)
        {
            _role = role;
            _slice = slice;
            _time = phase;
            _seated = role=="Blue" || role=="Rose";
            _top = -transform.localPosition.y;
            _interval = role switch { "Chef"=>6.8f, "Blue"=>5.65f, "Rose"=>7.2f, "Tea"=>5.2f, "Buyer"=>6.2f, _=>4.8f };
            Transform Part(string id) => shop.Part(id, transform, Vector3.zero);
            _body = Part(role+"Body");
            _head = Part(role+"Head");
            _eyes = shop.Part("Eyes",_head,new Vector3(0,.128f,0));
            _mouth = shop.Part("Mouth",_head,new Vector3(0,.057f,.12f));
            for (int i=0;i<2;i++)
            {
                float s = 2*i-1;
                _upper[i] = Part(role+"Sleeve");
                _lower[i] = Part("Forearm");
                _hand[i] = Part("Grip");
                var hip = new Vector3(s*.088f,0,0);
                var knee = _seated ? new Vector3(s*.123f,-.036f,.344f) : new Vector3(s*.11f,-.36f,.062f);
                var ankle = _seated ? new Vector3(s*.132f,-.445f,.227f) : new Vector3(s*.138f,-.724f,s*.055f);
                Link(Part("Thigh"),hip,knee,.403f);
                Link(Part("Shin"),knee,ankle,.38f);
                var foot=Part("Sandal");
                if (i==1) _foot=foot;
                foot.localPosition=ankle;
                foot.localRotation=Quaternion.Euler(_seated ? 11 : 0,s*13,0);
            }
            if (_seated)
            {
                _food = new Vector3(.026f,_top,slice ? .574f : .601f);
                Part("Ramen").localPosition = _food;
                _noodles = Part("Noodles");
                _tool = Part("Chopsticks");
            }
            else
            {
                _tool = Part(role switch { "Chef"=>"Ladle","Tea"=>"Towel",_=>"Apple" });
                if (role=="Chef")
                {
                    Part("Ramen").localPosition = new Vector3(_slice ? .025f : -.195f,_top,.49f);
                    _broth = Part("Broth");
                }
            }
            Animate(0);
        }

        void Update()
        {
            if (Time.deltaTime<=0) return;
            Animate(Time.deltaTime);
        }

        static float Ease(float a, float b, float f) => SmoothStep(0,1,InverseLerp(a,b,f));
        static float Pulse(float f,float a,float b,float c,float d) => Ease(a,b,f)*(1-Ease(c,d,f));

        void Animate(float dt)
        {
            _time += dt;
            Cycles = FloorToInt(_time/_interval);
            float f = Repeat(_time/_interval,1);
            float wave = Sin(_time*2.17f);
            float blink = Abs(Repeat(_time,2.1f+.21f*_interval)-1.25f);
            _eyes.localScale = new Vector3(1,Lerp(.055f,1,Ease(.012f,.085f,blink)),1);
            var player = NinjaPlayerController.Instance;
            bool nearby = false;
            Vector3 local = Vector3.zero;
            if (player && player.ActiveActor)
            {
                local = transform.InverseTransformPoint(player.ActiveActor.position);
                nearby = local.sqrMagnitude < 12.25f && local.z > -.15f;
            }
            if (nearby && _look<=0) _greet = 1f;
            _greet = Max(0,_greet-dt*.85f);
            _look = MoveTowards(_look, nearby ? 1 : 0, dt*2.6f);
            _turn = Lerp(_turn, nearby ? Clamp(Atan2(local.x,local.z)*Rad2Deg,-46,46) : 0,1-Exp(-dt*6));
            float nod = Sin(PI*_greet);
            float bite = _seated ? Pulse(f,.22f,.43f,.58f,.76f) : 0;
            float glance = _seated ? Pulse(f,.72f,.81f,.92f,1) : _look;
            float lean = (_seated ? 12 + 9*bite : 5 + 2*wave) + nod*6;
            float sway = _role=="Tea" ? .078f*Sin(_time*2.7f) : .012f*wave;
            _body.localPosition = new Vector3(sway,.006f*wave,0);
            _body.localRotation = Quaternion.Euler(lean,3*wave,-wave);
            Vector3 At(float x,float y,float z) => _body.localPosition + _body.localRotation * new Vector3(x,y,z);
            _head.localPosition = At(0,.494f,.016f);
            _head.localRotation = Quaternion.Euler(13+3*wave+10*bite+nod*10-13*glance,
                _seated ? (_role=="Blue" ? 28 : -28)*glance : _turn+wave*5, 2*wave);
            float chew = _seated ? Pulse(f,.43f,.49f,.76f,.81f) * (.6f+.4f*Sin(_time*17)) : _greet*Abs(wave);
            _mouth.localScale = new Vector3(1,.09f+.94f*chew,1);
            _head.localPosition += Vector3.down * (.006f*chew);
            Vector3 left,right;
            if (_seated)
            {
                _foot.localRotation = Quaternion.Euler(11+9*Pulse(f,.58f,.67f,.72f,.93f)*Sin(_time*8),13,0);
                float lift = Pulse(f,.17f,.432f,.56f,.74f);
                float swallow = Ease(.426f,.555f,f);
                var broth = _food+Vector3.up*.119f;
                var mouth = _head.localPosition + _head.localRotation*new Vector3(.005f,.052f,.143f);
                var tip = Vector3.Lerp(broth,mouth,lift);
                tip += new Vector3(.023f*Sin(_time*8),0,.025f*Cos(_time*8))*(1-lift);
                tip.y += .036f*Sin(PI*lift);
                var axis = Vector3.Lerp(new Vector3(.52f,.58f,-.73f),new Vector3(.91f,.03f,.37f),lift).normalized;
                _tool.localPosition = tip;
                _tool.localRotation = Quaternion.FromToRotation(Vector3.up,axis);
                right = tip+axis*.159f;
                left = _food+new Vector3(-.139f,.087f,-.071f);
                bool strands = lift>.035f && swallow<.99f;
                if (_noodles.gameObject.activeSelf!=strands) _noodles.gameObject.SetActive(strands);
                if (strands)
                {
                    var end = Vector3.Lerp(broth,tip,swallow);
                    end.x += .012f*Sin(_time*10);
                    Link(_noodles,end,tip,1);
                }
            }
            else if (_role=="Chef")
            {
                // Keep Chef Teuchi's ladle and right forearm cleanly to his RIGHT side (never crossing his nose/eyes!)
                float pour = Pulse(f,.48f,.66f,.76f,.94f);
                float raise = Pulse(f,.40f,.53f,.91f,1);
                float angle = Min(f/.45f,1)*4*PI;
                Vector3 pot = _slice ? new Vector3(.42f,_top+.26f,.46f) : new Vector3(.38f,_top+.24f,.50f);
                pot += new Vector3(.065f*Cos(angle),0,.065f*Sin(angle));
                Vector3 tip = Vector3.Lerp(pot,new Vector3(_slice ? .06f : -.12f,_top+.16f,.48f),pour);
                tip.y += .068f*raise;
                var axis = new Vector3(.52f-.18f*pour,.58f,-.60f).normalized;
                _tool.localPosition = tip;
                float tilt = Pulse(f,.66f,.70f,.75f,.80f);
                _tool.localRotation = Quaternion.FromToRotation(Vector3.up,axis)*Quaternion.Euler(0,0,34*tilt);
                if (_broth.gameObject.activeSelf!=(tilt>.08f)) _broth.gameObject.SetActive(tilt>.08f);
                if (_broth.gameObject.activeSelf)
                {
                    var spout = tip+new Vector3(-.034f,-.025f,0);
                    Link(_broth,spout,new Vector3(spout.x,_top+.109f,spout.z),1);
                    _broth.localScale = new Vector3(tilt,_broth.localScale.y,tilt);
                }
                right = tip+_tool.localRotation*Vector3.up*.24f;
                left = new Vector3(_slice ? -.14f : -.26f,_top+.105f,.42f);
            }
            else if (_role=="Tea")
            {
                float scrub = 1-Pulse(f,.67f,.76f,.92f,1);
                right = new Vector3(.097f+scrub*.21f*Sin(4*PI*f),_top+.052f,.384f+scrub*.086f*Sin(8*PI*f));
                _tool.localPosition = new Vector3(right.x,_top+.015f,right.z);
                _tool.localRotation = Quaternion.Euler(0,16*Sin(4*PI*f),0);
                left = new Vector3(-.235f,_top+.048f,.32f);
            }
            else
            {
                float examine = Pulse(f,.09f,.34f,.66f,.92f);
                float exchange = _role=="Buyer" ? -.06f : .08f;
                _tool.localPosition = Vector3.Lerp(new Vector3(exchange,_top+.148f,.52f),
                    new Vector3(.02f,.386f+.025f*wave,.327f),examine);
                _tool.localRotation = Quaternion.Euler(12*wave,100*Sin(PI*f),0);
                right = _tool.localPosition + new Vector3(.061f,-.04f,-.038f);
                left = Vector3.Lerp(new Vector3(-.22f,.155f,.34f),_tool.localPosition+new Vector3(-.062f,-.036f,-.023f),examine);
            }
            Reach(0,At(-.165f,.378f,0),left);
            Reach(1,At(.165f,.378f,0),right);
        }

        internal static void Link(Transform part,Vector3 from,Vector3 to,float length)
        {
            var d = to-from;
            part.localPosition=from;
            part.localRotation=Quaternion.FromToRotation(Vector3.up,d);
            part.localScale=new Vector3(1,d.magnitude/length,1);
        }

        void Reach(int i, Vector3 shoulder, Vector3 grip)
        {
            // Solve both arm segments in the actor's plane, elbows down and away from the ribs.
            Vector3 delta = grip-shoulder;
            Vector3 pole = Vector3.ProjectOnPlane(new Vector3(i==0 ? -.56f : .56f,-1,-.42f),delta).normalized;
            float bend = Sqrt(Max(.0004f,.28f*.28f-delta.sqrMagnitude*.25f));
            Vector3 elbow = shoulder+delta*.49f+pole*bend;
            Link(_upper[i],shoulder,elbow,.235f);
            Link(_lower[i],elbow,grip,.274f);
            _hand[i].localPosition=grip;
            _hand[i].localRotation=Quaternion.LookRotation((grip-elbow).normalized,Vector3.up);
        }
    }
}
