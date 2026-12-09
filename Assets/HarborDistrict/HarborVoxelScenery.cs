using UnityEngine;

public static class HarborVoxelScenery
{
    static readonly Color Brick=new Color(.47f,.25f,.20f);
    static readonly Color Oxide=new Color(.48f,.16f,.16f);
    static readonly Color Ivory=new Color(.80f,.76f,.62f);
    static readonly Color Glass=new Color(.18f,.28f,.32f);
    static readonly Color Rubber=new Color(.12f,.13f,.14f);
    static readonly Color Timber=new Color(.45f,.30f,.19f);
    static readonly Color Olive=new Color(.35f,.42f,.20f);

    public static void Install(Transform district)
    {
        if(!district || district.Find("Voxel street detail")) return;
        var holder=new GameObject("Voxel street detail").transform;
        holder.SetParent(district,false);
        var source=Resources.Load<Shader>("InhumanityVoxel");
        if(!source) return;
        var palette=new Material(source) { name="Shared street palette" };
        foreach(var candidate in district.GetComponentsInChildren<MeshRenderer>())
        {
            if(candidate.name!="Park tree crown" && candidate.name!="Tree canopy") continue;
            candidate.enabled=false;
            Foliage(holder,palette,candidate.bounds.center);
        }

        Van(holder,palette,new Vector3(-11,0,26),8,new Color(.70f,.66f,.48f));
        Van(holder,palette,new Vector3(32,0,65),-15,new Color(.66f,.70f,.66f));
        Crates(holder,palette,new Vector3(89,.045f,25.5f));
        for(int i=0;i<5;i++)
        {
            var mesh=new VoxelCharacterArt.Part(Vector3.zero,1);
            Box(mesh,0,0,0,.66f,.045f,.66f,Rubber);
            for(int bar=-2;bar<=2;bar++) Box(mesh,bar*.103f,.025f,0,.03f,.019f,.47f,Glass);
            MeshAt(holder,palette,"Storm drain",new Vector3(-22+i*11,.079f,15.45f),0,mesh);
        }
    }

    static void Van(Transform parent,Material material,Vector3 point,float yaw,Color paint)
    {
        var mesh=new VoxelCharacterArt.Part(Vector3.zero,1);
        Box(mesh,0,.77f,0,2.08f,.85f,4.3f,paint,.14f);
        Box(mesh,0,1.52f,-.51f,2.04f,1.20f,3.18f,paint,.18f);
        Box(mesh,0,2.14f,-.64f,1.95f,.19f,2.95f,Ivory,.07f);
        Box(mesh,0,1.54f,1.10f,1.78f,.65f,.058f,Glass,.025f);
        Box(mesh,0,1.55f,1.147f,.045f,.70f,.033f,Rubber);
        Box(mesh,0,.86f,2.16f,1.18f,.30f,.10f,Rubber);
        Box(mesh,0,.55f,2.21f,2.03f,.23f,.23f,Glass);
        Box(mesh,0,.55f,-2.20f,2.03f,.23f,.22f,Glass);
        for(int side=-1;side<=1;side+=2)
        {
            Box(mesh,side*1.027f,1.56f,.56f,.06f,.57f,.88f,Glass);
            Box(mesh,side*1.048f,1.02f,.26f,.07f,.069f,.30f,Rubber);
            Box(mesh,side*.78f,.91f,2.165f,.30f,.22f,.07f,Ivory);
            Box(mesh,side*.80f,.93f,-2.145f,.22f,.38f,.065f,Oxide);
            for(int end=-1;end<=1;end+=2)
            {
                Box(mesh,side*1.0f,.48f,end*1.37f,.36f,.73f,.76f,Rubber,.16f);
                Box(mesh,side*1.193f,.48f,end*1.37f,.047f,.35f,.34f,Glass,.015f);
            }
        }
        var vehicle=MeshAt(parent,material,"Abandoned harbor van",point,yaw,mesh);
        var body=vehicle.AddComponent<BoxCollider>();
        body.center=new Vector3(0,.95f,0);
        body.size=new Vector3(2.1f,1.90f,4.3f);
    }

    static void Crates(Transform parent,Material material,Vector3 point)
    {
        var mesh=new VoxelCharacterArt.Part(Vector3.zero,1);
        for(int i=0;i<3;i++)
        {
            float x=i==2?-.48f:i*.94f-.48f;
            float y=i==2?1.1f:.38f;
            Box(mesh,x,y,0,.87f,.72f,.79f,Timber);
            for(int side=-1;side<=1;side+=2)
                Box(mesh,x+side*.32f,y,.405f,.13f,.74f,.08f,Ivory);
            Box(mesh,x,y,.423f,.53f,.11f,.068f,Brick);
        }
        MeshAt(parent,material,"Banded freight crates",point,16,mesh);
    }

    static void Foliage(Transform parent,Material material,Vector3 position)
    {
        var mesh=new VoxelCharacterArt.Part(Vector3.zero,1);
        Box(mesh,0,0,0,3.04f,2.00f,3.12f,Olive,.22f);
        Box(mesh,-.72f,.90f,-.57f,2.47f,1.35f,2.41f,new Color(.43f,.50f,.23f),.18f);
        Box(mesh,.82f,.13f,.65f,2.76f,1.46f,2.65f,new Color(.29f,.36f,.17f),.20f);
        Box(mesh,-1.15f,-.49f,.55f,1.59f,1.14f,1.72f,new Color(.30f,.39f,.19f),.15f);
        Box(mesh,.17f,1.50f,.31f,1.83f,.97f,1.66f,new Color(.50f,.57f,.27f),.15f);
        MeshAt(parent,material,"Layered park foliage",position,0,mesh);
    }

    static void Box(VoxelCharacterArt.Part mesh,float x,float y,float z,float w,float h,float d,Color paint,float bevel=.025f)
        =>mesh.Box(new Vector3(x,y,z),new Vector3(w,h,d),paint,bevel,0);

    static GameObject MeshAt(Transform holder,Material palette,string label,Vector3 position,float yaw,VoxelCharacterArt.Part mesh)
    {
        var prop=new GameObject(label);
        prop.transform.SetParent(holder,false);
        prop.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
        prop.AddComponent<MeshFilter>().sharedMesh=mesh.Finish();
        prop.AddComponent<MeshRenderer>().sharedMaterial=palette;
        return prop;
    }
}

