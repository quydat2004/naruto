using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.VerticalSlice
{
    public sealed class VillageGardens : MonoBehaviour
    {
        Material _paint;
        Material _shade;
        Mesh _footprint;
        Mesh[] _plants;
        Mesh[] _farTrees;
        readonly System.Collections.Generic.List<Mesh> _scenery = new();
        readonly System.Random _rng = new(13579);
        public int Trees { get; private set; }
        public int Meadows { get; private set; }
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)_rng.NextDouble());

        void Awake()
        {
            var shader=Resources.Load<Shader>("GardenWind");
            if(!shader || !shader.isSupported) return;
            _paint=new Material(shader) {enableInstancing=true};
            var shadeShader=Resources.Load<Shader>("StreetShade");
            if(shadeShader && shadeShader.isSupported)
            {
                _shade=new Material(shadeShader) {enableInstancing=true};
                _footprint=new Mesh { name="Ground contact" };
                _footprint.vertices=new[]{new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)};
                _footprint.triangles=new[]{0,1,2,0,2,3};
                _footprint.UploadMeshData(true);
            }
            _plants=new[]
            {
                new GardenMesh(10).Tree("Mountain cherry",0xb94c76,0xffcbd7,petals:true),
                new GardenMesh(21).Tree("Zelkova",0x236242,0xa6d34d),
                new GardenMesh(38).Tree("Autumn maple",0xb23826,0xffae34),
                new GardenMesh(45).Tree("Bay laurel",0x175361,0x69c99f),
                new GardenMesh(59).Tree("Golden rain",0x875232,0xfada5a),
                new GardenMesh(68).Palm(),
                new GardenMesh(71).Flowers(0xfff6ce),
                new GardenMesh(82).Flowers(0xb4aaff)
            };
            _farTrees=new[]
            {
                new GardenMesh(10,true).Tree("Cherry canopy",0xb94c76,0xffcbd7),
                new GardenMesh(21,true).Tree("Zelkova canopy",0x236242,0xa6d34d),
                new GardenMesh(38,true).Tree("Maple canopy",0xb23826,0xffae34),
                new GardenMesh(45,true).Tree("Laurel canopy",0x175361,0x69c99f),
                new GardenMesh(59,true).Tree("Golden canopy",0x875232,0xfada5a)
            };
            var regionMgr = ShinobiWorldRegionManager.Instance;
            Transform MakeVillageRoot(string villageId)
            {
                var r = new GameObject("Gardens_" + villageId).transform;
                r.SetParent(transform, false);
                regionMgr?.RegisterVillageAttachment(villageId, r.gameObject);
                return r;
            }
            var konohaRoot = MakeVillageRoot("Konoha");
            void Leaf(int type,float x,float z,float size)
            {
                float y=VerticalSliceSpawnAligner.SampleKonohaFloorY(x,z,1.5f);
                Plant(type,new Vector3(x,y,z),size,konohaRoot);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                Leaf(sign<0?0:1,sign*8.7f,-136,1.14f);
                Leaf(1,sign*12.8f,-131,.88f);
                Leaf(0,sign*12.6f,-116,.92f);
                Leaf(sign<0?1:0,sign*8.1f,-105,1.15f);
                Leaf(1,sign*8.4f,-84,1.06f);
                Leaf(0,sign*7.25f,sign<0?-70:-65,1.27f);
                Leaf(1,sign*15,-62,1.25f);
                Leaf(1,sign*22,-106,1.18f);
                Leaf(0,sign*22,-82,1.17f);
                for(int k=0;k<7;k++)
                {
                    Leaf(k%2,sign*Range(29,38),-62+Range(-1,1)-k*11,Range(.91f,1.36f));
                    Leaf(k%2,sign*(24+k*9),-32+Range(-2,2),Range(1,1.32f));
                }
                for(int i=0;i<35;i++)
                {
                    float z=-137+i*2.18f+Range(-.36f,.36f);
                    if(Mathf.Abs(z+124)<3.3f || Mathf.Abs(z+94)<4 || (sign>0 && Mathf.Abs(z+118)<3.6f))continue;
                    Leaf(6+_rng.Next(2),sign*Range(5.82f,7.03f),z,Range(.72f,1.24f));
                    if(i%3==0)Leaf(6,sign*Range(8,9),z+1,1.23f);
                }
                foreach(float z in new[]{-104,-102,-100,-88,-86,-84,-131,-117})
                    Leaf(6+_rng.Next(2),sign*(z<-110?13:21),z,1.14f);
            }
            // The avenue already has wooden poles at these cross streets.
            foreach (float z in new[] {-130f,-102f,-74f,-20f})
            {
                float x = z < -60 ? 4.95f : 5.95f;
                float left = VerticalSliceSpawnAligner.SampleKonohaFloorY(-x,z,1);
                float right = VerticalSliceSpawnAligner.SampleKonohaFloorY(x,z,1);
                var cloth = new GardenMesh(318).Avenue("Konoha",x,right-left);
                _scenery.Add(cloth);
                Hang(cloth, new Vector3(0,left,z),Quaternion.identity,false,konohaRoot);
            }
            foreach(var v in ShinobiWorldRegionManager.Villages)
            {
                if(v.id=="Konoha")continue;
                var vRoot = MakeVillageRoot(v.id);
                int type=v.id switch {"Suna"=>5,"Iwa"=>2,"Kumo"=>4,_=>3};
                var center=new Vector3(v.centerXZ.x,v.fastTravelPos.y-.15f,v.centerXZ.y);
                var banners = new GardenMesh(417).Avenue(v.id,6.1f,0);
                _scenery.Add(banners);
                var horizon = new GardenMesh(541+type*17).Horizon(v.id);
                _scenery.Add(horizon);
                var vista = new GameObject(horizon.name);
                vista.transform.SetParent(vRoot,false);
                vista.transform.SetPositionAndRotation(center,Quaternion.Euler(0,v.fastTravelYaw,0));
                vista.AddComponent<MeshFilter>().sharedMesh=horizon;
                var skyline=vista.AddComponent<MeshRenderer>();
                skyline.sharedMaterial=_paint;
                skyline.shadowCastingMode=ShadowCastingMode.Off;
                skyline.lightProbeUsage=LightProbeUsage.Off;
                skyline.reflectionProbeUsage=ReflectionProbeUsage.Off;
                float spacing = v.id=="Kumo" || v.id=="Ame" ? 24f : 34f;
                foreach (float offset in new[] {-spacing,spacing})
                    Hang(banners,center+Vector3.right*offset,Quaternion.Euler(0,90,0),true,vRoot);
                for(int side=-1;side<=1;side+=2)
                for(int along=-1;along<=1;along+=2)
                {
                    foreach(float x in new[]{13,27,41,56})
                    {
                        var p=center+new Vector3(along*(x+Range(-1,1)),0,side*Range(7.8f,8.6f));
                        Plant(type,p,Range(.82f,1.18f),vRoot);
                        Plant(type==3?7:6,p+Vector3.right*1.16f,.93f,vRoot);
                    }
                    Plant(type,center+new Vector3(10*along,0,side*25),1.13f,vRoot);
                    Plant(type,center+new Vector3(17*along,0,side*27),.96f,vRoot);
                }
            }
        }

        void Hang(Mesh cloth, Vector3 position, Quaternion rotation, bool posts, Transform parent)
        {
            var go = new GameObject(cloth.name);
            go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(position,rotation);
            go.AddComponent<MeshFilter>().sharedMesh = cloth;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _paint;
            renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.105f,new Renderer[]{renderer})});
            lod.RecalculateBounds();
            if (!posts) return;
            for (int side=-1;side<=1;side+=2)
            {
                var post=go.AddComponent<CapsuleCollider>();
                post.radius=.18f;
                post.height=5.8f;
                post.center=new Vector3(6.1f*side,2.84f,0);
            }
        }

        void Plant(int type,Vector3 position,float size,Transform parent)
        {
            bool tree=type<6;
            var go=new GameObject(_plants[type].name);
            go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,Range(0,360),0));
            go.transform.localScale=Vector3.one*size;
            go.AddComponent<MeshFilter>().sharedMesh=_plants[type];
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=_paint;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            var lod=go.AddComponent<LODGroup>();
            if (type < _farTrees.Length)
            {
                var proxy=new GameObject("Distant canopy");
                proxy.transform.SetParent(go.transform,false);
                proxy.AddComponent<MeshFilter>().sharedMesh=_farTrees[type];
                var far=proxy.AddComponent<MeshRenderer>();
                far.sharedMaterial=_paint;
                far.shadowCastingMode=ShadowCastingMode.Off;
                far.lightProbeUsage=LightProbeUsage.Off;
                far.reflectionProbeUsage=ReflectionProbeUsage.Off;
                lod.SetLODs(new[]{new LOD(.33f,new Renderer[]{renderer}),new LOD(.048f,new Renderer[]{far})});
            }
            else lod.SetLODs(new[]{new LOD(tree?.075f:.095f,new Renderer[]{renderer})});
            lod.RecalculateBounds();
            if(tree)
            {
                Trees++;
                var trunk=go.AddComponent<CapsuleCollider>();
                trunk.radius=.265f;
                trunk.height=type==5?4.45f:2.62f;
                trunk.center=new Vector3(.085f,trunk.height*.5f,0);
                Contact(go.transform,1.53f,1.36f);
            }
            else
            {
                Meadows++;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        internal void Contact(Transform root,float width,float length)
        {
            if (!_shade) return;
            var pad=new GameObject("Footing");
            pad.transform.SetParent(root,false);
            pad.transform.localPosition=Vector3.up*.074f;
            pad.transform.localScale=new Vector3(width,1,length);
            pad.AddComponent<MeshFilter>().sharedMesh=_footprint;
            var rend=pad.AddComponent<MeshRenderer>();
            rend.sharedMaterial=_shade;
            rend.shadowCastingMode=ShadowCastingMode.Off;
            rend.receiveShadows=false;
            rend.lightProbeUsage=LightProbeUsage.Off;
            rend.reflectionProbeUsage=ReflectionProbeUsage.Off;
            var lod=pad.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.022f,new Renderer[]{rend})});
            lod.RecalculateBounds();
        }

        void OnDestroy()
        {
            if(_shade) Destroy(_shade);
            if(_footprint) Destroy(_footprint);
            if(_paint) Destroy(_paint);
            if(_plants!=null) foreach(var m in _plants)Destroy(m);
            if(_farTrees!=null) foreach(var m in _farTrees)Destroy(m);
            foreach(var mesh in _scenery) Destroy(mesh);
        }
    }
}
