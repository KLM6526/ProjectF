using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The broad flare marks the muzzle in the chase camera. The bolt carries a narrow
// luminous tip down its trail, while the rifle leaves a short amber streak.
public sealed class RangedShotFx : MonoBehaviour
{
    static readonly RangedShotFx[] pool = new RangedShotFx[40];
    static int cursor;
    static Material ink;
    static Mesh star, bolt;
    static readonly Color Amber = new(1f,.57f,.19f);
    static readonly Color AmberCore = new(1f,.95f,.69f);
    static readonly Color Frost = new(.32f,.83f,1f);
    static readonly Color FrostCore = new(.82f,1f,1f);

    LineRenderer trail;
    Transform accent;
    MeshFilter accentShape;
    Vector3 start, end;
    float birth, duration;
    bool isBolt;
    int bornFrame;

    public static void Play(Vector3 from, Vector3 to, bool crossbow)
    {
        Vector3 travel=to-from;
        if (travel.sqrMagnitude < .0001f) return;
        var fx=pool[cursor];
        if (!fx) pool[cursor]=fx=new GameObject("Weapon discharge").AddComponent<RangedShotFx>();
        cursor=(cursor+1)%pool.Length;
        fx.start=from;
        fx.end=to;
        fx.isBolt=crossbow;
        fx.transform.SetPositionAndRotation(from,Quaternion.LookRotation(travel));
        fx.duration=crossbow ? Mathf.Clamp(travel.magnitude/250f,.075f,.20f) : .11f;
        fx.birth=Time.time;
        fx.bornFrame=Time.frameCount;
        fx.accentShape.sharedMesh=crossbow ? bolt : star;
        fx.trail.startWidth=crossbow ? .045f : .07f;
        fx.trail.endWidth=crossbow ? .075f : .028f;
        fx.gameObject.SetActive(true);
        fx.Paint(0f);
    }

    void Awake()
    {
        if (!ink)
        {
            var template=Fx.TracerMaterial;
            ink=template ? new Material(template) : new Material(Shader.Find("Sprites/Default"));
            ink.name="Weapon light";
            ink.mainTexture=Texture2D.whiteTexture;
            ink.color=Color.white;
        }
        if (!star) star=BuildAccent(false);
        if (!bolt) bolt=BuildAccent(true);
        trail=gameObject.AddComponent<LineRenderer>();
        trail.sharedMaterial=ink;
        trail.useWorldSpace=true;
        trail.positionCount=2;
        trail.shadowCastingMode=ShadowCastingMode.Off;
        trail.receiveShadows=false;
        accent=new GameObject("Light at muzzle or bolt tip").transform;
        accent.SetParent(transform,false);
        accentShape=accent.gameObject.AddComponent<MeshFilter>();
        var visual=accent.gameObject.AddComponent<MeshRenderer>();
        visual.sharedMaterial=ink;
        visual.shadowCastingMode=ShadowCastingMode.Off;
        visual.receiveShadows=false;
    }

    static Mesh BuildAccent(bool crossbow)
    {
        var vertices=new List<Vector3>(); var colors=new List<Color>(); var indices=new List<int>();
        Color tip=crossbow?FrostCore:AmberCore, edge=crossbow?Frost:Amber;
        // Faceted brush strokes fan from a shared white-hot centre, visible from either side.
        int petals=crossbow?4:7;
        for(int i=0;i<petals;i++)
        {
            float angle=i*2f*Mathf.PI/petals;
            Vector3 radial=new(Mathf.Cos(angle),Mathf.Sin(angle),0);
            Vector3 across=new(-radial.y,radial.x,0);
            float width=crossbow?.032f:.068f;
            float length=crossbow?.34f:(i%2==0?.53f:.28f);
            var basePoint=Vector3.forward*.025f;
            var middle=radial*(crossbow?.047f:.12f)+Vector3.forward*.115f;
            var peak=Vector3.forward*length+radial*(crossbow?0f:(i%2==0?.17f:.25f));
            int a=vertices.Count;
            vertices.Add(basePoint);vertices.Add(middle+across*width);vertices.Add(peak);vertices.Add(middle-across*width);
            colors.Add(tip);colors.Add(edge);colors.Add(tip);colors.Add(edge);
            indices.AddRange(new[]{a,a+1,a+2,a,a+2,a+3,a+2,a+1,a,a+3,a+2,a});
        }
        var mesh=new Mesh{name=crossbow?"Moonlit bolt":"Sunfire muzzle petals"};
        mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
        return mesh;
    }

    void Update()
    {
        float t=(Time.time-birth)/duration;
        if(t>=1f && Time.frameCount>bornFrame+1) { gameObject.SetActive(false); return; }
        Paint(Mathf.Clamp01(t));
    }

    void Paint(float t)
    {
        float travel=isBolt?Mathf.Lerp(.025f,1f,t):Mathf.Min(1f,.40f+t*3.5f);
        float tail=isBolt?Mathf.Max(0,travel-.25f):Mathf.Clamp01(t*1.15f);
        Vector3 head=Vector3.Lerp(start,end,travel);
        trail.SetPosition(0,Vector3.Lerp(start,end,Mathf.Min(travel,tail)));
        trail.SetPosition(1,head);
        Color c=isBolt?Frost:Amber; c.a=(1f-t)*.65f;
        Color core=isBolt?FrostCore:AmberCore; core.a=(1f-t);
        trail.startColor=c; trail.endColor=core;
        accent.position=isBolt?head:start;
        float size=isBolt?1f-.45f*t:Mathf.Max(0,1f-t*1.6f);
        accent.localScale=Vector3.one*size;
    }
}
