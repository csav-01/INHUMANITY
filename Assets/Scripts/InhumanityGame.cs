using System.Collections.Generic;
using UnityEngine;

public partial class InhumanityGame : MonoBehaviour
{
    public static InhumanityGame Instance;
    public PlayerZombie player;
    public readonly List<HumanNPC> humans = new List<HumanNPC>();
    public readonly List<HordeFollower> horde = new List<HordeFollower>();
    public int infected, xp, tutorialStep;
    public int TotalInfections { get; set; }
    const int LauncherActivationSize = 10;
    const int LauncherDeactivationSize = 8;
    bool hordeLaunchersActive;

    public bool LaunchersActive => harbor.Captured >= 3 || hordeLaunchersActive;
    public int Aggression => LaunchersActive ? 3 : harbor.Captured >= 2 || TotalInfections >= 5 ? 2 : 1;

    void RefreshHordeLaunchers()
    {
        if (horde.Count >= LauncherActivationSize) hordeLaunchersActive = true;
        else if (horde.Count <= LauncherDeactivationSize) hordeLaunchersActive = false;
    }
    public bool SurvivorsAggressive => Aggression > 1 || TotalInfections >= 3;
    float nextRocketLaunch;

    public bool TryReserveRocket()
    {
        if (Time.time < nextRocketLaunch) return false;
        nextRocketLaunch = Time.time + 1.75f;
        return true;
    }

    public void ReplaceFallenFollower(HordeFollower follower)
    {
        horde.Remove(follower);
        infected = Mathf.Max(0, infected - 1);
        harbor.RespawnSurvivor(follower.origin, player.transform.position);
        Notify("A horde member fell. A survivor has returned to the district.");
    }
    public enum HordeOrder { Swarm, Follow, Stay, Defend, Attack }
    public HumanNPC FocusTarget { get; private set; }
    public HordeOrder Order { get; private set; }
    public bool started;
    public string message = "";
    public float messageUntil;
    HarborMission harbor;
    public HarborRoutes Routes { get; } = new HarborRoutes();
    GUIStyle title, body, caption;
    bool hasPlayed;

    void Awake()
    {
        Instance = this;
        harbor = gameObject.AddComponent<HarborMission>();
        SetPlaying(false);
        ApplyHarborLight();
        ReadOptions();
        ReadBindings();
    }

    void ApplyHarborLight()
    {
        var sun = GameObject.Find("Sun")?.GetComponent<Light>();
        if (!sun) return;
        sun.transform.rotation = Quaternion.Euler(32, -48, 0);
        sun.color = new Color(1f,.86f,.69f);
        sun.intensity = 1.12f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .7f;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.53f,.64f,.74f);
        RenderSettings.ambientEquatorColor = new Color(.41f,.44f,.45f);
        RenderSettings.ambientGroundColor = new Color(.28f,.25f,.23f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 50f;
        RenderSettings.fogEndDistance = 185f;
        RenderSettings.fogColor = new Color(.66f,.72f,.74f);
    }

    void SetPlaying(bool value)
    {
        started = value;
        Time.timeScale = value ? 1f : 0f;
        hasPlayed |= value;
        Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !value;
    }

    void OnDestroy()
    {
        ReleaseCharacterPreview();
        if (Instance == this) Time.timeScale = 1f;
    }

    void Update()
    {
        if (player && player.health <= 0) return;
        if (HandleOverlayKeys()) return;
        if (harbor.Complete)
        {
            if (Input.GetKeyDown(KeyCode.Return)) harbor.Restart();
            return;
        }
        if (!started && Input.GetKeyDown(KeyCode.Return)) SetPlaying(true);
        if (started && Input.GetKeyDown(KeyCode.Escape)) SetPlaying(false);
        if (!started || !player || player.health <= 0) return;
        RefreshHordeLaunchers();
        if (Order == HordeOrder.Attack && (!FocusTarget || FocusTarget.dead)) SetOrder(HordeOrder.Follow);
        for (int i=0;i<5;i++) if (Pressed(i)) SetOrder((HordeOrder)i);
        harbor.Tick(this);
    }

