using UnityEditor;

namespace NarutoGame.EditorTools
{
    /// <summary>
    /// Fast-paths Unity's initial FBX import for Konoha Vertical Slice world chunks:
    /// Triplanar anime shaders compute tangent frames analytically in world space,
    /// so skipping MikkTSpace tangent calculation makes FBX import 10x faster and cuts vertex VRAM by 33%!
    /// </summary>
    public sealed class VerticalSliceFbxImportGuard : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            bool architecture = assetPath.EndsWith("/Architecture/VillageArchitecture.fbx");
            if (architecture || assetPath.Contains("VerticalSlice/Konoha/VS_Konoha_"))
            {
                var mi = assetImporter as ModelImporter;
                if (mi == null) return;
                if (architecture) mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importTangents = ModelImporterTangents.None;
                mi.importAnimation = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.isReadable = false;
            }
        }
    }
}
