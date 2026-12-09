using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Mission state belongs to this playthrough. Restart reloads the original scene.
[DefaultExecutionOrder(-100)]
public sealed class HarborMission : MonoBehaviour
{
    public const int RequiredInfections = 3;
    const float ActivationRadius = 4f;
    static readonly RaycastHit[] interactionHits = new RaycastHit[32];
    static readonly Vector3[] Stations = {
        new Vector3(-68.9f, 1, 20), new Vector3(12, 1, 65),
        new Vector3(70.5f, 1, 63), new Vector3(97.5f, 1, 13)
    };
    static readonly string[] Names = { "West Market", "North Clinic", "Freight Yard", "Ferry Pier" };
    static readonly string[] Actions = { "Jam the market relay", "Cut the clinic signal", "Open the port channel", "Board the ferry" };
    static readonly Vector3[] CrowdSpawns = {
        new Vector3(-57,1.05f,14), new Vector3(-70,1.05f,17),
        new Vector3(15,1.05f,61), new Vector3(27,1.05f,66),
        new Vector3(58,1.05f,59), new Vector3(69,1.05f,14)
    };
    public static IReadOnlyList<Vector3> SurvivorCrowdSpawns => CrowdSpawns;
    static readonly (string name, Rect area, Vector3 marker)[] Landmarks = {
        ("Breakwater Supply",new Rect(-6,25,18,13),new Vector3(3,0,31)),
        ("Harbor Dispatch",new Rect(-74,-40,12,11),new Vector3(-68,0,-35)),
        ("Port Break Room",new Rect(-5,-63,12,12),new Vector3(1,0,-57)),
        ("Maintenance",new Rect(66,-6,12,12),new Vector3(72,0,-.5f)),
        ("Cedar Row",new Rect(-74,-66,153,27),new Vector3(-31,0,-46))
    };
    static readonly Rect[] DistrictAreas = {
        new Rect(-87,17,29,19), new Rect(6,55,28,27),
        new Rect(68,23,26,45), new Rect(80,7,35,13)
    };
    HumanNPC survivorTemplate;
    BreakwaterStation station;
    HarborInteriors interiors;
    public bool HasDressing => station && station.HasDressing;
    public string InteractionPrompt { get; private set; }
    readonly Dictionary<Font, Material> labelMaterials = new Dictionary<Font, Material>();
    public int Captured => Mathf.Min(stage,3);
    public int Stage => stage;
    public float Elapsed => elapsed;
    public void Restore(int step,float seconds,float defenseLeft=0) {
        stage=Mathf.Clamp(step,0,Stations.Length);
        elapsed=Mathf.Max(0,seconds);
        DefenseLeft=stage<3 ? Mathf.Clamp(defenseLeft,0,defenseDuration) : 0;
        if(DefenseLeft>0) AssignResponders(InhumanityGame.Instance);
        UpdateLights();
    }
    [SerializeField, Min(1)] float defenseDuration = 12f;
    [SerializeField, Min(2)] float defenseRadius = 8f;
    public float DefenseLeft { get; private set; }
    readonly List<HumanNPC> responders = new List<HumanNPC>();
    Renderer[] lenses;
    int stage;
    float elapsed;
    public bool Complete => stage >= Stations.Length;
    public string Clock => $"{(int)elapsed / 60:00}:{(int)elapsed % 60:00}";

    void Start()
    {
        // The saved scene includes the map. The original Rebuild Playtest Scene
        // command generates a fresh scene, so give that path the same district.
        if (GameObject.Find("Harbor District") == null)
        {
            var prefab = Resources.Load<GameObject>("InhumanityHarbor/Harbor District");
            if (prefab) Instantiate(prefab, Vector3.zero, Quaternion.identity).name = "Harbor District";
        }
        station = gameObject.AddComponent<BreakwaterStation>();
        station.Initialize();
        interiors = new HarborInteriors(transform);
        var district=GameObject.Find("Harbor District");
        if(district) HarborStreets.Install(district.transform);
        if(district) HarborVoxelScenery.Install(district.transform);
        StyleWorldLabels();
        if(district) lenses=System.Array.FindAll(district.GetComponentsInChildren<Renderer>(), r=>r.name=="Signal lens");
        UpdateLights();
    }

