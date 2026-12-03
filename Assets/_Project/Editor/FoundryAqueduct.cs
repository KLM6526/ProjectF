using UnityEngine;
using static FoundryBrushMesh;

// Two arcades follow the canyon lip. The voussoirs and openings are modeled so
// changing altitude reveals the sky through them. All three galleries stand off-map.
internal static class FoundryAqueduct
{
    static readonly Color shadow = Pigment("555576"), stone = Pigment("B57969"), sunlit = Pigment("EEB483"),
        trim = Pigment("ECC18A"), copper = Pigment("9B6658"), cool = Pigment("499B9B");

    public static void Build(GameObject root)
    {
        var walls = new FoundryBrushMesh();
        var water = new FoundryBrushMesh();
        Arcade(walls,-128,-26,12,0);
        Arcade(walls,22,72,7,-3.5f);
        Arcade(walls,115,161,6,4);
        foreach(float a in new[]{-99f,-96.2f,48f,132f})
            Waterfall(water,a,a>100?36:30, a==-99f?8:4);
        var stoneMesh = walls.Save("Canyon aqueduct arcades");
        var fallsMesh = water.Save("Spillway cascades");
        Place(root,stoneMesh,FoundryBrushMesh.Material("Canyon garden pigments"),Vector3.zero);
        var falls = Place(root,fallsMesh,FoundryBrushMesh.Material("Canyon spillwater",1),Vector3.zero);
        falls.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Vector3 Rim(float a,float y,float radial=0)
    {
        float angle=a*Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(angle)*(168+radial),y,Mathf.Cos(angle)*(154+radial));
    }

    static void Arcade(FoundryBrushMesh mesh,float start,float end,int spans,float offset)
    {
        float width=(end-start)/spans;
        for(int i=0;i<spans;i++)
        {
            float a=start+width*i, b=a+width;
            Arch(mesh,a,b,offset+.6f,13.4f,offset+17.2f,2.1f);
            Arch(mesh,a,(a+b)*.5f,offset+21.6f,6.2f,offset+30.2f,1.85f);
            Arch(mesh,(a+b)*.5f,b,offset+21.6f,6.2f,offset+30.2f,1.85f);
            Pillar(mesh,(a+b)*.5f,offset+17,offset+21.65f,.83f,1.81f);
            Pillar(mesh,a,-36,offset+17.2f,1.55f,2.5f);
            Pillar(mesh,a,offset+17,offset+21.65f,1.02f,2.15f);
            if(i==spans-1)
            {
                Pillar(mesh,b,-36,offset+17.2f,1.55f,2.5f);
                Pillar(mesh,b,offset+17,offset+21.65f,1.02f,2.15f);
            }
        }
        foreach(float h in new[]{offset+16.6f,offset+30.1f})
        {
            mesh.Patch(spans*4,4,(u,v)=>
            {
                float a=Mathf.Lerp(start,end,u);
                return (Rim(a,h+v*1.15f,-2.4f-.42f*Mathf.Sin(v*Mathf.PI)),
                    Color.Lerp(copper,trim,Mathf.Clamp01(v*1.35f)));
            });
            mesh.Patch(spans*4,2,(u,v)=>(Rim(Mathf.Lerp(start,end,u),h+1.15f,Mathf.Lerp(-2.4f,2.45f,v)),sunlit));
        }
    }

    static void Arch(FoundryBrushMesh mesh,float left,float right,float foot,float rise,float crown,float depth)
    {
        // Sampling the elliptic opening in angle gives a near-vertical tangent at the pier.
        float Along(float t)=>Mathf.Lerp(left,right,.5f-.5f*Mathf.Cos(t*Mathf.PI));
        float Soffit(float t)=>foot+Mathf.Sin(t*Mathf.PI)*rise;
        for(int side=-1;side<=1;side+=2)
        {
            float face=side*depth;
            mesh.Patch(18,5,(u,v)=>
            {
                float y=Mathf.Lerp(Soffit(u),crown,v);
                float wash=.37f+.17f*Mathf.Sin(8*u+v*2.9f)+.13f*Mathf.Sin(u*5-v)+v*.23f;
                return (Rim(Along(u),y,face),Color.Lerp(stone,sunlit,wash));
            });
        }
        mesh.Patch(18,3,(u,v)=>(Rim(Along(u),Soffit(u),Mathf.Lerp(-depth,depth,v)),
            Color.Lerp(shadow,stone,.19f+Mathf.Abs(v-.5f)*.46f)));
        const int blocks=13;
        for(int i=0;i<blocks;i++)
        {
            int block=i;
            mesh.Patch(3,2,(u,v)=>
            {
                float t=(block+Mathf.Lerp(.023f,.975f,u))/blocks;
                float angle=Along(t)+Mathf.Cos(Mathf.PI*t)*(v-.5f)*-.19f;
                float y=Soffit(t)+v*(block==blocks/2?1.54f:1.08f)*(.42f+.58f*Mathf.Sin(Mathf.PI*t));
                return (Rim(angle,y,-depth-.065f-.12f*Mathf.Sin(v*Mathf.PI)),
                    Color.Lerp(copper,trim,.31f+.34f*v+.11f*Mathf.Sin(block*7.45f)));
            });
        }
    }

    static void Pillar(FoundryBrushMesh mesh,float angle,float bottom,float top,float width,float depth)
    {
        mesh.Patch(12,10,(u,v)=>
        {
            float a=u*Mathf.PI*2;
            float flare=1+.37f*Mathf.Pow(1-v,4)+.19f*Mathf.Pow(v,6);
            float side=Mathf.Sign(Mathf.Cos(a))*Mathf.Pow(Mathf.Abs(Mathf.Cos(a)),.55f);
            float front=Mathf.Sign(Mathf.Sin(a))*Mathf.Pow(Mathf.Abs(Mathf.Sin(a)),.55f);
            var position=Rim(angle+width*.36f*side*flare,Mathf.Lerp(bottom,top,v),front*depth*flare);
            Color color=Color.Lerp(shadow,stone,.28f+.21f*v+.20f*Mathf.Cos(a));
            return (position,Color.Lerp(color,sunlit,Mathf.SmoothStep(0,1,(v-.76f)*4)));
        });
    }

    static void Waterfall(FoundryBrushMesh mesh,float angle,float lip,float width)
    {
        var light=Pigment("CEF0D7"); var deep=Pigment("3C899A");
        for(int strand=0;strand<5;strand++)
        {
            int index=strand;
            mesh.Patch(6,24,(u,v)=>
            {
                float fringe=Mathf.Sin(v*8+angle+index)*.10f*v;
                float across=(index+u)/5f-.5f;
                float a=angle+across*width*.37f*(1+v*.18f)+fringe;
                float y=lip-v*(lip+35+index*1.7f);
                float radial=-3.15f-Mathf.Sin(v*Mathf.PI*.6f)*6.2f-.23f*Mathf.Sin(v*17+index);
                var baseColor=Color.Lerp(deep,cool,.42f+.2f*Mathf.Cos(index*3.2f+u));
                return (Rim(a,y,radial),Color.Lerp(baseColor,light,.15f+.44f*Mathf.Pow(u,2)+.22f*(1-v)));
            });
        }
    }
}
