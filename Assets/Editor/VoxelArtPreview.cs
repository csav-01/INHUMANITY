using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VoxelArtPreview
{
    const string Showcase = "Assets/Scenes/CharacterShowcase.unity";
    const string Playtest = "Assets/Scenes/InhumanityPlaytest.unity";
    const string AssetRoot = "Assets/HarborDistrict/Resources/Editable Characters";

    [MenuItem("INHUMANITY/Asset Tools/Open Character Showcase")]
    static void Open()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Showcase)) Build();
        var scene = EditorSceneManager.OpenScene(Showcase);
        Selection.activeGameObject = scene.GetRootGameObjects().First(go => go.name == "Editable characters");
        if (SceneView.lastActiveSceneView)
        {
            var view = SceneView.lastActiveSceneView;
            view.LookAt(new Vector3(0,1,-3),Quaternion.Euler(22,180,0),13);
            view.Focus();
        }
    }

    static void Build()
    {
        var source = SceneManager.GetSceneByPath(Playtest);
        bool openedSource = !source.isLoaded;
        if (openedSource) source = EditorSceneManager.OpenScene(Playtest,OpenSceneMode.Additive);
        var origins = source.GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<HumanNPC>())
            .Select(npc => npc.transform.position)
            .Concat(HarborMission.SurvivorCrowdSpawns).ToArray();
        if (openedSource) EditorSceneManager.CloseScene(source,true);

        var studio = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(studio);
        var display = new GameObject("Editable characters").transform;
        var players = Group(display,"Players");
        var humans = Group(display,"Survivors");
        var infected = Group(display,"Infected previews");
        if (!AssetDatabase.IsValidFolder(AssetRoot))
            AssetDatabase.CreateFolder("Assets/HarborDistrict/Resources","Editable Characters");
        var library = ScriptableObject.CreateInstance<VoxelCharacterLibrary>();
        AssetDatabase.CreateAsset(library,AssetRoot+"/Character Library.asset");
        var entries = new List<VoxelCharacterLibrary.Appearance>();
        var shader = Resources.Load<Shader>("InhumanityVoxel");
        for (int i = 0; i < 2; i++)
        {
            bool male = i == 1;
            string name = male ? "Male player" : "Female player";
            var figure = MakeFigure(players,name,new Vector3((i-.5f)*2.7f,0,2.6f));
            entries.Add(Bake(figure,0,0,true,male,shader,library));
        }

        var seen = new HashSet<int>();
        int index = 0;
        foreach (var origin in origins)
        {
            int role = VoxelCharacterArt.SurvivorRole(origin);
            int seed = VoxelCharacterArt.SurvivorSeed(origin);
            int key = VoxelCharacterArt.AppearanceKey(seed,role,false);
            if (!seen.Add(key)) continue;
            string name = $"{(HumanNPC.Role)role} {++index:00}";
            int column = (index-1)%5, row = (index-1)/5;
            float x = (column-2)*3.35f, z = -row*3f;
            var figure = MakeFigure(humans,name,new Vector3(x-.61f,0,z));
            var entry = Bake(figure,seed,role,false,false,shader,library);
            entries.Add(entry);
            var copy = Object.Instantiate(figure,infected);
            copy.name = name+" infected";
            copy.localPosition = new Vector3(x+.61f,0,z);
            var preview = new Material(shader) { parent = entry.material, name = copy.name+" preview" };
            preview.SetFloat("_Infected",1);
            AssetDatabase.AddObjectToAsset(preview,library);
            foreach (var renderer in copy.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.SetPropertyBlock(null);
                renderer.sharedMaterial = preview;
            }
        }

        library.appearances = entries.ToArray();
        EditorUtility.SetDirty(library);
        AddStudio(display);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(studio,Showcase);
        EditorSceneManager.CloseScene(studio,true);
    }

    static Transform Group(Transform parent,string name)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent,false);
        return child;
    }

    static Transform MakeFigure(Transform parent,string name,Vector3 position)
    {
        var figure = Group(parent,name);
        figure.localPosition = position;
        return figure;
    }

    static VoxelCharacterLibrary.Appearance Bake(Transform figure,int seed,int role,bool hero,bool male,
        Shader shader,VoxelCharacterLibrary library)
    {
        var joints = VoxelCharacterArt.Apply(figure,seed,role,hero,male);
        var material = new Material(shader) { name = figure.name };
        material.SetFloat("_Infected",hero ? 1 : 0);
        AssetDatabase.CreateAsset(material,AssetRoot+"/"+figure.name+".mat");
        var entry = new VoxelCharacterLibrary.Appearance
        {
            key = VoxelCharacterArt.AppearanceKey(seed,role,hero,male),
            meshes = new Mesh[joints.Length],
            material = material
        };
        for (int i = 0; i < joints.Length; i++)
        {
            var filter = joints[i].GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(filter.sharedMesh);
            mesh.name = figure.name+" "+joints[i].name;
            AssetDatabase.AddObjectToAsset(mesh,library);
            entry.meshes[i] = filter.sharedMesh = mesh;
            var renderer = joints[i].GetComponent<MeshRenderer>();
            renderer.SetPropertyBlock(null);
            renderer.sharedMaterial = material;
        }
        return entry;
    }

    static void AddStudio(Transform display)
    {
        var sun = new GameObject("Studio light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.1f;
        sun.transform.rotation = Quaternion.Euler(42,145,0);
        RenderSettings.sun = sun;
        RenderSettings.ambientLight = new Color(.55f,.58f,.64f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Studio floor";
        floor.transform.position = new Vector3(0,-.13f,-3);
        floor.transform.localScale = new Vector3(20,.22f,17);
        var camera = new GameObject("Showcase camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.15f,.19f,.24f);
        camera.orthographic = true;
        camera.orthographicSize = 7.6f;
        camera.transform.position = new Vector3(0,10,16);
        camera.transform.LookAt(display.position+new Vector3(0,0,-3));
    }

    [MenuItem("INHUMANITY/Asset Tools/Open Character Showcase",true)]
    static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;
}
