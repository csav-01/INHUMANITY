using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;

[InitializeOnLoad]
public static class BuildInhumanity
{
    const string ScenePath = "Assets/Scenes/InhumanityPlaytest.unity";
    static BuildInhumanity()
    {
        EditorApplication.delayCall += () => { if (!File.Exists(ScenePath)) Create(); };
    }
    [MenuItem("INHUMANITY/Rebuild Playtest Scene")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Material grass = Mat("Grass", new Color(.34f,.57f,.32f));
        Material road = Mat("Road", new Color(.19f,.23f,.25f));
        Material path = Mat("Sidewalk", new Color(.6f,.61f,.56f));
        Material wall = Mat("Building", new Color(.63f,.65f,.57f));
        Material roof = Mat("Roof", new Color(.32f,.37f,.40f));
        Material wood = Mat("Wood", new Color(.43f,.29f,.17f));
        Material leaf = Mat("Leaf", new Color(.22f,.46f,.26f));
        Material skin = Mat("Skin", new Color(.9f,.7f,.48f));
        Material blue = Mat("Blue Shirt", new Color(.2f,.46f,.7f));
        Material pants = Mat("Pants", new Color(.18f,.2f,.28f));
        Material green = Mat("Zombie Green", new Color(.35f,.74f,.36f));
        Material infectedShirt = Mat("Zombie Shirt", new Color(.46f,.27f,.42f));
        Block("Ground", new Vector3(0,-.55f,0), new Vector3(90,1,90), grass);
        Block("Road", new Vector3(0,-.02f,12), new Vector3(90,.07f,9), road);
        Block("Road 2", new Vector3(19,-.015f,0), new Vector3(8,.07f,90), road);
        Block("Walkway", new Vector3(0,.025f,5.9f), new Vector3(90,.08f,1.3f), path);
        for(int i=-3;i<=3;i++) Block("Road dash", new Vector3(i*12,.035f,12), new Vector3(5,.02f,.17f), path);
        for(int i=0;i<8;i++)
        {
            float x = -30 + (i%4)*13; float z = -18 + (i/4)*18;
            House(x,z,wall,roof,wood);
        }
        for(int i=0;i<30;i++)
        {
            float x = -42+(i*17%83), z=-39+(i*29%79);
            if (Mathf.Abs(z-12)<7 || Mathf.Abs(x-19)<6 || (x>-35 && x<12 && z>-25 && z<12)) continue;
            Block("Tree trunk", new Vector3(x,1.4f,z), new Vector3(.75f,2.8f,.75f), wood);
            Block("Tree canopy", new Vector3(x,3.5f,z), new Vector3(3.4f,3.3f,3.4f), leaf);
        }
        GameObject manager = new GameObject("Game Manager"); var game = manager.AddComponent<InhumanityGame>();
        GameObject player = new GameObject("Player Zombie"); player.transform.position = new Vector3(0,1.05f,0);
        var cc = player.AddComponent<CharacterController>(); cc.height=2.1f; cc.radius=.38f; cc.center=new Vector3(0,.05f,0);
        var p = player.AddComponent<PlayerZombie>(); game.player = p;
        Character(player.transform, green, infectedShirt, pants, "Visual");
        GameObject camera = new GameObject("Third Person Camera"); camera.tag="MainCamera";
        var cam = camera.AddComponent<Camera>(); cam.fieldOfView=65; camera.AddComponent<AudioListener>();
        camera.transform.position = new Vector3(0,4,-4);
        camera.AddComponent<ThirdPersonCamera>().target = player.transform;
        for(int i=0;i<10;i++)
        {
            GameObject human = new GameObject("Human Survivor " + (i+1));
            human.transform.position = new Vector3(-24+(i%5)*10,1.05f,-11+(i/5)*32);
            var npc = human.AddComponent<HumanNPC>();
            npc.visual = Character(human.transform,skin,blue,pants,"Visual").transform;
        }
        GameObject sun = new GameObject("Sun"); var light=sun.AddComponent<Light>(); light.type=LightType.Directional; light.intensity=1.5f; sun.transform.rotation=Quaternion.Euler(45,-35,0);
        RenderSettings.ambientLight = new Color(.65f,.72f,.8f);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new [] {new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("INHUMANITY playtest created. Open Assets/Scenes/InhumanityPlaytest.unity and press Play.");
    }
    static Material Mat(string name,Color color)
    {
        Directory.CreateDirectory("Assets/Materials"); string path="Assets/Materials/"+name+".mat";
        Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null) { Shader s=Shader.Find("Universal Render Pipeline/Lit"); if(s==null) s=Shader.Find("Standard"); m=new Material(s); AssetDatabase.CreateAsset(m,path); }
        if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",color);
        if(m.HasProperty("_Color")) m.SetColor("_Color",color);
        return m;
    }
    static GameObject Block(string name,Vector3 pos,Vector3 scale,Material material,Transform parent=null)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name;
        if(parent) go.transform.SetParent(parent,false);
        go.transform.localPosition=pos; go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=material;
        return go;
    }
    static GameObject Character(Transform parent,Material skin,Material shirt,Material pants,string name)
    {
        GameObject root=new GameObject(name); root.transform.SetParent(parent,false);
        root.transform.localPosition = new Vector3(0,-1.05f,0);
        Block("Torso",new Vector3(0,1.35f,0),new Vector3(.9f,.9f,.48f),shirt,root.transform);
        Block("Head",new Vector3(0,2.05f,0),new Vector3(.68f,.68f,.64f),skin,root.transform);
        var la=Block("Left Arm",new Vector3(-.66f,1.35f,0),new Vector3(.36f,.85f,.4f),skin,root.transform);
        var ra=Block("Right Arm",new Vector3(.66f,1.35f,0),new Vector3(.36f,.85f,.4f),skin,root.transform);
        var ll=Block("Left Leg",new Vector3(-.24f,.48f,0),new Vector3(.4f,.9f,.42f),pants,root.transform);
        var rl=Block("Right Leg",new Vector3(.24f,.48f,0),new Vector3(.4f,.9f,.42f),pants,root.transform);
        var anim=root.AddComponent<ZombieVisual>(); anim.leftArm=la.transform; anim.rightArm=ra.transform; anim.leftLeg=ll.transform; anim.rightLeg=rl.transform;
        foreach(Collider c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return root;
    }
    static void House(float x,float z,Material wall,Material roof,Material door)
    {
        Block("House",new Vector3(x,2,z),new Vector3(8,4,7),wall);
        Block("Roof",new Vector3(x,4.3f,z),new Vector3(8.7f,.7f,7.7f),roof);
        Block("Door",new Vector3(x,1.25f,z-3.57f),new Vector3(1.4f,2.5f,.12f),door);
    }
}
