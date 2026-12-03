using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Structural faces use world UVs. Curved surfaces keep their own normals and
// wrapping UVs so a painted mark can travel around a ridge or forged vane.
internal sealed class FoundryGeometry
{
    readonly List<Vector3> vertices = new();
    readonly List<Vector2> uv = new();
    readonly List<int> indices = new();
    readonly List<Vector3> normals = new();

    void Face(Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
    {
        int n = vertices.Count;
        var normal = Vector3.Cross(b - a, c - a).normalized;
        void Add(Vector3 p)
        {
            vertices.Add(p);
            normals.Add(normal);
            uv.Add((Mathf.Abs(normal.y) > .55f ? new Vector2(p.x,p.z) :
                Mathf.Abs(normal.x) > .6f ? new Vector2(p.z,p.y) : new Vector2(p.x,p.y)) * .16f);
        }
        Add(a); Add(b); Add(c);
        indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
        if (d.HasValue)
        {
            Add(d.Value); indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
        }
    }

    void Patch(Vector3[] p,Vector3[] normal,Vector2[] coords)
    {
        int k=vertices.Count;
        vertices.AddRange(p); normals.AddRange(normal); uv.AddRange(coords);
        indices.Add(k); indices.Add(k+1); indices.Add(k+2);
        indices.Add(k); indices.Add(k+2); indices.Add(k+3);
    }

    public static Vector3[] Corners(float x, float z, float width, float depth, float clip)
    {
        float w = width * .5f, h = depth * .5f, k = Mathf.Min(clip,w*.8f,h*.8f);
        return new Vector3[] {new(x-w+k,0,z+h),new(x+w-k,0,z+h),new(x+w,0,z+h-k),
            new(x+w,0,z-h+k),new(x+w-k,0,z-h),new(x-w+k,0,z-h),new(x-w,0,z-h+k),new(x-w,0,z+h-k)};
    }

    void Loft(Vector3[] bottom, Vector3[] top)
    {
        for (int i = 0; i < bottom.Length; i++)
        {
            int j = (i + 1) % bottom.Length;
            Face(bottom[i], bottom[j], top[j], top[i]);
            if (i > 0 && i < bottom.Length - 1)
            {
                Face(top[0],top[i],top[j]); Face(bottom[0],bottom[j],bottom[i]);
            }
        }
    }

    public void Plate(float x,float z,float width,float depth,float low,float high,float clip)
    {
        var b = Corners(x,z,width,depth,clip);
        var t = new Vector3[b.Length];
        for (int i = 0; i < b.Length; i++) { t[i] = b[i] + Vector3.up * high; b[i].y = low; }
        Loft(b,t);
    }

    public void Drum(Vector3 center,float lowRadius,float topRadius,float height,int sides, float phase=0)
    {
        var b = new Vector3[sides]; var t = new Vector3[sides];
        for (int i=0; i<sides; i++)
        {
            float a = phase + 2 * Mathf.PI * i / sides;
            var radial = new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            b[i] = center + radial * lowRadius;
            t[i] = center + Vector3.up * height + radial * topRadius;
        }
        Loft(b,t);
    }

    // Windward buttresses run up the cliff and swing in the prevailing wind.
    // The table top rolls over its lip at different elevations on each side.
    public void Mesa(Vector3 basePoint,float wide,float deep,float height,float phase,int seed,float taper)
    {
        const int sides=26;
        float[] altitude={0,.19f,.36f,.46f,.49f,.59f,.72f,.82f,.88f,.93f,.978f,1};
        float[] profile={1.13f,1.02f,.93f,.88f,.91f,.78f,.72f,.69f,.73f,.71f,.61f,.47f};
        int rows=altitude.Length;
        var grid=new Vector3[rows,sides];
        var smooth=new Vector3[rows,sides];
        for(int j=0;j<rows;j++)
        {
            float t=altitude[j], twist=t*t*.32f*Mathf.Sin(seed*2.32f);
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides+phase;
                float buttress=.13f*Mathf.Sin(a*3+.9f*seed)+.085f*Mathf.Cos(a*5-seed+twist*3)+.052f*Mathf.Sin(a*8+seed*2+twist);
                float r=(profile[j]+(1-t)*buttress*.52f+buttress)*Mathf.Lerp(1,taper,t*t);
                float cant=.07f*Mathf.Sin(2*a+seed)+.045f*Mathf.Cos(a*3-seed);
                if(seed%4==0)
                {
                    // The wide caprock protects a nearly level table, cut
                    // back steeply on its lee face.
                    r=(1.13f-.35f*t+(.11f*Mathf.Sin(t*8)+.04f)*t+buttress)*Mathf.Lerp(1,.86f,t*t*t);
                    cant=.025f*Mathf.Cos(a*2+seed);
                }
                if(seed%4==2)
                    cant+=.19f*Mathf.Sin(a+seed)*t;
                var curl=new Vector3(wide*.35f*Mathf.Sin(seed)*t*t,0,deep*.34f*Mathf.Cos(seed*2)*t*t);
                grid[j,i]=basePoint+curl+new Vector3(wide*r*Mathf.Sin(a+twist),height*t*(1+cant),deep*r*Mathf.Cos(a+twist));
            }
        }
        for(int j=0;j<rows;j++)
            for(int i=0;i<sides;i++)
                smooth[j,i]=Vector3.Cross(grid[j,(i+1)%sides]-grid[j,(i+sides-1)%sides],
                    grid[Mathf.Min(j+1,rows-1),i]-grid[Mathf.Max(0,j-1),i]).normalized;
        float wrap=.16f*Mathf.PI*(wide+deep);
        var crown=Vector3.zero;
        for(int i=0;i<sides;i++) crown+=grid[rows-1,i]/sides;
        for(int i=0;i<sides;i++)
        {
            int k=(i+1)%sides;
            for(int j=0;j<rows-1;j++)
            {
                Vector3[] p={grid[j,i],grid[j,k],grid[j+1,k],grid[j+1,i]};
                Vector3[] ns={smooth[j,i],smooth[j,k],smooth[j+1,k],smooth[j+1,i]};
                float u=wrap*i/sides,v=wrap*(i+1)/sides;
                Patch(p,ns,new Vector2[]{new(u,p[0].y*.16f),new(v,p[1].y*.16f),new(v,p[2].y*.16f),new(u,p[3].y*.16f)});
            }
            Face(crown,grid[rows-1,i],grid[rows-1,k]);
        }
    }

