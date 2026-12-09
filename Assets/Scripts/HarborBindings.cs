using UnityEngine;

public partial class InhumanityGame
{
    public const int MeleeAction = 7;
    public const int InfectAction = 8;
    public const int InteractAction = 9;
    public const int DressingAction = 10;
    public const int MapAction = 11;

    static readonly string[] bindingNames = {
        "Swarm","Follow / regroup","Stay","Defend","Order horde attack","Sprint","Jump","Attack (melee)","Infect",
        "Interact / use","Use dressing","District map","Move forward","Move backward","Move left","Move right","Mutations"
    };
    static readonly KeyCode[] defaults = {
        KeyCode.J,KeyCode.R,KeyCode.K,KeyCode.L,KeyCode.F,KeyCode.LeftShift,KeyCode.Space,KeyCode.Mouse0,KeyCode.Mouse1,
        KeyCode.E,KeyCode.Alpha1,KeyCode.Tab,KeyCode.W,KeyCode.S,KeyCode.A,KeyCode.D,KeyCode.M
    };
    readonly KeyCode[] bindings = new KeyCode[defaults.Length];
    int captureBinding = -1;
    Vector2 bindingScroll;
    void ReadBindings()
    {
        for (int i=0;i<bindings.Length;i++) bindings[i]=(KeyCode)PlayerPrefs.GetInt("Harbor.binding."+i,(int)defaults[i]);
    }

    public bool Pressed(int action) => Input.GetKeyDown(bindings[action]);
    public bool Held(int action) => Input.GetKey(bindings[action]);
    public int Axis(int positive,int negative) => (Held(positive)?1:0)-(Held(negative)?1:0);

    public string KeyLabel(int action) => DisplayKey(bindings[action]);

    public string InteractionLabel(string action) => $"[{KeyLabel(InteractAction)}] {action}";

    static string DisplayKey(KeyCode key)
    {
        int number = (int)key - (int)KeyCode.Alpha0;
        if (number >= 0 && number <= 9) return number.ToString();
        switch(key)
        {
            case KeyCode.Mouse0: return "Left mouse";
            case KeyCode.Mouse1: return "Right mouse";
            case KeyCode.Mouse2: return "Middle mouse";
            case KeyCode.LeftShift: return "Left Shift";
            default: return key.ToString();
        }
    }

    void DrawBindings(float x,float y,float width)
    {
        var input=Event.current;
        var mouseTarget=new Rect(x+width-140,y,140,24);
        bool captureMouse=input.type==EventType.MouseDown && mouseTarget.Contains(input.mousePosition);
        if(captureBinding>=0 && (input.type==EventType.KeyDown || captureMouse))
        {
            KeyCode key=input.isMouse ? (KeyCode)((int)KeyCode.Mouse0+input.button) : input.keyCode;
            if(key!=KeyCode.Escape && key!=KeyCode.Return && key!=KeyCode.None)
            {
                int existing=System.Array.IndexOf(bindings,key);
                if(existing>=0 && existing!=captureBinding)
                {
                    bindings[existing]=bindings[captureBinding];
                    PlayerPrefs.SetInt("Harbor.binding."+existing,(int)bindings[existing]);
                }
                bindings[captureBinding]=key;
                PlayerPrefs.SetInt("Harbor.binding."+captureBinding,(int)key);
                PlayerPrefs.Save();
                captureBinding=-1;
            }
            else if(key==KeyCode.Escape) captureBinding=-1;
            input.Use();
        }
        GUI.Label(new Rect(x,y,captureBinding>=0?width-144:width,24),captureBinding>=0?"Press a key. Esc cancels.":"Select a key to change it.",caption);
        if(captureBinding>=0)
        {
            Fill(mouseTarget,new Color(.21f,.27f,.26f));
            GUI.Label(mouseTarget,"Click to bind mouse",caption);
        }
        bindingScroll=GUI.BeginScrollView(new Rect(x,y+27,width,248),bindingScroll,new Rect(0,0,width-22,bindings.Length*36));
        for(int i=0;i<bindings.Length;i++)
        {
            GUI.Label(new Rect(4,i*36,204,32),bindingNames[i],body);
            if(ActionRow(new Rect(210,i*36,width-236,31),captureBinding==i?"Press a key":KeyLabel(i),captureBinding==i))
                captureBinding=i;
        }
        GUI.EndScrollView();
    }
}
