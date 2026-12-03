using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The lobby inspects a copy of the live player's visual hierarchy in its own offscreen studio.
public sealed class GuardianHeroInspection : MonoBehaviour
{
    const int StudioLayer = 30;
    const float FrameWidth = 1280, FrameHeight = 644;
    static readonly Color Ink = new(.055f,.095f,.13f), Edge = new(.13f,.23f,.27f);
    static readonly Color Accent = new(.35f,.85f,.79f), Paper = new(.87f,.93f,.92f);
    GuardianFrontEnd front;
    Font font;
    RectTransform panel;
    Button opener,modelTab,artTab,left,right,back;
    Text nameplate,hint;
    GameObject studio;
    Camera lens;
    RawImage surface;
    RenderTexture target;
    KitDef kit;
    float yaw;

    public bool IsOpen => panel && panel.gameObject.activeSelf;
    public bool ShowingArt => IsOpen && kit && kit.turnaround && surface.texture == kit.turnaround;
    public SkinnedMeshRenderer Figure { get; private set; }

    public void Install(GuardianFrontEnd menu)
    {
        front=menu;
        font=front.heroTitle.font;
        opener=ActionButton(front.lobbyGroup.transform,"Inspect hero","영웅 살펴보기",-550,-213,220,44,21,Open);
        opener.interactable=false;
    }

    void Update()
    {
        if(!opener || !front.lobbyGroup.isActiveAndEnabled) return;
        var player=PlayerHealth.Local;
        opener.interactable=player && player.TryGetComponent<ArenaFighterVisual>(out var art) && art.ReadyForInspection;
    }

    void Open()
    {
        if(IsOpen || !front.lobbyGroup.isActiveAndEnabled || front.BuildOpen || FoundryIntro.IsPlaying) return;
        var player=PlayerHealth.Local;
        if(!player || !player.TryGetComponent<PlayerSkills>(out var hero) || !hero.Kit ||
            !player.TryGetComponent<ArenaFighterVisual>(out var appearance) || !appearance.ReadyForInspection) return;
        if(!panel) BuildPanel();
        kit=hero.Kit;
        string role=kit.role==Role.Dealer?"딜러":kit.role==Role.Tank?"탱커":"지원";
        nameplate.text=kit.characterName+"   /   "+role;
        studio=new GameObject("Hero inspection studio");
        studio.transform.position=new Vector3(0,-640,0);
        Figure=appearance.CreateInspectionFigure(studio.transform);
        foreach(var part in Figure.GetComponentsInChildren<Transform>(true)) part.gameObject.layer=StudioLayer;
        Vector3 center=Figure.sharedMesh.bounds.center;
        var extent=Figure.sharedMesh.bounds.extents;
        lens=new GameObject("Turntable camera").AddComponent<Camera>();
        lens.transform.SetParent(studio.transform,false);
        lens.cullingMask=1 << StudioLayer;
        lens.clearFlags=CameraClearFlags.SolidColor;
        lens.backgroundColor=new Color(.085f,.145f,.175f);
        lens.orthographic=true;
        lens.orthographicSize=1.15f*Mathf.Max(extent.y+.035f,new Vector2(extent.x,extent.z).magnitude*FrameHeight/FrameWidth);
        lens.nearClipPlane=.1f; lens.farClipPlane=12f;
        lens.allowHDR=false;
        lens.allowMSAA=false;
        lens.depth=-50;
        float scale=GetComponentInParent<Canvas>().scaleFactor;
        int heightLimit=Mathf.Min(2048,Mathf.FloorToInt(SystemInfo.maxTextureSize*FrameHeight/FrameWidth));
        int height=Mathf.Clamp(Mathf.CeilToInt(FrameHeight*scale),Mathf.Min(384,heightLimit),heightLimit);
        target=new RenderTexture(Mathf.RoundToInt(height*FrameWidth/FrameHeight),height,24,RenderTextureFormat.ARGB32)
            { name="Lobby hero turntable",filterMode=FilterMode.Bilinear };
        target.Create();
        lens.targetTexture=target;
        lens.transform.localPosition=new Vector3(0,center.y+.32f,4.7f);
        lens.transform.LookAt(studio.transform.position+new Vector3(0,center.y,0));
        Lamp("Softbox", new Vector3(-1.6f,2.5f,2.45f),new Color(1f,.87f,.71f),13);
        Lamp("Cool rim", new Vector3(1.6f,2.2f,-1.9f),new Color(.54f,.82f,1f),15);
        yaw=-18f;
        Figure.transform.localRotation=Quaternion.Euler(0,yaw,0);
        panel.gameObject.SetActive(true);
        front.lobbyGroup.interactable=front.lobbyGroup.blocksRaycasts=false;
        SetSheet(false);
        if(EventSystem.current) EventSystem.current.SetSelectedGameObject(back.gameObject);
    }

    void Lamp(string id,Vector3 offset,Color color,float power)
    {
        var light=new GameObject(id).AddComponent<Light>();
        light.transform.SetParent(studio.transform,false);
        light.transform.localPosition=offset;
        light.type=LightType.Point;
        light.renderMode=LightRenderMode.ForcePixel;
        light.cullingMask=1<<StudioLayer;
        light.color=color; light.intensity=power; light.range=5f;
    }