    // Tapered, forged blades and cliff arches share a four-point spine.
    public void Sweep(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 plane,
        Vector3 widths,float thickness,int steps=12)
    {
        const int section=10;
        var p=new Vector3[steps+1,section];
        var n=new Vector3[steps+1,section];
        for(int j=0;j<=steps;j++)
        {
            float t=(float)j/steps,s=1-t;
            Vector3 center=s*s*s*a+3*s*s*t*b+3*s*t*t*c+t*t*t*d;
            Vector3 tangent=(s*s*(b-a)+2*s*t*(c-b)+t*t*(d-c)).normalized;
            Vector3 axis=Vector3.Cross(tangent,plane).normalized;
            Vector3 depth=Vector3.Cross(tangent,axis).normalized;
            float width=Mathf.Max(.025f,s*s*widths.x+2*s*t*widths.y+t*t*widths.z);
            float thick=Mathf.Max(.035f,thickness*Mathf.Min(1.0f,width));
            for(int i=0;i<section;i++)
            {
                float angle=i*2*Mathf.PI/section;
                float x=Mathf.Cos(angle),z=Mathf.Sin(angle);
                p[j,i]=center+axis*(x*width)+depth*(z*thick);
                n[j,i]=(axis*(x/width)+depth*(z/thick)).normalized;
            }
        }
        float length=(Vector3.Distance(a,b)+Vector3.Distance(b,c)+Vector3.Distance(c,d))*.16f;
        for(int j=0;j<steps;j++) for(int i=0;i<section;i++)
        {
            int k=(i+1)%section;
            float u=(float)i/section,v=(float)(i+1)/section;
            float h=length*j/steps,next=length*(j+1)/steps;
            Patch(new[]{p[j,i],p[j,k],p[j+1,k],p[j+1,i]},new[]{n[j,i],n[j,k],n[j+1,k],n[j+1,i]},
                new Vector2[]{new(u,h),new(v,h),new(v,next),new(u,next)});
        }
        for(int i=1;i<section-1;i++){Face(p[0,0],p[0,i+1],p[0,i]); Face(p[steps,0],p[steps,i],p[steps,i+1]);}
    }

