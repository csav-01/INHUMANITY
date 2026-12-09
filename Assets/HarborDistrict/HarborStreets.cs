using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Built from the same layout whenever the playtest scene or its fallback is loaded.
public sealed class HarborStreets
{
    const float RoadTop = .042f;
    const float WalkTop = .077f;
    const float WalkWidth = 1.8f;
    readonly Transform root;
    readonly Material palette;
    readonly Material asphalt;
    readonly Material lettering;
    Material lampGlow;
    readonly Rect[] roads = {
        Rect.MinMaxRect(-95, 7.5f, 81, 16.5f),
        Rect.MinMaxRect(15, -49, 23, 65.8f),
        Rect.MinMaxRect(-65.5f, 12, -58.5f, 62),
        Rect.MinMaxRect(-65, 56, 68, 64),
        Rect.MinMaxRect(60, 12, 68, 62),
        Rect.MinMaxRect(-72, -49, 77, -43)
    };
    // x, z, road width, axis of traffic (1 for east/west).
    static readonly Vector4[] Crossings = {
        new Vector4(-68,12,9,1), new Vector4(-62,19,7,0),
        new Vector4(12.5f,12,9,1), new Vector4(25.5f,12,9,1),
        new Vector4(19,5,8,0), new Vector4(19,19,8,0),
        new Vector4(64,19,8,0), new Vector4(19,53.5f,8,0),
        new Vector4(12.5f,60,8,1),
        new Vector4(64,53.5f,8,0), new Vector4(12.5f,-46,6,1)
    };

    static readonly Color Concrete = new Color(.61f,.61f,.54f);
    static readonly Color Curb = new Color(.76f,.74f,.65f);
    static readonly Color Paint = new Color(.92f,.90f,.79f);
    static readonly Color Metal = new Color(.22f,.26f,.26f);
    static readonly Color Glass = new Color(.20f,.39f,.46f);
    static readonly Color Trim = new Color(.84f,.84f,.75f);

    public static void Install(Transform district)
    {
        if (district && !district.Find("Harbor street upgrades"))
            new HarborStreets(district).Build(district);
    }

    HarborStreets(Transform district)
    {
        root = new GameObject("Harbor street upgrades").transform;
        root.SetParent(district, false);
        palette = new Material(Resources.Load<Shader>("InhumanityVoxel"));
        var original = district.GetComponentsInChildren<Renderer>().First(r => r.name == "Asphalt street");
        asphalt = original.sharedMaterial;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lettering = new Material(Resources.Load<Shader>("HarborWorldText"));
        lettering.mainTexture = font.material.mainTexture;
    }

    void Build(Transform district)
    {
        var scenery = district.GetComponentsInChildren<Transform>();
        var sceneRoots = district.gameObject.scene.GetRootGameObjects();
        foreach (var part in scenery)
            if (part.name == "Asphalt street" || part.name == "Lane marking" || part.name == "Crosswalk")
                part.gameObject.SetActive(false);
        foreach (var part in sceneRoots)
            if (part.name == "Road" || part.name == "Road 2" || part.name == "Walkway" || part.name == "Road dash" ||
                part.name == "Roof" || part.name == "Door")
                part.SetActive(false);

        BuildSurfaces();
        foreach (var crossing in Crossings) MarkCrossing(crossing);
        foreach (var road in roads) MarkLanes(road);
        Stop(new Vector3(-65.95f,0,20.9f), 7);
        Stop(new Vector3(59.55f,0,20.9f), 8);
        Sign("Harbor Ave", new Vector3(14.5f,0,17.1f), 0);
        Sign("Clinic Way", new Vector3(23.5f,0,55.4f), 90);
        Sign("Cedar Row", new Vector3(14.45f,0,-42.5f), 0);

        GroundScenery(district, scenery, sceneRoots);
        BuildMarket(district.Find("West market"));
        BuildHospital(district.Find("North clinic"));
        BuildFreightAndFerry(district);
        RelocateRelay(district.Find("West market"),0);
        RelocateRelay(district.Find("Container yard and ferry"),2);
        EndStreet(-72,-46,-1);
        EndStreet(77,-46,1);
        var houses = sceneRoots.Where(obj => obj.name == "House")
            .Select(obj => obj.transform).OrderBy(t => t.position.z).ThenBy(t => t.position.x).ToArray();
        for (int i = 0; i < houses.Length; i++)
        {
            var point = houses[i].position;
            bool frontRow = point.z > -9;
            point.z = frontRow ? (i % 2 == 0 ? -1.2f : -.1f) : -22 - i % 2;
            houses[i].gameObject.SetActive(false);
            BuildHouse(point, i, frontRow ? 5.7f : -41.2f, frontRow ? 1 : -1);
        }
        var residential = district.Find("Residential edge and park");
        if (residential)
        {
            var outerHouses = residential.Cast<Transform>().Where(t => t.name == "Row house").ToArray();
            foreach (Transform item in residential)
                if (item.name == "Row house" || item.name == "Cornice" || item.name == "Window" || item.name == "Entrance")
                    item.gameObject.SetActive(false);
            for (int i = 0; i < outerHouses.Length; i++)
                BuildHouse(outerHouses[i].position + Vector3.back * (i % 2), i + 8, -50.8f, 1);
        }
        Physics.SyncTransforms();
    }

