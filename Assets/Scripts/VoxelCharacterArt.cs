using System.Collections.Generic;
using UnityEngine;

public static class VoxelCharacterArt
{
    static readonly Dictionary<int,Mesh[]> Library = new Dictionary<int,Mesh[]>();
    static readonly Vector3[] Pivots = {
        Vector3.zero, new Vector3(-.47f,1.25f,0),new Vector3(.47f,1.25f,0),
        new Vector3(-.195f,.66f,0),new Vector3(.195f,.66f,0)
    };
    static readonly Color[] Fabric = {
        new Color(.54f,.17f,.19f), new Color(.33f,.29f,.48f), new Color(.24f,.39f,.44f),
        new Color(.65f,.33f,.15f), new Color(.36f,.43f,.27f), new Color(.74f,.77f,.69f),
        new Color(.24f,.34f,.53f), new Color(.42f,.32f,.25f), new Color(.33f,.21f,.29f)
    };
    static Material shared;
    static VoxelCharacterLibrary editableLibrary;
    static readonly int InfectedId = Shader.PropertyToID("_Infected");

    public static int AppearanceKey(int seed,int role,bool hero,bool male=false)
    {
        int identity = unchecked(seed & int.MaxValue);
        int variant = hero ? (male ? 37 : 36) : identity % 9 + 9*(identity/9%4);
        return variant + 38*role;
    }

    public static int SurvivorSeed(Vector3 origin) => unchecked(
        Mathf.RoundToInt(origin.x*100)*73856093 ^ Mathf.RoundToInt(origin.z*100)*19349663);

    public static int SurvivorRole(Vector3 origin) =>
        Mathf.Abs(Mathf.RoundToInt(origin.x*11+origin.z*7))%4;

    public static Transform[] Apply(Transform root, int seed, int role, bool hero, bool male=false)
    {
        int key = AppearanceKey(seed,role,hero,male);
        if (!editableLibrary && Application.isPlaying)
            editableLibrary = Resources.Load<VoxelCharacterLibrary>("Editable Characters/Character Library");
        VoxelCharacterLibrary.Appearance appearance = editableLibrary ? editableLibrary.Find(key) : null;
        Mesh[] meshes = appearance?.meshes;
        if (meshes == null || meshes.Length != Pivots.Length || System.Array.Exists(meshes,mesh => !mesh))
        {
            if (!Library.TryGetValue(key,out meshes) || !meshes[0])
            {
                meshes = Build(key%38,role,hero,male);
                Library[key] = meshes;
            }
        }
        if (!shared)
        {
            var shader=Resources.Load<Shader>("InhumanityVoxel");
            shared=new Material(shader ? shader : Shader.Find("Standard")) { name="Voxel character shared palette" };
        }
        foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled=false;
        var copiedRig=root.Find("Voxel chibi rig");
        if(copiedRig)
        {
            copiedRig.gameObject.SetActive(false);
            copiedRig.name="Discarded template rig";
            Object.Destroy(copiedRig.gameObject);
        }
        var rig=new GameObject("Voxel chibi rig").transform;
        rig.SetParent(root,false);
        var joints=new Transform[5];
        string[] names={"Head and jacket","Left shoulder","Right shoulder","Left hip","Right hip"};
        for(int i=0;i<joints.Length;i++)
        {
            var joint=new GameObject(names[i]).transform;
            joint.SetParent(rig,false);
            joint.localPosition=Pivots[i];
            Mesh saved = appearance != null && i < appearance.meshes.Length ? appearance.meshes[i] : null;
            joint.gameObject.AddComponent<MeshFilter>().sharedMesh=saved ? saved : meshes[i];
            joint.gameObject.AddComponent<MeshRenderer>().sharedMaterial=appearance != null && appearance.material
                ? appearance.material : shared;
            joints[i]=joint;
        }
        SetInfected(root,hero);
        return joints;
    }

    public static void SetInfected(Transform root,bool infected)
    {
        var rig=root.Find("Voxel chibi rig");
        if(!rig) return;
        var tint=new MaterialPropertyBlock();
        tint.SetFloat(InfectedId,infected?1:0);
        foreach(var renderer in rig.GetComponentsInChildren<MeshRenderer>()) renderer.SetPropertyBlock(tint);
    }