    public void Ring(Vector3 c,float outer,float inner,float height,int sides,float start=0,float sweep=360)
    {
        for (int i=0;i<sides;i++)
        {
            float a = (start+sweep*i/sides)*Mathf.Deg2Rad;
            float b = (start+sweep*(i+1)/sides)*Mathf.Deg2Rad;
            Vector3 f = new(Mathf.Sin(a),0,Mathf.Cos(a)), g = new(Mathf.Sin(b),0,Mathf.Cos(b));
            var up = Vector3.up * height;
            Face(c+inner*f+up,c+outer*f+up,c+outer*g+up,c+inner*g+up);
            Face(c+outer*f,c+outer*g,c+outer*g+up,c+outer*f+up);
            Face(c+inner*g,c+inner*f,c+inner*f+up,c+inner*g+up);
            Face(c+inner*g,c+outer*g,c+outer*f,c+inner*f);
        }
    }

    // Beams follow a segment in three dimensions, including diagonal trusses.
    public void Beam(Vector3 a,Vector3 b,float width,float thickness)
    {
        var along = (b-a).normalized;
        var right = Vector3.Cross(Vector3.up,along);
        if (right.sqrMagnitude < .001f) right = Vector3.right;
        right = right.normalized * (width*.5f);
        var up = Vector3.Cross(along,right).normalized * (thickness*.5f);
        Vector3[] lo = {a-right-up,b-right-up,b+right-up,a+right-up};
        Vector3[] hi = {a-right+up,b-right+up,b+right+up,a+right+up};
        Loft(lo,hi);
    }

    public void Ramp(Vector3 foot, Vector3 lip, float width)
    {
        var right = Vector3.Cross(Vector3.up,lip-foot).normalized * width*.5f;
        Vector3[] top = {foot-right,lip-right,lip+right,foot+right};
        Vector3[] bottom = new Vector3[4];
        for (int i=0;i<4;i++) bottom[i]=new(top[i].x,-.35f,top[i].z);
        Loft(bottom,top);
    }

    public void Sail(Vector3 pole,float sign)
    {
        Vector3 Point(float t,float v)
        {
            float width=Mathf.Lerp(2.75f,.045f,Mathf.Pow(t,1.55f));
            float fullness=Mathf.Clamp01(width/1.2f);
            float wave=Mathf.Sin(t*8.4f-v*.8f*fullness);
            return pole+new Vector3(sign*(8.3f*t-.3f*v*(1-t)),
                -.23f*t-1.55f*t*t+.42f*wave*t-v*width,
                1.23f*wave*Mathf.Sin(t*Mathf.PI*.86f)+.19f*v*fullness);
        }
        const int cols=14,rows=4;
        for(int i=0;i<cols;i++) for(int j=0;j<rows;j++)
        {
            float t=(float)i/cols,end=(float)(i+1)/cols,v=(float)j/rows,next=(float)(j+1)/rows;
            var a=Point(t,v);var b=Point(end,v);var c=Point(end,next);var d=Point(t,next);
            Vector3 Normal(float x,float y)=>Vector3.Cross(Point(Mathf.Min(1,x+.001f),y)-Point(Mathf.Max(0,x-.001f),y),
                Point(x,y+.001f)-Point(x,y-.001f)).normalized;
            var na=Normal(t,v);var nb=Normal(end,v);var nc=Normal(end,next);var nd=Normal(t,next);
            Patch(new[]{a,b,c,d},new[]{na,nb,nc,nd},new Vector2[]{new(t,v),new(end,v),new(end,next),new(t,next)});
            Patch(new[]{d,c,b,a},new[]{-nd,-nc,-nb,-na},new Vector2[]{new(t,next),new(end,next),new(end,v),new(t,v)});
        }
    }

    public void AddSurface(Mesh mesh,Transform placement)
    {
        var v=mesh.vertices; var tri=mesh.triangles;
        for(int i=0;i<tri.Length;i+=3)
            Face(placement.TransformPoint(v[tri[i]]),placement.TransformPoint(v[tri[i+1]]),placement.TransformPoint(v[tri[i+2]]));
    }

    public GameObject Save(GameObject parent,string key,Material material,bool solid=false,string directory=TempestFoundryBuild.Art)
    {
        string path = directory + "/" + key + ".asset";
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create=!saved;
        if(create) saved=new Mesh {name=key}; else saved.Clear();
        saved.indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
        saved.SetVertices(vertices); saved.SetUVs(0,uv); saved.SetNormals(normals); saved.SetTriangles(indices,0);
        saved.RecalculateBounds();
        if(create) AssetDatabase.CreateAsset(saved,path); else EditorUtility.SetDirty(saved);
        var go = new GameObject(key);
        go.transform.SetParent(parent.transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=saved;
        go.AddComponent<MeshRenderer>().sharedMaterial=material;
        if(solid) go.AddComponent<MeshCollider>().sharedMesh=saved;
        return go;
    }
}
