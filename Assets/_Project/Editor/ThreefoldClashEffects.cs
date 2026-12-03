using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Scythe wakes, chipped guard sparks and furnace ash for the staged raid duel.
internal sealed class ThreefoldClashEffects : IDisposable
{
    static readonly float[] Strikes = {
        5.15f,5.62f,6.07f,6.51f,7.00f,9.88f,10.23f,10.56f,10.90f,11.26f,
        11.65f,13.88f,14.21f,14.60f,18.75f,19.20f,23.62f,23.94f,24.22f,24.55f
    };
    static readonly Color Blood = new(.21f,.011f,.038f), Carmine = new(.74f,.026f,.050f),
        Vermilion = new(1.34f,.125f,.046f), Flame = new(1.55f,.47f,.105f),
        Platinum = new(1.55f,1.47f,1.34f), Steel = new(.43f,.64f,.78f),
        Coal = new(.105f,.073f,.09f), Amber = new(1.16f,.52f,.14f);
    readonly GameObject host;
    readonly Mesh mesh;
    readonly Material ink, glow;
    readonly Light bounce;
    readonly List<Vector3> vertices = new(10000);
    readonly List<Color> colors = new(10000);
    readonly List<int> paintedIndices = new(16000), hotIndices = new(22000);
    Matrix4x4 worldToMesh;
    const float Tau = 2 * Mathf.PI;