    void BuildPanel()
    {
        panel=Box(front.transform,"Hero inspection",0,0,0,0);
        panel.anchorMin=Vector2.zero;panel.anchorMax=Vector2.one;
        panel.offsetMin=panel.offsetMax=Vector2.zero;
        panel.gameObject.SetActive(false);
        panel.gameObject.AddComponent<Image>().color=new Color(.013f,.026f,.042f,.94f);
        var settings=front.transform.Find("Controls");
        if(settings) panel.SetSiblingIndex(settings.GetSiblingIndex());
        var paper=Box(panel,"Fitting room",0,0,1370,868);
        paper.gameObject.AddComponent<Image>().color=Ink;
        nameplate=Label(paper,"Selected hero","", -378,365,520,66,43,TextAnchor.MiddleLeft);
        modelTab=ActionButton(paper,"Model","전투 모델",333,367,179,54,24,()=>SetSheet(false));
        artTab=ActionButton(paper,"Art","원화",536,367,175,54,24,()=>SetSheet(true));
        var frame=Box(paper,"Stage",0,4,FrameWidth,FrameHeight);
        frame.gameObject.AddComponent<Image>().color=new Color(.085f,.145f,.175f);
        surface=Box(frame,"View",0,0,FrameWidth,FrameHeight).gameObject.AddComponent<RawImage>();
        var drag=surface.gameObject.AddComponent<EventTrigger>();
        var turn=new EventTrigger.Entry{eventID=EventTriggerType.Drag};
        turn.callback.AddListener(e=>
        {
            if(e is PointerEventData pointer && pointer.button==PointerEventData.InputButton.Left)
                Rotate(-pointer.delta.x*.35f/Mathf.Max(.1f,GetComponentInParent<Canvas>().scaleFactor));
        });
        drag.triggers.Add(turn);
        left=ActionButton(paper,"Turn left","왼쪽 회전",-548,-370,179,54,22,()=>Rotate(-30));
        right=ActionButton(paper,"Turn right","오른쪽 회전",-354,-370,179,54,22,()=>Rotate(30));
        hint=Label(paper,"Pointer hint","드래그하여 회전",-85,-370,304,50,21,TextAnchor.MiddleLeft);
        hint.color=new Color(.69f,.78f,.79f);
        back=ActionButton(paper,"Back","영웅 선택으로",518,-371,240,62,25,Close);
    }

    void SetSheet(bool reference)
    {
        reference=reference && kit.turnaround;
        surface.texture=reference ? (Texture)kit.turnaround : target;
        float ratio=(float)surface.texture.width/surface.texture.height;
        float width=Mathf.Min(FrameWidth,FrameHeight*ratio);
        surface.rectTransform.sizeDelta=new Vector2(width,width/ratio);
        lens.enabled=!reference;
        modelTab.interactable=reference;
        artTab.interactable=!reference && kit.turnaround;
        modelTab.image.color=reference?Edge:Accent;
        artTab.image.color=reference?Accent:Edge;
        modelTab.GetComponentInChildren<Text>().color=reference?Paper:Ink;
        artTab.GetComponentInChildren<Text>().color=reference?Ink:Paper;
        left.gameObject.SetActive(!reference);
        right.gameObject.SetActive(!reference);
        hint.gameObject.SetActive(!reference);
    }

    void Rotate(float degrees)
    {
        if(!IsOpen || ShowingArt || !Figure)return;
        yaw=Mathf.Repeat(yaw+degrees,360);
        Figure.transform.localRotation=Quaternion.Euler(0,yaw,0);
    }

    public void Close()
    {
        if(!IsOpen)return;
        panel.gameObject.SetActive(false);
        RemoveStudio();
        if(front && front.lobbyGroup.isActiveAndEnabled && !KeyBindingsMenu.IsOpen && !FoundryIntro.IsPlaying)
        {
            front.lobbyGroup.interactable=front.lobbyGroup.blocksRaycasts=true;
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(opener.gameObject);
        }
    }

    void RemoveStudio()
    {
        if(surface)surface.texture=null;
        if(lens){lens.enabled=false;lens.targetTexture=null;}
        if(studio){studio.SetActive(false);Destroy(studio);}
        if(target){target.Release();Destroy(target);}
        Figure=null; studio=null; target=null; lens=null; kit=null;
    }

    void OnDestroy() => RemoveStudio();

    static RectTransform Box(Transform parent,string id,float x,float y,float width,float height)
    {
        var rect=new GameObject(id,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.sizeDelta=new Vector2(width,height);
        rect.anchoredPosition=new Vector2(x,y);
        return rect;
    }

    Text Label(Transform parent,string id,string text,float x,float y,float width,float height,int size,TextAnchor anchor)
    {
        var label=Box(parent,id,x,y,width,height).gameObject.AddComponent<Text>();
        label.font=font;label.fontSize=size;label.text=text;label.alignment=anchor;
        label.color=Paper;label.raycastTarget=false;
        return label;
    }

    Button ActionButton(Transform parent,string id,string text,float x,float y,float width,float height,int size,UnityEngine.Events.UnityAction action)
    {
        var rect=Box(parent,id,x,y,width,height);
        var image=rect.gameObject.AddComponent<Image>();
        image.color=Edge;
        var button=rect.gameObject.AddComponent<Button>();
        button.targetGraphic=image;
        var colors=button.colors;
        colors.disabledColor=Color.white;
        colors.highlightedColor=new Color(.81f,1f,.97f);
        colors.pressedColor=new Color(.56f,.8f,.79f);
        button.colors=colors;
        Label(rect,"Text",text,0,0,width-8,height-2,size,TextAnchor.MiddleCenter);
        button.onClick.AddListener(action);
        return button;
    }
}