    static Rect Widen(Rect r) =>
        Rect.MinMaxRect(r.xMin-WalkWidth, r.yMin-WalkWidth, r.xMax+WalkWidth, r.yMax+WalkWidth);

    static Rect CrossingArea(Vector4 crossing)
    {
        bool horizontal = crossing.w > 0;
        float half = crossing.z/2 + WalkWidth;
        return new Rect(crossing.x-(horizontal ? 1.35f : half), crossing.y-(horizontal ? half : 1.35f),
            horizontal ? 2.7f : half*2, horizontal ? half*2 : 2.7f);
    }

    void BuildSurfaces()
    {
        var sidewalks = roads.Select(Widen).ToArray();
        var crossings = Crossings.Select(CrossingArea).ToArray();
        var limits = roads.Concat(sidewalks).Concat(crossings).ToArray();
        var xs = limits.SelectMany(r => new[] { r.xMin, r.xMax }).Distinct().OrderBy(x => x).ToArray();
        var zs = limits.SelectMany(r => new[] { r.yMin, r.yMax }).Distinct().OrderBy(z => z).ToArray();
        var verts = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        var walk = new VoxelCharacterArt.Part(Vector3.zero, 1);

        for (int x = 1; x < xs.Length; x++)
        for (int z = 1; z < zs.Length; z++)
        {
            float left = xs[x-1], right = xs[x], near = zs[z-1], far = zs[z];
            var center = new Vector2((left+right)/2, (near+far)/2);
            if (!sidewalks.Any(r => r.Contains(center)) || right-left < .001f || far-near < .001f) continue;
            if (roads.Any(r => r.Contains(center)))
            {
                int offset = verts.Count;
                verts.AddRange(new[] { new Vector3(left,RoadTop,near), new Vector3(left,RoadTop,far),
                    new Vector3(right,RoadTop,far), new Vector3(right,RoadTop,near) });
                for (int corner = offset; corner < offset+4; corner++)
                    uv.Add(new Vector2(verts[corner].x, verts[corner].z)/5);
                triangles.AddRange(new[] { offset,offset+1,offset+2, offset,offset+2,offset+3 });
            }
            else
            {
                // Lower the sidewalk landing at the zebra crossing. The shallow
                // lip stays below the horde's obstacle sampling height.
                float top = crossings.Any(r => r.Contains(center)) ? RoadTop : WalkTop;
                var size = new Vector3(right-left,.24f,far-near);
                var point = new Vector3(center.x,top-size.y/2,center.y);
                AddConcretePanels(walk,point,size);
                ColliderAt(point, size);
                if (top == WalkTop)
                {
                    if (roads.Any(r => r.Contains(new Vector2(left-.015f,center.y))))
                        walk.Box(new Vector3(left+.055f,top+.001f,center.y),new Vector3(.11f,.005f,size.z),Curb,0,0);
                    if (roads.Any(r => r.Contains(new Vector2(right+.015f,center.y))))
                        walk.Box(new Vector3(right-.055f,top+.001f,center.y),new Vector3(.11f,.005f,size.z),Curb,0,0);
                    if (roads.Any(r => r.Contains(new Vector2(center.x,near-.015f))))
                        walk.Box(new Vector3(center.x,top+.002f,near+.055f),new Vector3(size.x,.005f,.11f),Curb,0,0);
                    if (roads.Any(r => r.Contains(new Vector2(center.x,far+.015f))))
                        walk.Box(new Vector3(center.x,top+.002f,far-.055f),new Vector3(size.x,.005f,.11f),Curb,0,0);
                }
            }
        }

        var street = new GameObject("Continuous asphalt and intersections");
        street.transform.SetParent(root,false);
        var mesh = new Mesh { name = "World aligned asphalt" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals();
        street.AddComponent<MeshFilter>().sharedMesh = mesh;
        street.AddComponent<MeshRenderer>().sharedMaterial = asphalt;
        street.AddComponent<MeshCollider>().sharedMesh = mesh;
        Render("Continuous sidewalks and lowered crossings", walk);
    }

    static void AddConcretePanels(VoxelCharacterArt.Part walk,Vector3 point,Vector3 size)
    {
        bool alongX = size.x >= size.z;
        float span = alongX ? size.x : size.z;
        int count = Mathf.CeilToInt(span/1.65f);
        float length = span/count;
        for (int i = 0; i < count; i++)
        {
            float offset = -span/2+(i+.5f)*length;
            var axis = alongX ? Vector3.right : Vector3.forward;
            var panel = size - axis*Mathf.Min(.018f,length*.12f);
            if (alongX) panel.x -= span-length;
            else panel.z -= span-length;
            walk.Box(point+axis*offset,panel,i%2==0?Concrete:Concrete*.97f,0,0);
        }
    }

    void ColliderAt(Vector3 center, Vector3 size)
    {
        var collider = root.gameObject.AddComponent<BoxCollider>();
        collider.center = center;
        collider.size = size;
    }

    void MarkCrossing(Vector4 crossing)
    {
        bool horizontal = crossing.w > 0;
        int stripes = Mathf.FloorToInt(crossing.z/.9f);
        for (int i = 0; i < stripes; i++)
        {
            float offset = (i-(stripes-1)*.5f)*.9f;
            Block("Zebra stripe",new Vector3(crossing.x+(horizontal?0:offset),RoadTop+.003f,crossing.y+(horizontal?offset:0)),
                horizontal ? new Vector3(2.2f,.004f,.42f) : new Vector3(.42f,.004f,2.2f),Paint);
        }
    }

    void MarkLanes(Rect road)
    {
        bool horizontal = road.width > road.height;
        float start = horizontal ? road.xMin : road.yMin;
        float end = horizontal ? road.xMax : road.yMax;
        for (float position = start+4; position < end-3; position += 7)
        {
            var p = horizontal ? new Vector2(position,road.center.y) : new Vector2(road.center.x,position);
            if (horizontal && road.center.y == 12 && p.x > 76) continue;
            var marking = Rect.MinMaxRect(p.x-(horizontal?1.7f:.12f),p.y-(horizontal?.12f:1.7f),
                p.x+(horizontal?1.7f:.12f),p.y+(horizontal?.12f:1.7f));
            if (roads.Any(r => r != road && Widen(r).Overlaps(marking)) ||
                Crossings.Any(c => CrossingArea(c).Overlaps(marking))) continue;
            Block("Lane center dash",new Vector3(p.x,RoadTop+.004f,p.y),
                new Vector3(marking.width,.004f,marking.height),new Color(.83f,.73f,.46f));
        }
    }

    void Stop(Vector3 point, float width)
    {
        var red = new Color(.71f,.13f,.11f);
        Block("Stop sign post",point+Vector3.up*1.25f,new Vector3(.09f,2.55f,.09f),Metal);
        var face = new GameObject("Octagonal stop sign");
        face.transform.SetParent(root,false);
        face.transform.localPosition = point + new Vector3(0,2.42f,.047f);
        var vertices = new Vector3[9];
        var triangles = new int[48];
        for (int i = 0; i < 8; i++)
        {
            float angle = (i+.5f)*Mathf.PI/4;
            vertices[i+1] = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*.38f;
            int next = (i+1)%8+1;
            int start = i*6;
            triangles[start+1] = i+1;
            triangles[start+2] = next;
            triangles[start+4] = next;
            triangles[start+5] = i+1;
        }
        var mesh = new Mesh { name = "Stop sign plate", vertices = vertices, triangles = triangles };
        mesh.colors = Enumerable.Repeat(red,9).ToArray();
        mesh.uv = vertices.Select(v => new Vector2(v.x+.5f,v.y+.5f)).ToArray();
        mesh.normals = Enumerable.Repeat(Vector3.forward,9).ToArray();
        face.AddComponent<MeshFilter>().sharedMesh = mesh;
        face.AddComponent<MeshRenderer>().sharedMaterial = palette;
        Text("STOP",point+new Vector3(0,2.42f,.057f),0,.047f);
        Block("Stop line",new Vector3(point.x+width*.25f+.45f,RoadTop+.004f,point.z),
            new Vector3(width*.43f,.005f,.28f),Paint);
    }

    void Sign(string title, Vector3 point, float yaw)
    {
        Block("Street sign post",point+Vector3.up*1.55f,new Vector3(.10f,3.1f,.10f),Metal);
        var sign = Block("Street name",point+Vector3.up*3.03f,new Vector3(1.72f,.32f,.13f),
            new Color(.15f,.32f,.30f));
        sign.transform.rotation = Quaternion.Euler(0,yaw,0);
        Text(title,sign.transform.position+sign.transform.forward*.081f,yaw,.033f);
        Text(title,sign.transform.position-sign.transform.forward*.081f,yaw+180,.033f);
    }

    void GroundScenery(Transform districtRoot, Transform[] district, GameObject[] scene)
    {
        var trees = scene.Where(obj => obj.name == "Tree trunk").Select(obj => obj.transform)
            .Concat(district.Where(t => t.name == "Park tree trunk"));
        var crowns = scene.Where(obj => obj.name == "Tree canopy").Select(obj => obj.transform)
            .Concat(district.Where(t => t.name == "Park tree crown")).ToArray();
        foreach (var trunk in trees)
        {
            var position = trunk.position;
            var crown = crowns.FirstOrDefault(t => Mathf.Abs(t.position.x-position.x)<.01f &&
                Mathf.Abs(t.position.z-position.z)<.01f);
            var foot = new Vector2(position.x,position.z);
            if (position.x > -6.7f && position.x < 12.7f && position.z > 24 && position.z < 38.7f)
                foot = position.x < 3 ? new Vector2(-8.7f,35.7f) : new Vector2(11.5f,40.5f);
            if (roads.Any(r => Widen(r).Contains(foot))) foot = OffStreet(foot, 2.4f);
            var newPosition = new Vector3(foot.x,Ground(foot)+trunk.localScale.y*.5f-.025f,foot.y);
            if (crown)
            {
                crown.position += newPosition - position;
                crown.SetParent(districtRoot,true);
            }
            trunk.position = newPosition;
        }

        var heads = district.Where(t => t.name == "Lamp head").ToArray();
        foreach (var pole in district.Where(t => t.name == "Street light"))
        {
            var old = pole.position;
            var head = heads.OrderBy(t => (t.position-old-Vector3.up*2.5f).sqrMagnitude).First();
            if (old.z < -45) old.x += 4.8f;
            var foot = OffStreet(new Vector2(old.x,old.z), .22f);
            var nearest = roads.OrderBy(r => (Closest(r,foot)-foot).sqrMagnitude).First();
            var edge = Closest(nearest,foot);
            var direction = new Vector3(edge.x-foot.x,0,edge.y-foot.y).normalized;
            float y = Ground(foot);
            pole.position = new Vector3(foot.x,y+2.48f,foot.y);
            head.position = pole.position+Vector3.up*2.5f+direction*.5f;
            head.rotation = Quaternion.FromToRotation(Vector3.right,direction);
            Block("Lamp concrete footing",new Vector3(foot.x,y+.04f,foot.y),new Vector3(.36f,.16f,.36f),Curb);
            var lens = Block("Down-facing lamp lens",head.position-Vector3.up*.177f,new Vector3(.42f,.025f,.38f),Paint);
            if (Shader.Find("Unlit/Color") is Shader glow && glow)
            {
                if (!lampGlow) lampGlow = new Material(glow) { color = new Color(1,.83f,.56f) };
                lens.GetComponent<Renderer>().sharedMaterial = lampGlow;
            }
            var beam = new GameObject("Streetlight beam");
            beam.transform.SetParent(root,false);
            beam.transform.SetPositionAndRotation(head.position-Vector3.up*.19f,
                Quaternion.LookRotation(Vector3.down+direction*.3f));
            var light = beam.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 78;
            light.range = 9;
            light.intensity = 3.0f;
            light.renderMode = LightRenderMode.ForcePixel;
            light.color = new Color(1,.88f,.65f);
            light.shadows = LightShadows.None;
        }
    }

    static Vector2 Closest(Rect r, Vector2 p) => new Vector2(Mathf.Clamp(p.x,r.xMin,r.xMax), Mathf.Clamp(p.y,r.yMin,r.yMax));
    static float Ground(Vector2 point) => Mathf.Abs(point.x)<45 && Mathf.Abs(point.y)<45 ? -.05f : -.18f;

    Vector2 OffStreet(Vector2 point, float clearance)
    {
        Vector2 best = point;
        float bestDistance = float.PositiveInfinity;
        foreach (var road in roads)
        {
            var r = Widen(road);
            var edge = Closest(r,point);
            var candidates = new[] { new Vector2(r.xMin-clearance,edge.y),new Vector2(r.xMax+clearance,edge.y),
                new Vector2(edge.x,r.yMin-clearance),new Vector2(edge.x,r.yMax+clearance) };
            foreach (var candidate in candidates)
            {
                float distance = (candidate-point).sqrMagnitude;
                if (distance >= bestDistance || roads.Any(other => Widen(other).Contains(candidate))) continue;
                best = candidate;
                bestDistance = distance;
            }
        }
        return best;
    }

    void EndStreet(float x,float z,int direction)
    {
        Block("End of street line",new Vector3(x-direction*.9f,RoadTop+.004f,z),
            new Vector3(.19f,.005f,5.4f),Paint);
        for (int i = -1; i <= 1; i++)
            Block("End of street bollard",new Vector3(x+direction*.26f,.46f,z+i*1.95f),
                new Vector3(.16f,.86f,.16f),Metal,solid:true);
    }

    void RelocateRelay(Transform group,int index)
    {
        if (!group) return;
        var pedestal = group.Find("Relay pedestal");
        if (!pedestal) return;
        Vector3 station = HarborMission.StationPosition(index);
        Vector3 delta = station - pedestal.position;
        delta.y = .075f;
        foreach (Transform prop in group)
            if (prop.name == "Relay pedestal" || prop.name == "Signal lens" || prop.name == "Antenna")
                prop.position += delta;
        Block("Relay concrete pad",new Vector3(station.x,-.08f,station.z),new Vector3(2.25f,.31f,2.25f),
            Concrete,solid:true);
    }

    void BuildFreightAndFerry(Transform district)
    {
        var freight = district.Find("Container yard and ferry");
        var streets = district.Find("Harbor roads and shoreline");
        if (!freight || !streets) return;
        var yard = new Color(.43f,.45f,.43f);
        var rail = new Color(.25f,.30f,.29f);
        var warning = new Color(.92f,.70f,.20f);
        Block("Freight loading apron",new Vector3(81,-.105f,46),new Vector3(23.8f,.30f,44),yard,solid:true);
        Block("Pier approach apron",new Vector3(81,-.11f,22),new Vector3(23.8f,.29f,6.1f),yard,solid:true);
        Block("Freight access from Clinic Way",new Vector3(69.35f,-.10f,62.8f),new Vector3(2.3f,.28f,2.35f),yard,solid:true);
        Block("Freight access from Harbor Avenue",new Vector3(81,-.10f,18.7f),new Vector3(5.6f,.28f,2.8f),yard,solid:true);
        foreach (Transform item in freight)
        {
            if (item.name == "Freight container")
            {
                Vector3 p = item.position;
                float halfWidth = item.localScale.x/2+.23f;
                float halfDepth = item.localScale.z/2+.23f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Block("Container bay border",new Vector3(p.x+side*halfWidth,.052f,p.z),
                        new Vector3(.09f,.01f,halfDepth*2),warning);
                    Block("Container bay border",new Vector3(p.x,.052f,p.z+side*halfDepth),
                        new Vector3(halfWidth*2,.01f,.09f),warning);
                }
            }
            if (item.name == "Gantry tower")
            {
                Vector3 p = item.position;
                Block("Gantry concrete footing",new Vector3(p.x,.045f,p.z),
                    new Vector3(2.2f,.26f,2.4f),Concrete,solid:true);
                Block("Gantry rail",new Vector3(p.x,.055f,p.z-3),
                    new Vector3(.17f,.05f,8.25f),rail);
            }
        }
        Block("Hoist carriage",new Vector3(84,7.73f,64),new Vector3(.56f,.43f,.64f),rail);
        Block("Container lifting spreader",new Vector3(84,7.30f,64),new Vector3(2.7f,.20f,1.08f),warning);
        foreach (int side in new[] {-1,1})
            Block("Spreader latch",new Vector3(84+side*1.15f,7.12f,64),new Vector3(.25f,.24f,.8f),rail);
        for (int i = 0; i < 8; i++)
            Block("Loading lane marking",new Vector3(71,.052f,26+i*4.1f),new Vector3(.13f,.01f,2.6f),Paint);

        var deck = freight.Find("Boarding deck");
        if (deck) deck.gameObject.SetActive(false);
        var hull = freight.Find("Ferry hull");
        // The hull mesh is a scaled unit cube with no deck collision.
        if (hull && !hull.GetComponent<BoxCollider>())
            hull.gameObject.AddComponent<BoxCollider>();
        var wheelhouse = freight.Find("Wheelhouse");
        if (wheelhouse && !wheelhouse.GetComponent<BoxCollider>())
            wheelhouse.gameObject.AddComponent<BoxCollider>();
        var wall = streets.Cast<Transform>().FirstOrDefault(t => t.name == "Boundary seawall" && t.position.x > 90);
        if (wall)
        {
            wall.gameObject.SetActive(false);
            const float openingHalfWidth = 4.7f;
            KeepSeawallSegment(wall,-88,13-openingHalfWidth);
            KeepSeawallSegment(wall,13+openingHalfWidth,88);
        }

        var timber = new Color(.55f,.39f,.24f);
        for (int plank = 0; plank < 18; plank++)
            Block("Boarding deck plank",new Vector3(82+.98f*(plank+.5f),-.055f,13),
                new Vector3(.965f,.26f,8.3f),plank%2==0?timber:timber*.92f);
        ColliderAt(new Vector3(90.82f,-.055f,13),new Vector3(17.64f,.26f,8.3f));
        for (int side = -1; side <= 1; side += 2)
        {
            float z = 13+side*4.04f;
            Block("Pier handrail",new Vector3(91.0f,1.04f,z),new Vector3(16.9f,.10f,.12f),rail,solid:true);
            for (int post = 0; post < 8; post++)
                Block("Pier railing upright",new Vector3(82.7f+post*2.35f,.57f,z),
                    new Vector3(.11f,1.05f,.11f),rail,solid:true);
        }
        var gangway = Block("Ferry gangway",new Vector3(97.79f,.55f,13),new Vector3(3.72f,.13f,4.1f),timber,solid:true);
        gangway.transform.rotation = Quaternion.Euler(0,0,16f);
        for (int side = -1; side <= 1; side += 2)
            Block("Boarding sign support",new Vector3(82.25f,1.68f,13+side*3.25f),
                new Vector3(.13f,3.4f,.13f),rail,solid:true);
        Block("Ferry boarding sign",new Vector3(82.25f,3.19f,13),new Vector3(.17f,.68f,6.65f),
            new Color(.15f,.32f,.30f));
        Text("FERRY BOARDING",new Vector3(82.15f,3.19f,13),270,.112f);
    }

