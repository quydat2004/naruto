using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NarutoGame.EditorTools
{
    public static class VillageArchitectureBuilder
    {
        const string Folder = "Assets/Game/VerticalSlice/Architecture/";
        const string Prefab = Folder + "VillageStreets.prefab";
        const string Scene = "Assets/Game/Scenes/VerticalSlice_KonohaNaruto.unity";

        [Serializable] struct PlatformBox
        {
            public float x, y, z, width, height, depth;
        }

        [Serializable] struct Platforms { public PlatformBox[] boxes; }

        static void BuildBalconies(Transform parent)
        {
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "Balconies.json");
            var boxes = JsonUtility.FromJson<Platforms>(data.text).boxes;
            if (boxes == null || boxes.Length == 0 || boxes.Length % 2 != 0)
                throw new InvalidOperationException("Missing balcony deck/rail pair");
            for (int n = 0; n < boxes.Length; n++)
            {
                var box = boxes[n];
                var part = new GameObject((n % 2 == 0 ? "Deck_" : "Rail_") + n/2);
                part.transform.SetParent(parent, false);
                part.transform.localPosition = new Vector3(box.x, box.y, box.z);
                part.AddComponent<BoxCollider>().size = new Vector3(box.width, box.height, box.depth);
            }
        }

        [MenuItem("Tools/Naruto/Architecture/Refresh six villages")]
        public static void Refresh()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(Scene);
            var root = GameObject.Find("Konoha_VerticalSlice_World");
            if (!root) throw new InvalidOperationException("Missing village root");
            Install(root.transform);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Cannot save village scene");
            AssetDatabase.SaveAssets();
        }

        public static void Install(Transform world)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "VillageArchitecture.fbx");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "VillagePalette.shader");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "VillagePalette.png");
            if (!model || !texture || !shader || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Village architecture import failed. Check the Blender export and shader.");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Folder + "VillagePalette.mat");
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, Folder + "VillagePalette.mat");
            }
            mat.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(mat);
            var streets = new GameObject("VillageStreets");
            try
            {
                int count = 0;
                long tris = 0;
                foreach (var source in model.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = source.sharedMesh;
                    if (mesh.subMeshCount != 1 || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                        throw new InvalidOperationException("Invalid architecture mesh " + mesh.name);
                    var cell = new GameObject(source.name);
                    cell.transform.SetParent(streets.transform, false);
                    cell.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                    cell.transform.localScale = source.transform.lossyScale;
                    cell.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = cell.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = mat;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

                    // Base FBXs provide the distant silhouette and original room collision.
                    // Fix apparent size so one prop and a busy block have the same exit distance.
                    var group = cell.AddComponent<LODGroup>();
                    bool fine = source.name.StartsWith("Fine_", StringComparison.Ordinal);
                    float distance = fine ? 39f : 86f;
                    group.SetLODs(new[] { new LOD(0.2f, new Renderer[] { renderer }) });
                    group.localReferencePoint = mesh.bounds.center;
                    group.size = distance * 0.2f / Mathf.Abs(cell.transform.lossyScale.x);
                    if (renderer.bounds.size.magnitude > 100 || renderer.bounds.size.magnitude < 0.5f)
                        throw new InvalidOperationException("Unexpected world bounds " + source.name + " " + renderer.bounds);
                    count++;
                    tris += mesh.GetIndexCount(0) / 3;
                }
                if (count == 0) throw new InvalidOperationException("No buildings exported");
                BuildBalconies(streets.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(streets, Prefab)) throw new InvalidOperationException("Prefab save failed");
                Debug.Log($"[Architecture] {count} spatial cells, {tris} triangles before culling");
            }
            finally { UnityEngine.Object.DestroyImmediate(streets); }

            if (world.Find("VillageStreets") == null)
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), world);
        }

        public static void RefreshAndBuild()
        {
            Refresh();
            VerticalSliceSceneBuilder.BuildVerticalSliceWin64();
        }
    }
}
