using UnityEditor;
using UnityEngine;
using static FoundryBrushMesh;

internal static class FoundryGrove
{
    static readonly Color bark = Pigment("5A484D"), barkLight = Pigment("C28B62");
    static readonly Color leafShade = Pigment("185568"), leafBody = Pigment("25857E"), leafLight = Pigment("92BC80");
    static readonly Color reedShade = Pigment("557966"), reedLight = Pigment("E1B46F");
    const float Circle = 2 * Mathf.PI;

    public static void Install(GameObject root)
    {
        var sky = AssetDatabase.LoadAssetAtPath<Texture2D>(TempestFoundryBuild.Art + "/Canyon cloud sea.png");
        if (!sky) throw new System.IO.FileNotFoundException("Missing painted canyon panorama");
        var skyMaterial = AssetDatabase.LoadAssetAtPath<Material>(TempestFoundryBuild.Art + "/Foundry sky.mat");
        skyMaterial.SetTexture("_Panorama",sky);
        EditorUtility.SetDirty(skyMaterial);
        AssetDatabase.SaveAssetIfDirty(skyMaterial);
        RenderSettings.skybox = skyMaterial;
        var garden = new GameObject("바람정원");
        garden.transform.SetParent(root.transform,false);
        var paint = FoundryBrushMesh.Material("Canyon garden pigments");
        var juniper = Tree(3).Save("Windshear juniper");
        var acacia = Tree(9).Save("Leeward acacia");
        var grass = Reeds().Save("Amber oatgrass");
        var banner = new FoundryBrushMesh();
        banner.Patch(20,18,(u,v) =>
        {
            float free=1-v, fork=1.14f*Mathf.Pow(1-Mathf.Abs(2*u-1),3);
            var position=new Vector3(.26f+u*4.3f+free*free*.46f,
                -free*(6.8f-fork)-.08f*Mathf.Sin(u*Mathf.PI),
                free*.66f+(.07f+.25f*free)*Mathf.Sin(u*12+free*2.4f));
            return (position,new Color(.97f,.97f,1,free));
        });
        var rail = new FoundryBrushMesh();
        rail.Patch(14,9,(u,v)=>
        {
            float angle=u*Circle;
            float radius=.12f+.08f*Mathf.Pow(Mathf.Abs(v*2-1),8);
            return (new Vector3(v*4.98f,.04f+Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius),
                Color.Lerp(barkLight,reedLight,.38f+.24f*Mathf.Cos(angle)));
        });
        Mesh silk=banner.Save("Heron swallowtail silk"), brass=rail.Save("Banner suspension rod");
        var crest=FoundryBrushMesh.Material("House of the Heron");
        var textile=AssetDatabase.LoadAssetAtPath<Texture2D>(TempestFoundryBuild.Art+"/Heron standard.png");
        if (!textile) throw new System.IO.FileNotFoundException("Missing heron standard textile");
        crest.SetTexture("_Crest",textile);
        crest.SetFloat("_UseCrest",1);
        crest.EnableKeyword("_WOVEN_CREST");
        EditorUtility.SetDirty(crest);
        void Standard(Vector3 at,float scale,float yaw)
        {
            Place(garden,silk,crest,at,scale,yaw);
            Place(garden,brass,paint,at,scale,yaw);
        }
        // Tall trees grow on the edge and on existing solid boiler roofs. The upper
        // galleries, relay landings, boss telegraphs and player camera lanes stay open.
        for (int side = -1; side <= 1; side += 2)
        for (int end = -1; end <= 1; end += 2)
        {
            Standard(new Vector3(side*72,13.1f,end*49),1.06f,side>0?170:-12);
            Standard(new Vector3(side*13,8.5f,end*107),.81f,side>0?-15:185);
            Place(garden, juniper, paint, new Vector3(side*39,4.56f,end*74),.88f,side*end*31);
            Place(garden, acacia, paint, new Vector3(side*31,4.56f,end*70),.65f,side*end*75);
            Place(garden, grass, paint, new Vector3(side*41,4.57f,end*73),1.08f,end*43);
            Place(garden, acacia, paint, new Vector3(side*118,2.9f,end*130),2.25f,end*46);
            Place(garden, juniper, paint, new Vector3(side*145,2.9f,end*90),1.88f,side*37);
            Place(garden, juniper, paint, new Vector3(side*68,2.9f,end*132),1.62f,end*73);
            Place(garden, grass, paint, new Vector3(side*69.5f,.02f,end*48),1.3f,end*61);
            Place(garden, grass, paint, new Vector3(side*26.8f,2.7f,end*34),.82f,side*39);
            Place(garden, grass, paint, new Vector3(side*15,.02f,end*107),1.12f,end*37);
        }
    }

