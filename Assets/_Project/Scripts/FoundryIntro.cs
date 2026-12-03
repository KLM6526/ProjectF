using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A local, skippable establishing sequence before the server starts a round.
// The three camera shots are baked animation assets, editable in Unity's Animation window.
public sealed class FoundryIntro : MonoBehaviour
{
    public AnimationClip[] shots;
    public AudioClip overture;
    public Font titleFont;
    public const float Duration=7.4f;
    public static bool IsPlaying => active && active.playing;
    public static int CurrentShot => IsPlaying ? active.shot : -1;
    static FoundryIntro active;
    bool playing, brainWasEnabled, preview;
#if UNITY_EDITOR
    public bool EditorSampling { get; set; }
    public void SampleForExport(float seconds)
    {
        clock=Mathf.Clamp(seconds,0,Duration);
        Evaluate();
    }
#endif
    float clock, oldFov;
    int shot;
    Action after;
    TempestWarden boss;
    Camera lens;
    CinemachineBrain brain;
    Vector3 oldPosition, carriagePosition;
    Quaternion oldRotation, carriageRotation, rotorRotation;
    GameObject rig, frame;
    Image fade;
    Text title, caption;
    AudioSource score;

    void Awake() => active=this;
    public static bool TryPlay(Action whenFinished) => active && active.StartSequence(whenFinished);
    public static void Skip() { if(IsPlaying) active.Finish(true); }

    bool StartSequence(Action whenFinished)
    {
        if(playing || !GuardianArenaMap.IsTempest || shots==null || shots.Length!=3 ||
            !RunManager.Instance || RunManager.Instance.Phase!=RunPhase.Lobby ||
            !GuardianMatch.Instance || GuardianMatch.Instance.Active || !TempestWarden.Instance || !Camera.main) return false;
        after=whenFinished;
        boss=TempestWarden.Instance;
        lens=Camera.main;
        brain=lens.GetComponent<CinemachineBrain>();
        brainWasEnabled=brain && brain.enabled;
        if(brain) brain.enabled=false;
        oldPosition=lens.transform.position; oldRotation=lens.transform.rotation; oldFov=lens.fieldOfView;
        carriagePosition=boss.carriage.localPosition; carriageRotation=boss.carriage.localRotation;
        rotorRotation=boss.rotor.localRotation;
        preview=!boss.model.gameObject.activeSelf;
        boss.model.gameObject.SetActive(true);
        rig=new GameObject("Cinematic camera rail");
        CreateFrame();
        score=gameObject.AddComponent<AudioSource>();
        score.playOnAwake=false; score.spatialBlend=0; score.clip=overture;
        score.volume=.82f*GuardianSoundscape.MusicGain;
        if(overture) score.Play();
        playing=true; clock=0; shot=-1;
        Evaluate();
        Debug.Log("[CINEMA QA] foundry sequence started in lobby");
        return true;
    }

