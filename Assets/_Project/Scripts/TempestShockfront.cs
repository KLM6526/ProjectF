using UnityEngine;
using UnityEngine.Rendering;

// A tracked, non-damaging pressure front for the furnace lifting off, crashing down and venting.
public sealed class TempestShockfront : MonoBehaviour
{
    static Mesh _ring;
    float _start, _radius, _duration;
    public static void Burst(Transform altar,Vector3 position,float radius,float duration,Material material)
    {
        if (!material) return;
        var go = new GameObject("아라크 · 충격파");
        go.transform.SetParent(altar,true);
        go.transform.position=position+Vector3.up*.17f;
        if (!_ring) _ring=MakeBand();
        go.AddComponent<MeshFilter>().sharedMesh=_ring;
        var rend=go.AddComponent<MeshRenderer>();
        rend.sharedMaterial=material;
        rend.shadowCastingMode=ShadowCastingMode.Off; rend.receiveShadows=false;
        var pulse=go.AddComponent<TempestShockfront>();
        pulse._start=Time.time; pulse._duration=duration; pulse._radius=radius;
        go.transform.localScale=Vector3.one*.1f;
    }
    void Update()
    {
        float t=(Time.time-_start)/_duration;
        if(t>=1){Destroy(gameObject);return;}
        float size=Mathf.Lerp(.15f,_radius,1-(1-t)*(1-t));
        transform.localScale=new Vector3(size,Mathf.Sin(Mathf.PI*t)*1.1f,size);
    }
    static Mesh MakeBand()
    {
        const int sides=72;
        var points=new Vector3[sides*4];
        var indices=new int[sides*6];
        for(int i=0;i<sides;i++)
        {
            float a=i*Mathf.PI*2/sides,b=(i+.88f)*Mathf.PI*2/sides;
            var x=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));var z=new Vector3(Mathf.Sin(b),0,Mathf.Cos(b));
            int n=i*4,m=i*6;
            points[n]=x*.95f+Vector3.up*.33f;points[n+1]=x;points[n+2]=z;points[n+3]=z*.95f+Vector3.up*.33f;
            indices[m]=n;indices[m+1]=n+1;indices[m+2]=n+2;indices[m+3]=n;indices[m+4]=n+2;indices[m+5]=n+3;
        }
        var mesh=new Mesh{name="Segmented plasma pressure front",vertices=points,triangles=indices};
        mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
}
