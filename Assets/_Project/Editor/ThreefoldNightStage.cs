using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Temporary, world-space scenery built around the raid choreography.</summary>
internal sealed class ThreefoldNightStage : IDisposable
{
    const string Art = "Assets/_Project/Art/Cinematics/Threefold/";
    readonly List<Renderer> hidden = new();
    readonly List<Terrain> hiddenTerrain = new();
    readonly List<Object> resources = new();
    readonly Vector3 origin;
    readonly GameObject set;
    readonly Material basalt;
    readonly System.Random noise = new(317065);

    public ThreefoldNightStage(Transform stage, Transform boss, Vector3 origin)
    {
        this.origin=origin;
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Art+"ThreefoldNightStage.shader");
        var panorama=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Midnight Foundry.png");
        if (!shader || !panorama)
            throw new FileNotFoundException("Missing the Midnight Foundry panorama or its stage shader in "+Art);
        set=new GameObject("Midnight Foundry • film set") { hideFlags=HideFlags.DontSave };
        set.transform.SetParent(stage,false);
        set.transform.position=origin;
        try
        {
            foreach (var item in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (!item.enabled || item.gameObject.scene!=stage.gameObject.scene ||
                    item.transform.IsChildOf(stage) || item.transform.IsChildOf(boss)) continue;
                hidden.Add(item);
                item.enabled=false;
            }
            foreach (var terrain in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                if (!terrain.enabled || terrain.gameObject.scene!=stage.gameObject.scene ||
                    terrain.transform.IsChildOf(stage) || terrain.transform.IsChildOf(boss)) continue;
                hiddenTerrain.Add(terrain);
                terrain.enabled=false;
            }
            Material Surface(string name,int mode)
            {
                var m=new Material(shader) { name=name, hideFlags=HideFlags.DontSave };
                m.SetFloat("_Mode",mode); m.SetVector("_Origin",origin);
                resources.Add(m);
                return m;
            }
            basalt=Surface("Blue basalt and kiln soot",0);
            var iron=Surface("Burnished midnight iron",1);
            var fire=Surface("Exposed copper fire",2);
            var horizon=Surface("Midnight Foundry • panoramic painting",3);
            horizon.SetTexture("_Backdrop",panorama);
            var masonry=new Geometry(); var metal=new Geometry(); var embers=new Geometry();
            Deck(masonry);
            HotJoints(metal,embers);
            Gallery(masonry,metal,embers);
            Mount(masonry,basalt,"Fractured basalt slabs");
            Mount(metal,iron,"Brass gallery and casting rails");
            Mount(embers,fire,"Furnace joints and lamps");
            Mount(Horizon(),horizon,"Painted skyline");
            Point("Copper rim on the carapace",new Vector3(-5,5,-4),new Color(1f,.39f,.18f),6.2f,18);
            Point("Indigo bounce from the gallery",new Vector3(9,4,7),new Color(.36f,.55f,1f),4.0f,16);
            Contact(origin+Vector3.down*1000,origin+Vector3.down*1000,origin+Vector3.down*1000);
        }
        catch { Dispose(); throw; }
    }

    public void Contact(Vector3 wolf,Vector3 fox,Vector3 owl)
    {
        basalt.SetVector("_Wolf",wolf);
        basalt.SetVector("_Fox",fox);
        basalt.SetVector("_Owl",owl);
    }

    public void Dispose()
    {
        foreach (var item in hidden) if (item) item.enabled=true;
        foreach (var terrain in hiddenTerrain) if (terrain) terrain.enabled=true;
        hidden.Clear(); hiddenTerrain.Clear();
        if (set) Object.DestroyImmediate(set);
        foreach (var item in resources) if (item) Object.DestroyImmediate(item);
        resources.Clear();
    }

    float Between(float low,float high) => Mathf.Lerp(low,high,(float)noise.NextDouble());
    static Color RGB(int r,int g,int b) => new Color32((byte)r,(byte)g,(byte)b,255);
    static Vector3 V(float x,float y,float z) => new(x,y,z);

    void Mount(Geometry g,Material material,string name)
    {
        var mesh=g.Build(name);
        resources.Add(mesh);
        var piece=new GameObject(name) { hideFlags=HideFlags.DontSave };
        piece.transform.SetParent(set.transform,false);
        piece.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=piece.AddComponent<MeshRenderer>();
        r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.receiveShadows=material==basalt;
        r.allowOcclusionWhenDynamic=false;
    }

    void Point(string name,Vector3 local,Color color,float intensity,float range)
    {
        var holder=new GameObject(name) { hideFlags=HideFlags.DontSave };
        holder.transform.SetParent(set.transform,false);
        holder.transform.localPosition=local;
        var l=holder.AddComponent<Light>();
        l.type=LightType.Point; l.color=color; l.range=range; l.intensity=intensity; l.shadows=LightShadows.None;
    }

    static Geometry Horizon()
    {
        var mesh=new Geometry();
        const int segments=144;
        const float radius=89;
        for (int i=0;i<segments;i++)
        {
            Vector3 P(int j,float y)
            {
                float angle=2*Mathf.PI*j/segments;
                return V(Mathf.Sin(angle)*radius,y,8-Mathf.Cos(angle)*radius);
            }
            // The four sections mirror at the painting's architectural edges. The
            // original floor meets our deck at its own horizon, one quarter up the plate.
            float u=.48f+4f*i/segments, next=u+4f/segments;
            int start=mesh.vertices.Count;
            mesh.Vertex(P(i,-20),new Vector2(u,-.13f),Color.white);
            mesh.Vertex(P(i+1,-20),new Vector2(next,-.13f),Color.white);
            mesh.Vertex(P(i+1,78),new Vector2(next,1.47f),Color.white);
            mesh.Vertex(P(i,78),new Vector2(u,1.47f),Color.white);
            mesh.Face(start,start+1,start+2); mesh.Face(start,start+2,start+3);
            mesh.Tri(P(i,78),P(i+1,78),V(0,106,8),Color.white,new Vector2(.5f,1.48f));
        }
        return mesh;
    }

    void Deck(Geometry g)
    {
        g.Quad(V(-96,-.14f,-87),V(-96,-.14f,105),V(96,-.14f,105),V(96,-.14f,-87),RGB(56,44,57));
        float z=-31;
        while (z<48)
        {
            float depth=Between(1.35f,2.05f);
            float x=-39-Between(0,2.7f);
            while (x<39)
            {
                float width=Between(2.05f,3.85f), gap=Between(.018f,.042f);
                float left=x+gap,right=x+width-gap,front=z+gap,back=z+depth-gap;
                float h=Between(-.045f,-.021f);
                var c=Color.Lerp(RGB(61,66,86),RGB(82,73,82),Between(0,.93f));
                c=Color.Lerp(c,RGB(65,76,91),Between(0,.36f));
                var corners=new[] { V(left+Between(.06f,.25f),h,front),V(left,h,front+Between(.04f,.21f)),
                    V(left,h,back-Between(.04f,.20f)),V(left+Between(.035f,.30f),h,back),
                    V(right-Between(.04f,.18f),h,back),V(right,h,back-Between(.03f,.20f)),
                    V(right,h,front+Between(.04f,.25f)),V(right-Between(.06f,.23f),h,front) };
                var center=V((left+right)/2,h+.005f,(front+back)/2);
                for (int k=0;k<8;k++)
                {
                    var a=corners[k]; var b=corners[(k+1)%8];
                    g.Tri(center,a,b,c);
                    var lip=Color.Lerp(c,RGB(119,106,112),k==1 || k==2 ? .31f : .08f);
                    g.Quad(a,b,b+(b-center).normalized*.023f+Vector3.down*.028f,
                        a+(a-center).normalized*.023f+Vector3.down*.028f,lip);
                }
                x+=width;
            }
            z+=depth;
        }
    }

    void HotJoints(Geometry iron,Geometry fire)
    {
        // The marks are crucible damage in a few local clusters; the quiet ground
        // between them keeps the attack trails legible in close shots.
        var starts=new[] { V(-13,-.014f,12),V(-7,-.014f,17),V(5,-.014f,4.5f),V(8,-.014f,16),
            V(-5,-.014f,3),V(3,-.014f,21),V(13,-.014f,9),V(-14,-.014f,1),
            V(-1,-.014f,-4),V(-10,-.014f,26),V(14,-.014f,26),V(3,-.014f,31) };
        foreach (var start in starts)
        {
            float angle=Between(-2.8f,2.8f);
            Vector3 pos=start;
            int steps=noise.Next(6,13);
            for (int k=0;k<steps;k++)
            {
                angle+=Between(-.71f,.71f);
                Vector3 dir=V(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 end=pos+dir*Between(.24f,.69f);
                float heat=Mathf.Sin(Mathf.PI*(k+.8f)/(steps+.7f));
                Line(iron,pos,end,Between(.065f,.13f),RGB(49,39,48));
                Line(fire,pos+Vector3.up*.002f,end+Vector3.up*.002f,.008f+.025f*heat,
                    Color.Lerp(RGB(117,56,36),RGB(238,133,56),heat*Between(.40f,.98f)));
                if (k==steps/2 || k==steps/2-2)
                {
                    var split=Quaternion.Euler(0,Between(38,75),0)*dir;
                    var elbow=pos+split*Between(.24f,.55f);
                    Line(fire,pos+Vector3.up*.002f,elbow,.011f,RGB(153,76,47));
                    Line(iron,elbow,elbow+Quaternion.Euler(0,-24,0)*split*.42f,.019f,RGB(49,39,52));
                }
                pos=end;
            }
        }
    }

    static void Line(Geometry g,Vector3 a,Vector3 b,float width,Color c)
    {
        var w=Vector3.Cross((b-a).normalized,Vector3.up)*width*.5f;
        g.Quad(a-w,a+w,b+w,b-w,c);
    }

    void Gallery(Geometry stone,Geometry iron,Geometry fire)
    {
        var ash=RGB(60,55,75); var steel=RGB(62,57,71); var brass=RGB(140,94,65);
        var rivet=RGB(158,112,77); var glow=RGB(249,145,63);
        void Fence(Vector3 first,Vector3 last,int bays)
        {
            var direction=(last-first).normalized;
            for(int i=0;i<=bays;i++)
            {
                var p=Vector3.Lerp(first,last,(float)i/bays);
                iron.Rod(p,p+Vector3.up*.27f,.25f,.17f,ash,8);
                iron.Rod(p+Vector3.up*.24f,p+Vector3.up*1.07f,.10f,.064f,steel,8);
                iron.Rod(p+Vector3.up*.96f,p+Vector3.up*1.06f,.123f,.125f,brass,8);
                iron.Rod(p+Vector3.up*1.06f,p+Vector3.up*1.18f,.12f,.045f,rivet,6);
                if (i==bays) continue;
                var b=Vector3.Lerp(first,last,(float)(i+1)/bays);
                iron.Rod(p+Vector3.up*.96f,b+Vector3.up*.96f,.059f,.059f,brass,8);
                var prev=p+Vector3.up*.66f;
                for (int j=1;j<=9;j++)
                {
                    float u=j/9f;
                    var next=Vector3.Lerp(p,b,u)+Vector3.up*(.65f-.30f*Mathf.Sin(Mathf.PI*u));
                    iron.Rod(prev,next,.027f,.027f,steel,5); prev=next;
                }
            }
            stone.Rod(first-V(0,.09f,0)-direction*.24f,last-V(0,.09f,0)+direction*.24f,.29f,.29f,ash,8);
        }
        Fence(V(-20,0,-6),V(-20,0,7),4);
        Fence(V(-20,0,21),V(-13,0,32),4);
        Fence(V(21,0,-9),V(22,0,3),4);
        Fence(V(22,0,19),V(19,0,32),4);
        Fence(V(-14,0,-13),V(-6,0,-14),3);
        Fence(V(6,0,-14),V(15,0,-13),3);
        Fence(V(-10,0,35),V(7,0,35),5);
        foreach (var p in new[] {V(-19,0,-5),V(21,0,-8),V(-19,0,22),V(21,0,20),V(-9,0,35),V(13,0,-13)})
        {
            stone.Rod(p,p+Vector3.up*.34f,.65f,.45f,ash,8);
            iron.Rod(p+Vector3.up*.3f,p+Vector3.up*1.2f,.36f,.23f,steel,8);
            iron.Rod(p+Vector3.up*1.17f,p+Vector3.up*1.40f,.25f,.48f,brass,8);
            fire.Rod(p+Vector3.up*1.42f,p+Vector3.up*1.56f,.38f,.27f,glow,8);
            iron.Rod(p+Vector3.up*1.59f,p+Vector3.up*1.71f,.30f,.025f,steel,8);
            for (int i=0;i<6;i++)
            {
                var offset=Quaternion.Euler(0,60*i,0)*Vector3.forward;
                iron.Rod(p+Vector3.up*1.32f+offset*.36f,p+Vector3.up*1.59f+offset*.28f,.025f,.03f,steel,5);
            }
        }
    }

    sealed class Geometry
    {
        public readonly List<Vector3> vertices=new();
        readonly List<Color32> colours=new();
        readonly List<Vector2> uvs=new();
        readonly List<int> indices=new();
        public void Vertex(Vector3 a,Vector2 uv,Color color)
        {
            vertices.Add(a); uvs.Add(uv); colours.Add(color);
        }
        public void Face(int a,int b,int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color pigment,Vector2 uv=default)
        {
            int id=vertices.Count;
            Vertex(a,uv,pigment); Vertex(b,uv,pigment); Vertex(c,uv,pigment); Face(id,id+1,id+2);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color pigment)
        {
            int id=vertices.Count;
            Vertex(a,default,pigment); Vertex(b,default,pigment); Vertex(c,default,pigment); Vertex(d,default,pigment);
            Face(id,id+1,id+2); Face(id,id+2,id+3);
        }
        public void Rod(Vector3 a,Vector3 b,float bottom,float top,Color color,int sides)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.85f?Vector3.right:Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            Vector3 Ring(int j)
            {
                float angle=Mathf.PI*2*j/sides;
                return u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
            }
            for (int j=0;j<sides;j++)
            {
                var r=Ring(j); var s=Ring(j+1);
                Quad(a+r*bottom,a+s*bottom,b+s*top,b+r*top,color);
                Tri(b,b+r*top,b+s*top,color);
            }
        }
        public Mesh Build(string name)
        {
            var mesh=new Mesh { name=name,hideFlags=HideFlags.DontSave,
                indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16 };
            mesh.SetVertices(vertices); mesh.SetUVs(0,uvs); mesh.SetColors(colours);
            mesh.SetTriangles(indices,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
