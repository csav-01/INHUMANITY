using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class InhumanityGame
{
    enum Page { Home, Map, Mutations, Options, Controls, Credits }
    Page page;
    bool keybindsFromSettings;
    public bool MaleCharacter { get; private set; }

    void SelectCharacter(bool male)
    {
        MaleCharacter=male;
        PlayerPrefs.SetInt("Harbor.maleCharacter",male?1:0);
        PlayerPrefs.Save();
        RefreshPlayerAppearance();
    }

    RenderTexture characterPortrait;
    Transform previewStage, previewModel;
    Camera previewCamera;
    bool portraitMale;
    bool previewDirty, previewDragged;
    float previewYaw = -19f;

    void LateUpdate()
    {
        if(started || hasPlayed || page!=Page.Home || harbor.Complete) return;
        if (!previewStage) CreateCharacterPreview();
        if (portraitMale != MaleCharacter)
        {
            VoxelCharacterArt.Apply(previewModel,0,0,true,MaleCharacter);
            portraitMale = MaleCharacter;
            previewDirty = true;
        }
        if (!previewDirty) return;
        previewModel.localRotation = Quaternion.Euler(0,previewYaw,0);
        previewCamera.Render();
        previewDirty = false;
    }

    void CreateCharacterPreview()
    {
        characterPortrait = new RenderTexture(384,384,16) { name="Character selection preview" };
        previewStage = new GameObject("Character preview stage").transform;
        previewStage.SetParent(transform,false);
        previewStage.position = new Vector3(0,-80,0);
        previewModel = new GameObject("Selected zombie").transform;
        previewModel.SetParent(previewStage,false);
        VoxelCharacterArt.Apply(previewModel,0,0,true,MaleCharacter);

        var lens=new GameObject("Preview camera").AddComponent<Camera>();
        previewCamera = lens;
        lens.enabled=false;
        lens.transform.SetParent(previewStage,false);
        lens.transform.localPosition=new Vector3(.15f,1.38f,4);
        lens.transform.LookAt(previewStage.position+Vector3.up*1.11f);
        lens.orthographic=true;
        lens.orthographicSize=1.19f;
        lens.farClipPlane=8;
        lens.clearFlags=CameraClearFlags.SolidColor;
        lens.backgroundColor=new Color(.075f,.105f,.115f);
        lens.targetTexture=characterPortrait;

        var key=new GameObject("Preview light").AddComponent<Light>();
        key.transform.SetParent(previewStage,false);
        key.transform.localPosition=new Vector3(-1,2.7f,2.4f);
        key.type=LightType.Point;
        key.range=6;
        key.intensity=3.5f;
        key.color=new Color(1,.88f,.78f);

        portraitMale=MaleCharacter;
        previewDirty = true;
    }

    void DrawCharacterPreview(Rect panel)
    {
        Panel(panel);
        var modelArea = new Rect(panel.x+7,panel.y+4,panel.width-14,panel.height-26);
        GUI.DrawTexture(modelArea,characterPortrait,ScaleMode.ScaleToFit);
        GUI.Label(new Rect(panel.x+14,panel.yMax-23,panel.width-28,21),"Click or drag to rotate",caption);

        int control = GUIUtility.GetControlID(FocusType.Passive,modelArea);
        Event input = Event.current;
        switch (input.GetTypeForControl(control))
        {
            case EventType.MouseDown when input.button == 0 && modelArea.Contains(input.mousePosition):
                GUIUtility.hotControl = control;
                previewDragged = false;
                input.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == control:
                if (Mathf.Abs(input.delta.x) > .01f)
                {
                    RotateCharacterPreview(-input.delta.x*1.6f);
                    previewDragged = true;
                }
                input.Use();
                break;
            case EventType.MouseUp when input.button == 0 && GUIUtility.hotControl == control:
                if (!previewDragged && modelArea.Contains(input.mousePosition))
                    RotateCharacterPreview(45f);
                GUIUtility.hotControl = 0;
                input.Use();
                break;
        }
    }

    void ReleaseCharacterPreview()
    {
        if (previewCamera) previewCamera.targetTexture = null;
        if (characterPortrait)
        {
            characterPortrait.Release();
            Destroy(characterPortrait);
        }
    }

    void RotateCharacterPreview(float degrees)
    {
        previewYaw = Mathf.Repeat(previewYaw+degrees,360f);
        previewDirty = true;
    }

    void RefreshPlayerAppearance()
    {
        if(player && player.GetComponentInChildren<ZombieVisual>() is ZombieVisual visual)
            visual.BuildAppearance(0,0,true,MaleCharacter);
    }
    void LeavePage()
    {
        bool resume=page==Page.Map || page==Page.Mutations;
        bool settings=page==Page.Controls && keybindsFromSettings;
        captureBinding=-1;
        page=settings?Page.Options:Page.Home;
        if(resume) SetPlaying(true);
    }
    string menuMessage="";
    public int runner, claws, regrowth;
    public float sensitivity, cameraDistance, difficulty;
    public int Level => 1+xp/75;
    public int Threat => Mathf.Clamp(1+infected/4+harbor.Captured,1,6);
    float brightness = 1;
    float uiSize = 1f;
    int Points => Level-1-runner-claws-regrowth;
    static Snapshot pending;
    Snapshot relayCheckpoint;
    static string pathOverride;
    static string SavePath { get => pathOverride ?? Path.Combine(Application.persistentDataPath,"harbor-campaign-v1.json"); set => pathOverride=value; }

    [Serializable] class Resident {
        public Vector3 origin, position;
        public float health;
        public bool converted;
    }
    [Serializable] class Snapshot {
        public int version, stage, infected, totalInfections, xp, runner, claws, regrowth;
        public float health, stamina, elapsed, defenseLeft;
        public Vector3 player;
        public bool maleCharacter, hordeLaunchersActive;
        public List<Resident> residents;
    }

    void ReadOptions() {
        MaleCharacter=PlayerPrefs.GetInt("Harbor.maleCharacter",0)==1;
        sensitivity=PlayerPrefs.GetFloat("Harbor.look",2.5f);
        cameraDistance=PlayerPrefs.GetFloat("Harbor.camera",3.5f);
        difficulty=1;
        brightness=Mathf.Clamp(PlayerPrefs.GetFloat("Harbor.brightness",1),.18f,1);
        uiSize=Mathf.Clamp(PlayerPrefs.GetFloat("Harbor.uiSize",1f),.75f,1.4f);
    }
    IEnumerator Start() {
        if(pending==null) yield break;
        var data=pending; pending=null;
        relayCheckpoint = data;
        MaleCharacter=data.maleCharacter;
        yield return null; yield return null;
        var byOrigin=new Dictionary<Vector3,HumanNPC>();
        foreach(var human in humans) if(human) byOrigin[human.Origin]=human;
        foreach(var resident in data.residents) {
            if(!byOrigin.TryGetValue(resident.origin,out var human)) continue;
            human.transform.position=resident.position;
            if (resident.converted)
            {
                human.TakeDamage(100000);
                if (resident.health > 0 && human.TryGetComponent<HordeFollower>(out var follower))
                    follower.RestoreHealth(resident.health);
            }
            else human.health=resident.health;
        }
        RefreshPlayerAppearance();
        player.RestoreCheckpoint(data.player, data.health, data.stamina);
        xp=data.xp; infected=data.infected; runner=data.runner; claws=data.claws; regrowth=data.regrowth;
        TotalInfections = Mathf.Max(data.infected, data.totalInfections);
        hordeLaunchersActive = data.hordeLaunchersActive;
        harbor.Restore(data.stage,data.elapsed,data.defenseLeft);
        yield return null;
        if(!harbor.Complete) SetPlaying(true);
    }
    public void SaveRelayCheckpoint() {
        if (!player || player.health <= 0 || harbor.Stage < 2 || harbor.Complete) return;
        var data=new Snapshot { version=2,totalInfections=TotalInfections,hordeLaunchersActive=hordeLaunchersActive,maleCharacter=MaleCharacter,stage=harbor.Stage,defenseLeft=harbor.DefenseLeft,elapsed=harbor.Elapsed,infected=infected,xp=xp,
            health=player.health,stamina=player.stamina,player=player.transform.position,runner=runner,claws=claws,regrowth=regrowth,
            residents=new List<Resident>() };
        foreach(var h in humans) if(h && !h.dead) data.residents.Add(new Resident{origin=h.Origin,position=h.transform.position,health=h.health});
        foreach (var h in FindObjectsByType<HordeFollower>())
            if (!h.Fallen) data.residents.Add(new Resident{origin=h.origin,position=h.transform.position,health=h.Health,converted=true});
        relayCheckpoint = data;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            string tmp=SavePath+".tmp";
            File.WriteAllText(tmp,JsonUtility.ToJson(data));
            if(File.Exists(SavePath)) File.Replace(tmp,SavePath,SavePath+".previous");
            else File.Move(tmp,SavePath);
            menuMessage="Checkpoint saved.";
            Notify("Checkpoint saved.");
        } catch (Exception e) {
            menuMessage = "Checkpoint available for this session. Disk save failed.";
            Notify(menuMessage);
            Debug.LogWarning(e);
        }
    }
    public void RestartAfterDeath()
    {
        pending = relayCheckpoint;
        harbor.Restart();
    }

    void ContinueGame() {
        foreach(string path in new[]{SavePath,SavePath+".previous"}) {
            try {
                var data=JsonUtility.FromJson<Snapshot>(File.ReadAllText(path));
                if(data==null || (data.version!=1 && data.version!=2) || data.residents==null || data.residents.Count>512 ||
                    data.stage<2 || data.stage>3 || !(data.health>0 && data.health<=100) ||
                    !(data.player.sqrMagnitude<1000000) || data.residents.Exists(r=>r==null || !(r.position.sqrMagnitude<1000000))) continue;
                pending=data; harbor.Restart();return;
            } catch(Exception) { }
        }
        menuMessage="No readable checkpoint found.";
    }
    bool HandleOverlayKeys() {

        if (captureBinding >= 0) return true;
        if(page!=Page.Home) {
            if(Input.GetKeyDown(KeyCode.Escape) || (page==Page.Map && Pressed(MapAction)) ||
               (page==Page.Mutations && Pressed(16))) {
                LeavePage();
            }
            return true;
        }
        if(started && (Pressed(MapAction)||Pressed(16))) {
            page=Pressed(MapAction)?Page.Map:Page.Mutations;SetPlaying(false);return true;
        }
        return false;
    }

    static readonly Color paper = new Color(.9f,.94f,.90f);
    GUIStyle menuTitle, actionLabel;

    bool ActionRow(Rect r, string label, bool primary=false, bool available=true)
    {
        bool hover = available && r.Contains(Event.current.mousePosition);
        Fill(r,hover ? new Color(.24f,.32f,.30f) : primary ? amber : new Color(.09f,.15f,.15f));
        if (hover) Fill(new Rect(r.x,r.y,4,r.height),amber);
        actionLabel.normal.textColor = available ? primary && !hover ? Color.black : paper : Color.gray;
        GUI.Label(new Rect(r.x+15,r.y,r.width-22,r.height),label,actionLabel);
        return available && GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    void DrawCampaignMenu(float w,float h)
    {
        if (menuTitle == null)
        {
            menuTitle=Label(38,paper,true);
            actionLabel=Label(16,paper,true);
            actionLabel.alignment=TextAnchor.MiddleLeft;
        }
        Fill(new Rect(0,0,w,h),new Color(.014f,.034f,.04f,.48f));
        float x=Mathf.Max(32,(w-900)*.5f);
        float y=(h-446)*.5f;
        var panel=new Rect(x,y,456,446);
        Panel(panel);
        float left=x+27, width=402;
        GUI.Label(new Rect(left,y+13,width,22),"INHUMANITY    /    HARBOR DISTRICT",caption);
        string heading=page==Page.Home ? harbor.Complete ? "Harbor overrun" : hasPlayed ? "Paused" : "Last ferry out" :
            page==Page.Controls ? "Keybinds" : page==Page.Options ? "Settings" : page==Page.Map ? "District map" : page.ToString();
        GUI.Label(new Rect(left,y+36,width,57),heading,menuTitle);
        Fill(new Rect(left,y+98,width,1),new Color(.31f,.39f,.38f));
        float row=y+111;
        bool Item(string label,bool primary=false,bool enabled=true)
        {
            bool hit=ActionRow(new Rect(left,row,width,32),label,primary,enabled);
            row+=36;
            return hit;
        }
        if(page==Page.Home)
        {
            bool active=hasPlayed && !harbor.Complete;
            if(Item(active?"Resume game":"New game",true))
            {
                if(harbor.Complete) harbor.Restart(); else SetPlaying(true);
            }
            if(Item("Continue from checkpoint",false,File.Exists(SavePath)||File.Exists(SavePath+".previous"))) ContinueGame();
            if(Item("Settings")) page=Page.Options;
            if(Item("Keybinds")) { keybindsFromSettings=false; page=Page.Controls; }
            if(Item("Credits")) page=Page.Credits;
            if(hasPlayed && Item("Return to title")) harbor.Restart();
            if(Item("Exit game"))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            }
            GUI.Label(new Rect(left,row,width,39),menuMessage,caption);
            float side=x+486, sideWidth=Mathf.Min(350,w-side-25);
            Panel(new Rect(side,y+16,sideWidth,149));
            GUI.Label(new Rect(side+16,y+28,sideWidth-32,20),harbor.Complete?"AFTER ACTION":"CAMPAIGN OBJECTIVE",caption);
            GUI.Label(new Rect(side+16,y+55,sideWidth-32,104),harbor.Complete?$"{infected} infected   /   {xp} XP   /   {harbor.Clock}":
                active?harbor.Objective(this):"Build a horde, silence the harbor relays, and take the last ferry.",body);
            if(!hasPlayed && !harbor.Complete)
            {
                float selectorY=y+179;
                Panel(new Rect(side,selectorY,sideWidth,88));
                GUI.Label(new Rect(side+16,selectorY+9,sideWidth-32,24),"NEW GAME CHARACTER",caption);
                float buttonWidth=(sideWidth-40)/2;
                if(ActionRow(new Rect(side+16,selectorY+38,buttonWidth,33),"Female",!MaleCharacter))
                    SelectCharacter(false);
                if(ActionRow(new Rect(side+24+buttonWidth,selectorY+38,buttonWidth,33),"Male",MaleCharacter))
                    SelectCharacter(true);
                if(characterPortrait)
                    DrawCharacterPreview(new Rect(side,selectorY+96,sideWidth,166));
            }
            return;
        }
        if(page==Page.Options)
        {
            GUI.Label(new Rect(left,row,width,22),"DISPLAY",caption);
            uiSize=Slider(left,row+21,width,"UI size","uiSize",uiSize,.75f,1.4f,true);
            brightness=Slider(left,row+76,width,"Scene brightness","brightness",brightness,.18f,1,true);
            GUI.Label(new Rect(left,row+132,width,22),"CAMERA",caption);
            sensitivity=Slider(left,row+154,width,"Look sensitivity","look",sensitivity,.5f,5);
            cameraDistance=Slider(left,row+209,width,"Follow distance","camera",cameraDistance,2,7);
            if(ActionRow(new Rect(left,row+265,width,31),"Edit keybinds"))
            {
                keybindsFromSettings=true;
                page=Page.Controls;
            }
        }
        else if(page==Page.Controls)
        {
            DrawBindings(left,row,width);
        }
        else if(page==Page.Mutations)
        {
            GUI.Label(new Rect(left,row,width,28),$"Level {Level}     /     {Points} available points",caption);
            row+=40;
            if(Item($"Runner   /   Rank {runner}     +8% speed",false,Points>0))runner++;
            if(Item($"Claws   /   Rank {claws}     +7 strike damage",false,Points>0))claws++;
            if(Item($"Regrowth   /   Rank {regrowth}     +1 HP per second",false,Points>0))regrowth++;
            GUI.Label(new Rect(left,row+8,width,55),"Regrowth begins after eight seconds without damage.",body);
        }
        else if(page==Page.Map)
        {
            GUI.Label(new Rect(left,row,width,28),$"RELAYS   {harbor.Captured} / 3      THREAT   {Threat}",caption);
            harbor.DrawMap(this,new Rect(left,row+35,246,246),caption,true);
            GUI.Label(new Rect(left+258,row+35,145,125),
                $"NEXT STOP\n{harbor.ObjectiveLocation}\n\nHover over a marker to see its name.",body);
            GUI.Label(new Rect(left+258,row+164,145,110),
                "Amber  Objective\nGreen  Secured\nWhite  You\nCyan  Horde\nRed  Responder",caption);
        }
        else GUI.Label(new Rect(left,row,width,130),"Inhumanity\nGame Design class project\n\nHarbor District development team",body);
        if(ActionRow(new Rect(left,y+399,width,32),"Back"))
        {
            LeavePage();
        }
    }

    float Slider(float x,float y,float width,string name,string key,float value,float min,float max,bool percent=false)
    {
        GUI.Label(new Rect(x,y,width-80,26),name,body);
        GUI.Label(new Rect(x+width-66,y,66,26),percent ? Mathf.RoundToInt(100*value)+"%" : value.ToString("0.0"),caption);
        var rect=new Rect(x,y+30,width,20);
        float next=GUI.HorizontalSlider(rect,value,min,max,GUIStyle.none,GUIStyle.none);
        float fraction=Mathf.InverseLerp(min,max,next);
        Fill(new Rect(x,y+37,width,4),new Color(.24f,.32f,.31f));
        Fill(new Rect(x,y+37,width*fraction,4),amber);
        Fill(new Rect(x+(width-8)*fraction,y+32,8,14),paper);
        if(next!=value) PlayerPrefs.SetFloat("Harbor."+key,next);
        return next;
    }
}
