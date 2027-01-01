#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Xingzhe.Arena;

namespace Xingzhe.Editor
{
    public sealed class BlenderAssetImporter : AssetPostprocessor
    {
        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        private static string RepositoryRoot => Path.GetDirectoryName(ProjectRoot);
        private static string ManifestPath => Path.Combine(RepositoryRoot,
            BlenderExportManifest.ExportDirectory, "manifest.json");

        [MenuItem("Xingzhe/Import Blender Exports")]
        public static void Import()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            BlenderExport[] entries = ReadManifest();
            if (entries.Length == 0)
                return;

            string folder = BlenderExportManifest.ModelDirectory.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/_Project", "Models");
            if (!AssetDatabase.IsValidFolder(folder) || IsLink(Path.Combine(ProjectRoot, folder)))
            {
                Debug.LogError("Cannot safely import FBX files into " + folder);
                return;
            }

            int imported = 0;
            foreach (BlenderExport entry in entries)
            {
                string source = Path.Combine(RepositoryRoot, entry.fbx);
                string target = Path.Combine(ProjectRoot, entry.AssetPath);
                try
                {
                    var file = new FileInfo(source);
                    if (!file.Exists || file.Length != entry.fbx_bytes || IsLink(source) ||
                        (File.Exists(target) && IsLink(target)))
                    {
                        Debug.LogWarning("Skipping missing, linked or size-mismatched export " + entry.fbx);
                        continue;
                    }

                    // The gate FBX refers to the artist's absolute paths. Import local copies first.
                    if (entry.name == "zuixianju_gatehouse")
                    {
                        ImportTexture("jiu_banner.png");
                        ImportTexture("zuixianju_plaque.png");
                    }
                    else if (entry.name == "wine_stall_awning")
                        ImportTexture("wusan_banner.png");

                    // Preserve the destination metadata and GUID across art revisions.
                    File.Copy(source, target, overwrite: true);
                    AssetDatabase.ImportAsset(entry.AssetPath,
                        ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(entry.AssetPath) != null)
                        imported++;
                    else
                        Debug.LogWarning("Unity could not load " + entry.AssetPath);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    Debug.LogWarning("Cannot import " + entry.fbx + ". " + error.Message);
                }
            }
            Debug.Log($"Xingzhe imported {imported}/{entries.Length} FBX files. Skipped files keep any previous Unity copy.");
        }

        private static void ImportTexture(string fileName)
        {
            string source = Path.Combine(RepositoryRoot, "blender-assets", "textures", fileName);
            string asset = BlenderExportManifest.ModelDirectory + fileName;
            string target = Path.Combine(ProjectRoot, asset);
            try
            {
                if (!File.Exists(source) || IsLink(source) || (File.Exists(target) && IsLink(target)))
                    return;
                File.Copy(source, target, overwrite: true);
                AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                // A texture is optional. Its absence must not prevent importing the gate mesh.
                Debug.LogWarning("Cannot import " + fileName + ". " + error.Message);
            }
        }

        private void OnPostprocessMaterial(Material material)
        {
            string fileName;
            if (assetPath == BlenderExportManifest.ModelDirectory + "wine_stall_awning.fbx" &&
                material.name == "Wusan_Banner_Mat")
                fileName = "wusan_banner.png";
            else if (assetPath == BlenderExportManifest.ModelDirectory + "zuixianju_gatehouse.fbx")
            {
                switch (material.name)
                {
                    case "Jiu_Banner_Mat": fileName = "jiu_banner.png"; break;
                    case "Zuixianju_Plaque_Mat": fileName = "zuixianju_plaque.png"; break;
                    default: return;
                }
            }
            else
                return;
            var image = AssetDatabase.LoadAssetAtPath<Texture2D>(BlenderExportManifest.ModelDirectory + fileName);
            if (image != null)
                material.mainTexture = image;
        }

        private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        private static BlenderExport[] ReadManifest()
        {
            try
            {
                return BlenderExportManifest.Parse(File.ReadAllText(ManifestPath));
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException ||
                                           error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Blender exports unavailable. " + error.Message);
                return Array.Empty<BlenderExport>();
            }
        }

        // Import workers can be separate processes. Resolve the entry from disk, never from menu state.
        private BlenderExport Entry()
        {
            if (!assetPath.StartsWith(BlenderExportManifest.ModelDirectory, StringComparison.Ordinal) ||
                !assetPath.EndsWith(".fbx", StringComparison.Ordinal))
                return null;
            return Array.Find(ReadManifest(), item => item.AssetPath == assetPath);
        }

        private void OnPreprocessModel()
        {
            BlenderExport entry = Entry();
            if (entry == null)
                return;

            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.addCollider = false;
            importer.animationType = entry.IsHumanoid
                ? ModelImporterAnimationType.Human : ModelImporterAnimationType.None;
            if (entry.IsHumanoid)
            {
                // A Humanoid request does not guarantee a valid Avatar or skin weights.
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
        }

        private void OnPostprocessModel(GameObject model)
        {
            BlenderExport entry = Entry();
            // No duplicate actor colliders on hand-held props or solid boxes across an open stall.
            if (entry == null || entry.IsHumanoid || entry.name == "qimei_staff" ||
                entry.name == "xingzhe_blade" || entry.name == "wine_stall_awning")
                return;

            // Work in metres before parenting. FBX roots may include an axis or unit conversion.
            var proxy = new GameObject("Collision");
            Vector3 size = new Vector3(entry.width_m, entry.height_m, entry.depth_m);
            proxy.transform.position = new Vector3(0f, size.y * 0.5f, 0f);
            if (entry.name == "arena_pillar" || entry.name == "wine_vat_intact" || entry.name == "wine_jar")
            {
                var capsule = proxy.AddComponent<CapsuleCollider>();
                capsule.radius = entry.name == "arena_pillar" ? KuaihuolinLayout.PillarRadius :
                    Mathf.Min(size.x, size.z) * 0.5f;
                capsule.height = size.y;
                capsule.isTrigger = entry.name == "wine_jar";
            }
            else
            {
                var box = proxy.AddComponent<BoxCollider>();
                box.size = size;
                box.isTrigger = entry.name == "wooden_stool" || entry.name == "wine_gourd" ||
                                entry.name == "wine_vat_broken";
            }
            proxy.transform.SetParent(model.transform, true);
        }
    }
}
#endif