    static void KeepSeawallSegment(Transform original,float from,float to)
    {
        var section = Object.Instantiate(original.gameObject,original.parent);
        section.name = "Boundary seawall";
        section.transform.position = new Vector3(original.position.x,original.position.y,(from+to)/2);
        section.transform.localScale = new Vector3(original.localScale.x,original.localScale.y,to-from);
        section.SetActive(true);
    }

    void BuildMarket(Transform market)
    {
        if (!market) return;
        foreach (Transform part in market)
        {
            switch (part.name)
            {
                case "Market hall":
                case "Cornice":
                case "Window":
                case "Entrance":
                case "Produce counter":
                case "Canopy post":
                case "Striped awning":
                    part.gameObject.SetActive(false);
                    break;
            }
        }

        const float x = -76f;
        const float front = 23.5f;
        var green = new Color(.15f,.33f,.25f);
        var brick = new Color(.59f,.38f,.26f);
        var timber = new Color(.47f,.30f,.17f);
        var red = new Color(.68f,.23f,.16f);
        Path(x+.25f,18.29f,front+.1f,17.3f);
        Block("Market floor",new Vector3(x,-.06f,28),new Vector3(17,.23f,9),Concrete,solid:true);
        Block("Market rear wall",new Vector3(x,2.6f,32.35f),new Vector3(17,5.3f,.3f),brick,solid:true);
        Block("Market roof",new Vector3(x,5.3f,28),new Vector3(17.7f,.34f,9.7f),green,solid:true);
        Block("Market fascia",new Vector3(x,4.45f,front-.1f),new Vector3(17,1.45f,.4f),green,solid:true);
        Block("Market sign border",new Vector3(x,4.45f,front-.33f),new Vector3(8.25f,1.06f,.1f),Trim);
        Block("Market sign panel",new Vector3(x,4.45f,front-.40f),new Vector3(8,.87f,.075f),green);
        Text("WEST MARKET",new Vector3(x,4.45f,front-.45f),180,.14f);
        Text("FRESH PRODUCE",new Vector3(x-6.05f,4.45f,front-.315f),180,.053f);
        Text("GROCERIES",new Vector3(x+6.05f,4.45f,front-.315f),180,.053f);

        for (int side = -1; side <= 1; side += 2)
        {
            Block("Market side wall",new Vector3(x+side*8.35f,2.6f,28),new Vector3(.3f,5.3f,9),brick,solid:true);
            Block("Storefront sill wall",new Vector3(x+side*5,.43f,front),new Vector3(6.9f,.86f,.25f),brick,solid:true);
            Block("Storefront glass",new Vector3(x+side*5,2.28f,front),new Vector3(6.9f,2.88f,.16f),Glass,solid:true);
            for (int mullion = 0; mullion < 4; mullion++)
                Block("Storefront mullion",new Vector3(x+side*(1.62f+mullion*2.24f),2.28f,front-.12f),
                    new Vector3(.13f,2.92f,.18f),Trim);
            Block("Entry jamb",new Vector3(x+side*1.53f,1.87f,front-.14f),new Vector3(.25f,3.74f,.38f),green,solid:true);
            Block("Awning column",new Vector3(x+side*7.75f,1.48f,front-2),new Vector3(.15f,2.95f,.15f),green,solid:true);
            BuildProduceDisplay(x+side*5.2f,front-1.18f,timber,side);
            BuildProduceDisplay(x+side*5.2f,28.6f,timber,-side);
        }

        for (int i = 0; i < 18; i++)
        {
            float stripeX = x+(i-8.5f)*.9f;
            var color = i%2 == 0 ? red : Trim;
            var stripe = Block("Striped market awning",new Vector3(stripeX,3.04f,front-1.06f),
                new Vector3(.9f,.10f,2.12f),color);
            stripe.transform.rotation = Quaternion.Euler(-10,0,0);
            Block("Market awning valance",new Vector3(stripeX,2.78f,front-2.10f),new Vector3(.9f,.22f,.08f),color);
        }
        Block("Entrance header",new Vector3(x,3.48f,front-.12f),new Vector3(3.12f,.40f,.3f),green);
        Text("ENTRY",new Vector3(x,3.48f,front-.29f),180,.062f);
    }

