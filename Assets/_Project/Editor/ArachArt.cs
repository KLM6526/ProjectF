using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Arach's rolled enamel forms and their surface coordinates, baked into native Unity meshes.
static class ArachArt
{
    const string MeshFolder = "Assets/_Project/Materials/TempestWarden/";
    const string PaintFolder = "Assets/_Project/Art/Characters/TempestWarden/";
    const float Turn = Mathf.PI * 2f;

    public static Mesh Lamina() => Surface("Raised carapace lamina", 44, 22, (a,t) =>
    {
        float arch = Mathf.Sin(t * Mathf.PI);
        float radius = .016f + Mathf.Pow(Mathf.Max(0,arch),.58f) * (.78f + .34f*t);
        float crown = -Mathf.Cos(a);
        float height = crown * (crown > 0 ? .58f : .29f);
        height += .09f * Mathf.Pow(Mathf.Max(0,crown),11);
        return new Vector3(Mathf.Sin(a)*radius, height*radius + .13f*arch - .09f*(1-t), 2*t-1);
    });

    // The shin plates are bowed along their leading edge and curl back toward the shaft at each end.
    public static Mesh Greave() => Surface("Swept mantis greave", 32, 18, (a,t) =>
    {
        float arch = Mathf.Max(0,Mathf.Sin(t*Mathf.PI));
        float r = .045f + Mathf.Pow(arch,.60f)*(.62f+.65f*t);
        float ridge = Mathf.Max(0,Mathf.Cos(a));
        return new Vector3(Mathf.Sin(a)*r, t-.5f,
            Mathf.Cos(a)*r*.72f + .38f*arch + .19f*ridge*ridge*r);
    });

    // A falcate beetle horn. Build the section perpendicular to the tangent to retain a continuous edge.
    public static Mesh Crescent() => Surface("Scythe of the storm", 32, 26, (a,t) =>
    {
        Vector2 p0 = new(0,0), p1 = new(.15f,.82f), p2 = new(.57f,1.15f), p3 = new(1.35f,.72f);
        float s = 1-t;
        Vector2 center = s*s*s*p0 + 3*s*s*t*p1 + 3*s*t*t*p2 + t*t*t*p3;
        Vector2 direction = (3*s*s*(p1-p0)+6*s*t*(p2-p1)+3*t*t*(p3-p2)).normalized;
        Vector2 right = new(-direction.y,direction.x);
        float r = .009f + Mathf.Pow(s,.71f)*(.27f + .21f*Mathf.Sin(Mathf.PI*t));
        Vector2 section = center + right * (Mathf.Cos(a)*r);
        return new Vector3(Mathf.Sin(a)*r*.65f, section.x, section.y);
    });

    public static Mesh Eye() => Surface("Convex storm eye", 48, 14, (a,t) =>
    {
        float r = .001f + .999f*t, x = Mathf.Sin(a);
        return new Vector3(x*r, Mathf.Cos(a)*(1f-.36f*x*x)*r, .31f*(1-r*r));
    }, p => new Vector2(.5f+p.x*.5f,.5f+p.y*.5f));

    public static Mesh Turned(string name, int sides, Vector2[] profile, bool toothed)
    {
        int rings = (profile.Length-1)*4;
        return Surface(name, sides, rings, (a,t) =>
        {
            float k = t*(profile.Length-1);
            int i = Mathf.Min(Mathf.FloorToInt(k),profile.Length-2);
            float fraction = k-i;
            Vector2 p0 = profile[Mathf.Max(0,i-1)], p1 = profile[i], p2 = profile[i+1],
                p3 = profile[Mathf.Min(i+2,profile.Length-1)];
            float r = .5f*((2*p1.x) + (-p0.x+p2.x)*fraction +
                (2*p0.x-5*p1.x+4*p2.x-p3.x)*fraction*fraction +
                (-p0.x+3*p1.x-3*p2.x+p3.x)*fraction*fraction*fraction);
            if(toothed) r *= .93f + .07f * Mathf.Clamp(Mathf.Cos(12*a)*2.5f,-1,1);
            return new Vector3(Mathf.Sin(a)*r, Mathf.Lerp(p1.y,p2.y,fraction), Mathf.Cos(a)*r);
        }, null, true);
    }

