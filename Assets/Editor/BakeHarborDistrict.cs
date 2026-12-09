using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

static class BakeHarborDistrict
{
    const string ScenePath = "Assets/Scenes/InhumanityPlaytest.unity";
    const string SourcePrefab = "Assets/HarborDistrict/Resources/InhumanityHarbor/Harbor District.prefab";

    [MenuItem("INHUMANITY/Bake editable Harbor District")]
    public static void Bake()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || scene.isDirty)
            throw new System.InvalidOperationException("Open the saved InhumanityPlaytest scene with no unsaved edits.");
        var manager = Object.FindAnyObjectByType<InhumanityGame>();
        if (!manager) throw new System.InvalidOperationException("The playtest scene is missing its game manager.");

        GameObject district = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "Harbor District");
        if (district && district.transform.Find("Harbor street upgrades"))
        {
            Selection.activeGameObject = district;
            Debug.Log("This scene already contains the editable Harbor District.");
            return;
        }
        if (!district)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefab);
            district = (GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            PrefabUtility.UnpackPrefabInstance(district,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        }
        HarborStreets.Install(district.transform);
        HarborVoxelScenery.Install(district.transform);
        new HarborInteriors(manager.transform);
        BreakwaterStation.InstallSign();

        string folder = AssetDatabase.GUIDToAssetPath(
            AssetDatabase.CreateFolder("Assets/HarborDistrict","Editable Harbor"));
        string materials = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(folder,"Materials"));
        var meshes = new Dictionary<Mesh,Mesh>();
        Mesh firstMesh = null;
        string meshPath = folder+"/Harbor Geometry.asset";
        var palette = new Dictionary<string,Material>();
        var roots = new [] { district.transform, manager.transform.Find("Harbor interiors") };
        foreach (var root in roots)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (!mesh || EditorUtility.IsPersistent(mesh)) continue;
                if (!meshes.TryGetValue(mesh,out Mesh saved))
                {
                    saved = Object.Instantiate(mesh);
                    saved.name = filter.name;
                    if (!firstMesh) { AssetDatabase.CreateAsset(saved,meshPath); firstMesh = saved; }
                    else AssetDatabase.AddObjectToAsset(saved,firstMesh);
                    meshes.Add(mesh,saved);
                }
                filter.sharedMesh = saved;
            }
            foreach (var collider in root.GetComponentsInChildren<MeshCollider>(true))
                if (collider.sharedMesh && meshes.TryGetValue(collider.sharedMesh,out Mesh saved))
                    collider.sharedMesh = saved;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.TryGetComponent<TextMesh>(out var text))
                {
                    if (!text.font) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    renderer.sharedMaterial = text.font.material;
                    continue;
                }
                var source = renderer.sharedMaterial;
                if (!source) continue;
                var overrides = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(overrides);
                if (EditorUtility.IsPersistent(source) && overrides.isEmpty) continue;
                string group = SurfaceGroup(renderer.name);
                Color tint = overrides.GetColor("_Color");
                bool tinted = !overrides.isEmpty && tint.a > 0;
                string key = tinted ? group+" "+ColorUtility.ToHtmlStringRGB(tint) : group;
                if (!palette.TryGetValue(key,out Material material))
                {
                    material = new Material(source) { name = key };
                    if (tinted)
                    {
                        if (material.HasProperty("_Color")) material.SetColor("_Color",tint);
                        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",tint);
                    }
                    string path = AssetDatabase.GenerateUniqueAssetPath(materials+"/"+key+".mat");
                    AssetDatabase.CreateAsset(material,path);
                    palette.Add(key,material);
                }
                renderer.sharedMaterial = material;
                renderer.SetPropertyBlock(null);
            }
        }

        var camera = Camera.main;
        if (camera)
        {
            var view = new Vector3(13,10,-3);
            camera.transform.SetPositionAndRotation(view,Quaternion.LookRotation(new Vector3(19,0,12)-view));
        }
        Selection.activeGameObject = district;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new System.InvalidOperationException("Unity could not save InhumanityPlaytest.");
        Debug.Log($"Baked {meshes.Count} editable meshes and {palette.Count} materials into {folder}.");
    }

    static string SurfaceGroup(string name)
    {
        string part = name.ToLowerInvariant();
        if (part.Contains("lamp lens")) return "Lamp lenses";
        if (part.Contains("sidewalk") || part.Contains("paved") || part.Contains("footing") ||
            part.Contains("apron") || part.Contains("pad")) return "Concrete and sidewalks";
        if (part.Contains("stripe") && !part.Contains("awning") || part.Contains("marking") ||
            part.Contains("lane") || part.Contains("stop line") || part.Contains("street line")) return "Road markings";
        if (part.Contains("glass")) return "Window glass";
        if (part.Contains("roof") || part.Contains("gable")) return "Roofs and gables";
        if (part.Contains("window")) return "Window frames";
        if (part.Contains("house body") || part.Contains("siding")) return "House siding";
        if (part.Contains("foliage") || part.Contains("hedge") || part.Contains("garden bed")) return "Foliage and hedges";
        if (part.Contains("awning") || part.Contains("valance")) return "Market canvas";
        if (part.Contains("market") || part.Contains("storefront") || part.Contains("produce")) return "Market frontage";
        if (part.Contains("deck plank") || part.Contains("gangway") || part.Contains("crate")) return "Pier timber and crates";
        if (part.Contains("stop sign")) return "Stop signs";
        return "Exterior and room details";
    }
}