    void BuildProduceDisplay(float x,float z,Color wood,int side)
    {
        Block("Produce table",new Vector3(x,.49f,z),new Vector3(2.9f,.86f,.98f),wood,solid:true);
        var display = new VoxelCharacterArt.Part(Vector3.zero,1);
        Color[] produce = { new Color(.68f,.16f,.11f),new Color(.84f,.46f,.13f),new Color(.36f,.53f,.20f) };
        for (int bin = 0; bin < 3; bin++)
        {
            float offset = (bin-1)*.91f;
            display.Box(new Vector3(offset,.98f,0),new Vector3(.84f,.19f,.78f),wood,0,0);
            for (int row = 0; row < 2; row++)
            for (int piece = 0; piece < 3; piece++)
                display.Box(new Vector3(offset+(piece-1)*.21f,1.12f,(row-.5f)*.26f),
                    new Vector3(.19f,.21f,.21f),produce[side > 0 ? bin : 2-bin],.035f,0);
        }
        Render("Produce crates and stock",display).transform.localPosition = new Vector3(x,0,z);
    }

    void BuildHospital(Transform clinic)
    {
        if (!clinic) return;
        foreach (Transform part in clinic)
            if (part.name == "Window" || part.name == "Entrance" || part.name == "Cornice" || part.name.StartsWith("Clinic cross"))
                part.gameObject.SetActive(false);

        var teal = new Color(.19f,.38f,.42f);
        var blue = new Color(.24f,.45f,.52f);
        Block("Roof cap",new Vector3(18,9.13f,74),new Vector3(21.8f,.25f,12.75f),teal);
        for (int story = 0; story < 3; story++)
        for (int bay = -3; bay <= 3; bay++)
        {
            if (Mathf.Abs(bay) <= 1) continue;
            Window(new Vector3(18+bay*2.9f,1.75f+story*2.65f,67.66f),1.8f,1.43f,-1,teal);
        }
        Block("Glazed entrance surround",new Vector3(18,1.55f,67.47f),new Vector3(4.9f,3.1f,.49f),teal,solid:true);
        for (int side = -1; side <= 1; side += 2)
        {
            Block("Glass entry door",new Vector3(18+side*.96f,1.43f,67.20f),new Vector3(1.81f,2.65f,.07f),blue,solid:true);
            Block("Door push bar",new Vector3(18+side*.96f,1.23f,67.14f),new Vector3(1.1f,.08f,.08f),Trim);
            Block("Covered entry column",new Vector3(18+side*2.95f,1.75f,66.12f),new Vector3(.27f,3.5f,.27f),teal,solid:true);
        }
        ColliderAt(new Vector3(18,1.42f,67.19f),new Vector3(3.8f,2.8f,.31f));
        Block("Covered drop-off",new Vector3(18,3.57f,66.65f),new Vector3(6.65f,.30f,2.48f),teal);
        Block("Hospital identity panel",new Vector3(18,5.46f,67.43f),new Vector3(6.4f,2.9f,.23f),teal);
        Block("Medical cross upright",new Vector3(18,5.94f,67.27f),new Vector3(.34f,1.22f,.10f),Paint);
        Block("Medical cross arm",new Vector3(18,5.94f,67.27f),new Vector3(1.22f,.34f,.10f),Paint);
        Text("HOSPITAL",new Vector3(18,4.68f,67.27f),180,.115f);
        Path(18,65.8f,67.65f,4.6f);
    }

