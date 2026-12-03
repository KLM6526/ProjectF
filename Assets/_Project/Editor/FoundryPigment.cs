using UnityEditor;
using UnityEngine;

// A packed brush plate is laid down once per surface family. Red carries the
// body colour, green the dark cut, and blue the broken dry-brush highlight.
internal static class FoundryPigment
{
    const int Size=512;
    const float Tau=2*Mathf.PI;
    internal enum Surface { Paving, Canyon, Enamel }

    public static void BindMinerals(Material material, bool courtyard)
    {
        var wash=AssetDatabase.LoadAssetAtPath<Texture2D>(TempestFoundryBuild.Art+"/Mineral wash.png");
        if(!wash) throw new System.IO.FileNotFoundException("Missing landscape mineral wash.");
        if(courtyard)
        {
            // ThreeGateScenery batches have UVs in world metres * 0.16.
            material.SetTexture("_DetailAlbedoMap",wash);
            material.SetTextureScale("_DetailAlbedoMap",Vector2.one/(136f*.16f));
            material.SetTextureOffset("_DetailAlbedoMap",new Vector2(.5f,.5f));
            material.SetFloat("_DetailAlbedoMapScale",1f);
            material.DisableKeyword("_DETAIL_SCALED");
            material.EnableKeyword("_DETAIL_MULX2");
        }
        else material.SetTexture("_MineralWash",wash);
    }