    void LateUpdate()
    {
        if(!playing) return;
        if(!lens || !boss || !RunManager.Instance || RunManager.Instance.Phase!=RunPhase.Lobby) { Finish(false);return; }
#if UNITY_EDITOR
        if(EditorSampling) return;
#endif
        var keyboard=Keyboard.current; var pad=Gamepad.current;
        if(clock>.18f && ((keyboard!=null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame ||
            keyboard.enterKey.wasPressedThisFrame)) || (pad!=null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame))))
        {Finish(true);return;}
        clock+=Time.unscaledDeltaTime;
        if(clock>=Duration) {Finish(true);return;}
        Evaluate();
    }

    void Evaluate()
    {
        int next=clock<2.45f?0:clock<4.5f?1:2;
        float start=next==0?0:next==1?2.45f:4.5f;
        float duration=next==0?2.45f:next==1?2.05f:2.9f;
        if(shot!=next)
        {
            shot=next;
            title.text=next==0?"폭풍 주조소":next==1?"동쪽 제단":"뇌전의 아라크";
            caption.text=next==0?"기류를 타고 세 거점을 잇는 전장":next==1?"잠들어 있던 주조로가 깨어난다":"앞다리의 코일을 깨뜨리면 핵이 내려온다";
        }
        float u=Mathf.Clamp01((clock-start)/duration);
        shots[shot].SampleAnimation(rig,u*shots[shot].length);
        lens.transform.SetPositionAndRotation(rig.transform.position,rig.transform.rotation);
        lens.fieldOfView=shot==0?58:shot==1?48:Mathf.Lerp(48,53,u);
        float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.45f,5.65f,clock));
        float lift=Mathf.Lerp(.2f,TempestWarden.RaisedHeight,rise);
        boss.carriage.localPosition=Vector3.up*lift;
        boss.carriage.localRotation=Quaternion.Euler(-3.5f*Mathf.Sin(rise*Mathf.PI),0,0);
        boss.rotor.localRotation=rotorRotation*Quaternion.Euler(0,clock*clock*4,0);
        for(int i=0;i<boss.struts.Length;i++) boss.struts[i].Pose(lift,.22f*Mathf.Sin(rise*Mathf.PI),i);
        float opacity=Mathf.Max(1-Mathf.Clamp01(clock/.24f),Mathf.Clamp01((clock-(Duration-.28f))/.28f));
        fade.color=new Color(0,0,0,opacity);
    }

    void CreateFrame()
    {
        frame=new GameObject("출전 시네마틱",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=frame.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=99;
        var scale=frame.GetComponent<CanvasScaler>(); scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution=new Vector2(1280,720); scale.matchWidthOrHeight=.5f;
        RectTransform Rect(string name,Vector2 min,Vector2 max,Vector2 offsetMin,Vector2 offsetMax)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(frame.transform,false);rt.anchorMin=min;rt.anchorMax=max;
            rt.offsetMin=offsetMin;rt.offsetMax=offsetMax;
            return rt;
        }
        Image Tint(RectTransform rect,Color c)
        {var im=rect.gameObject.AddComponent<Image>(); im.color=c; im.raycastTarget=false;return im;}
        Text Words(RectTransform rect,int size,Color c,string value)
        {
            var t=rect.gameObject.AddComponent<Text>(); t.font=titleFont; t.fontSize=size; t.color=c;
            t.text=value; t.alignment=TextAnchor.MiddleLeft; t.raycastTarget=false;
            return t;
        }
        Tint(Rect("Top",new Vector2(0,1),Vector2.one,new Vector2(0,-46),Vector2.zero),Color.black);
        Tint(Rect("Caption band",Vector2.zero,new Vector2(1,0),Vector2.zero,new Vector2(0,78)),new Color(.022f,.036f,.05f,.96f));
        title=Words(Rect("Location",Vector2.zero,Vector2.zero,new Vector2(32,38),new Vector2(545,74)),30,Color.white,"");
        caption=Words(Rect("Caption",Vector2.zero,Vector2.zero,new Vector2(33,7),new Vector2(780,39)),19,new Color(.67f,.9f,.90f),"");
        var skip=Rect("Skip",new Vector2(1,0),new Vector2(1,0),new Vector2(-211,18),new Vector2(-26,60));
        var bg=Tint(skip,new Color(.13f,.21f,.25f));bg.raycastTarget=true;
        var button=skip.gameObject.AddComponent<Button>(); button.targetGraphic=bg;button.onClick.AddListener(Skip);
        var hint=Words(Rect("Skip label",new Vector2(1,0),new Vector2(1,0),new Vector2(-206,18),new Vector2(-31,60)),17,Color.white,"건너뛰기  ·  Space");
        hint.alignment=TextAnchor.MiddleCenter;
        fade=Tint(Rect("Dissolve",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero),Color.black);
    }

    void Finish(bool advance)
    {
        if(!playing) return;
        playing=false;
        if(score) {score.Stop();Destroy(score);}
        if(boss)
        {
            boss.carriage.localPosition=carriagePosition; boss.carriage.localRotation=carriageRotation;
            boss.rotor.localRotation=rotorRotation;
            foreach(var leg in boss.struts) leg.Pose(carriagePosition.y,0,0);
            if(preview) boss.model.gameObject.SetActive(false);
        }
        if(lens) {lens.transform.SetPositionAndRotation(oldPosition,oldRotation);lens.fieldOfView=oldFov;}
        if(brain) brain.enabled=brainWasEnabled;
        if(frame) Destroy(frame);
        if(rig) Destroy(rig);
        var continuation=after;after=null;
        Debug.Log($"[CINEMA QA] finished after {clock:F2}s, enter match={advance}");
        if(advance) continuation?.Invoke();
    }

    void OnDisable() { if(playing) Finish(false); }
    void OnDestroy() { if(active==this) active=null; }
}