    void BuildHouse(Vector3 point, int index, float sidewalk, int front)
    {
        Color[] siding = { new Color(.63f,.47f,.34f),new Color(.47f,.58f,.60f),new Color(.64f,.63f,.46f),
            new Color(.61f,.41f,.35f),new Color(.52f,.58f,.45f) };
        Color wall = siding[index % siding.Length];
        var roof = Color.Lerp(Metal,wall,.23f);
        int type = index % 3;
        float w = type == 0 ? 8.2f : 7.0f;
        float d = type == 2 ? 7.8f : 6.1f;
        float h = type == 1 ? 5.5f : 3.25f;
        float x = point.x, z = point.z, face = z + front*d/2;
        Block("House body",new Vector3(x,h/2-.09f,z),new Vector3(w,h+.18f,d),wall,solid:true);
        float slope = type == 1 ? 27 : 19;
        float span = (w+.7f)/2;
        float rise = Mathf.Tan(slope*Mathf.Deg2Rad)*span;
        for (int side = -1; side <= 1; side += 2)
        {
            var panel = Block("Pitched roof",new Vector3(x+side*span/2,h+rise/2,z),
                new Vector3(span/Mathf.Cos(slope*Mathf.Deg2Rad),.22f,d+.65f),roof);
            panel.transform.rotation = Quaternion.Euler(0,0,-side*slope);
        }
        Gables(x,z,w,d,h,rise,wall);
        Block("Front door frame",new Vector3(x,1.07f,face+front*.08f),new Vector3(1.44f,2.14f,.17f),Trim);
        Block("Front door",new Vector3(x,1.06f,face+front*.18f),new Vector3(1.12f,1.91f,.09f),roof);
        Block("Front door handle",new Vector3(x+.34f,1,face+front*.25f),new Vector3(.09f,.08f,.06f),Paint);
        for (int side = -1; side <= 1; side += 2)
        {
            Window(new Vector3(x+side*2.1f,1.61f,face+front*.1f),type==0?1.65f:1.34f,1.04f,front,Trim);
            if (type == 1) Window(new Vector3(x+side*1.8f,4.04f,face+front*.1f),1.31f,1.26f,front,Trim);
        }
        if (type != 0)
        {
            Block("Porch shelter",new Vector3(x,2.5f,face+front*.7f),new Vector3(2.65f,.18f,1.65f),roof);
            for (int side = -1; side <= 1; side += 2)
                Block("Porch support",new Vector3(x+side*1.2f,1.23f,face+front*1.35f),new Vector3(.13f,2.46f,.13f),Trim);
        }
        Path(x,face,sidewalk,1.28f);
        float hedgeX = x+(index%2==0?1:-1)*(w/2+.52f);
        Block("Low yard hedge",new Vector3(hedgeX,.26f,face-front*.75f),new Vector3(.58f,.72f,2.2f),
            new Color(.31f,.41f,.23f),.08f,solid:true);
        Block("Front garden bed",new Vector3(x-2.35f,.025f,face+front*.66f),new Vector3(2.15f,.09f,.65f),
            new Color(.34f,.43f,.26f));
    }

