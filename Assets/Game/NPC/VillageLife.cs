using System.Collections.Generic;
using NarutoGame.Player;
using NarutoGame.VerticalSlice;
using NarutoGame.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NarutoGame.NPC
{
    // All positions in each shop are relative to its worktop. The two versions of
    // Konoha have different furniture, floor heights and street orientations.
    public sealed class VillageLife : MonoBehaviour
    {
        readonly Dictionary<string,Mesh> _parts = new Dictionary<string,Mesh>();
        Material _material, _steam;
        Transform _shop, _market;
        bool _slice;
        static Transform _counter;
        internal static bool AtRamenCounter
        {
            get
            {
                if (!_counter || !_counter.gameObject.activeInHierarchy) return false;
                var pc = NinjaPlayerController.Instance;
                if (!pc || !pc.ActiveActor) return false;
                var p = _counter.InverseTransformPoint(pc.ActiveActor.position);
                return Mathf.Abs(p.x) < 3.3f && p.z < -.48f && p.z > -3.2f && Mathf.Abs(p.y + 1f) < 1.3f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= EnterVillage;
            SceneManager.sceneLoaded += EnterVillage;
        }

        static void EnterVillage(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "OpenWorld_Shinobi" && scene.name != "VerticalSlice_KonohaNaruto") return;
            var root = new GameObject("Konoha Residents");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<VillageLife>();
        }

        public Transform Part(string id, Transform parent, Vector3 p)
        {
            Transform t = Node(id, parent, p);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = _parts[id];
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _material;
            return t;
        }

        static Transform Node(string id, Transform parent, Vector3 p)
        {
            Transform t = new GameObject(id).transform;
            t.SetParent(parent, false);
            t.localPosition = p;
            return t;
        }

        static void Block(Transform parent, Vector3 p, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = p;
            box.size = size;
        }

        void Board(Transform parent, int color, float x, float y, float z, float w, float h, float d)
        {
            Part("Timber"+color, parent, new Vector3(x,y,z)).localScale = new Vector3(w,h,d);
        }

        void Start()
        {
            _slice = gameObject.scene.name == "VerticalSlice_KonohaNaruto";
            _material = Resources.Load<Material>("VillageLifeCel");
            var library = Resources.Load<GameObject>("VillageLife");
            if (!library || !_material) { enabled = false; return; }
            foreach (var filter in library.GetComponentsInChildren<MeshFilter>(true))
                _parts.Add(filter.name, filter.sharedMesh);
            BuildRamenBar();
            BuildFruitStand();
            if (_slice)
            {
                gameObject.AddComponent<VillageGardens>();
                VillageWalker.Populate(this);
            }
            Update();
        }

        void Update()
        {
            var player = NinjaPlayerController.Instance;
            if (!player || !player.ActiveActor) return;
            Vector3 p = player.ActiveActor.position;
            ActivateNear(_shop,p);
            ActivateNear(_market,p);
        }

        static void ActivateNear(Transform group, Vector3 position)
        {
            if (!group) return;
            bool visible = (position - group.position).sqrMagnitude < (group.gameObject.activeSelf ? 4900 : 3600);
            if (visible != group.gameObject.activeSelf) group.gameObject.SetActive(visible);
        }

        VillageResident Resident(Transform group, string role, float x, float y, float z, float yaw, float phase)
        {
            var root = Node(role, group, new Vector3(x,y,z));
            root.localRotation = Quaternion.Euler(0,yaw,0);
            var actor = root.gameObject.AddComponent<VillageResident>();
            actor.Build(this,role,phase,_slice);
            var hit = root.gameObject.AddComponent<CapsuleCollider>();
            hit.height = 1.48f;
            hit.center = Vector3.up * (-y-.25f);
            hit.radius = .21f;
            return actor;
        }

        void BuildRamenBar()
        {
            _shop = Node("Ichiraku",transform,_slice ? new Vector3(11,1.23f,-33.95f) : new Vector3(11.734f,1.081f,-31.448f));
            if (!_slice)
            {
                _shop.localRotation = Quaternion.Euler(0,4,0);
                // Extend the riverbank to the avenue. One surface collider under the planks.
                for (int i=0;i<14;i++)
                    Board(_shop,i%3==0 ? 0 : 1,-1.35f,-.833f,-1.02f-i*.204f,10.1f,.135f,.202f);
                Block(_shop,new Vector3(-1.35f,-.833f,-2.346f),new Vector3(10.1f,.135f,2.856f));
                Board(_shop,2,-1.35f,-.833f,-3.78f,10.14f,.15f,.07f);
                for(int i=0;i<5;i++)
                    Board(_shop,1,-6.21f+i*2.42f,-1.1f,-3.66f,.145f,.86f,.145f);
                Part("Stockpot",_shop,new Vector3(-.14f,0,.035f));
                _steam = KonohaAmbientVFX.CreateBrothSteam(_shop,_shop.TransformPoint(-.14f,.27f,.035f));
            }
            Block(_shop,new Vector3(0,-.5f,0),new Vector3(6.85f,1,.94f));
            // A timber pass with shelves, serving dishes and spice bins behind the staff.
            for (int j=0;j<2;j++)
            {
                float s = j==0 ? -1 : 1;
                Board(_shop,1,s*2.09f,.21f,.823f,1.65f,.046f,.221f);
                Board(_shop,0,s*2.09f,.435f,.918f,1.73f,.50f,.06f);
                for (int k=0;k<5;k++)
                {
                    float x = s*(1.52f+k*.274f);
                    float h = .143f+.035f*(k%3);
                    Board(_shop,k%2==0 ? 3 : 0,x,.23f+h*.5f,.796f,.193f,h,.157f);
                    Board(_shop,4,x,.24f+h,.796f,.208f,.029f,.174f);
                    Board(_shop,4,x,.301f,.716f,.062f,.087f,.018f);
                }
            }
            Resident(_shop,"Chef",_slice ? .48f : .28f,-.194f,.61f,180,0);
            Resident(_shop,"Tea",2.51f,-.19f,.60f,180,1.5f);
            float seat = _slice ? -.333f : -.218f;
            float depth = _slice ? -.935f : -.821f;
            float dx = _slice ? 1.3f : 1.25f;
            Resident(_shop,"Blue",-dx,seat,depth,0,.7f);
            Resident(_shop,"Rose",dx,seat,depth,0,3.1f);
            for (int i=-2;i<=2;i++)
                Block(_shop,new Vector3(i*dx,seat-.42f,depth),new Vector3(.38f,.62f,.39f));
            if (_slice)
            {
                _counter = _shop;
                if (!Progression.PlayerProgressionAndEconomy.Instance)
                    gameObject.AddComponent<Progression.PlayerProgressionAndEconomy>();
            }
            else
            {
                var shop = Node("NPC_RamenCook",_shop,new Vector3(.27f,-.96f,.26f)).gameObject.AddComponent<VillageNPCController>();
                shop.npcId = "IchirakuCook";
                shop.displayNameVi = "Bếp trưởng quán mì Ichiraku";
                shop.npcRole = VillageNPCRole.ShopMerchant;
                shop.interactRadius = 3.45f;
                shop.dialogueSequenceId = "SEQ_RAMEN";
            }
        }

        void BuildFruitStand()
        {
            float ground = _slice ? VerticalSliceSpawnAligner.SampleKonohaFloorY(5.5f,-118,1.69f)
                : WorldChunkStreamer.Instance.SampleGroundHeight(new Vector3(6,1.7f,-118),1.7f);
            _market = Node("FruitStand",transform,new Vector3(_slice ? 5.47f : 6.3f,ground+.93f,-118));
            _market.localRotation = Quaternion.Euler(0,90,0);
            Board(_market,1,0,-.066f,0,2.26f,.132f,.69f);
            Board(_market,0,0,-.495f,0,2.1f,.86f,.60f);
            for (int i=-4;i<=4;i++)
                Board(_market,2,i*.23f,-.495f,-.307f,.021f,.85f,.034f);
            Block(_market,new Vector3(0,-.46f,0),new Vector3(2.26f,.93f,.69f));
            for (int s=-1;s<=1;s+=2)
            {
                Board(_market,2,s*1.08f,.26f,.31f,.08f,2.38f,.08f);
                Board(_market,0,0,.05f,s*.285f,2.08f,.1f,.035f);
            }
            for (int i=-4;i<=4;i++)
            {
                int c = i%2==0 ? 3 : 4;
                Board(_market,c,i*.27f,1.39f,0,.27f,.063f,1.53f);
                Board(_market,c,i*.27f,1.28f,-.745f,.265f,.205f,.045f);
            }
            for (int section=-1;section<=1;section++)
            {
                string fruit = section==0 ? "Apple" : section<0 ? "Pear" : "Citrus";
                float x = section*.667f;
                for (int i=0;i<4;i++)
                    for (int j=-1;j<=1;j++)
                        Part(fruit,_market,new Vector3(x+(i-1.5f)*.151f,.061f,j*.154f)).localRotation = Quaternion.Euler(j*9,i*37,j*3);
                for (int j=-1;j<=1;j++)
                    Part(fruit,_market,new Vector3(x+j*.151f,.151f,.075f));
                Board(_market,2,x+.332f,.057f,0,.021f,.114f,.57f);
                Board(_market,4,x,.005f,-.323f,.21f,.107f,.02f);
                Board(_market,1,x,-.013f,-.337f,.117f,.007f,.011f);
                Board(_market,1,x,.017f,-.337f,.147f,.012f,.011f);
            }
            Resident(_market,"Vendor",-.36f,-.112f,.55f,180,.1f);
            Resident(_market,"Buyer",.39f,-.112f,-.68f,0,2.2f);
            MergeFixtures(_market);
            MergeFixtures(_shop);
        }

        // Counter fittings share one vertex colour material. Only the direct,
        // stationary mesh children are batched. Residents keep independent pivots.
        void MergeFixtures(Transform group)
        {
            var parts = new List<CombineInstance>();
            foreach (Transform t in group)
            {
                if (!t.TryGetComponent<MeshFilter>(out var filter)) continue;
                parts.Add(new CombineInstance {mesh=filter.sharedMesh, transform=group.worldToLocalMatrix*t.localToWorldMatrix});
                t.gameObject.SetActive(false);
                Destroy(t.gameObject);
            }
            var mesh = new Mesh {name=group.name+" fittings"};
            mesh.CombineMeshes(parts.ToArray());
            group.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            group.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _material;
        }

        void OnDestroy()
        {
            if (_steam) Destroy(_steam);
            foreach (var group in new[]{_shop,_market})
                if (group && group.TryGetComponent<MeshFilter>(out var mf)) Destroy(mf.sharedMesh);
        }
    }
}