    static Mesh Surface(string name, int sides, int rings, Func<float,float,Vector3> point,
        Func<Vector3,Vector2> planar = null, bool closeCaps = false)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var texcoords = new List<Vector2>();
        var indices = new List<int>();
        int stride = sides+1;
        for(int j=0;j<=rings;j++)
        {
            float t = (float)j/rings;
            for(int i=0;i<=sides;i++)
            {
                float u=(float)i/sides, a=u*Turn;
                Vector3 p=point(a,t);
                Vector3 around=point(a+.002f,t)-point(a-.002f,t);
                Vector3 along=point(a,Mathf.Min(1,t+.001f))-point(a,Mathf.Max(0,t-.001f));
                vertices.Add(p);
                Vector3 normal=Vector3.Cross(around,along);
                normals.Add(normal/Mathf.Max(1e-15f,normal.magnitude));
                texcoords.Add(planar==null ? new Vector2(u,t) : planar(p));
                if(i==sides || j==rings) continue;
                int n=j*stride+i;
                indices.Add(n); indices.Add(n+1); indices.Add(n+stride);
                indices.Add(n+1); indices.Add(n+stride+1); indices.Add(n+stride);
            }
        }
        if(closeCaps)
        {
            for(int end=0;end<=1;end++)
            {
                int offset=vertices.Count;
                float y=point(0,end).y;
                var normal=end==0 ? Vector3.down : Vector3.up;
                vertices.Add(new Vector3(0,y,0)); normals.Add(normal); texcoords.Add(new Vector2(.5f,.5f));
                for(int i=0;i<=sides;i++)
                {
                    Vector3 p=point(Turn*i/sides,end);
                    vertices.Add(p); normals.Add(normal); texcoords.Add(new Vector2(.5f+p.x*.46f,.5f+p.z*.46f));
                    if(i==sides) continue;
                    indices.Add(offset); indices.Add(offset+2+i-end); indices.Add(offset+1+i+end);
                }
            }
        }
        string path=MeshFolder+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create=!mesh;
        if(create) mesh=new Mesh { name=name }; else mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0,texcoords);
        mesh.SetTriangles(indices,0); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        if(create) AssetDatabase.CreateAsset(mesh,path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    public static Material Enamel(string name, int cell, float metal, float sheen)
    {
        var mat=MaterialAsset(name,"Universal Render Pipeline/Lit");
        Texture texture=AssetDatabase.LoadAssetAtPath<Texture2D>(PaintFolder+"Arach_Enamel.png");
        Texture normal=AssetDatabase.LoadAssetAtPath<Texture2D>(MeshFolder+"Rolled enamel relief.png");
        Texture finish=AssetDatabase.LoadAssetAtPath<Texture2D>(MeshFolder+"Rolled enamel finish.png");
        if(!texture || !normal || !finish) throw new InvalidOperationException("Missing painted finish for Arach.");
        mat.SetTexture("_BaseMap",texture);
        // Inset each tile by 2px at both edges to keep adjacent finishes out of the mip chain.
        mat.SetTextureScale("_BaseMap",new Vector2(508f/1536f,508f/1024f));
        mat.SetTextureOffset("_BaseMap",new Vector2((cell%3*512+2)/1536f,(cell/3*512+2)/1024f));
        // Lit samples all three textures with the transformed BaseMap UVs.
        mat.SetTexture("_BumpMap",normal); mat.SetFloat("_BumpScale",.70f);
        mat.SetTexture("_MetallicGlossMap",finish);
        mat.EnableKeyword("_NORMALMAP"); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetColor("_BaseColor",Color.white); mat.SetFloat("_Metallic",metal);
        mat.SetFloat("_Smoothness",Mathf.Min(1f,sheen*3.75f));
        mat.DisableKeyword("_EMISSION"); mat.SetColor("_EmissionColor",Color.black);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static Material StormEye()
    {
        var mat=MaterialAsset("The storm iris","Universal Render Pipeline/Unlit");
        Texture eye=AssetDatabase.LoadAssetAtPath<Texture2D>(PaintFolder+"Arach_StormEye.png");
        if(!eye) throw new InvalidOperationException("Missing painted eye for Arach.");
        mat.SetTexture("_BaseMap",eye); mat.SetColor("_BaseColor",Color.white);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material MaterialAsset(string name,string shader)
    {
        string path=MeshFolder+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat) return mat;
        mat=new Material(Shader.Find(shader)){name=name};
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
}
