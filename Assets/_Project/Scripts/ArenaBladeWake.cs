using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Two tapered light ribbons per action. Geometry is reused, including across rapid-fire casts.</summary>
public sealed class ArenaBladeWake : MonoBehaviour
{
    public enum Shape { Right, Left, Heavy, Shot, Spiral, Ward, Halo, Dash }
    const int Segments=22, Ribbons=2;
    readonly Vector3[] verts=new Vector3[(Segments+1)*2*Ribbons];
    readonly int[] tris=new int[Segments*12*Ribbons];
    Mesh mesh;
    MeshRenderer display;
    Shape shape;
    float started, duration;
    bool active;

    public void Setup(Material ink)
    {
        var go=new GameObject("Action ribbons");
        go.transform.SetParent(transform,false);
        display=go.AddComponent<MeshRenderer>();
        display.sharedMaterial=ink;
        display.shadowCastingMode=ShadowCastingMode.Off;
        display.receiveShadows=false;
        display.forceRenderingOff=true;
        mesh=new Mesh { name="Arena wake" };
        mesh.MarkDynamic();
        int t=0;
        for(int rim=0;rim<Ribbons;rim++) for(int i=0;i<Segments;i++) {
            int a=(rim*(Segments+1)+i)*2,b=a+1,c=a+2,d=a+3;
            tris[t++]=a;tris[t++]=c;tris[t++]=b;tris[t++]=b;tris[t++]=c;tris[t++]=d;
            tris[t++]=b;tris[t++]=c;tris[t++]=a;tris[t++]=d;tris[t++]=c;tris[t++]=b;
        }
        mesh.vertices=verts;mesh.triangles=tris;
        var normals=new Vector3[verts.Length];
        for(int i=0;i<normals.Length;i++)normals[i]=Vector3.up;
        mesh.normals=normals;
        mesh.bounds=new Bounds(Vector3.up*1.1f,Vector3.one*6);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
    }
    public void Play(Shape next,float seconds)
    {
        shape=next; started=Time.time; duration=Mathf.Max(.06f,seconds);
        active=true;
    }
    public void Clear()
    {
        active=false;
        if(display)display.forceRenderingOff=true;
    }
    void LateUpdate()
    {
        if(!active)return;
        float age=(Time.time-started)/duration;
        float delay=shape==Shape.Right||shape==Shape.Left||shape==Shape.Heavy?.12f:.015f;
        float end=shape==Shape.Halo?.94f:shape==Shape.Ward?.82f:.83f;
        if(age>=end) {Clear();return;}
        if(age<delay) {display.forceRenderingOff=true;return;}
        display.forceRenderingOff=false;
        float progress=Mathf.Clamp01((age-delay)/(end-delay));
        float intensity=Mathf.Sin(Mathf.PI*progress);
        for(int rim=0;rim<Ribbons;rim++)
        {
            for(int i=0;i<=Segments;i++)
            {
                float u=(float)i/Segments;
                float point=Mathf.Clamp01(progress*1.35f-.44f*(1-u)-rim*.045f);
                float taper=Mathf.Sin(Mathf.PI*u)*intensity*(rim==0?1:.43f);
                Vector3 center,edge;
                switch(shape)
                {
                    case Shape.Shot:
                        center=new Vector3(.40f+(rim-.5f)*.067f,1.15f+(rim-.5f)*.045f,.32f+point*1.61f);
                        edge=new(.037f,.028f,0);
                        break;
                    case Shape.Dash:
                        center=new Vector3((rim==0?-.36f:.36f),.82f+.24f*u,-1.34f+point*1.47f);
                        edge=new(0,.046f,0);
                        break;
                    case Shape.Heavy:
                        float chop=Mathf.Lerp(-1.0f,1.91f,point);
                        center=new((rim-.5f)*.42f,1.25f+Mathf.Cos(chop)*.91f,.23f+Mathf.Sin(chop)*.97f);
                        edge=new(.073f,0,0);
                        break;
                    case Shape.Halo:case Shape.Spiral:case Shape.Ward:
                        float a=(point*1.21f+rim*.5f)*2*Mathf.PI;
                        float radius=shape==Shape.Halo?.68f+progress*1.03f:shape==Shape.Ward?.70f:.42f+point*.56f;
                        float y=shape==Shape.Ward?1.10f+.46f*Mathf.Sin(a):shape==Shape.Halo?.55f+progress*1.2f:.66f+point*1.08f;
                        center=new(Mathf.Sin(a)*radius,y,Mathf.Cos(a)*radius);
                        edge=new(0,shape==Shape.Halo?.094f:.045f,0);
                        break;
                    default:
                        float sign=shape==Shape.Left?-1:1;
                        float swing=Mathf.Lerp(-1.84f,1.69f,point)*sign;
                        float r=1.04f-rim*.13f;
                        center=new(Mathf.Sin(swing)*r,1.16f+(point-.5f)*.58f*sign+rim*.1f,.06f+Mathf.Cos(swing)*r);
                        edge=new(.018f,.089f,0);
                        break;
                }
                int at=(rim*(Segments+1)+i)*2;
                verts[at]=center-edge*taper;verts[at+1]=center+edge*taper;
            }
        }
        mesh.vertices=verts;
    }
    void OnDestroy(){if(mesh)Destroy(mesh);}
}
