using System.Collections.Generic;
using UnityEngine;

public sealed class HarborInteriors
{
    const string RootName = "Harbor interiors";
    readonly List<Transform> doors = new List<Transform>();
    readonly HashSet<Transform> open = new HashSet<Transform>();
    readonly Material material;
    readonly List<Light> lights = new List<Light>();
    public string Prompt { get; private set; }

    public HarborInteriors(Transform parent)
    {
        var existing = parent.Find(RootName);
        if (existing)
        {
            foreach (Transform room in existing)
            {
                var door = room.Find("Door hinge");
                var light = room.Find("Interior light");
                if (door) doors.Add(door);
                if (light && light.TryGetComponent<Light>(out var lamp)) lights.Add(lamp);
            }
            return;
        }
        var sample = GameObject.Find("Station sliding door");
        if (!sample || !sample.TryGetComponent<Renderer>(out var renderer)) return;
        material = renderer.sharedMaterial;
        var root = new GameObject(RootName).transform;
        root.SetParent(parent,false);
        Build(root,"Harbor dispatch office",new Vector3(-68,0,-34.7f),0,180,-41.2f);
        Build(root,"Maintenance bunkhouse",new Vector3(72,0,-.55f),1,0,5.7f);
        Build(root,"Port break room",new Vector3(1,0,-57.1f),2,0,-50.8f);
    }

    void Build(Transform parent,string name,Vector3 position,int roomType,float yaw,float sidewalk)
    {
        var room = new GameObject(name).transform;
        room.SetParent(parent);
        room.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
        bool office=roomType==0;
        Color trim=office?new Color(.20f,.43f,.48f):roomType==1?new Color(.45f,.28f,.16f):new Color(.39f,.45f,.25f);
        var wall = Color.Lerp(trim,new Color(.62f,.64f,.58f),.6f);
        var wood = new Color(.4f,.26f,.17f);
        var tile = new Color(.34f,.37f,.36f);
        Block(room,"Floor",0,-.17f,0,10,.42f,8,tile);
        Block(room,"Roof",0,3.65f,0,10.4f,.35f,8.4f,wood);
        Block(room,"West wall",-4.9f,1.8f,0,.2f,3.6f,8,wall);
        Block(room,"East wall",4.9f,1.8f,0,.2f,3.6f,8,wall);
        Block(room,"Back wall",0,1.8f,-3.9f,10,3.6f,.2f,wall);
        Block(room,"Entry wall",-3.15f,1.8f,3.9f,3.7f,3.6f,.2f,wall);
        Block(room,"Entry wall",3.15f,1.8f,3.9f,3.7f,3.6f,.2f,wall);
        Block(room,"Lintel",0,3.25f,3.9f,2.6f,.7f,.2f,wall);
        var hinge=new GameObject("Door hinge").transform;
        hinge.SetParent(room,false);
        hinge.localPosition=new Vector3(-1.24f,0,3.9f);
        Block(hinge,"Door",1.24f,1.46f,0,2.48f,2.82f,.10f,wood);
        Block(hinge,"Handle",2.22f,1.28f,.17f,.1f,.12f,.2f,new Color(.82f,.69f,.42f));
        doors.Add(hinge);
        Block(room,office?"Dispatch desk":"Dining table",-2.8f,.52f,-1.7f,2.2f,1,1,wood);
        Block(room,"Chair",-2.8f,.29f,-.55f,.7f,.58f,.7f,tile);
        Block(room,"Chair back",-2.8f,.76f,-.26f,.7f,.56f,.13f,tile);
        Block(room,office?"Filing cabinet":"Cupboard",3.5f,.96f,-2.8f,1.2f,1.9f,.9f,tile);
        Block(room,office?"Bench":"Bunk",3.3f,.26f,.5f,1.4f,.52f,2.5f,wood);
        Block(room,"Cushion",3.3f,.59f,.5f,1.35f,.18f,2.45f,new Color(.31f,.42f,.46f));
        Block(room,"Entrance step",0,-.07f,4.48f,2.8f,.23f,1.25f,tile);
        float approachEnd = room.InverseTransformPoint(new Vector3(position.x,0,sidewalk)).z + .04f;
        const float stepEnd = 5.10f;
        Block(room,"Sidewalk connection",0,-.07f,(stepEnd+approachEnd)/2,2.45f,.28f,
            approachEnd-stepEnd,new Color(.61f,.61f,.54f));
        Block(room,"Awning",0,2.92f,4.54f,3.7f,.13f,1.38f,trim);
        Block(room,"Sign plate",0,3.32f,4.02f,4.6f,.47f,.12f,trim);
        var sign=new GameObject("Entrance lettering").transform;
        sign.SetParent(room,false);
        sign.localPosition=new Vector3(0,3.32f,4.10f);
        sign.localRotation=Quaternion.Euler(0,180,0);
        var lettering=sign.gameObject.AddComponent<TextMesh>();
        lettering.text=office?"HARBOR DISPATCH":roomType==1?"MAINTENANCE":"PORT BREAK ROOM";
        lettering.anchor=TextAnchor.MiddleCenter;
        lettering.fontSize=52;
        lettering.characterSize=.078f;
        lettering.color=new Color(.94f,.91f,.76f);
        for(int side=-1;side<=1;side+=2)
        {
            Block(room,"Window recess",side*3.1f,1.87f,4.015f,2.2f,1.15f,.04f,tile);
            Block(room,"Window pane",side*3.1f,1.87f,4.045f,1.98f,.93f,.035f,new Color(.22f,.33f,.36f));
            Block(room,"Window divider",side*3.1f,1.87f,4.083f,.07f,1.08f,.042f,trim);
        }
        if(office)
        {
            Block(room,"Radio cabinet",-3.75f,1.01f,-2.87f,1.2f,1.95f,.64f,trim);
            Block(room,"Dispatch radio",-2.82f,1.10f,-1.86f,.63f,.25f,.37f,tile);
            Block(room,"Radio indicator",-2.82f,1.12f,-1.66f,.29f,.045f,.035f,new Color(.83f,.71f,.30f));
            Block(room,"Wall noticeboard",0,2.03f,-3.75f,2.6f,1.1f,.10f,wood);
        }
        else if(roomType==1)
        {
            Block(room,"Tool chest",-3.6f,.66f,-2.77f,1.55f,1.23f,.78f,trim);
            for(int i=0;i<3;i++) Block(room,"Drawer handle",-3.6f,.35f+i*.29f,-2.34f,.84f,.06f,.09f,tile);
            Block(room,"Folded blanket",3.3f,.74f,-.16f,1.24f,.14f,.73f,trim);
        }
        else
        {
            Block(room,"Kitchen counter",-1.58f,.5f,-3.16f,2.7f,1,.85f,trim);
            Block(room,"Countertop",-1.58f,1.04f,-3.16f,2.8f,.12f,.92f,tile);
            Block(room,"Microwave",-1.97f,1.29f,-3.2f,.81f,.39f,.63f,wood);
            Block(room,"Fridge",.84f,1.02f,-3.22f,1.2f,2.02f,1.01f,wall);
        }
        Block(room,"Ceiling fixture",0,3.45f,0,1.45f,.16f,.38f,new Color(.78f,.79f,.66f));
        var fixture=new GameObject("Interior light").transform;
        fixture.SetParent(room,false);
        fixture.localPosition=new Vector3(0,3.23f,0);
        var lamp=fixture.gameObject.AddComponent<Light>();
        lamp.type=LightType.Point;
        lamp.color=office?new Color(.78f,.88f,1):new Color(1,.85f,.62f);
        lamp.range=8;
        lamp.intensity=2.3f;
        lights.Add(lamp);
        Block(room,"Light switch",1.7f,1.37f,3.77f,.18f,.26f,.08f,tile);
    }

