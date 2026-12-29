using System;
using System.Collections;
using System.IO;
using System.Text;
using NarutoGame.Combat;
using NarutoGame.Enemies;
using NarutoGame.Party;
using NarutoGame.Player;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    public sealed partial class SkillPresentationAudit
    {
        // Position the existing rival inside the arena. Open its attack range only on cue.
        // Use live damage, guard timing and target selection without injecting hits.
        IEnumerator CaptureDuel(NinjaPlayerController player, CombatController combat, Camera camera, PartyMemberState hero)
        {
            var rival = FindObjectOfType<EnemyAIController>();
            if (!rival) { Record(false,"Missing rival"); yield break; }
            var root = hero.actorObject.transform;
            var actor = hero.heroController;
            Transform Bone(HumanBodyBones id) => actor.Animator.GetBoneTransform(id);
            var left = Bone(HumanBodyBones.LeftFoot);
            var right = Bone(HumanBodyBones.RightFoot);
            var handL = Bone(HumanBodyBones.LeftHand);
            var handR = Bone(HumanBodyBones.RightHand);
            var hips = Bone(HumanBodyBones.Hips);
            var target = RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(960,540,TextureFormat.RGB24,false);
            var log = new StringBuilder("frame,yaw,guard,hp,enemy,action,leftX,leftY,leftZ,rightX,rightY,rightZ,lowestWrist,hips,x,z,range,steps\n");
            int parries=0, hits=0;
            void Parry(bool perfect,Vector3 pos) { if (perfect) parries++; }
            void Hit(string text,Vector3 p,float damage,bool crit) { hits++; }
            combat.OnPerfectDodgeOrParry += Parry;
            combat.OnHitLanded += Hit;
            rival.tier = EnemyTier.ChuninScout;
            rival.detectRange = rival.moveSpeed = rival.attackRange = 0;
            player.TeleportTo(new Vector3(0,2,-18));
            root.rotation=Quaternion.identity;
            rival.transform.SetPositionAndRotation(root.position+Vector3.forward*1.55f,Quaternion.Euler(0,180,0));
            for(int i=0;i<12;i++) yield return null;
            combat.ToggleLockOn(root.position);
            Record(ReferenceEquals(combat.LockedTarget,rival),"Locked existing arena rival");
            var end = new WaitForEndOfFrame();
            var initial = root.position;
            float maxYaw=0, maxSide=0, maxBack=0, blockDamage=0, cleanDamage=0;
            float hp=hero.currentHp;
            bool hitWhileBlocking=false;
            int steps=0;
            float blockRange=0, hitRange=0, minWrist=10, recoil=0, braceHeight=0;
            for (int f=0;f<270;f++)
            {
                player.vGuard = f<117 || (f>=150 && f<175);
                player.vMoveX=f>=8 && f<26 ? 1 : f>=30 && f<48 ? -1 : 0;
                player.vMoveZ=f>=50 && f<63 ? -1 : f>=66 && f<79 ? 1 : 0;
                bool attack = (f>=84 && f<99) || (f>=145 && f<162) || (f>=208 && f<223);
                rival.attackRange=attack ? 2.6f : 0;
                if (f==84 || f==145 || f==208) UnityEngine.Random.InitState(320+f);
                if (f==232 || f==243 || f==255) combat.ExecuteLightCombo(hero);
                // Keep frustum-dependent VFX visible during Update, including the tell and impact.
                var focus = (root.position+rival.transform.position)*.5f + Vector3.up*.90f;
                camera.transform.position=focus+new Vector3(3.95f,.81f,1.44f);
                camera.transform.LookAt(focus);
                camera.fieldOfView=33;
                Vector3 direction=new Vector3(player.vMoveX,0,player.vMoveZ);
                Vector3 front=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
                player.vMoveX=Vector3.Dot(direction,Vector3.Cross(Vector3.up,front));
                player.vMoveZ=Vector3.Dot(direction,front);
                yield return null;
                yield return end;
                var delta = rival.transform.position-root.position;
                float yaw = Vector3.Angle(root.forward, Vector3.ProjectOnPlane(delta,Vector3.up));
                if (f>=8 && f<80)
                {
                    maxYaw=Mathf.Max(maxYaw,yaw);
                    maxSide=Mathf.Max(maxSide,root.position.x-initial.x);
                    maxBack=Mathf.Max(maxBack,initial.z-root.position.z);
                }
                if (f==116) blockDamage=hp-hero.currentHp;
                if (f==224) cleanDamage=hp-hero.currentHp-blockDamage;
                if (player.IsGuarding && actor.currentAction=="Hit") hitWhileBlocking=true;
                float wrist=Mathf.Min(handL.position.y,handR.position.y)-root.position.y;
                if (f==92) braceHeight=hips.position.y-root.position.y;
                if (f>=93 && f<108)
                {
                    minWrist=Mathf.Min(minWrist,wrist);
                    recoil=Mathf.Max(recoil,braceHeight-hips.position.y+root.position.y);
                }
                if (hero.currentHp<hp && blockRange==0) blockRange=delta.magnitude;
                if (f>200 && hero.currentHp<hp-blockDamage && hitRange==0) hitRange=delta.magnitude;
                if (f==81) steps=actor.Motion.GuardSteps;
                var l = left.position;
                var r = right.position;
                log.AppendLine(FormattableString.Invariant($"{f},{yaw:F2},{player.IsGuarding},{hero.currentHp:F1},{rival.currentHp:F1},{actor.currentAction},{l.x:F4},{l.y-root.position.y:F4},{l.z:F4},{r.x:F4},{r.y-root.position.y:F4},{r.z:F4},{wrist:F4},{hips.position.y-root.position.y:F4},{root.position.x:F4},{root.position.z:F4},{delta.magnitude:F4},{actor.Motion.GuardSteps}"));
                var previous = RenderTexture.active;
                var destination = camera.targetTexture;
                camera.targetTexture=target;
                camera.Render();
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,960,540),0,0,false);
                camera.targetTexture=destination;
                RenderTexture.active=previous;
                File.WriteAllBytes(Path.Combine(_dir,$"{f*2:000}.jpg"),pixels.EncodeToJPG(93));
            }
            combat.OnPerfectDodgeOrParry -= Parry;
            combat.OnHitLanded -= Hit;
            RenderTexture.ReleaseTemporary(target);
            Destroy(pixels);
            Record(maxSide>.65f && maxBack>.45f,$"side={maxSide:F2} back={maxBack:F2}");
            Record(maxYaw<15,$"peak guard angle={maxYaw:F1} degrees");
            Record(steps>=6,$"guard steps={steps}");
            Record(minWrist>1.18f && recoil>.02f,$"lowest wrist={minWrist:F3} recoil={recoil:F3}");
            Record(blockRange>.87f && blockRange<1.42f && hitRange>.87f && hitRange<1.25f,$"block distance={blockRange:F2} direct distance={hitRange:F2}");
            Record(!hitWhileBlocking,"Blocked hit preserves defensive pose");
            Record(blockDamage>0 && cleanDamage>blockDamage,$"block={blockDamage:F1} direct={cleanDamage:F1}");
            Record(parries==1,$"perfect parries={parries}");
            Record(hits==3,$"combo hits={hits}");
            File.WriteAllText(Path.Combine(_dir,"duel.csv"),log.ToString());
            File.WriteAllLines(Path.Combine(_dir,"duel.txt"),_report);
        }
    }
}