    public ThreefoldClashEffects(Transform parent)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Cinematics/Threefold/ThreefoldFlux.shader");
        if (!shader) throw new InvalidOperationException("Missing Threefold flux shader");
        host = new GameObject("Arach · vermilion blade wakes and guard sparks") {hideFlags=HideFlags.DontSave};
        host.transform.SetParent(parent,false);
        mesh = new Mesh {name="Scythe wakes, platinum sparks, cinders",hideFlags=HideFlags.DontSave};
        mesh.MarkDynamic();
        host.AddComponent<MeshFilter>().sharedMesh = mesh;
        Material Pigment(string name, bool luminous)
        {
            var mat = new Material(shader) {name=name, hideFlags=HideFlags.DontSave, renderQueue=luminous?3031:3025};
            mat.SetFloat("_Source",(float)BlendMode.SrcAlpha);
            mat.SetFloat("_Dest",(float)(luminous?BlendMode.One:BlendMode.OneMinusSrcAlpha));
            return mat;
        }
        ink=Pigment("Lacquer red, steel and ash",false); glow=Pigment("Molten scythe edge and platinum",true);
        var renderer=host.AddComponent<MeshRenderer>(); renderer.sharedMaterials=new[]{ink,glow};
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        var lamp=new GameObject("Guard contact bounce");lamp.transform.SetParent(host.transform,false);
        bounce=lamp.AddComponent<Light>();bounce.type=LightType.Point;bounce.shadows=LightShadows.None;
    }

    public void Dispose()
    {
        Object.DestroyImmediate(mesh);Object.DestroyImmediate(ink);Object.DestroyImmediate(glow);
        Object.DestroyImmediate(host);
    }

    static float R(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    // Integer scrambling keeps the spray stable across seeks and independent exports.
    static float Noise(int i,int seed)
    {
        uint n=unchecked((uint)(i*747796405 + seed*289133645));
        n=(n^(n>>16))*2246822519u;n=(n^(n>>13))*3266489917u;
        return ((n^(n>>16))&0xffffu)/65535f;
    }
    int V(Vector3 p,Color c,float alpha)
    {
        int id=vertices.Count;c.a=Mathf.Clamp01(alpha);
        vertices.Add(worldToMesh.MultiplyPoint3x4(p));colors.Add(c);return id;
    }
    static void Tri(List<int> indices,int a,int b,int c)
    {indices.Add(a);indices.Add(b);indices.Add(c);}
    static void Quad(List<int> indices,int a,int b,int c,int d)
    {Tri(indices,a,b,c);Tri(indices,c,d,a);}

    // Lozenge-section shards remain visible edge-on as the lens passes the impact point.
    void Splinter(Vector3 p,Vector3 q,float width,Color shaft,Color edge,float opacity,bool bright)
    {
        var axis=q-p;float len=axis.magnitude;if(len<.003f||opacity<.01f)return;axis/=len;
        var side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.91f?Vector3.forward:Vector3.up).normalized*width;
        var normal=Vector3.Cross(axis,side)*.63f;var swell=Vector3.Lerp(p,q,.42f);
        int a=V(p,shaft,opacity*.50f), b=V(swell+side,shaft,opacity*.76f);
        V(swell+normal,edge,opacity);V(swell-side,edge,opacity*.82f);V(swell-normal,shaft,opacity*.6f);
        int end=V(q,edge,opacity);
        for(int i=0;i<4;i++){int j=(i+1)%4;Tri(paintedIndices,a,b+i,b+j);Tri(paintedIndices,end,b+j,b+i);}
        if(bright)
        {
            int hot=V(p,edge,opacity*.48f);V(swell+side*.55f,edge,opacity);
            V(swell-side*.46f,edge,opacity*.8f);V(q,edge,opacity*.9f);
            Tri(hotIndices,hot,hot+1,hot+2);Tri(hotIndices,hot+2,hot+1,hot+3);
        }
    }

    void Scythe(Vector3 at,Vector3 forward,Vector3 across,int sign,int id,float beat)
    {
        bool finisher=id==4||id==10||id==19;
        float radius=(finisher?5.0f:3.85f)+.55f*Noise(id,48);
        var tangent=(across*sign*(.62f+.35f*Noise(id,17))+Vector3.up*Mathf.Lerp(-1.04f,1.13f,Noise(id,41))).normalized;
        var radial=(forward+Vector3.up*(.24f+.23f*Noise(id,91))).normalized;
        tangent=Vector3.ProjectOnPlane(tangent,radial).normalized;
        var pole=Vector3.Cross(radial,tangent).normalized;
        var hub=at-radial*radius;
        float opacity=R(-.257f,-.124f,beat)*(1-R(.074f,.235f,beat));
        if(opacity<.009f)return;
        float head=beat*(beat<0?6.85f:5.7f)+.020f;
        float sweep=(finisher?1.82f:1.47f)*(.76f+.24f*R(-.18f,-.02f,beat));
        Vector3 Point(float a,float r,float lift)=>hub+(radial*Mathf.Cos(a)+tangent*Mathf.Sin(a))*r+pole*lift;
        // Layers share the cutting edge. Several broken flyaway strokes leave a clear outside silhouette.
        for(int layer=0;layer<4;layer++)
        {
            float offset=layer==0?0:.11f*layer;
            float trail=layer==0?sweep:sweep*(.67f+.045f*layer);
            float split=layer==0?1:.41f/layer;
            int previous=-1;
            for(int j=0;j<=29;j++)
            {
                float u=j/29f,a=head-offset-trail*(1-u),wave=Mathf.Sin(Mathf.PI*u);
                float tooth=.018f*Mathf.Sin(29*u+id)*Mathf.Sin(Mathf.PI*u);
                float breadth=(finisher?.615f:.44f)*Mathf.Pow(Mathf.Max(0,wave),.7f)*split;
                float outer=radius-.11f*layer;
                float bend=-.20f*layer*Mathf.Sin(u*Mathf.PI)+.09f*Mathf.Sin(3.1f*u+id)*wave;
                float alpha=opacity*(layer==0?1:.60f)*(.22f+.78f*Mathf.Pow(u,.43f));
                int k=V(Point(a,outer-breadth+tooth,bend),Blood,alpha*.63f);
                V(Point(a,outer-breadth*.70f,bend+.08f*wave),Carmine,alpha*.93f);
                V(Point(a,outer-breadth*.25f,bend+.045f*wave),Vermilion,alpha*.93f);
                V(Point(a,outer,bend),Flame,alpha*.95f);
                V(Point(a,outer-breadth*.21f,bend-.072f*wave),Carmine,alpha*.85f);
                V(Point(a,outer+.006f,bend),Flame,alpha*.78f);
                V(Point(a,outer-Mathf.Max(.007f,breadth*.105f),bend+.025f*wave),Vermilion,alpha*.90f);
                if(previous>=0)
                {
                    for(int s=0;s<4;s++)Quad(paintedIndices,previous+s,previous+s+1,k+s+1,k+s);
                    Quad(paintedIndices,previous+4,previous,k,k+4);
                    Quad(hotIndices,previous+5,previous+6,k+6,k+5);
                }
                previous=k;
            }
        }
    }

    void Guard(Vector3 at,Vector3 forward,Vector3 across,int id,int hand,float age,float strength)
    {
        if(age<-.016f||age>.59f||strength<.01f)return;
        bool heavy=id==4||id==10||id==13||id==19;
        int count=heavy?65:38;var over=Vector3.up;
        for(int n=0;n<count;n++)
        {
            float delay=Noise(n,id+11)*.05f;
            float t=age+.018f-delay;
            if(t<0)continue;
            float ttl=.17f+.32f*Noise(n,id+36);
            if(t>ttl)continue;
            int fan=n%4;float a=Noise(n,id+62)*Tau;
            var fanAxis=fan==0?over+across*.5f*hand:fan==1?-across*hand+over*.33f:
                fan==2?forward*.8f+across*.5f*hand+over*.28f:across*hand+over*.23f;
            var dir=(fanAxis+new Vector3(Mathf.Cos(a),Mathf.Sin(a),Mathf.Sin(a*1.7f))*
                (.20f+.47f*Noise(n,id+83))).normalized;
            float speed=(heavy?12.5f:9.7f)*( .30f+.95f*Noise(n,id+37));
            Vector3 Fly(float dt)=>at+dir*speed*(1-Mathf.Exp(-3.6f*dt))/3.6f-over*(3.9f*dt*dt);
            float trail=.028f+.045f*Noise(n,id+28);
            float dim=1-R(ttl*.34f,ttl,t);float alpha=strength*dim;
            Vector3 tip=Fly(t),tail=Fly(Mathf.Max(0,t-trail));
            Splinter(tail,tip+dir*.018f,(.010f+.024f*Noise(n,id+48))*dim,
                n%5==0?Steel:Amber,t<ttl*.48f?Platinum:Flame,alpha,true);
        }
        if(age<.093f&&age>=-.012f)
        {
            float light=strength*(1-R(.003f,.093f,age));
            var normal=Vector3.Cross(forward,across).normalized;
            foreach(var axis in new[]{across+over*.38f,forward+over*.48f,normal})
            {
                var stretch=axis.normalized*(.17f+.53f*light)*(heavy?1.25f:1);
                Splinter(at-stretch,at+stretch,.051f*light,Amber,Platinum,light,true);
            }
        }
        if(heavy&&age>0&&age<.41f)
        {
            float u=R(0,.41f,age), r=.12f+(id==19?4.7f:2.3f)*u;
            var y=(over+forward*.24f).normalized;
            for(int i=0;i<36;i++)
            {
                if(i%6==5)continue;
                float a=i*Tau/36f+.17f;
                Vector3 Loop(float b)=>at+(across*Mathf.Cos(b)+y*Mathf.Sin(b))*r;
                Splinter(Loop(a),Loop(a+Tau/36f),.009f+.023f*(1-u),Steel,Platinum,(1-u)*.81f*strength,true);
            }
        }
    }

    void Furnace(Vector3 origin,float t)
    {
        float heat=.3f+.36f*R(3.65f,6,t)+.34f*R(21.7f,24.5f,t);
        for(int i=0;i<106;i++)
        {
            float z=2.2f+Noise(i,31)*19,x=(Noise(i,67)-.5f)*24;
            float u=Mathf.Repeat(Noise(i,21)+t*(.12f+.19f*Noise(i,56)),1);
            float fade=R(0,.09f,u)*(1-R(.64f,1,u));
            float stream=(t*.83f+i)*(.7f+Noise(i,93)*.34f);
            Vector3 at=origin+new Vector3(x+.43f*Mathf.Sin(stream)+u*u*1.8f,
                .06f+u*(2.3f+Noise(i,82)*4.8f),z+.32f*Mathf.Cos(stream));
            var axis=new Vector3(.18f*Mathf.Sin(stream),.63f,.12f*Mathf.Cos(stream))*
                (.042f+.19f*Noise(i,76));
            bool ember=i%3!=0;
            Splinter(at-axis,at+axis,ember?.014f:.031f,Coal,ember?Flame:Steel,
                heat*fade*(ember?.69f:.36f),ember);
        }
    }

    public void Sample(float t,Vector3 origin,Vector3 contact,float beat,int side,bool active)
    {
        vertices.Clear();colors.Clear();paintedIndices.Clear();hotIndices.Clear();
        worldToMesh=host.transform.worldToLocalMatrix;
        Furnace(origin,t);
        bounce.enabled=false;
        if(active)
        {
            int id=0;
            float hitTime=t-beat;
            for(int i=1;i<Strikes.Length;i++)
                if(Mathf.Abs(hitTime-Strikes[i])<Mathf.Abs(hitTime-Strikes[id]))id=i;
            int hand=side<0?-1:1;
            var forward=Vector3.ProjectOnPlane(contact-origin,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            var across=Vector3.Cross(Vector3.up,forward);
            Scythe(contact,forward,across,hand,id,beat);
            Guard(contact,forward,across,id,hand,beat,1);
            // Successive blows overlap their cooler trailing sparks as the new blade winds up.
            if(beat<0&&id>0&&Strikes[id]-Strikes[id-1]<.56f)
                Guard(contact-across*hand*.23f,forward,across,id-1,-hand,t-Strikes[id-1],.47f);
            float flash=(1-R(.008f,.135f,Mathf.Abs(beat)))*((beat<0)?.29f:1);
            if(flash>.015f)
            {
                bounce.enabled=true;bounce.transform.position=contact+forward*.24f;
                bounce.color=Color.Lerp(new Color(1,.22f,.07f),new Color(1,.90f,.70f),flash);
                bounce.range=5.8f;bounce.intensity=flash*8.4f;
            }
        }
        mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.subMeshCount=2;
        mesh.SetTriangles(paintedIndices,0,false);mesh.SetTriangles(hotIndices,1,false);mesh.RecalculateBounds();
    }
}