    void Gables(float x,float z,float w,float d,float h,float rise,Color color)
    {
        // Voxel stepped courses close the triangular ends under the pitched roof.
        const int courses = 7;
        for (int i = 0; i < courses; i++)
        {
            float fraction = (i+.5f)/courses;
            for (int side = -1; side <= 1; side += 2)
                Block("Gable siding",new Vector3(x,h+rise*fraction,z+side*(d/2-.06f)),
                    new Vector3(w*(1-fraction),rise/courses+.005f,.14f),color);
        }
    }

    void Window(Vector3 p,float w,float h,int front,Color frame)
    {
        Block("Window recess",p,new Vector3(w,h,.16f),Metal);
        Block("Window glass",p+Vector3.forward*front*.095f,new Vector3(w-.16f,h-.15f,.04f),Glass);
        for (int side = -1; side <= 1; side += 2)
        {
            Block("Window jamb",p+new Vector3(side*(w-.075f)/2,0,front*.13f),new Vector3(.075f,h,.12f),frame);
            Block("Window rail",p+new Vector3(0,side*(h-.075f)/2,front*.13f),new Vector3(w,.075f,.12f),frame);
        }
        Block("Window mullion",p+Vector3.forward*front*.13f,new Vector3(.055f,h,.10f),frame);
        Block("Window sill",p+new Vector3(0,-h/2,front*.16f),new Vector3(w+.14f,.08f,.24f),frame);
    }

