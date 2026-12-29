using System;
using System.Collections;
using System.IO;
using System.Text;
using NarutoGame.Combat;
using NarutoGame.Party;
using NarutoGame.Player;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    public sealed partial class SkillPresentationAudit
    {
        // Use the live controller, fixed input and a camera following the root, with samples after IK.
        IEnumerator CaptureActions(NinjaPlayerController player, CombatController combat, Camera camera, PartyMemberState hero)
        {
            var animator = hero.heroController.Animator;
            var root = animator.transform;
            Transform Bone(HumanBodyBones id) => animator.GetBoneTransform(id);
            var joints = new[] { Bone(HumanBodyBones.LeftHand), Bone(HumanBodyBones.RightHand),
                Bone(HumanBodyBones.LeftFoot), Bone(HumanBodyBones.RightFoot), Bone(HumanBodyBones.Hips),
                Bone(HumanBodyBones.Head) };
            var log = new StringBuilder("frame,action,miss,rootY,lx,ly,lz,rx,ry,rz,lfx,lfy,lfz,rfx,rfy,rfz,hx,hy,hz,nx,ny,nz\n");
            int misses = 0, resolved = 0, peakTrail = 0;
            float guardHeight=0, lowestAnkle=1;
            bool forwardDash=false, standingLand=false;
            void Miss() => misses++;
            combat.OnMissSwing += Miss;
            var target = RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32);
            var image = new Texture2D(960,540,TextureFormat.RGB24,false);
            var end = new WaitForEndOfFrame();
            player.TeleportTo(new Vector3(0,2,-119));
            root.rotation = Quaternion.identity;
            for (int n=0;n<12;n++) yield return null;
            Time.captureFramerate = 60;
            Vector3 start = root.position;
            Vector3 offset = new Vector3(3.25f,.57f,1.76f);
            var view = camera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(-offset,Vector3.up).normalized;
            int guards = 0, dashes = 0, airborne = 0;
            GameObject blade = null;
            for (int f=0; f<540; ++f)
            {
                if (f==0 || f==23 || f==47) combat.ExecuteLightCombo(hero);
                if (f==111) combat.ExecuteHeavyStrike(hero);
                if (f==169) combat.ExecuteKunaiThrow(hero);
                player.vGuard = f>=215 && f<256;
                bool move = f>=280 && f<440;
                player.vWalk = f<314;
                player.vSprint = f>=347;
                player.vMoveX = move ? -forward.x : 0;
                player.vMoveZ = move ? forward.z : 0;
                player.vDashDown = f==369;
                player.vJumpDown = f==392 || f==467;
                view.rotation = Quaternion.LookRotation(forward);
                yield return null;
                yield return end;
                if (player.IsGuarding)
                {
                    guards++;
                    guardHeight=Mathf.Max(guardHeight, Mathf.Min(joints[0].position.y,joints[1].position.y)-root.position.y);
                }
                if (f==175)
                {
                    blade = GameObject.Find("Naruto_Kunai");
                    Record(blade && Vector3.Distance(blade.transform.position,joints[1].position)<.21f,
                        "Kunai held during wind-up");
                }
                if (f==182) Record(blade && Vector3.Distance(blade.transform.position,joints[1].position)>1f,
                    "Kunai released into flight");
                if (f==238) Record(!blade,"Kunai retired after flight");
                var motion = hero.heroController.Motion;
                peakTrail = Mathf.Max(peakTrail,motion.TrailVertices);
                forwardDash |= hero.heroController.currentAction=="Dash";
                standingLand |= hero.heroController.currentAction=="Land";
                if (f<200) lowestAnkle = Mathf.Min(lowestAnkle,Mathf.Min(joints[2].position.y,joints[3].position.y)-root.position.y);
                if (misses != resolved)
                {
                    resolved=misses;
                    var point=root.InverseTransformPoint(joints[misses<=2 ? misses-1 : 3].position);
                    Record(point.z>.56f && point.y>.85f, $"contact {misses} frame={f} height={point.y:F3} reach={point.z:F3}");
                }
                if (player.mode==NinjaLocomotionMode.Dashing) dashes++;
                if (player.mode==NinjaLocomotionMode.Airborne) airborne++;
                log.Append(FormattableString.Invariant($"{f},{hero.heroController.currentAction},{misses},{root.position.y-start.y:F4}"));
                foreach (var bone in joints)
                {
                    Vector3 p = root.InverseTransformPoint(bone.position);
                    log.Append(FormattableString.Invariant($",{p.x:F4},{p.y:F4},{p.z:F4}"));
                }
                log.AppendLine();
                if ((f & 1) != 0) continue;
                Vector3 focus = root.position + new Vector3(0,.87f,.25f);
                view.position = focus + offset;
                view.LookAt(focus);
                camera.fieldOfView = 35;
                var previous = RenderTexture.active;
                var previousTarget = camera.targetTexture;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,960,540),0,0,false);
                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(_dir,$"{f:000}.jpg"), image.EncodeToJPG(93));
            }
            Record(guardHeight>1.19f && lowestAnkle>.055f,$"guard={guardHeight:F3} minAnkle={lowestAnkle:F3}");
            Record(forwardDash && standingLand, $"forwardDash={forwardDash} standingLand={standingLand}");
            Record(peakTrail>24 && hero.heroController.Motion.TrailVertices==0,$"trail peak={peakTrail} cleared");
            combat.ExecuteLightCombo(hero);
            for (int n=0;n<3;n++) yield return null;
            bool dodged = player.TriggerDodgeDash(-root.right);
            bool sidestep = hero.heroController.currentAction=="Dodge";
            for (int n=0;n<22;n++) yield return null;
            Record(dodged && sidestep && misses==4, "Side dodge interrupts a pending strike");
            player.TeleportTo(start);
            yield return null;
            Record(hero.heroController.Motion.TrailVertices==0, "Teleport clears trail");
            combat.OnMissSwing -= Miss;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
            Record(misses==4, $"Resolved swings {misses}/4");
            Record(guards>=35 && dashes>=9 && airborne>=60, $"guard={guards} dash={dashes} airborne={airborne}");
            File.WriteAllText(Path.Combine(_dir,"joints.csv"),log.ToString());
            File.WriteAllLines(Path.Combine(_dir,"actions.txt"),_report);
        }
    }
}
