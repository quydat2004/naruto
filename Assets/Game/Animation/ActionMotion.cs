using NarutoGame.Characters;
using NarutoGame.Player;
using NarutoGame.VFX;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NarutoGame.Animation
{
    // Layered after terrain IK. Authored hips and shoulders drive the action.
    // Correct reach after humanoid retargeting, then sample the solved limb for the brush stroke.
    [DefaultExecutionOrder(48)]
    public sealed partial class ActionMotion : MonoBehaviour
    {
        Animator _anim;
        NarutoHeroController _hero;
        ShinobiAnimationRigController _rig;
        Transform _left, _right, _heel, _support, _hips, _toeL, _toeR;
        float _shield, _lift;
        int _serial, _heavySerial = -1;
        Vector3 _plant;
        int _plantSerial = -1;
        bool _counter;
        public void BeginHeavyKick(bool counter = false)
        {
            _heavySerial = _hero.ActionSerial;
            _counter = counter;
        }
        bool Heavy => _heavySerial == _hero.ActionSerial;
        public int TrailVertices => _ink?.VertexCount ?? 0;
        SkillRibbons _ink;
        readonly Vector3[] _points = new Vector3[24];
        readonly float[] _times = new float[24];
        int _count;
        static readonly int Jab = Animator.StringToHash("Combo1");
        static readonly int Cross = Animator.StringToHash("Combo2");
        static readonly int Kick = Animator.StringToHash("Combo3");
        static readonly int Throw = Animator.StringToHash("KunaiThrow");
        static readonly int Dash = Animator.StringToHash("Dash");
        static readonly int Dodge = Animator.StringToHash("Dodge");
        static readonly int Land = Animator.StringToHash("Land");

        // The outward swing reaches the centre line one sample after the direct kick.
        public const float SweepContact = 15f / 60f;
        public static float Contact(int step) => (step == 1 ? 9f : step == 2 ? 10f : 14f) / 60f;

        void Awake()
        {
            _anim = GetComponent<Animator>();
            _hero = GetComponent<NarutoHeroController>();
            _rig = GetComponent<ShinobiAnimationRigController>();
            _left = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _right = _anim.GetBoneTransform(HumanBodyBones.RightHand);
            _heel = _anim.GetBoneTransform(HumanBodyBones.RightFoot);
            _support = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            _toeL = _anim.GetBoneTransform(HumanBodyBones.LeftToes);
            _toeR = _anim.GetBoneTransform(HumanBodyBones.RightToes);
            _hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
        }

        bool Player => NinjaPlayerController.Instance != null && NinjaPlayerController.Instance.ActiveActor == transform;
        static float Smooth(float x) => SmoothStep(0f,1f,Clamp01(x));
        static float Pulse(float t, float start, float peak, float hold, float end) =>
            Smooth((t-start)/(peak-start)) * (1f-Smooth((t-hold)/(end-hold)));

        void Wrist(bool left, Vector3 target, float weight)
        {
            var goal = left ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
            var hint = left ? AvatarIKHint.LeftElbow : AvatarIKHint.RightElbow;
            _anim.SetIKPositionWeight(goal,weight);
            _anim.SetIKPosition(goal,transform.TransformPoint(target));
            _anim.SetIKHintPositionWeight(hint,weight*.72f);
            _anim.SetIKHintPosition(hint,transform.TransformPoint(new Vector3(left ? -.39f : .39f,.88f,.16f)));
        }

        void Support(AvatarIKGoal goal, float weight)
        {
            var p = _anim.GetIKPosition(goal);
            // Keep the loaded foot still during the transfer of weight.
            if (goal == AvatarIKGoal.LeftFoot && _plantSerial == _hero.ActionSerial)
                p = Vector3.Lerp(p,_plant,weight);
            p.y = transform.position.y + .098f;
            _anim.SetIKPositionWeight(goal,weight);
            _anim.SetIKPosition(goal,p);
            _anim.SetIKRotationWeight(goal,weight*.78f);
            _anim.SetIKRotation(goal,transform.rotation);
        }

        AnimatorStateInfo Pose => _anim.IsInTransition(0) ? _anim.GetNextAnimatorStateInfo(0) : _anim.GetCurrentAnimatorStateInfo(0);
        static bool Attacking(int id) => id==Jab || id==Cross || id==Kick || id==Throw;

        void OnAnimatorIK(int layer)
        {
            if (layer!=0 || !_rig) return;
            var pose = Pose;
            int id = pose.shortNameHash;
            var player = NinjaPlayerController.Instance;
            bool controlled = Player;
            if (!controlled && id!=Jab && id!=Cross && id!=Kick && id!=Hit) return;
            _shield = MoveTowards(_shield,controlled && player.IsGuarding ? 1f : 0f,Time.deltaTime*10f);
            if (!Attacking(id))
            {
                if (controlled) DefensePose(player.IsGuarding,id);
                if ((id==Land || id==Hit) && _rig.isGrounded)
                {
                    float w = Pulse(pose.normalizedTime,0,.12f,.68f,1);
                    Support(AvatarIKGoal.LeftFoot,w);
                    Support(AvatarIKGoal.RightFoot,w);
                }
                return;
            }
            float t = pose.normalizedTime * pose.length;
            bool kick = id==Kick, jab = id==Jab, throwing = id==Throw;
            _returnToGuard = 0;
            _planted = false;
            if (!throwing) _readyUntil = Time.time + .49f;
            float contact = Contact(kick ? 3 : jab ? 1 : 2);
            float stance = Pulse(t,0,.065f,contact+.025f,pose.length*.94f);
            float arms = throwing ? stance : Max(stance,.86f*Smooth(t/.053f));
            float extend = Pulse(t,contact*.42f,contact,contact+.016f,contact+(kick ? .155f : .12f));
            if (_rig.isGrounded)
            {
                if (kick && _plantSerial != _hero.ActionSerial)
                {
                    _plantSerial = _hero.ActionSerial;
                    _plant = transform.TransformPoint(new Vector3(-.13f,0,.105f));
                }
                Support(AvatarIKGoal.LeftFoot,stance);
                if (!kick) Support(AvatarIKGoal.RightFoot,stance*.92f);
            }
            if (kick)
            {
                float fold = Pulse(t,.02f,.114f,contact+.034f,.407f);
                Wrist(true,new Vector3(-.18f-.13f*extend,1.34f+.06f*fold,.32f-.17f*extend),arms*.9f);
                Vector3 foot = new Vector3(.08f,1.16f,.77f);
                if (Heavy)
                {
                    // The power kick chambers out to the side, then cuts across the target.
                    float sweep = Smooth((t-contact+.107f)/.207f);
                    float chamber = Pulse(t,.025f,.135f,contact+.023f,.405f);
                    float arc = Lerp(1.12f,-.89f,sweep);
                    float reach = Lerp(.46f,.78f,extend);
                    foot = new Vector3(Sin(arc)*reach, .67f+.33f*extend, Cos(arc)*reach);
                    if (_counter)
                    {
                        foot.y += .18f*extend;
                        _anim.bodyRotation = Quaternion.AngleAxis(19f*(1-2*sweep)*chamber,transform.up)*_anim.bodyRotation;
                        _anim.bodyPosition += transform.forward * (.07f*extend);
                    }
                    extend = chamber;
                    Wrist(false,new Vector3(.55f,1.06f,-.26f),chamber*.94f);
                    _anim.bodyRotation = Quaternion.AngleAxis(13f*chamber,transform.forward)*_anim.bodyRotation;
                }
                else
                {
                    // Lift the knee before extending. Fold the heel underneath on return.
                    foot = Vector3.Lerp(new Vector3(.17f,.53f,.14f), foot, extend);
                    Wrist(false,new Vector3(.24f+.20f*extend,1.16f-.12f*extend,.18f-.52f*extend),fold*.82f);
                    extend = fold;
                }
                _anim.SetIKPositionWeight(AvatarIKGoal.RightFoot,extend*.96f);
                _anim.SetIKPosition(AvatarIKGoal.RightFoot,transform.TransformPoint(foot));
                _anim.SetIKHintPositionWeight(AvatarIKHint.RightKnee,extend*.66f);
                _anim.SetIKHintPosition(AvatarIKHint.RightKnee,transform.TransformPoint(new Vector3(.41f,1.35f,.4f)));
            }
            else
            {
                var chamber = new Vector3(jab ? -.25f : .25f,throwing ? 1.51f : 1.22f,throwing ? -.08f : .19f);
                var tip = new Vector3(jab ? -.065f : .06f,throwing ? 1.36f : jab ? 1.31f : 1.24f,.89f);
                float side = jab ? -1 : 1;
                float load = Pulse(t,0,contact*.36f,contact*.45f,contact);
                float recover = Pulse(t,contact,contact+.067f,contact+.087f,contact+.205f);
                Vector3 path = Vector3.Lerp(chamber,tip,extend);
                path += new Vector3(side*.064f,throwing ? .076f : -.046f,-.113f)*load;
                path += new Vector3(side*(jab ? .035f : .092f),throwing ? .16f : .048f,0)*Sin(PI*extend);
                path += new Vector3(-side*.07f,-.107f,.046f)*recover;
                if (!throwing && controlled)
                {
                    // Shift from the rear foot into the fist, then settle back into guard.
                    float transfer = extend - .57f*load - .35f*recover;
                    _anim.bodyRotation = Quaternion.AngleAxis(-side*(jab ? 8 : 13)*transfer, transform.up)
                        * Quaternion.AngleAxis(4f*transfer,transform.right)*_anim.bodyRotation;
                    _anim.bodyPosition += transform.rotation * new Vector3(-side*.022f*transfer,
                        -.024f*(load+recover), .046f*transfer);
                }
                Wrist(jab,path,arms*.96f);
                Wrist(!jab,new Vector3(-side*(.16f+.07f*extend),1.31f+.064f*load-.06f*extend,
                    .28f+.096f*load-.108f*extend),arms*.95f);
            }
        }

        public void ResetMotion()
        {
            _count=0;
            _heavySerial=_plantSerial=-1;
            _defenseAt = -10;
            _lift=_shield=0;
            ClearDefense();
            _ink?.Clear();
        }

        void OnDisable() => ResetMotion();
        void OnDestroy() => _ink?.Dispose();

        void LateUpdate()
        {
            if ((!Player && !_hero.isClone) || !_rig)
            {
                if (_count>0) ResetMotion();
                return;
            }
            if (Time.deltaTime<=0) return;
            var pose=Pose;
            int id=pose.shortNameHash;
            bool dash=id==Dash || id==Dodge, kick=id==Kick;
            bool acting=Attacking(id);
            float t=pose.normalizedTime*pose.length;
            if (_serial!=_hero.ActionSerial)
            {
                _serial=_hero.ActionSerial;
                _count=0;
                _ink?.Clear();
            }
            // Humanoid retargeting may lower the weight-bearing foot. Move the mesh only.
            float lift = 0;
            if ((acting || id==Land || id==Hit || dash) && _rig.isGrounded)
            {
                float y=Min(_heel.position.y,_support.position.y)-.088f;
                if (_toeL && _toeR) y=Min(y,Min(_toeL.position.y,_toeR.position.y)-.028f);
                lift=Clamp(transform.position.y-y,0,.105f);
            }
            _lift=Max(lift,MoveTowards(_lift,0,Time.deltaTime*.85f));
            if (_lift>0) _hips.position+=Vector3.up*_lift;

            float impact=Contact(kick ? 3 : id==Jab ? 1 : 2);
            bool heavy = kick && Heavy;
            bool trace=dash || (acting && id!=Throw && t>=impact*.28f && t<=impact+(heavy ? .083f : .033f));
            float now=Time.time, duration=dash ? .145f : kick ? .135f : .105f;
            int first=0;
            while(first<_count && now-_times[first]>duration) first++;
            if (_count==_points.Length && first==0) first++;
            if (first>0)
            {
                _count-=first;
                System.Array.Copy(_points,first,_points,0,_count);
                System.Array.Copy(_times,first,_times,0,_count);
            }
            if (trace)
            {
                var point=dash ? _hips.position : (kick ? _heel : id==Jab ? _left : _right).position;
                _points[_count]=point;
                _times[_count++]=now;
            }
            bool defense = Player && now-_defenseAt < .47f;
            bool ward = Player && _shield > .02f && id==Guard;
            bool slash = Player && acting && id!=Throw && t>impact*.35f && t<impact+.255f;
            if (_count<2 && !defense && !ward && !slash)
            {
                if (_ink?.VertexCount>0) _ink.Clear();
                return;
            }
            var camera = Camera.main;
            if (!camera) { _ink?.Clear(); return; }
            if (_ink==null) _ink=new SkillRibbons();
            _ink.Begin(camera.transform);
            if (ward) DrawWard();
            if (defense) DefenseWave(now-_defenseAt);
            if (slash) StrikeArc(t,impact,id==Jab,kick,heavy);
            if (_count<2) { _ink.Draw(); return; }
            var color=heavy ? new Color(1f,.22f,.048f) : kick ? new Color(1f,.47f,.055f) : new Color(.045f,.74f,1f);
            if (heavy && _counter) color = Gold;
            float fade=Smooth(1-(now-_times[_count-1])/duration);
            float width=dash ? .066f : heavy ? .164f : kick ? .119f : .075f;
            if (_hero.isClone)
            {
                color = new Color(1f,.58f,.085f);
                width *= .74f;
                fade *= .83f;
            }
            var end = _points[_count-1];
            var dir = (end-_points[0]).normalized;
            var normal = Vector3.Cross(dir, camera.transform.position-end).normalized;
            _ink.Trail(_points,_count,-normal*width*.32f,width*1.7f,color,fade*.32f);
            _ink.Trail(_points,_count,Vector3.zero,width,color,fade);
            _ink.Trail(_points,_count,normal*(dash ? .27f : width*.86f),width*.26f,color,fade*.8f);
            if (dash) DashWake(end, dir, fade);
            float flash = Smooth(1-Abs(t-(heavy ? SweepContact : impact))/.068f)*fade;
            if (acting && id!=Throw && flash>.01f)
            {
                color.a = flash*.77f;
                _ink.Glint(end,(kick ? .22f : .15f)*flash,color);
                _ink.Glow(end,kick ? .39f : .26f,color);
                for(int i=-2;i<=2;i++)
                {
                    Vector3 streak = dir + normal*(i*.41f);
                    _ink.Shard(end+streak*.07f,end+streak*(.28f-.042f*Abs(i)),.021f,color);
                }
            }
            _ink.Draw();
        }
    }
}