    void Block(Transform parent,string name,float x,float y,float z,float w,float h,float d,Color color)
    {
        var block=GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name=name;
        block.transform.SetParent(parent,false);
        block.transform.localPosition=new Vector3(x,y,z);
        block.transform.localScale=new Vector3(w,h,d);
        var renderer=block.GetComponent<Renderer>();
        renderer.sharedMaterial=material;
        var tint=new MaterialPropertyBlock();
        tint.SetColor("_Color",color);
        tint.SetColor("_BaseColor",color);
        renderer.SetPropertyBlock(tint);
    }

    public bool Tick(InhumanityGame game, bool allowToggle)
    {
        Vector3 player = game.player.transform.position;
        Transform nearest = null;
        float distance = 3.3f;
        foreach (var door in doors)
        {
            var center = door.parent.TransformPoint(new Vector3(0, 1.3f, 3.9f));
            float range = Vector3.Distance(center, player);
            if (range < distance && HarborMission.CanUseFrom(player, center, door))
            {
                nearest = door;
                distance = range;
            }
            float target = open.Contains(door) ? -90f : 0f;
            door.localRotation = Quaternion.RotateTowards(door.localRotation, Quaternion.Euler(0, target, 0), Time.deltaTime * 230);
        }

        Light nearbyLight = null;
        const float switchReach = 1.45f;
        float switchDistance = switchReach;
        foreach (var light in lights)
        {
            var room = light.transform.parent;
            var local = room.InverseTransformPoint(player);
            var button = new Vector3(1.7f, 1.37f, 3.71f);
            float range = Vector3.Distance(local, button);
            if (local.z >= 3.72f || range >= switchDistance ||
                !HarborMission.CanUseFrom(player, room.TransformPoint(button), null)) continue;
            nearbyLight = light;
            switchDistance = range;
        }

        Prompt = string.Empty;
        bool pressed = allowToggle && game.Pressed(InhumanityGame.InteractAction);
        if (nearbyLight)
        {
            Prompt = game.InteractionLabel(nearbyLight.enabled ? "Turn lights off" : "Turn lights on");
            if (pressed) nearbyLight.enabled = !nearbyLight.enabled;
            return pressed;
        }
        if (!nearest) return false;

        bool isOpen = open.Contains(nearest);
        Vector3 relative = nearest.parent.InverseTransformPoint(player);
        if (isOpen && Mathf.Abs(relative.x) < 1.6f && Mathf.Abs(relative.z - 3.9f) < .8f)
        {
            Prompt = "Step clear of the doorway to close it.";
            return false;
        }

        Prompt = game.InteractionLabel(isOpen ? "Close door" : "Open door");
        if (!pressed) return false;
        if (isOpen) open.Remove(nearest);
        else open.Add(nearest);
        return true;
    }
}
