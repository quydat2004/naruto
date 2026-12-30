using System.Collections;
using System.Collections.Generic;
using System.IO;
using NarutoGame.Audio;
using NarutoGame.Characters;
using NarutoGame.Combat;
using NarutoGame.NPC;
using NarutoGame.Party;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    public sealed partial class SkillPresentationAudit
    {
        IEnumerator CheckCounters(NinjaPlayerController player, PartyManager party, Camera camera)
        {
            var hud = VerticalSliceAnimeHUD.Instance;
            hud.BeginJourney();
            hud.hideHudForPortraitShot = false;
            hud.OpenSparring();
            var end = new WaitForEndOfFrame();
            yield return end;
            Record(hud.ActiveMenu == VerticalSliceAnimeHUD.MenuPanel.Sparring && player.inputLocked &&
                Time.timeScale == 0, "Training pauses combat");
            hud.CloseAllMenus();
            hud.hideHudForPortraitShot = true;
            var member = party.ActiveMember;
            var roster = Resources.Load<CharacterRosterDatabase>("CharacterRosterDatabase");
            Record(roster && roster.entries.Count == 49, "Training roster");
            var names = new HashSet<string>();
            var start = new Vector3(0,2,-108);
            foreach (var entry in roster.entries)
            {
                player.TeleportTo(start);
                player.ActiveActor.rotation = Quaternion.identity;
                party.ReviveAndRestoreAll();
                yield return new WaitForSeconds(.35f);
                var id = entry.characterId;
                var move = CounterTechnique.Find(id);
                if (move == null || !names.Add(move.Name) || !hud.StartSparring(entry))
                {
                    Record(false, id + " spawn or technique");
                    continue;
                }
                var enemy = hud.SparringOpponent;
                yield return null;
                var rig = enemy.GetComponentInChildren<Animator>();
                var left = rig && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.LeftHand) : null;
                var right = rig && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.RightHand) : null;
                var mid = (enemy.transform.position + player.ActiveActor.position)*.5f + Vector3.up;
                camera.transform.position = mid + enemy.transform.right * 3.8f + enemy.transform.forward * 1.65f + Vector3.up*.7f;
                camera.transform.LookAt(mid);
                int hitSounds = GameAudioManager.Instance.CounterHits;
                float before = member.currentHp;
                float gap = 10;
                int signs = 0, verts = 0;
                bool premature = false;
                enemy.ReceiveAttack(member, 10, ChakraElement.Taijutsu, Vector3.zero, false);
                var cast = enemy.Counter;
                bool photo = id is "Naruto" or "Gaara" or "Pain" or "Neji" or "Itachi" or "Shikamaru" or "Sasuke" or "Kakashi" or "Sakura" or "Madara";
                for (int i=0; i<39 && cast; i++)
                {
                    yield return end;
                    if (cast.Signing)
                    {
                        signs++;
                        if (left && right) gap = Mathf.Min(gap, Vector3.Distance(left.position,right.position));
                    }
                    verts = Mathf.Max(verts, cast.Vertices);
                    if (i<18 && member.currentHp < before) premature = true;
                    if (photo && i == 14 && left && right)
                    {
                        var view = camera.transform;
                        var previous = view.position;
                        var rotation = view.rotation;
                        var hands = (left.position + right.position) * .5f;
                        var focus = hands + Vector3.up*.1f;
                        view.position = focus + enemy.transform.forward*1.06f + enemy.transform.right*.54f;
                        view.LookAt(focus);
                        Capture(camera, id + "_Seal", 960,540);
                        Record(Vector3.Distance(hands, (left.position+right.position)*.5f) < .03f,
                            id + " hands stable through rendering");
                        view.SetPositionAndRotation(previous, rotation);
                    }
                    if (photo && i == 24) Capture(camera, id + "_Cast", 960,540);
                    if (photo && i == 31) Capture(camera, id + "_Impact", 960,540);
                }
                // Let the effect finish before challenging the cooldown with a second hit.
                yield return new WaitForSeconds(.34f);
                enemy.ReceiveAttack(member, 10, ChakraElement.Taijutsu, Vector3.zero, false);
                bool ok = cast && !cast.Busy && cast.Cooldown > 0 && cast.Contacts == 1 && member.currentHp < before
                    && GameAudioManager.Instance.CounterHits == hitSounds + 1 && !premature && signs >= 10 && gap < .21f && verts > 0 && !player.ActiveActor.GetComponent<CounterCast>();
                Record(ok, $"{id} signs={signs} gap={gap:F3} vertices={verts} contacts={cast?.Contacts} dmg={before-member.currentHp:F1}");
                hud.EndSparring();
            }

            party.ReviveAndRestoreAll();
            player.TeleportTo(start);
            yield return new WaitForSeconds(.45f);
            if (!hud.StartSparring(roster.FindById("Kisame"))) Record(false,"Failed to spawn Kisame");
            else
            {
                var opponent = hud.SparringOpponent;
                member.currentHp = 2;
                CombatController.Instance.ExecuteLightCombo(member);
                float deadline = Time.time + 2.5f;
                while (Time.time < deadline && member.currentHp > 1) yield return null;
                Record(opponent.Counter && opponent.Counter.Contacts == 1 && opponent.CurrentHp < opponent.MaxHp &&
                    member.currentHp == 1 && member.currentChakra < member.maxChakra,
                    $"Light combo triggers drain and safe training floor, hp={member.currentHp} chakra={member.currentChakra}");
                hud.EndSparring();
            }
            party.ReviveAndRestoreAll();
            player.TeleportTo(start);
            yield return new WaitForSeconds(.45f);
            if (!hud.StartSparring(roster.FindById("Neji"))) Record(false,"Failed to spawn Neji");
            else
            {
                var opponent = hud.SparringOpponent;
                int hitSounds = GameAudioManager.Instance.CounterHits;
                opponent.ReceiveAttack(member, 20, ChakraElement.Fire, Vector3.zero, false);
                yield return new WaitForSeconds(.68f);
                player.TriggerDodgeDash(player.ActiveActor.right);
                yield return new WaitForSeconds(.65f);
                Record(GameAudioManager.Instance.CounterHits == hitSounds && opponent.Counter && opponent.Counter.Contacts == 0 && member.currentHp == member.maxHp,
                    "Dodge avoids incoming response and contact sound");
                hud.EndSparring();
            }
            player.TeleportTo(start);
            yield return new WaitForSeconds(.45f);
            if (!hud.StartSparring(roster.entries[0])) Record(false,"Failed to spawn target");
            else
            {
                var target = hud.SparringOpponent;
                float hp = target.CurrentHp;
                party.ApplyDamageToActive(60,true,target);
                yield return new WaitForSeconds(.3f);
                Record(!player.ActiveActor.GetComponent<CounterCast>(), "Guard suppresses automatic response");
                party.ApplyDamageToActive(60,false,target);
                yield return new WaitForSeconds(1.5f);
                var cast = player.ActiveActor.GetComponent<CounterCast>();
                Record(cast && cast.Contacts == 1 && target.CurrentHp < hp && !target.Counter,
                    $"Hero response without recursion, contacts={cast?.Contacts} dmg={hp-target.CurrentHp}");
                float health = member.currentHp;
                target.ReceiveAttack(member, 20, ChakraElement.Fire, Vector3.forward, false);
                yield return new WaitForSeconds(.32f);
                player.TeleportTo(start);
                yield return new WaitForSeconds(1.2f);
                Record(!hud.SparringOpponent && member.currentHp == health, "Teleport cancels incoming response");
            }
            yield return CheckCounterBoundaries(player, party, hud, roster, start);
            // Pick an actual walker near the starting avenue. No edits to
            // the route or clock, so the test exercises normal movement.
            VillageWalker nearest = null;
            float best = 26;
            foreach (var walker in FindObjectsOfType<VillageWalker>())
            {
                float d = Vector3.Distance(walker.transform.position,start);
                if (d < best) { nearest = walker; best = d; }
            }
            if (nearest)
            {
                party.ReviveAndRestoreAll();
                var location = nearest.transform.position;
                player.TeleportTo(location + Vector3.up * .25f);
                yield return new WaitForSeconds(.3f);
                bool began = CombatController.Instance.ExecuteSignatureSkill(member);
                yield return new WaitForSeconds(1.35f);
                Record(began && nearest.SteppingAside && !nearest.Greeting &&
                    Vector3.Distance(location, nearest.transform.position) > 2.4f,
                    "Pedestrian retreats along the pavement during combat");
                player.TeleportTo(start);
                yield return null;
                yield return null;
                Record(!nearest.SteppingAside, "Pedestrian resumes route on combat reset");
            }
            else Record(false,"No pedestrian near starting avenue");
            File.WriteAllLines(Path.Combine(_dir,"counters.txt"),_report);
        }

        IEnumerator CheckCounterBoundaries(NinjaPlayerController player, PartyManager party,
            VerticalSliceAnimeHUD hud, CharacterRosterDatabase roster, Vector3 start)
        {
            var combat = CombatController.Instance;
            var actor = player.ActiveActor;
            var member = party.ActiveMember;
            var end = new WaitForEndOfFrame();
            foreach (string id in new[] { "RockLee", "Gaara", "Pain" })
            {
                player.TeleportTo(start);
                actor.rotation = Quaternion.identity;
                party.ReviveAndRestoreAll();
                yield return new WaitForSeconds(.45f);
                if (!hud.StartSparring(roster.FindById(id))) { Record(false,id+" boundary setup"); continue; }
                yield return null;
                var enemy = hud.SparringOpponent;
                var move = CounterTechnique.Find(id);
                var original = actor.position;
                int sounds = GameAudioManager.Instance.CounterHits;
                enemy.ReceiveAttack(member,10,ChakraElement.Taijutsu,Vector3.zero,false);
                var cast = enemy.Counter;
                float until = Time.time + 2;
                while (cast && !cast.Flying && Time.time < until) yield return end;
                bool released = cast && cast.Flying;
                var direction = Vector3.ProjectOnPlane(actor.position-enemy.transform.position,Vector3.up).normalized;
                var shift = id == "Pain" ? direction : Vector3.Cross(Vector3.up,direction);
                actor.position += shift*1.78f;
                Physics.SyncTransforms();
                yield return end;
                while (cast && cast.Flying && Time.time < until) yield return end;
                float step = Vector3.Distance(original,actor.position);
                float distance = Vector3.Distance(actor.position,enemy.transform.position);
                Record(released && cast && !cast.Flying && step > 1.3f && distance < move.Range &&
                    cast.Contacts == 0 && cast.Vertices == 0 && member.currentHp == member.maxHp &&
                    GameAudioManager.Instance.CounterHits == sounds,
                    $"{id} outside warning, no damage, hit sound or burst, step={step:F2} range={distance:F2} vertices={cast?.Vertices}");
                hud.EndSparring();
            }

            player.TeleportTo(start);
            actor.rotation = Quaternion.identity;
            party.ReviveAndRestoreAll();
            yield return new WaitForSeconds(.45f);
            if (!hud.StartSparring(roster.FindById("Neji"))) { Record(false,"Wall setup"); yield break; }
            yield return null;
            var target = hud.SparringOpponent;
            float hp = target.CurrentHp;
            var wall = new GameObject("Temporary cover").AddComponent<BoxCollider>();
            wall.transform.position = (actor.position + target.transform.position)*.5f + Vector3.up;
            wall.transform.rotation = Quaternion.LookRotation(target.transform.position - actor.position);
            wall.size = new Vector3(3,3,.18f);
            Physics.SyncTransforms();
            Record(!CombatController.ClearSight(actor.position,target.transform,actor) &&
                !ReferenceEquals(combat.FindBestTarget(actor.position,4f),target), "Wall blocks targeting");
            bool started = combat.ExecuteSignatureSkill(member);
            yield return new WaitForSeconds(HeroSignatureVFX.ThrustTime+.15f);
            Record(started && member.signatureVfx.ImpactAge > 0 && target.CurrentHp == hp && !target.Counter,
                $"Wall stops E damage and retaliation, hp={target.CurrentHp}/{hp}");
            wall.enabled = false;
            Destroy(wall.gameObject);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.85f);
            party.ReviveAndRestoreAll();
            bool open = ReferenceEquals(combat.FindBestTarget(actor.position,4f),target) && combat.ExecuteSignatureSkill(member);
            yield return new WaitForSeconds(HeroSignatureVFX.ThrustTime+.15f);
            Record(open && target.CurrentHp < hp, $"Same target exposed takes E, damage={hp-target.CurrentHp}");
            hud.EndSparring();
        }
    }
}
