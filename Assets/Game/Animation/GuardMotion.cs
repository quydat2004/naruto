using UnityEngine;
using static UnityEngine.Mathf;

namespace NarutoGame.Animation
{
    public sealed partial class ActionMotion
    {
        static readonly int Guard = Animator.StringToHash("Guard");
        static readonly int Hit = Animator.StringToHash("Hit");
        Vector3 _guardLeft, _guardRight, _stepFrom, _guardRoot, _velocity;
        float _stepAge, _stepDuration, _lastPose, _impactAt = -10f;
        bool _planted, _leftMoves, _swinging, _perfect;
        float _readyUntil = -10f;
        float _returnToGuard;
        public int GuardSteps { get; private set; }

        public void Brace(bool perfect)
        {
            _perfect = perfect;
            _impactAt = Time.time;
            _hero.vfx?.PulseGuard(perfect);
        }

        void ClearDefense()
        {
            _swinging = _planted = false;
            _velocity = Vector3.zero;
            _impactAt = _readyUntil = -10f;
            _returnToGuard = 0;
            GuardSteps = 0;
        }

        void GuardFoot(AvatarIKGoal goal, Vector3 position, float lift, float amount)
        {
            Vector3 normal = Vector3.up;
            float floor = transform.position.y;
            if (_rig.TryFootGround(position, out var hit))
            {
                floor = hit.point.y;
                normal = hit.normal;
            }
            position.y = floor + .096f + lift;
            var outward = goal == AvatarIKGoal.LeftFoot ? -7f : 14f;
            var facing = Quaternion.FromToRotation(Vector3.up,normal)*transform.rotation*Quaternion.Euler(0,outward,0);
            _anim.SetIKPositionWeight(goal,amount);
            _anim.SetIKPosition(goal,position);
            _anim.SetIKRotationWeight(goal,amount);
            _anim.SetIKRotation(goal,facing);
        }

        // Shoes stay at fixed world points while weight transfers. Predict the swing
        // endpoint from actual travel so walls and direction changes shorten the step.
        void Shuffle(float amount)
        {
            Vector3 center = transform.position;
            center.y = 0;
            Vector3 stance = transform.right * .157f - transform.forward * .117f;
            Vector3 left = center - stance, right = center + stance;
            float dt = Time.time - _lastPose;
            _lastPose = Time.time;
            Vector3 displacement = center - _guardRoot;
            _guardRoot = center;
            if (!_planted || dt > .15f || displacement.sqrMagnitude > .25f)
            {
                _guardLeft = left;
                _guardRight = right;
                _velocity = Vector3.zero;
                _planted = true;
                _swinging = false;
            }
            else if (dt > .0001f)
            {
                var speed = Vector3.ClampMagnitude(displacement/dt,1.85f);
                _velocity = Vector3.Lerp(_velocity,speed,1-Exp(-26f*dt));
                if (!_swinging)
                {
                    float dl = Vector3.Distance(_guardLeft,left);
                    float dr = Vector3.Distance(_guardRight,right);
                    if (Max(dl,dr) > .075f)
                    {
                        _leftMoves = Abs(dl-dr) < .025f ? Vector3.Dot(_velocity,stance)<0 : dl>dr;
                        _stepFrom = _leftMoves ? _guardLeft : _guardRight;
                        _stepDuration = Lerp(.205f,.146f,Clamp01(_velocity.magnitude/1.65f));
                        _stepAge = 0;
                        _swinging = true;
                    }
                }
                if (_swinging)
                {
                    _stepAge += dt;
                    Vector3 destination = (_leftMoves ? left : right) + _velocity * .115f;
                    Vector3 foot = Vector3.Lerp(_stepFrom,destination,Smooth(_stepAge/_stepDuration));
                    if (_leftMoves) _guardLeft = foot;
                    else _guardRight = foot;
                    if (_stepAge >= _stepDuration)
                    {
                        ++GuardSteps;
                        _swinging = false;
                    }
                }
            }
            float arc = _swinging ? Sin(PI*Clamp01(_stepAge/_stepDuration)) : 0;
            float height = arc * Lerp(.042f,.083f,Clamp01(_velocity.magnitude/1.65f));
            GuardFoot(AvatarIKGoal.LeftFoot,_guardLeft,_leftMoves ? height : 0,amount);
            GuardFoot(AvatarIKGoal.RightFoot,_guardRight,_leftMoves ? 0 : height,amount);
            _anim.bodyPosition += (transform.right*(_leftMoves ? .028f : -.028f) - Vector3.up*.023f) * (amount*arc);
        }

        void DefensePose(bool guarding, int id)
        {
            if (guarding && _rig.isGrounded && id==Guard) Shuffle(_shield);
            else _planted = false;
            float t = Time.time-_impactAt;
            float recoil = Pulse(t,0,.058f,.076f,.252f);
            float push = _perfect ? Pulse(t,.047f,.122f,.155f,.30f) : 0;
            float ready = Smooth((_readyUntil-Time.time)/.31f);
            if (!_rig.isGrounded || (id!=Guard && _rig.isInActionState && !guarding)) ready=0;
            _returnToGuard = MoveTowards(_returnToGuard,ready,Time.deltaTime*9f);
            float strength = Max(_shield,_returnToGuard*.87f);
            if (strength <= .001f || id==Hit || id==Dash || id==Dodge || !_rig.isGrounded) return;
            if (id!=Guard && _rig.isInActionState && !guarding) return;
            float breath=Sin(Time.time*4.3f)*.012f;
            Vector3 block = new Vector3(0,breath-.055f*recoil,.185f*push-.103f*recoil);
            Wrist(true, new Vector3(-.155f-.08f*push,1.29f+.094f*_shield,.38f)+block,strength*.97f);
            Wrist(false,new Vector3(.15f+.051f*push,1.24f+.075f*_shield,.28f)+block*.88f,strength*.97f);
            _anim.bodyPosition -= transform.up*(.038f*recoil*strength);
            _anim.bodyRotation = Quaternion.AngleAxis((6*push-8*recoil)*strength,transform.right)*_anim.bodyRotation;
        }
    }
}