    void Path(float x,float first,float last,float width)
    {
        float depth = Mathf.Abs(last-first);
        if (depth < .08f) return;
        var center = new Vector3(x,-.08f,(first+last)/2);
        var size = new Vector3(width,.28f,depth);
        Block("Paved approach",center,size,Concrete,solid:true);
    }

    GameObject Block(string name,Vector3 point,Vector3 size,Color color,float bevel=0,bool solid=false)
    {
        var part = new VoxelCharacterArt.Part(Vector3.zero,1);
        part.Box(Vector3.zero,size,color,bevel,0);
        var obj = Render(name,part);
        obj.transform.localPosition = point;
        if (solid) obj.AddComponent<BoxCollider>().size = size;
        return obj;
    }

    GameObject Render(string name,VoxelCharacterArt.Part part)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(root,false);
        obj.AddComponent<MeshFilter>().sharedMesh = part.Finish();
        obj.AddComponent<MeshRenderer>().sharedMaterial = palette;
        return obj;
    }

    void Text(string label,Vector3 point,float yaw,float size)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(root,false);
        obj.transform.SetPositionAndRotation(point,Quaternion.Euler(0,yaw+180,0));
        var text = obj.AddComponent<TextMesh>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = label;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 46;
        text.characterSize = size;
        text.color = Color.white;
        obj.GetComponent<MeshRenderer>().sharedMaterial = lettering;
    }
}