    void Awake()
    {
        // Clone the scene survivor before its Start equips a role and adds runtime components.
        var template = FindAnyObjectByType<HumanNPC>();
        if (template != null)
        {
            var inactive = new GameObject("Survivor respawn template");
            inactive.transform.SetParent(transform, false);
            inactive.SetActive(false);
            survivorTemplate = Instantiate(template, inactive.transform);
            foreach (var location in CrowdSpawns)
                Instantiate(template, location, Quaternion.identity).name = "Harbor survivor";
        }
    }

    public void RespawnSurvivor(Vector3 identity, Vector3 playerPosition)
    {
        if (!survivorTemplate) return;
        Vector3 destination = identity;
        float farthest = -1f;
        for (int i = 0; i < 64; i++)
        {
            var candidate = new Vector3(Random.Range(-84f, 80f), 1.1f, Random.Range(-62f, 73f));
            if (!Physics.Raycast(candidate + Vector3.up * .3f, Vector3.down, out var ground,
                2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground.normal.y < .8f) continue;
            candidate.y = ground.point.y + 1.1f;
            if (Physics.CheckCapsule(candidate - Vector3.up * .5f, candidate + Vector3.up * .5f,
                .48f, Physics.AllLayers, QueryTriggerInteraction.Ignore)) continue;
            float distance = (candidate - playerPosition).sqrMagnitude;
            if (distance < farthest) continue;
            destination = candidate;
            farthest = distance;
            if (distance >= 25f * 25f) break;
        }
        var survivor = Instantiate(survivorTemplate, destination, Quaternion.identity, survivorTemplate.transform.parent);
        survivor.name = "Returning survivor";
        survivor.SetRespawnOrigin(identity);
        survivor.transform.SetParent(null, true);
        survivor.InitializeSurvivor();
    }

    internal static Vector3 StationPosition(int index) => Stations[index];

    public void Tick(InhumanityGame game)
    {
        elapsed += Time.deltaTime;
        bool interacted = station && station.Tick(game);
        InteractionPrompt = station ? station.Prompt : string.Empty;
        if (interiors != null)
        {
            bool stationHasPrompt = !string.IsNullOrEmpty(InteractionPrompt);
            interacted |= interiors.Tick(game, !stationHasPrompt && !interacted);
            if (!stationHasPrompt) InteractionPrompt = interiors.Prompt;
        }

        if (DefenseLeft > 0 && !Complete) AdvanceDefense(game, Time.deltaTime);
        if (interacted || !string.IsNullOrEmpty(InteractionPrompt) || Complete || game.player.health <= 0) return;

        int nearby = NearbyStation(game);
        if (nearby < 0) return;

        string blocked = RelayBlock(game, nearby);
        if (!string.IsNullOrEmpty(blocked))
        {
            InteractionPrompt = blocked;
            return;
        }

        InteractionPrompt = game.InteractionLabel(Actions[stage]);
        if (!game.Pressed(InhumanityGame.InteractAction)) return;
        if (stage < 3) BeginDefense(game);
        else Secure(game);
        InteractionPrompt = string.Empty;
    }

    int NearbyStation(InhumanityGame game)
    {
        int nearest = -1;
        float closest = ActivationRadius;
        for (int i = 0; i < Stations.Length; i++)
        {
            float distance = Distance(game, i);
            if (distance > closest) continue;
            closest = distance;
            nearest = i;
        }
        return nearest;
    }

    string RelayBlock(InhumanityGame game, int index)
    {
        if (index < stage) return $"{Names[index]} secured. Next stop is {Names[stage]}.";
        if (index > stage) return $"{Names[index]} locked. Secure {Names[stage]} first.";

        int needed = RequiredInfections - game.infected;
        string name = index == Stations.Length - 1 ? "Ferry" : "Relay";
        if (needed > 0) return $"{name} locked. Infect {needed} more {Survivors(needed)}.";
        if (DefenseLeft > 0)
        {
            int contesting = CountResponders(true);
            return contesting == 0 ? "Relay jamming. Hold the perimeter." :
                $"Relay jam paused. {contesting} {Survivors(contesting)} in the relay zone.";
        }
        return string.Empty;
    }

    public static bool CanUseFrom(Vector3 player, Vector3 point, Transform item)
    {
        Vector3 eye = player + Vector3.up * .35f;
        Vector3 delta = point - eye;
        if (delta.sqrMagnitude < .0001f) return true;
        int count = Physics.RaycastNonAlloc(eye, delta.normalized, interactionHits, delta.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var collider = interactionHits[i].collider;
            if (item && (collider.transform == item || collider.transform.IsChildOf(item))) continue;
            if (collider.GetComponentInParent<PlayerZombie>()) continue;
            return false;
        }
        return count < interactionHits.Length;
    }

    public void BeginDefense(InhumanityGame game)
    {
        if(stage>=3 || DefenseLeft>0) return;
        DefenseLeft=defenseDuration;
        AssignResponders(game);
        game.Notify($"Relay jamming. Stay within {defenseRadius:g} m and clear the responders.");
        UpdateLights();
    }

    void AssignResponders(InhumanityGame game)
    {
        responders.Clear();
        var candidates=game.humans.FindAll(h=>h && !h.dead);
        Vector3 relay=Stations[stage];
        candidates.Sort((a,b)=>(a.transform.position-relay).sqrMagnitude.CompareTo((b.transform.position-relay).sqrMagnitude));
        for(int i=0;i<Mathf.Min(stage+1,candidates.Count);i++){
            responders.Add(candidates[i]);
            candidates[i].Contest(relay);
        }
    }

    public void AdvanceDefense(InhumanityGame game,float dt)
    {
        if(DefenseLeft<=0 || stage>=3) return;
        if(Distance(game, stage)>defenseRadius*2){
            EndDefense();
            game.Notify("Relay reclaimed. Return to retry.");
            return;
        }
        if(Distance(game, stage)>defenseRadius || CountResponders(true) > 0) return;
        DefenseLeft=Mathf.Max(0,DefenseLeft-dt);
        if(DefenseLeft<=0){EndDefense();Secure(game);}
    }

    int CountResponders(bool inZoneOnly)
    {
        int count = 0;
        foreach (var human in responders)
        {
            if (!human || human.dead) continue;
            if (!inZoneOnly || (human.transform.position - Stations[stage]).sqrMagnitude < ActivationRadius * ActivationRadius)
                count++;
        }
        return count;
    }

    static string Survivors(int count) => count == 1 ? "survivor" : "survivors";

    void EndDefense(){
        DefenseLeft=0;
        foreach(var human in responders) if(human) human.EndContest();
        responders.Clear();UpdateLights();
    }

    void UpdateLights(){
        if(lenses==null)return;
        foreach(var lens in lenses){
            int relay=0;
            for(int i=1;i<3;i++) if((Stations[i]-lens.transform.position).sqrMagnitude<(Stations[relay]-lens.transform.position).sqrMagnitude)relay=i;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_Color",relay<stage ? new Color(.35f,1f,.53f) : relay==stage && DefenseLeft>0 ? Color.yellow : new Color(1f,.37f,.12f));
            lens.SetPropertyBlock(tint);
        }
    }

    void Secure(InhumanityGame game)
    {
        game.Notify(Names[stage] + " secured");
        stage++;
        UpdateLights();
        game.xp+=50;
        if (stage >= 2 && !Complete) game.SaveRelayCheckpoint();
        if (Complete)
        {
            game.started = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    float Distance(InhumanityGame game, int index)
    {
        Vector3 delta = Stations[index] - game.player.transform.position;
        delta.y = 0;
        return delta.magnitude;
    }

    public string CurrentLocation(Vector3 position)
    {
        var point = new Vector2(position.x,position.z);
        for (int i = 0; i < DistrictAreas.Length; i++)
            if (DistrictAreas[i].Contains(point)) return Names[i];
        foreach (var landmark in Landmarks)
            if (landmark.area.Contains(point)) return landmark.name;
        if (new Rect(-95,7.5f,175,9).Contains(point)) return "Harbor Avenue";
        if (new Rect(15,16.5f,8,39.5f).Contains(point)) return "Clinic Way";
        return "Harbor District";
    }

    public string CurrentTask => Complete ? "Harbor secured" : Actions[stage];
    public string ObjectiveLocation => Complete ? Names[Names.Length-1] : Names[stage];

    public string Objective(InhumanityGame game)
    {
        if (Complete) return "Ferry secured. Harbor overrun.";

        float distance = Distance(game, stage);
        string direction = Bearing(game.player.transform.position, Stations[stage]);
        int needed = RequiredInfections - game.infected;
        if (needed > 0)
            return $"Locked · Infect {needed} more {Survivors(needed)}.";

        if (DefenseLeft > 0)
        {
            int contesting = CountResponders(true);
            int remaining = CountResponders(false);
            string status = distance > defenseRadius ? $"Jam paused. Return within {defenseRadius:g} m." :
                contesting > 0 ? $"Jam paused. Infect {contesting} {Survivors(contesting)} in the relay zone." :
                $"Stay within {defenseRadius:g} m and keep the relay clear.";
            return $"{Mathf.CeilToInt(DefenseLeft)} s left · {remaining} relay {Survivors(remaining)} remaining\n{status}";
        }

        if (distance <= ActivationRadius)
            return $"In range · {game.InteractionLabel(Actions[stage])}";

        string zone = stage < Stations.Length - 1 ? "relay" : "boarding point";
        return $"{Mathf.CeilToInt(distance)} m {direction} · Approach the {zone}.";
    }

    static string Bearing(Vector3 from, Vector3 to)
    {
        string[] compass = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        return compass[Mathf.RoundToInt(Mathf.Atan2(to.x-from.x, to.z-from.z) * Mathf.Rad2Deg / 45f + 8) % 8];
    }

    const float AtlasSize = 224;
    Camera survey;
    RenderTexture atlas;
    float nextSurvey;

    void LateUpdate()
    {
        // Keep the survey north-up. Both map views sample the same aerial image.
        if (!survey)
        {
            var mount = new GameObject("Harbor aerial survey");
            mount.transform.SetParent(transform, false);
            mount.transform.SetPositionAndRotation(new Vector3(0,48,0), Quaternion.Euler(90,0,0));
            survey = mount.AddComponent<Camera>();
            survey.enabled = false;
            survey.orthographic = true;
            survey.orthographicSize = AtlasSize / 2;
            survey.aspect = 1;
            survey.farClipPlane = 85;
            survey.clearFlags = CameraClearFlags.SolidColor;
            survey.backgroundColor = new Color(.12f,.21f,.23f);
            atlas = new RenderTexture(768,768,16) { name = "Harbor aerial map", wrapMode = TextureWrapMode.Clamp };
            survey.targetTexture = atlas;
        }
        if (Time.unscaledTime < nextSurvey) return;
        survey.Render();
        nextSurvey = Time.unscaledTime + 2;
    }

    void StyleWorldLabels()
    {
        Shader shader = Resources.Load<Shader>("HarborWorldText");
        if (!shader)
        {
            Debug.LogWarning("Place HarborWorldText.shader in a Resources folder to depth-test the harbor signs.", this);
            return;
        }

        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var label in root.GetComponentsInChildren<TextMesh>(true))
            {
                if (!label.font || !label.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                if (!labelMaterials.TryGetValue(label.font, out var material))
                {
                    material = new Material(shader) { name = $"{label.font.name} harbor sign lettering" };
                    material.mainTexture = label.font.material.mainTexture;
                    labelMaterials.Add(label.font, material);
                }
                renderer.sharedMaterial = material;
            }
        }
        Font.textureRebuilt += UpdateLabelAtlas;
    }

    void UpdateLabelAtlas(Font font)
    {
        if (labelMaterials.TryGetValue(font, out var material)) material.mainTexture = font.material.mainTexture;
    }

    void OnDestroy()
    {
        Font.textureRebuilt -= UpdateLabelAtlas;
        foreach (var material in labelMaterials.Values) Destroy(material);
        labelMaterials.Clear();
        if (survey) survey.targetTexture = null;
        if (atlas) { atlas.Release(); Destroy(atlas); }
    }

    public void DrawMap(InhumanityGame game, Rect map, GUIStyle caption, bool district = false)
    {
        float span = district ? AtlasSize : 66;
        var pos = game.player.transform.position;
        float cx = district ? 0 : pos.x, cz = district ? 0 : pos.z;
        GUI.BeginGroup(map);
        var frame = new Rect(0,0,map.width,map.height);
        InhumanityGame.Fill(frame,new Color(.12f,.21f,.23f));
        float west=cx-span/2, south=cz-span/2, half=AtlasSize/2;
        float mapWest=Mathf.Max(west,-half), mapEast=Mathf.Min(west+span,half);
        float mapSouth=Mathf.Max(south,-half), mapNorth=Mathf.Min(south+span,half);
        if (atlas && mapEast>mapWest && mapNorth>mapSouth)
        {
            var visible=new Rect((mapWest-west)/span*map.width,(south+span-mapNorth)/span*map.height,
                (mapEast-mapWest)/span*map.width,(mapNorth-mapSouth)/span*map.height);
            var uv=new Rect((mapWest+half)/AtlasSize,(mapSouth+half)/AtlasSize,
                (mapEast-mapWest)/AtlasSize,(mapNorth-mapSouth)/AtlasSize);
            GUI.DrawTextureWithTexCoords(visible,atlas,uv);
        }
        Vector2 At(Vector3 p) => new Vector2((.5f+(p.x-cx)/span)*map.width,(.5f-(p.z-cz)/span)*map.height);
        string hovered = null;
        float hoverDistance = 13f*13f;
        var mouse = Event.current.mousePosition;
        void Highlight(Vector2 point,string label)
        {
            if (!district || !frame.Contains(mouse)) return;
            float distance = (point-mouse).sqrMagnitude;
            if (distance > hoverDistance) return;
            hoverDistance = distance;
            hovered = label;
        }
        void Dot(Vector2 pt,float size,Color tone)
        {
            var rect = new Rect(pt.x-size/2-1,pt.y-size/2-1,size+2,size+2);
            InhumanityGame.Fill(rect,Color.black);
            InhumanityGame.Fill(new Rect(rect.x+1,rect.y+1,size,size),tone);
        }
        foreach(var member in game.horde) if(member) Dot(At(member.transform.position),3,Color.cyan);
        foreach(var responder in responders) if(responder && !responder.dead) Dot(At(responder.transform.position),4,new Color(1,.36f,.3f));
        if (district)
        {
            foreach (var landmark in Landmarks)
            {
                Vector2 point = At(landmark.marker);
                Dot(point,5,new Color(.63f,.79f,.85f));
                Highlight(point,landmark.name);
            }
        }
        for(int i=0;i<Stations.Length;i++)
        {
            Vector2 pt=At(Stations[i]);
            Highlight(pt,Names[i]+(i==stage ? " · Current objective" : i<stage ? " · Secured" : ""));
            if (i == stage)
            {
                if (!district)
                {
                    float radius = (DefenseLeft > 0 ? defenseRadius : ActivationRadius) / span * map.width;
                    var rim = new Color(1f, .68f, .2f, .85f);
                    for (int step = 0; step < 32; step++)
                    {
                        float angle = step * Mathf.PI / 16f;
                        Vector2 edge = pt + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                        if (frame.Contains(edge)) InhumanityGame.Fill(new Rect(edge.x - .75f, edge.y - .75f, 1.5f, 1.5f), rim);
                    }
                }
                pt = new Vector2(Mathf.Clamp(pt.x, 5, map.width - 5), Mathf.Clamp(pt.y, 5, map.height - 5));
            }
            Dot(pt,i==stage?8:5,i<stage?new Color(.36f,1,.59f):i==stage?new Color(1,.68f,.2f):Color.gray);
        }
        Vector2 player=district ? At(pos) : frame.center;
        player=new Vector2(Mathf.Clamp(player.x,12,map.width-12),Mathf.Clamp(player.y,12,map.height-12));
        var camera=Camera.main;
        float yaw=camera ? camera.transform.eulerAngles.y*Mathf.Deg2Rad : 0;
        Vector2 forward=new Vector2(Mathf.Sin(yaw),-Mathf.Cos(yaw));
        Vector2 right=new Vector2(-forward.y,forward.x);
        // Draw in group-local coordinates without rotating the IMGUI clipping matrix.
        for(int offset=-4;offset<=7;offset++)
        {
            int halfWidth=Mathf.Clamp((7-offset)/2,0,4);
            for(int side=-halfWidth;side<=halfWidth;side++)
            {
                Vector2 pixel=player+forward*offset+right*side;
                bool edge=offset==-4 || offset==7 || Mathf.Abs(side)==halfWidth;
                InhumanityGame.Fill(new Rect(pixel.x-.75f,pixel.y-.75f,1.5f,1.5f),edge?Color.black:Color.white);
            }
        }
        if (hovered != null)
        {
            var label = new GUIContent(hovered);
            float width = Mathf.Min(frame.width-8,caption.CalcSize(label).x+18);
            float x = Mathf.Clamp(mouse.x+12,4,frame.width-width-4);
            float y = Mathf.Clamp(mouse.y-32,4,frame.height-30);
            InhumanityGame.Fill(new Rect(x,y,width,25),new Color(.035f,.065f,.075f,.98f));
            GUI.Label(new Rect(x+7,y+1,width-12,24),label,caption);
        }
        GUI.EndGroup();
    }

    public void Restart() => SceneManager.LoadScene(gameObject.scene.name);
}

