#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using NarutoGame.Party;
using NarutoGame.NPC;
using NarutoGame.Player;
using NarutoGame.Progression;
using NarutoGame.Save;
using NarutoGame.UI;
using NarutoGame.VerticalSlice;
using NarutoGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NarutoGame.Benchmark
{
    public sealed class VillageLifeAudit : MonoBehaviour
    {
        static bool Enabled => Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-villageqa") >= 0;
        static bool Slice => Array.IndexOf(Environment.GetCommandLineArgs(), "-villageSlice") >= 0;
        static bool Video => Array.IndexOf(Environment.GetCommandLineArgs(), "-villageVideo") >= 0;
        public static void Run()
        {
            if (!Enabled) throw new InvalidOperationException("Use -batchmode -villageqa");
            EditorSceneManager.OpenScene("Assets/Game/Scenes/" + (Slice ? "VerticalSlice_KonohaNaruto" : "OpenWorld_Shinobi") + ".unity");
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (!Enabled) return;
            GameSaveSystem.AuditSaveDirectory = Path.GetFullPath("Logs/VillageTestSaves");
            DontDestroyOnLoad(new GameObject("Village audit").AddComponent<VillageLifeAudit>());
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory("Docs/VillageLife");
            Directory.CreateDirectory("Logs/VillageFrames");
            for (int i=0;i<20;i++) yield return null;
            var party = PartyManager.Instance;
            var player = NinjaPlayerController.Instance;
            bool ok = party.members.Count == 1 && party.ActiveMember.characterId == "Naruto" &&
                !party.allowKeyboardSwitch && !party.SwitchToIndex(1) &&
                !Array.Exists(FindObjectsOfType<PartyMemberAI>(), ai => ai.isActiveAndEnabled);
            Debug.Log($"Village QA solo={ok} count={party.members.Count}");
            if (!Slice) ok &= VerifyStorySave(party);
            Time.captureFramerate = 30;
            player.useVirtualInput = true;
            var follow = NinjaThirdPersonCamera.Instance;
            follow.cutsceneOverride = true;
            follow.menuPanoramaMode = false;
            if (VerticalSliceAnimeHUD.Instance) VerticalSliceAnimeHUD.Instance.hideHudForPortraitShot = true;
            foreach (var ui in FindObjectsOfType<Canvas>()) ui.enabled = false;
            var cam = Camera.main;
            cam.fieldOfView = 48;
            player.TeleportTo(new Vector3(4,2,-33));
            for (int i=0;i<35;i++) { Time.timeScale = 1; yield return null; }
            foreach (var p in new[]{new Vector3(11,.4f,-34.8f),new Vector3(9.7f,.4f,-34.8f),new Vector3(12.3f,.4f,-34.8f),new Vector3(5,1,-118)})
                Debug.Log($"Village QA ground {p} = {(Slice ? VerticalSliceSpawnAligner.SampleKonohaFloorY(p.x,p.z) : WorldChunkStreamer.Instance.SampleGroundHeight(p,p.y)):F3}");
            Shot(cam,"Shop",new Vector3(11,1.65f,-39.7f),new Vector3(11,1.45f,-33.8f));
            var people = FindObjectsOfType<VillageResident>();
            Debug.Log("Village QA active at shop="+people.Length);
            ok &= people.Length==4;
            if (!Slice) ok &= Array.Exists(FindObjectsOfType<VillageNPCController>(),n=>n.npcId=="IchirakuCook");
            float x = Slice ? 11 : 11.734f, z = Slice ? -33.95f : -31.448f, y = Slice ? 1.23f : 1.081f;
            var bar = new Vector3(x,y,z);
            Shot(cam,"Counter",bar+new Vector3(2.6f,.59f,-2.86f),bar+new Vector3(.12f,.19f,0));
            Shot(cam,"Bite",bar+new Vector3(-2.32f,.56f,-.26f),bar+new Vector3(-1.28f,.19f,-.62f));
            for(int i=0;i<169;i++)
            {
                if (i==109) Shot(cam,"Chef",bar+new Vector3(.62f,.51f,-1.46f),bar+new Vector3(.23f,.26f,.3f));
                if (Video)
                {
                    Vector3 from, focus;
                    if (i<47)
                    {
                        from=new Vector3(-2.44f+i*.004f,.54f,-.38f+i*.004f);
                        focus=new Vector3(-1.29f,.19f,-.62f);
                    }
                    else if (i<134)
                    {
                        from=new Vector3(-.84f+(i-47)*.014f,.49f,-1.5f);
                        focus=new Vector3(.19f,.25f,.32f);
                    }
                    else
                    {
                        from=new Vector3(2.05f,.96f,-2.78f);
                        focus=new Vector3(.93f,.18f,-.1f);
                    }
                    Shot(cam,null,bar+from,bar+focus,i);
                }
                yield return null;
            }
            // Wait through the longest loop even when the scene starts paused.
            for (int i=0;i<75;i++) yield return null;
            foreach(var resident in people)
            {
                Debug.Log($"Village QA {resident.name} cycles={resident.Cycles}");
                ok &= resident.Cycles>0;
            }
            if (!Slice)
            {
                player.TeleportTo(new Vector3(x,.35f,z-2.3f));
                for(int i=0;i<10;i++) yield return null;
                var cook=Array.Find(FindObjectsOfType<VillageNPCController>(),n=>n.npcId=="IchirakuCook");
                cook.TriggerInteraction();
                var hud=GameHUDAndMenusUI.Instance;
                var economy=PlayerProgressionAndEconomy.Instance;
                int balance=economy.ryo;
                bool shop=Vector3.Distance(cook.transform.position,player.ActiveActor.position)<=cook.interactRadius &&
                    hud.IsPauseMenuOpen && hud.ActiveTab==PauseMenuTab.ShopCraft && economy.BuyShopItem("ichiraku_ramen") &&
                    economy.ryo==balance-120;
                Debug.Log($"Village QA ramen purchase={shop}");
                ok &= shop;
                hud.SetPauseMenuOpen(false);
            }
            player.TeleportTo(new Vector3(0,2,-115));
            for (int i=0;i<20;i++) yield return null;
            var stand = new Vector3(Slice ? 5.47f : 6.3f,2.85f,-118);
            Shot(cam,"Street",stand+new Vector3(-2.63f,.58f,2.5f),stand);
            if (Video)
                for (int i=0;i<71;i++)
                {
                    Shot(cam,null,stand+new Vector3(-1.72f+i*.014f,.44f,2.04f),stand,169+i);
                    yield return null;
                }
            int marketCount=FindObjectsOfType<VillageResident>().Length;
            Debug.Log("Village QA market="+marketCount);
            ok &= marketCount==2;
            Debug.Log("Village QA passed="+ok);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool VerifyStorySave(PartyManager party)
        {
            var hero = party.ActiveMember;
            float hp = hero.currentHp;
            // Create a previous-format party in the isolated QA save directory.
            hero.currentHp = 735;
            party.members.Add(new PartyMemberState { characterId="Sasuke", currentHp=532 });
            party.members.Add(new PartyMemberState { characterId="Sakura", currentHp=233 });
            party.members.Add(new PartyMemberState { characterId="Kakashi", currentHp=423 });
            party.activeIndex = 2;
            bool saved = GameSaveSystem.SaveGame(2, out _);
            party.activeIndex = 0;
            party.members.RemoveRange(1,3);
            hero.currentHp = hp;
            bool loaded = saved && GameSaveSystem.LoadGame(2, out _) && party.ActiveMember == hero &&
                hero.currentHp == 735 && party.members.Count == 1;
            party.ApplyDamageToActive(50000);
            bool down = party.IsWholePartyDefeated() && party.ActiveMember == hero;
            party.ReviveAndRestoreAll();
            Debug.Log($"Village QA old save={loaded}, solo defeat={down}, recovered={hero.IsAlive}");
            return loaded && down && party.ActiveMember == hero && hero.IsAlive;
        }

        static void Shot(Camera cam,string name,Vector3 position,Vector3 focus,int frame=-1)
        {
            cam.transform.position = position;
            cam.transform.LookAt(focus);
            var old = RenderTexture.active;
            var dst = cam.targetTexture;
            var target = RenderTexture.GetTemporary(1280,720,24);
            var tex = new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture = target;
                cam.Render();
                RenderTexture.active = target;
                tex.ReadPixels(new Rect(0,0,1280,720),0,0);
                if(frame<0)
                    File.WriteAllBytes("Docs/VillageLife/" + (Slice ? "Slice" : "World") + name + ".png",tex.EncodeToPNG());
                else
                    File.WriteAllBytes($"Logs/VillageFrames/{frame:000}.jpg",tex.EncodeToJPG(95));
            }
            finally
            {
                cam.targetTexture = dst;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                Destroy(tex);
            }
        }
    }
}
#endif
