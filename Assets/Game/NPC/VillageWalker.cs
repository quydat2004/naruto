using NarutoGame.Combat;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NarutoGame.NPC
{
    // A closed course with straight sidewalks and semicircular turns. Parameter
    // is travelled distance, so turn speed and foot cadence agree with the route.
    public sealed class VillageWalker : MonoBehaviour
    {
        const float Radius=.59f, Stride=1.14f;
        readonly Transform[] _arm=new Transform[2],_sleeve=new Transform[2],_hand=new Transform[2],
                             _leg=new Transform[2],_shin=new Transform[2],_foot=new Transform[2];
        Transform _torso,_head,_eyes,_mouth,_rig;
        Vector3 _origin,_along,_side;
        float _span,_speed,_distance,_clock,_turn,_greet,_yield,_scale,_nextPose;
        bool _watch, _steppingAside;
        float _pace = 1;
        internal bool SteppingAside => _steppingAside;
        float[] _heights;
        public float Walked {get; private set;}
        internal bool Greeting => _watch && _greet>.06f;
        internal Vector3 Eyes => _eyes.position;

        public static void Populate(VillageLife life)
        {
            string[] roles={"Rose","Vendor","Buyer","Blue","Tea"};
            int serial=0;
            void Route(Vector3 p,Vector3 d,float length,float t,bool slope)
            {
                var go=new GameObject("Pedestrian "+serial);
                go.transform.SetParent(life.transform,false);
                var w=go.AddComponent<VillageWalker>();
                w._origin=p;
                w._along=d;
                w._side=Vector3.Cross(Vector3.up,d);
                w._span=length;
                w._distance=t*length;
                w._speed=.96f+.085f*(serial%5);
                w._scale=1.01f+.038f*(serial%4);
                w._clock=serial*.825f;
                if(slope)
                {
                    w._heights=new float[CeilToInt(length)+1];
                    for(int i=0;i<w._heights.Length;i++)
                    {
                        var q=p+d*i;
                        w._heights[i]=VerticalSliceSpawnAligner.SampleKonohaFloorY(q.x,q.z,1.5f);
                    }
                }
                w.Build(life,roles[serial++%roles.Length]);
                w.Move(0,Vector3.positiveInfinity);
            }
            for(int s=-1;s<=1;s+=2)
            {
                Route(new Vector3(s*2.96f,0,-134),Vector3.forward,31,s<0?.34f:1.14f,true);
                Route(new Vector3(s*2.84f,0,-91),Vector3.forward,29,s<0?.67f:1.2f,true);
                Route(new Vector3(s*2.72f,0,-32),Vector3.forward,23,s<0?1.62f:.28f,true);
            }
            foreach(var v in ShinobiWorldRegionManager.Villages)
            {
                if(v.id=="Konoha")continue;
                for(int s=-1;s<=1;s+=2)
                {
                    var a=new Vector3(v.centerXZ.x,v.fastTravelPos.y-.15f,v.centerXZ.y+s*3.3f);
                    float sign=Sign(v.fastTravelPos.x-v.centerXZ.x);
                    Route(a+Vector3.right*(sign*11),Vector3.right*sign,40,s<0?.38f:1.27f,false);
                }
            }
        }
        void Build(VillageLife life,string role)
        {
            _rig=new GameObject("Gait").transform;
            _rig.SetParent(transform,false);
            _rig.localScale=Vector3.one*_scale;
            life.GetComponent<VillageGardens>().Contact(_rig,.48f,.64f);
            Transform Part(string id) => life.Part(id,_rig,Vector3.zero);
            _torso=Part(role+"Body");
            _head=Part(role+"Head");
            _eyes=life.Part("Eyes",_head,new Vector3(0,.128f,0));
            _mouth=life.Part("Mouth",_head,new Vector3(0,.057f,.12f));
            for(int i=0;i<2;i++)
            {
                _arm[i]=Part("Forearm");
                _sleeve[i]=Part(role+"Sleeve");
                _hand[i]=Part("Grip");
                _leg[i]=Part("Thigh");
                _shin[i]=Part("Shin");
                _foot[i]=Part("Sandal");
            }
            _rig.gameObject.SetActive(false);
        }
        void Update()
        {
            if(Time.deltaTime<=0)return;
            var pc=NinjaPlayerController.Instance;
            if(pc && pc.ActiveActor)Move(Time.deltaTime,pc.ActiveActor.position);
        }
        Vector3 OnRoute(float distance, out Vector3 forward)
        {
            float arc=PI*Radius;
            distance=Repeat(distance,2*(_span+arc));
            bool back=distance>=_span+arc;
            float t=back?distance-_span-arc:distance;
            float angle=Max(0,t-_span)/Radius;
            float x=Min(t,_span)+Sin(angle)*Radius;
            if(back)x=_span-x;
            forward=(_along*Cos(angle)+_side*Sin(angle))*(back?-1:1);
            Vector3 p=_origin+_along*x+_side*(Cos(angle)*Radius*(back?1:-1));
            if(_heights!=null)
            {
                int k=Clamp(FloorToInt(x),0,_heights.Length-2);
                p.y=Lerp(_heights[k],_heights[k+1],x-k);
            }
            return p;
        }

        // Retreat along the pavement, including around its end turns. Looking
        // ahead avoids sending a pedestrian into the fight on the return lane.
        float SafeStep(Vector3 focus, float dt)
        {
            const float clearance=6.4f;
            var current=OnRoute(_distance,out _);
            var ahead=OnRoute(_distance+1,out _);
            if ((current-focus).sqrMagnitude >= clearance*clearance)
                return (ahead-focus).sqrMagnitude < clearance*clearance ? 0 : dt*_speed;
            for (int i=1;i<=16;i++)
            {
                if ((OnRoute(_distance+i,out _)-focus).sqrMagnitude >= clearance*clearance)
                    return 2.8f*dt;
                if ((OnRoute(_distance-i,out _)-focus).sqrMagnitude >= clearance*clearance)
                    return -2.8f*dt;
            }
            return 0;
        }

        void Move(float dt,Vector3 hero)
        {
            _clock+=dt;
            float step=dt*_speed;
            var hud=VerticalSliceAnimeHUD.Instance;
            var rival=hud ? hud.SparringOpponent : null;
            bool fighting=(rival && rival.IsAlive) || (CombatController.Instance && CombatController.Instance.IsInCombat);
            Vector3 focus=rival && rival.IsAlive && (rival.transform.position-hero).sqrMagnitude < 100 ? (rival.transform.position+hero)*.5f : hero;
            bool previous=_steppingAside;
            _steppingAside=fighting && (focus-OnRoute(_distance,out _)).sqrMagnitude < 81;
            if (_steppingAside) step=SafeStep(focus,dt);
            _pace=MoveTowards(_pace,step==0 ? 0 : 1,dt*6);
            Walked+=Abs(step);
            _distance=Repeat(_distance+step,2*(_span+PI*Radius));
            Vector3 p=OnRoute(_distance,out var forward);
            float dsq=(hero-p).sqrMagnitude;
            bool show=dsq<(_rig.gameObject.activeSelf?2025:1764);
            if(!show)
            {
                if(_rig.gameObject.activeSelf)_rig.gameObject.SetActive(false);
                return;
            }
            if(!_rig.gameObject.activeSelf){_rig.gameObject.SetActive(true);_nextPose=0;}
            var right=Vector3.Cross(Vector3.up,forward);
            float avoid=dsq<3.6f?Sign(Vector3.Dot(p-hero,right))*Clamp01((1.9f-Sqrt(dsq))*1.23f):0;
            _yield=MoveTowards(_yield,avoid,dt*2.9f);
            Vector3 heading=step<0 ? -forward : forward;
            if (_steppingAside && step==0) heading=Vector3.ProjectOnPlane(focus-p,Vector3.up).normalized;
            Quaternion facing=Quaternion.LookRotation(heading);
            if (dt>0 && (_steppingAside || previous || Vector3.Dot(heading,transform.forward)<.99f))
                facing=Quaternion.RotateTowards(transform.rotation,facing,dt*460);
            transform.SetPositionAndRotation(p+right*(_yield*.88f),facing);
            if(_clock<_nextPose)return;
            _nextPose=_clock+(dsq>400?.082f:0);
            Vector3 local=transform.InverseTransformPoint(hero);
            bool watch=!fighting && dsq<18 && local.z>-.4f;
            if (fighting) _greet=0;
            if(watch && !_watch && _greet<=0)_greet=1;
            _watch=watch;
            _turn=Lerp(_turn,watch?Clamp(Atan2(local.x,local.z)*Rad2Deg,-52,52):0,1-Exp(-dt*5));
            _greet=Max(0,_greet-dt*.76f);
            Pose();
        }
        void Pose()
        {
            float cycle=Walked/(_scale*Stride);
            float sway=Sin(2*PI*cycle)*_pace, breath=Sin(_clock*2.8f), greet=Sin(PI*_greet);
            var hip=new Vector3(.023f*sway,.766f-.022f*Cos(4*PI*cycle),0);
            _torso.localPosition=hip+Vector3.up*(.005f*breath);
            _torso.localRotation=Quaternion.Euler(2.5f+greet*5.5f,8*Cos(2*PI*cycle)*_pace,sway*2.2f);
            _head.localPosition=_torso.localPosition+_torso.localRotation*new Vector3(0,.494f,.014f);
            _head.localRotation=Quaternion.Euler(2+breath+greet*10,_turn+sway*3,-sway*2);
            float blink=SmoothStep(.07f,1,Abs(Repeat(_clock,3.71f)-.8f)*12);
            _eyes.localScale=new Vector3(1,blink,1);
            _mouth.localScale=new Vector3(1,.1f+greet*Abs(Sin(_clock*12)),1);
            for(int i=0;i<2;i++)
            {
                float s=i*2-1,f=Repeat(cycle+i*.5f,1);
                float swing=Max(0,2*f-1);
                float lift=Sin(PI*swing)*_pace;
                float z=_pace*Stride*(f<.5f?.25f-f:SmoothStep(-.25f,.25f,swing));
                var ankle=new Vector3(s*.11f,.069f+lift*.115f,z);
                var start=hip+Vector3.right*(s*.088f);
                var delta=ankle-start;
                var pole=Vector3.ProjectOnPlane(Vector3.forward,delta).normalized;
                var knee=start+.51f*delta+pole*Sqrt(Max(.0001f,.387f*.387f-.25f*delta.sqrMagnitude));
                VillageResident.Link(_leg[i],start,knee,.403f);
                VillageResident.Link(_shin[i],knee,ankle,.38f);
                _foot[i].localPosition=ankle;
                _foot[i].localRotation=Quaternion.Euler(18*lift*Cos(PI*swing),s*5,0);
                var shoulder=_torso.localPosition+_torso.localRotation*new Vector3(.158f*s,.384f,0);
                float wave=i==1?greet:0;
                float armSwing=Cos(2*PI*cycle+i*PI)*_pace;
                var elbow=shoulder+new Vector3(s*(.052f+.14f*wave),-.238f+wave*.17f,-.055f+armSwing*.14f);
                var hand=elbow+Vector3.Lerp(new Vector3(s*.008f,-.244f,.108f+armSwing*.18f),
                    new Vector3(.05f+.085f*Sin(_clock*16),.219f,.12f),wave);
                VillageResident.Link(_sleeve[i],shoulder,elbow,.235f);
                VillageResident.Link(_arm[i],elbow,hand,.274f);
                _hand[i].localPosition=hand;
                _hand[i].localRotation=Quaternion.LookRotation(hand-elbow);
            }
        }
    }
}