    static Mesh[] Build(int identity,int role,bool hero,bool male)
    {
        int style=identity%9;
        int palette=identity/9%4;
        bool femaleHero=hero && !male;
        bool maleHero=hero && male;
        bool longHair=femaleHero || (!hero && (style==1 || style==3 || style==5 || style==8));
        bool softFace=longHair;
        float width=style==4?1.21f:style==3?1.13f:style==2?.85f:1;
        float height=style==6?.92f:style==7?1.06f:1;
        Color skin=new Color(.87f,.59f,.43f, .45f);
        skin=Color.Lerp(skin,new Color(.42f,.25f,.18f,.45f),palette*.22f);
        Color dye=Fabric[style];
        if(hero) dye=maleHero?new Color(.46f,.13f,.17f):new Color(.43f,.18f,.26f);
        else if(role==3) dye=Fabric[6];
        else if(role==1) dye=Fabric[5];
        Color trim=Color.Lerp(dye,Color.black,.35f);
        Color pants=femaleHero?new Color(.28f,.30f,.22f):new Color(.17f,.20f,.28f), leather=new Color(.10f,.092f,.10f);
        Color canvas=new Color(.67f,.65f,.55f), metal=new Color(.48f,.51f,.51f);
        Color hair=style==6 ? new Color(.58f,.55f,.52f) : Color.Lerp(new Color(.18f,.105f,.085f),new Color(.47f,.26f,.12f),palette*.28f);
        var pieces=new Part[5];
        for(int i=0;i<5;i++) pieces[i]=new Part(Pivots[i],height);
        var body=pieces[0];
        void B(float x,float y,float z,float w,float h,float d,Color color,float bevel=.06f,float tilt=0)
            =>body.Box(new Vector3(x,y,z),new Vector3(w,h,d),color,bevel,tilt);
        B(0,.77f,0,.70f*width,.25f,.42f,pants);
        B(0,1.10f,0,.76f*width,.56f,.45f,trim);
        B(0,1.14f,.223f,.33f,.51f,.049f,canvas);
        B(0,1.43f,0,.27f,.23f,.29f,skin);
        for(int sign=-1;sign<=1;sign+=2)
        {
            B(sign*.255f*width,1.12f,.235f,.30f*width,.54f,.115f,dye,.035f,sign*2);
            B(sign*.27f*width,.99f,.308f,.18f,.13f,.062f,trim,.02f);
            B(sign*.13f,1.35f,.25f,.10f,.24f,.08f,trim,.025f,-sign*18);
            if(femaleHero || style==8) B(sign*.30f,1.18f,.302f,.073f,.52f,.055f,leather,.02f);
        }
        B(0,.807f,.235f,.72f*width,.076f,.072f,leather);
        B(0,.81f,.282f,.13f,.079f,.039f,metal,.014f);
        if(femaleHero || style==8)
        {
            B(0,1.13f,-.31f,.48f,.45f,.29f,new Color(.22f,.28f,.23f));
            B(0,1.23f,-.46f,.44f,.20f,.07f,leather);
        }
        if(maleHero)
        {
            Color hood=new Color(.34f,.33f,.38f);
            B(0,1.381f,-.181f,.65f,.29f,.37f,hood,.075f);
            B(0,1.459f,-.247f,.49f,.135f,.29f,trim,.04f);
            for(int side=-1;side<=1;side+=2)
            {
                B(side*.23f,1.382f,.10f,.185f,.135f,.31f,hood,.037f,side*13);
                B(side*.15f,1.245f,.301f,.026f,.23f,.037f,canvas,.008f,side*4);
            }
        }
        if(femaleHero)
        {
            B(0,1.285f,.278f,.14f,.075f,.035f,metal,.012f);
            B(0,1.339f,.277f,.035f,.063f,.033f,leather,.009f);
        }
        if(role==3 || role==1)
            B(-.23f,1.24f,.312f,.13f,.11f,.034f,role==1?new Color(.73f,.20f,.22f):new Color(.78f,.66f,.31f),.009f);

        B(0,1.79f,0,.78f,.65f,.66f,skin,softFace?.093f:.069f);
        Color outline=new Color(.105f,.077f,.085f);
        Color iris=new Color(.30f+palette*.08f,.24f,.18f,.74f);
        for(int sign=-1;sign<=1;sign+=2)
        {
            B(sign*.392f,1.77f,-.018f,.103f,.19f,.16f,skin,.03f);
            B(sign*.185f,1.81f,.325f,.225f,softFace?.208f:.177f,.033f,outline,.016f);
            B(sign*.185f,1.80f,.346f,.183f,softFace?.148f:.125f,.015f,new Color(.87f,.84f,.75f),.006f);
            B(sign*.156f,1.80f,.355f,.103f,softFace?.141f:.119f,.015f,iris,.005f);
            B(sign*.135f,1.835f,.363f,.037f,.037f,.01f,canvas,.003f);
            B(sign*.186f,1.944f,.332f,.21f,softFace?.034f:.046f,.022f,hair,.008f,sign*(femaleHero?7:maleHero?14:-5));
            if(softFace)
            {
                B(sign*.269f,1.694f,.320f,.084f,.036f,.021f,new Color(.76f,.43f,.37f,.45f),.006f);
                B(sign*.282f,1.906f,.341f,.047f,.045f,.018f,outline,.005f,sign*-14);
                B(sign*.196f,1.758f,.360f,.019f,.019f,.012f,canvas,.003f);
            }
        }
        B(0,1.72f,.337f,.086f,.078f,.042f,skin,.016f);
        B(0,softFace?1.649f:1.628f,.331f,softFace?.092f:.143f,.026f,.029f,outline,.006f);
        B(.238f,1.70f,.334f,.075f,.046f,.018f,skin,.005f);
        if(style==4 || style==6) B(0,1.57f,.28f,.44f,.137f,.16f,hair,.035f);
        if(style!=7)
        {
            // A continuous cap and temple bridge anchor each layered strand.
            B(0,2.027f,-.021f,.835f,.299f,.735f,hair,.069f);
            B(0,1.880f,-.228f,.786f,.418f,.325f,hair,.064f);
            if(longHair)
                B(0,1.696f,-.297f,.756f,.434f,.27f,hair,.062f);
            for(int i=0;i<5;i++)
            {
                float x=(i-2)*.149f;
                float lift=maleHero?(i%3)*.039f:(i%3)*.021f;
                B(x,2.118f-lift,.111f,.205f,.234f,.515f,Color.Lerp(hair,canvas,.037f*i),.042f,(i-2)*8);
                B(x,2.009f-(i%2)*.017f,.323f,.182f,.211f+(i%3)*.016f,.190f,
                    Color.Lerp(hair,outline,.08f*i),.034f,(i-2)*(maleHero?12:8)-8);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                B(sign*.358f,1.957f,.073f,.197f,.399f,.609f,hair,.047f,sign*6);
                if(longHair)
                {
                    B(sign*.374f,1.729f,-.141f,.206f,.500f,.499f,hair,.046f,sign*7);
                    B(sign*.371f,1.814f,.247f,.164f,.34f,.242f,Color.Lerp(hair,canvas,.069f),.031f,sign*7);
                    B(sign*.353f,1.582f,.267f,.130f,.286f,.195f,hair,.032f,sign*8);
                }
                else if(maleHero)
                    B(sign*.337f,1.906f,.294f,.14f,.315f,.203f,hair,.031f,sign*17);
            }
            if(femaleHero || (!hero && style==1))
            {
                B(.20f,2.087f,-.304f,.337f,.285f,.355f,hair,.063f,10);
                B(.23f,2.06f,-.457f,.256f,.223f,.219f,dye,.044f,11);
                B(.262f,1.902f,-.511f,.326f,.367f,.322f,hair,.055f,13);
                B(.312f,1.654f,-.506f,.265f,.302f,.28f,Color.Lerp(hair,canvas,.064f),.047f,17);
                B(.359f,1.476f,-.478f,.168f,.19f,.208f,hair,.039f,24);
            }
            if(femaleHero)
                B(-.292f,2.040f,.407f,.141f,.046f,.039f,new Color(.75f,.56f,.48f),.01f,31);
        }
        if(role==3 || style==7)
        {
            B(0,2.113f,0,.86f,.20f,.77f,dye,.068f);
            B(0,2.054f,.354f,.66f,.065f,.33f,trim,.024f);
        }
        if(style==6) B(0,1.812f,.367f,.17f,.033f,.024f,metal,.006f);

        for(int i=1;i<5;i++)
        {
            var part=pieces[i];
            float sign=i%2==1?-1:1;
            void P(float x,float y,float z,float w,float h,float d,Color color,float bevel=.035f)
                =>part.Box(new Vector3(x,y,z),new Vector3(w,h,d),color,bevel,0);
            if(i<=2)
            {
                float x=sign*(.49f+(width-1)*.61f);
                P(x,1.186f,0,.29f*width,.38f,.35f,dye);
                P(x,1.00f,.009f,.28f*width,.123f,.373f,trim);
                P(x,.89f,.025f,.233f*width,.18f,.255f,skin);
                P(x,.797f,.036f,.253f*width,.16f,.267f,skin);
                P(x-sign*.108f,.806f,.123f,.093f,.13f,.13f,skin,.019f);
                P(x,1.075f,.189f,.23f,.051f,.033f,role==0?canvas:trim,.008f);
            }
            else
            {
                float x=sign*.193f*width;
                P(x,.55f,0,.332f*width,.37f,.42f,pants);
                P(x,.318f,0,.30f*width,.29f,.36f,Color.Lerp(pants,dye,.12f));
                P(x+sign*.093f,.485f,.196f,.177f,.22f,.072f,trim);
                P(x,.131f,.067f,.34f*width,.255f,.48f,maleHero?trim:leather,.055f);
                if(hero)
                {
                    P(x,.205f,.263f,.21f,.028f,.047f,canvas,.008f);
                    P(x,.145f,.267f,.20f,.026f,.051f,canvas,.008f);
                    P(x,.102f,.289f,.26f,.078f,.078f,maleHero?canvas:metal,.017f);
                }
                P(x,.049f,.096f,.36f*width,.085f,.52f,canvas,.025f);
                P(x,.17f,.283f,.23f,.045f,.04f,metal,.01f);
            }
        }
        var result=new Mesh[5];
        for(int i=0;i<result.Length;i++) result[i]=pieces[i].Finish();
        return result;
    }