    static FoundryBrushMesh Tree(int seed)
    {
        var mesh = new FoundryBrushMesh();
        var random = new System.Random(seed);
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
        var basePoint = new Vector3(0,-.23f,0);
        var junction = new Vector3(.92f,3.7f,.16f);
        Branch(mesh,basePoint,new Vector3(-1.28f,2.7f,0),junction,.64f,.31f);
        for (int i = 0; i < 6; i++)
        {
            float angle = i*2.39996f + seed;
            var direction = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Branch(mesh,basePoint+direction*Range(.95f,1.55f),basePoint+direction*.38f,
                basePoint+Vector3.up*.9f,.09f,.33f);
        }
        for (int i = 0; i < 8; i++)
        {
            float angle = i*2.39996f + seed*.5f;
            float tier = i / 7f;
            var side = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var anchor = Vector3.Lerp(new Vector3(-.20f,1.75f,0),junction,.35f + tier*.65f);
            var crown = junction + Vector3.up*(tier*3.2f-.10f) + Vector3.right*(.85f+tier*1.3f)
                + side*Range(2.3f,3.9f)*(1-.53f*tier);
            Branch(mesh,anchor,anchor + side*1.4f + Vector3.up*.23f,crown,.25f-tier*.08f,.07f);
            for (int k = 0; k < 4; k++)
            {
                var pos = crown + new Vector3(Range(-1f,1.2f),Range(-.15f,.25f),Range(-.95f,1.1f));
                Canopy(mesh,pos,Range(.94f,1.48f),Range(.8f,1.35f),angle+k*.7f);
            }
        }
        return mesh;
    }

    static void Branch(FoundryBrushMesh mesh,Vector3 start,Vector3 bow,Vector3 tip,float low,float high)
    {
        mesh.Patch(12,8,(u,v) =>
        {
            Vector3 first = Vector3.Lerp(start,bow,v), second = Vector3.Lerp(bow,tip,v);
            Vector3 tangent = (second-first).normalized;
            var side = Vector3.Cross(tangent,Vector3.forward).normalized;
            var back = Vector3.Cross(side,tangent);
            float a = -Circle*u;
            float radius = Mathf.Lerp(low,high,v)*(1+.09f*Mathf.Cos(3*a+v*1.4f));
            var p = Vector3.Lerp(first,second,v) + (side*Mathf.Cos(a)+back*Mathf.Sin(a))*radius;
            float stripe = .5f+.5f*Mathf.Sin(3*a+2*v+.4f*Mathf.Sin(a+v));
            return (p,Color.Lerp(bark,barkLight,.15f+.5f*stripe*stripe+.12f*v));
        });
    }

    static void Canopy(FoundryBrushMesh mesh,Vector3 center,float length,float width,float phase)
    {
        mesh.Patch(18,9,(u,v) =>
        {
            float a = Circle*u;
            float lat = (v-.5f)*Mathf.PI, y = Mathf.Sin(lat);
            float lobes = 1+.10f*Mathf.Sin(5*a+phase)+.045f*Mathf.Cos(8*a-phase);
            var p = new Vector3(Mathf.Cos(a)*length*1.62f,0,Mathf.Sin(a)*width)*Mathf.Cos(lat)*lobes;
            p.y = y*.72f + p.x*.15f + .11f*Mathf.Sin(3*a+phase)*Mathf.Cos(lat);
            float stroke = .5f+.5f*Mathf.Sin(4*a+phase+v*3);
            Color pigment = Color.Lerp(leafShade,leafBody,Mathf.SmoothStep(.08f,.94f,v));
            pigment = Color.Lerp(pigment,leafLight,Mathf.Clamp01((v-.43f)*1.45f)*(.35f+.55f*stroke));
            pigment.a = .28f+.45f*v;
            return (center+p,pigment);
        });
        // Continuous pointed leaf clusters break the scalloped outline of the crown.
        for (int i=0;i<9;i++)
        {
            float a=i*Circle/9+phase;
            var outward=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var start=center+new Vector3(outward.x*length*1.22f,.04f,outward.z*width*.88f);
            Blade(mesh,start,outward+Vector3.right*.34f,1.05f,.26f,.33f,leafBody,leafLight);
        }
    }

    static FoundryBrushMesh Reeds()
    {
        var mesh = new FoundryBrushMesh();
        for (int i=0;i<68;i++)
        {
            float a=i*2.39996f;
            var outward=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            float size=.6f+.45f*Mathf.Sin(i*6.751f);
            var p=outward*Mathf.Sqrt(i/68f)*1.35f;
            Blade(mesh,p,outward*size+Vector3.right*.62f,.52f+size,.09f+size*.08f,1.15f+size,reedShade,reedLight);
        }
        return mesh;
    }

    static void Blade(FoundryBrushMesh mesh,Vector3 start,Vector3 direction,float length,float width,
        float height,Color root,Color light)
    {
        var side = Vector3.Cross(direction,Vector3.up).normalized;
        mesh.Patch(2,5,(u,v) =>
        {
            float cross = 2*u-1;
            float breadth = Mathf.Sin(v*Mathf.PI)*width;
            var p=start+direction*(v*v*length)+side*(cross*breadth);
            p.y += height*(1.6f*v-.73f*v*v) + (1-Mathf.Abs(cross))*breadth*.42f;
            var pigment=Color.Lerp(root,light,Mathf.Clamp01(v*.86f+(u-.5f)*.23f));
            pigment.a = v;
            return (p,pigment);
        });
    }
}