    public static Texture2D Bake(Surface surface)
    {
        string name=surface+" brush plate";
        string path=TempestFoundryBuild.Art+"/"+name+".asset";
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        bool create=!texture;
        if(create) texture=new Texture2D(Size,Size,TextureFormat.RGBA32,true,true){name=name};
        var p=new Color32[Size*Size];
        for(int y=0;y<Size;y++) for(int x=0;x<Size;x++)
        {
            float u=(x+.5f)/Size,v=(y+.5f)/Size;
            float wash=Noise(u,v,4,3,23),grain=Noise(u+.07f,v-.28f,41,62,54);
            float val=.27f+.42f*wash+.13f*grain,cut=0,edge=0;
            if(surface==Surface.Paving)
            {
                // A bonded pavement of large dressed slabs. Stonecutters left
                // the top lip irregular; alternate courses are offset.
                float sx=u+(.5f-Noise(u,v,12,9,35))*.013f;
                float sy=v+(.5f-Noise(u,v,9,14,12))*.018f;
                float rowCoord=sy*5;
                int row=Mathf.FloorToInt(rowCoord);
                float xx=sx*3.0f+((Mod(row,5)%2!=0)?.51f:.02f)+.08f*Mathf.Sin(Tau*Mod(row,5)/5);
                int col=Mathf.FloorToInt(xx);
                float fx=xx-col,fy=rowCoord-row;
                float d=Mathf.Min(Mathf.Min(fx,1-fx)*1.45f,Mathf.Min(fy,1-fy));
                cut=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.006f,.029f,d)))*.85f;
                float bevel=Mathf.Min(fx*1.45f,1-fy);
                edge=(1-Mathf.Clamp01(Mathf.Abs(bevel-.032f)/.029f))*(.30f+.55f*grain);
                val+=.21f*(Hash(Mod(col,3),Mod(row,5),27)-.5f);
            }
            if(surface==Surface.Canyon)
            {
                float drift=.027f*Mathf.Sin(u*Tau)+.018f*Mathf.Sin(u*Tau*2+1.8f)+.012f*Mathf.Sin(u*Tau*4-v*Tau);
                float layer=(v+drift)*3f+.14f*(wash-.5f);
                float f=Mathf.Repeat(layer,1),g=Mathf.Repeat((v+drift*.35f)*8+.23f*wash,1);
                float exposed=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.41f,.73f,Noise(u,v,4,6,91)));
                float veins=Noise(u+drift*.34f,v,13,2,76);
                cut+=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.015f,.13f,f)))*(.06f+.34f*exposed);
                cut+=Mathf.Max(0,veins-.62f)*.51f*wash;
                edge+=(1-Mathf.Clamp01(Mathf.Abs(f-.929f)/.043f))*(.05f+.53f*exposed)*grain;
                edge+=(1-Mathf.Clamp01(Mathf.Abs(g-.86f)/.049f))*.33f*exposed;
                val+=.14f*(f-.46f)+.30f*(veins-.50f);
            }
            p[x+Size*y]=new Color(val,cut,edge,1);
        }
        var random=new System.Random(743+(int)surface*307);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        // Lay broad overlapping gouache shapes first, then split-bristle marks
        // and the finer scratches. Each stroke wraps across the tile boundary.
        for(int pass=0;pass<3;pass++)
        {
            int count=pass==0?110:pass==1?460:720;
            for(int i=0;i<count;i++)
            {
                float cast=Range(-1,1);
                float length=pass==0?Range(55,178):pass==1?Range(18,73):Range(5,34);
                float width=pass==0?Range(4,15):pass==1?Range(1,4):Range(.55f,1.42f);
                float slope=surface==Surface.Canyon?Range(-.25f,.15f):surface==Surface.Paving?Range(-.64f,-.20f):Range(-.36f,-.11f);
                Stroke(p,Range(0,Size),Range(0,Size),length,width,slope,Range(-1,1)*width,.12f+Range(0,.30f),cast);
            }
        }
        texture.SetPixels32(p); texture.wrapMode=TextureWrapMode.Repeat;
        texture.anisoLevel=6; texture.filterMode=FilterMode.Trilinear; texture.Apply(true,false);
        if(create) AssetDatabase.CreateAsset(texture,path); else EditorUtility.SetDirty(texture);
        return texture;
    }

    static void Stroke(Color32[] pixels,float ox,float oy,float length,float width,float slope,float bend,float opacity,float tint)
    {
        for(int dx=0;dx<length;dx++)
        {
            float t=dx/length;
            float envelope=Mathf.Sin(t*Mathf.PI);
            float extent=width*Mathf.Sqrt(envelope)*(.70f+.3f*t);
            float center=oy+dx*slope+bend*envelope;
            for(int y=Mathf.FloorToInt(center-extent);y<=Mathf.CeilToInt(center+extent);y++)
            {
                float bristle=(y-center)/Mathf.Max(.1f,extent);
                float amount=(1-Mathf.Clamp01(Mathf.Abs(bristle)))*opacity*(.73f+.27f*Mathf.Sin(bristle*13+2*t));
                int index=Mod(Mathf.FloorToInt(ox+dx),Size)+Mod(y,Size)*Size;
                Color c=pixels[index];
                c.r=Mathf.Clamp01(c.r+amount*tint*.49f);
                c.b=Mathf.Clamp01(c.b+amount*Mathf.Max(0,tint-.15f)*.38f);
                pixels[index]=c;
            }
        }
    }

    static int Mod(int n,int period)=>(n%period+period)%period;
    static float Hash(int x,int y,int seed)
    {
        unchecked
        {
            uint n=(uint)(x*1274126177+y*374761393+seed*668265263);
            n=(n^(n>>13))*2246822519u;
            return ((n^(n>>16))&65535)/65535f;
        }
    }
    static float Noise(float u,float v,int cols,int rows,int seed)
    {
        float xx=u*cols,yy=v*rows;
        int x=Mathf.FloorToInt(xx),y=Mathf.FloorToInt(yy);
        float fx=Mathf.SmoothStep(0,1,xx-x),fy=Mathf.SmoothStep(0,1,yy-y);
        return Mathf.Lerp(Mathf.Lerp(Hash(Mod(x,cols),Mod(y,rows),seed),Hash(Mod(x+1,cols),Mod(y,rows),seed),fx),
            Mathf.Lerp(Hash(Mod(x,cols),Mod(y+1,rows),seed),Hash(Mod(x+1,cols),Mod(y+1,rows),seed),fx),fy);
    }
}