    internal sealed class Part
    {
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<Color> colors=new List<Color>();
        readonly List<int> indices=new List<int>();
        readonly Vector3 pivot;
        readonly float height;
        public Part(Vector3 pivot,float height) { this.pivot=pivot; this.height=height; }

        public void Box(Vector3 center,Vector3 size,Color color,float bevel,float tilt)
        {
            Vector3 half=size*.5f;
            float r=Mathf.Min(bevel,Mathf.Min(half.x,half.z)*.48f);
            Quaternion q=Quaternion.Euler(0,0,tilt);
            var ring=new[]{
                new Vector2(-half.x+r,-half.z),new Vector2(half.x-r,-half.z),
                new Vector2(half.x,-half.z+r),new Vector2(half.x,half.z-r),
                new Vector2(half.x-r,half.z),new Vector2(-half.x+r,half.z),
                new Vector2(-half.x,half.z-r),new Vector2(-half.x,-half.z+r)
            };
            Vector3 V(int index,float y)
            {
                Vector2 corner=ring[index%8];
                Vector3 value=center+q*new Vector3(corner.x,y,corner.y);
                value.y*=height;
                return value-pivot;
            }
            for(int i=0;i<8;i++) Quad(V(i,-half.y),V(i,half.y),V(i+1,half.y),V(i+1,-half.y),color);
            for(int i=1;i<7;i++)
            {
                Triangle(V(0,half.y),V(i+1,half.y),V(i,half.y),color);
                Triangle(V(0,-half.y),V(i,-half.y),V(i+1,-half.y),color);
            }
        }

        void Vertex(Vector3 point,Vector2 coordinate,Color tint)
        { vertices.Add(point); uv.Add(coordinate); colors.Add(tint); }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint)
        {
            int start=vertices.Count;
            Vertex(a,new Vector2(0,0),tint); Vertex(b,new Vector2(0,1),tint);
            Vertex(c,new Vector2(1,1),tint); Vertex(d,new Vector2(1,0),tint);
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
            indices.Add(start); indices.Add(start+2); indices.Add(start+3);
        }
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Color tint)
        {
            int start=vertices.Count;
            Vertex(a,Vector2.zero,tint); Vertex(b,Vector2.up,tint); Vertex(c,Vector2.right,tint);
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
        }
        public Mesh Finish()
        {
            var mesh=new Mesh { name="Voxel chibi segment" };
            if (vertices.Count > ushort.MaxValue)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}