    void SetOrder(HordeOrder order)
    {
        if (order == HordeOrder.Attack)
        {
            var selected = AimTarget();
            if (!selected)
            {
                Notify("Aim the crosshair at a survivor to focus an attack");
                return;
            }
            if (Order == HordeOrder.Attack && FocusTarget == selected) return;
            FocusTarget = selected;
        }
        else FocusTarget = null;

        Order = order;
        foreach (var follower in horde)
            if (follower) follower.MarkPost();
        if (order != HordeOrder.Swarm) Notify("Horde order: " + order);
    }

    HumanNPC AimTarget()
    {
        Camera camera = Camera.main;
        if (!camera) return null;
        HumanNPC best = null;
        float bestOffset = .02f;
        foreach (var human in humans)
        {
            if (!human || human.dead) continue;
            Vector3 point = human.transform.position;
            Vector3 viewport = camera.WorldToViewportPoint(point);
            if (viewport.z <= 0 || viewport.z > 35) continue;
            float offset = new Vector2((viewport.x-.5f)*camera.aspect, viewport.y-.5f).sqrMagnitude;
            if (offset >= bestOffset) continue;
            Vector3 eye = player.transform.position + Vector3.up*.7f;
            if (Physics.Linecast(eye, point, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            bestOffset = offset;
            best = human;
        }
        return best;
    }

    public void Notify(string text)
    {
        message = text;
        messageUntil = Time.time + 3f;
    }

    static GUIStyle Label(int size, Color color, bool bold = false)
    {
        return new GUIStyle(GUI.skin.label) {
            fontSize = size, wordWrap = true,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
            normal = { textColor = color }
        };
    }

    public static void Fill(Rect area, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    static readonly Color amber = new Color(1,.71f,.34f);
    static void Panel(Rect area)
    {
        Fill(area,new Color(.045f,.085f,.09f,.95f));
        Fill(new Rect(area.x,area.y,3,area.height),amber);
    }

    void OnGUI()
    {
        if (harbor == null || player == null) return;
        if (title == null)
        {
            title = Label(30, Color.white, true);
            body = Label(17, Color.white);
            caption = Label(13, new Color(1,.73f,.40f), true);
        }
        // Scale from a 1280x720 reference, while keeping the full menu on screen.
        var oldMatrix = GUI.matrix;
        float referenceScale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        float fitScale = Mathf.Min(Screen.width / 900f, Screen.height / 530f);
        float scale = Mathf.Min(referenceScale * uiSize, fitScale);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
        float w = Screen.width / scale, h = Screen.height / scale;
        Fill(new Rect(0,0,w,h),new Color(.012f,.018f,.04f,1-brightness));
        if (!started)
        {
            DrawCampaignMenu(w,h);
        }
        else
        {
            DrawNpcHealthBars(w,h);
            Panel(new Rect(12,12,300,85));
            GUI.Label(new Rect(24,17,250,20),"LV "+Level+"   /   STAGE "+Aggression+"   /   "+harbor.Clock,caption);
            GUI.Label(new Rect(24,39,250,27),$"Health {Mathf.CeilToInt(player.health)}    Horde {horde.Count}    XP {xp}",body);
            GUI.Label(new Rect(24,66,280,24),$"HORDE ORDER   /   {Order}",caption);
            Panel(new Rect(w-189,12,177,224));
            GUI.Label(new Rect(w-178,16,156,21),"HARBOR     /     NORTH",caption);
            harbor.DrawMap(this,new Rect(w-178,40,155,155),caption);
            Fill(new Rect(w-178,202,155,1),new Color(.31f,.39f,.38f));
            GUI.Label(new Rect(w-178,208,159,23),harbor.CurrentLocation(player.transform.position),body);
            DrawMissionHud(w,h);
            Panel(new Rect(w-189,h-51,177,39));
            GUI.Label(new Rect(w-178,h-48,157,21),harbor.HasDressing ? "STAMINA   /   Dressing" : "STAMINA",caption);
            Fill(new Rect(w-176,h-25,149,4),Color.gray);
            Fill(new Rect(w-176,h-25,149*Mathf.Clamp01(player.stamina/100),4),amber);
            GUI.Label(new Rect(w/2-6,h/2-12,22,28),"+",body);
            if (!string.IsNullOrEmpty(harbor.InteractionPrompt))
            {
                var prompt = new GUIContent(harbor.InteractionPrompt);
                float width = Mathf.Clamp(body.CalcSize(prompt).x + 22, 282, 410);
                float height = Mathf.Ceil(body.CalcHeight(prompt, width - 20));
                var panel = new Rect((w - width) / 2, h / 2 + 25, width, height + 12);
                Panel(panel);
                GUI.Label(new Rect(panel.x + 10, panel.y + 6, width - 20, height), prompt, body);
            }
            string alert = player.health <= 0 ? $"Defeated. {(relayCheckpoint != null ? "Restoring checkpoint." : "Returning to title.")} {player.DefeatedBy}" :
                Time.time < messageUntil ? message : "";
            if (alert.Length > 0)
            {
                const float alertWidth = 350f;
                float alertHeight = body.CalcHeight(new GUIContent(alert), alertWidth);
                GUI.Label(new Rect(24, 103, alertWidth, alertHeight), alert, body);
            }
        }
        GUI.matrix = oldMatrix;
    }

    void DrawNpcHealthBars(float width, float height)
    {
        if (Event.current.type != EventType.Repaint) return;
        var camera = Camera.main;
        if (!camera) return;
        foreach (var human in humans)
            if (human && !human.dead) DrawBar(human.transform, human.HealthBarAnchor, human.HealthFraction, new Color(.95f,.32f,.24f));
        foreach (var follower in horde)
            if (follower && !follower.Fallen) DrawBar(follower.transform, follower.HealthBarAnchor, follower.HealthFraction, new Color(.48f,.86f,.35f));

        void DrawBar(Transform actor, Vector3 anchor, float fraction, Color color)
        {
            Vector3 view = camera.WorldToViewportPoint(anchor);
            if (view.z <= 0 || view.z > 32f || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f) return;
            if (Physics.Linecast(camera.transform.position, anchor, out var hit, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(actor) &&
                !hit.transform.GetComponentInParent<PlayerZombie>()) return;
            float barWidth = Mathf.Lerp(34f, 23f, view.z / 32f);
            var rect = new Rect(view.x * width - barWidth * .5f, (1f - view.y) * height - 5f, barWidth, 6f);
            Fill(rect, new Color(.06f,.09f,.09f,.95f));
            Fill(new Rect(rect.x + 1f, rect.y + 1f, (barWidth - 2f) * fraction, 4f), color);
        }
    }

    void DrawMissionHud(float w,float h)
    {
        float width = Mathf.Min(w*.49f,430);
        float content = width-28;
        var status = new GUIContent(harbor.Objective(this));
        float statusHeight = Mathf.Ceil(body.CalcHeight(status,content));
        float height = statusHeight+128;
        var panel = new Rect(12,h-height-12,width,height);
        Panel(panel);
        float x = panel.x+14;
        float y = panel.y+8;
        GUI.Label(new Rect(x,y,content,20),harbor.ObjectiveLocation.ToUpperInvariant(),caption);
        GUI.Label(new Rect(x,y+20,content,23),harbor.CurrentTask,body);
        GUI.Label(new Rect(x,y+44,content,statusHeight),status,body);
        float details = y+49+statusHeight;
        Fill(new Rect(x,details,content,1),new Color(.31f,.39f,.38f));
        float column = content*.52f;
        GUI.Label(new Rect(x,details+5,column,19),"INFECTED / REQUIRED",caption);
        GUI.Label(new Rect(x+column,details+5,content-column,19),"SURVIVORS LEFT",caption);
        GUI.Label(new Rect(x,details+23,column,23),$"{infected} / {HarborMission.RequiredInfections}",body);
        GUI.Label(new Rect(x+column,details+23,content-column,23),humans.Count.ToString(),body);
        GUI.Label(new Rect(x,details+45,content,23),
            $"[{KeyLabel(MeleeAction)}] Attack     [{KeyLabel(InfectAction)}] Infect",caption);
    }
}

