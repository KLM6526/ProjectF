using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Orthographic studio thumbnails rendered from the shipped neutral mesh. A CPU pass gives identical art in batch/no-graphics builds.</summary>
public static class ArenaRosterPortraits
{
    const int Size=256;
    const int Samples=2;
    static readonly Vector3 Eye=new Vector3(.37f,.13f,.92f).normalized;
    static readonly Vector3 Key=new Vector3(-.58f,.82f,.76f).normalized;
    static readonly Vector3 Rim=new Vector3(.84f,.54f,-.42f).normalized;

    public static void Bake(ArenaFighterLibrary library,string art)
    {
        string folder=art+"/Portraits";
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(art,"Portraits");
        var atlas=(Texture2D)library.teams[0].GetTexture("_BaseMap");
        var ink=atlas.GetPixels32();
        int columns = Mathf.CeilToInt(Mathf.Sqrt(Roster.Keys.Length));
        int rows = Mathf.CeilToInt((float)Roster.Keys.Length / columns);
        var sheet = new Texture2D(Size*columns, Size*rows, TextureFormat.RGB24, false);
        for(int i=0;i<Roster.Keys.Length;i++)
        {
            string key=Roster.Keys[i].ToLowerInvariant();
            int model=ArenaFighterModel.Index(key);
            var paint=(Texture2D)library.MaterialFor(model,0).GetTexture("_BaseMap");
            bool authored=paint!=atlas;
            var image=Render(library.models[model],authored?HeroSculptBake.ReadPigment(paint):ink,
                paint.width,paint.height,key=="moth",authored);
            string path=folder+"/"+key+".png";
            byte[] bytes=image.EncodeToPNG();
            if(!File.Exists(path)||!File.ReadAllBytes(path).SequenceEqual(bytes))
                File.WriteAllBytes(path,bytes);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single||
                importer.mipmapEnabled||importer.textureCompression!=TextureImporterCompression.Uncompressed)
            {
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;
                importer.mipmapEnabled=false;
                importer.alphaIsTransparency=true;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            string kitPath="Assets/_Project/Tuning/Kit"+char.ToUpperInvariant(key[0])+key.Substring(1)+".asset";
            var kit=AssetDatabase.LoadAssetAtPath<KitDef>(kitPath);
            if(!kit)throw new System.InvalidOperationException("Missing kit for portrait: "+kitPath);
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if(!sprite)throw new System.InvalidOperationException("Portrait sprite import failed: "+path);
            if(kit.portrait!=sprite){kit.portrait=sprite;EditorUtility.SetDirty(kit);}
            var composite=image.GetPixels32();
            for(int y=0;y<Size;y++)
            for(int x=0;x<Size;x++)
            {
                int at=y*Size+x;
                var bg=Color.Lerp(new Color(.065f,.105f,.135f),new Color(.16f,.22f,.24f),.6f*y/Size+.4f*(1f-x/(float)Size));
                if(x<2||y<2||x>Size-3||y>Size-3)bg*=.63f;
                composite[at]=Color.Lerp(bg,composite[at],composite[at].a/255f);
            }
            sheet.SetPixels32((i%columns)*Size,(rows-1-i/columns)*Size,Size,Size,composite);
            Object.DestroyImmediate(image);
        }
        sheet.Apply();
        Directory.CreateDirectory("Builds/FoundryQA");
        File.WriteAllBytes("Builds/FoundryQA/arena-roster.png",sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
    }

    // Returns unpremultiplied alpha with edge coverage and a narrow ink silhouette for card readability.
    static Texture2D Render(Mesh mesh,Color32[] atlas,int atlasWidth,int atlasHeight,bool wideWings,bool authored)
    {
        float frame=wideWings?1.72f:1.33f;
        var focus=new Vector3(0,wideWings?1.52f:1.59f,0);
        return RenderStudio(mesh,atlas,atlasWidth,atlasHeight,Eye,focus,
            Size,Size,Size/frame,Key,Rim,authored);
    }

    internal static Texture2D RenderStudio(Mesh mesh,Color32[] atlas,int atlasWidth,int atlasHeight,
        Vector3 eye,Vector3 focus,int width,int height,float pixelsPerUnit,Vector3 key,Vector3 rimDirection,bool authored=false)
    {
        int pixelWidth=width*Samples,pixelHeight=height*Samples,count=pixelWidth*pixelHeight;
        Vector3 right=Vector3.Cross(eye,Vector3.up).normalized;
        Vector3 up=Vector3.Cross(right,eye);
        var z=new float[count];
        var pixels=new Color32[count];
        for(int i=0;i<count;i++)z[i]=float.NegativeInfinity;
        var v=mesh.vertices;var uv=mesh.uv;var tri=mesh.triangles;var normals=mesh.normals;
        var region=mesh.uv2;
        var gear=region.Length==0?null:AssetDatabase.LoadAssetAtPath<Texture2D>(HeroEquipmentBake.Pigment);
        var gearColors=gear?HeroSculptBake.ReadPigment(gear):null;
        var proj=new Vector3[v.Length];

        for(int i=0;i<v.Length;i++)
        {
            Vector3 delta=v[i]-focus;
            proj[i]=new Vector3(pixelWidth*.5f+Vector3.Dot(delta,right)*pixelsPerUnit*Samples,pixelHeight*.5f+Vector3.Dot(delta,up)*pixelsPerUnit*Samples,Vector3.Dot(delta,eye));
        }

        for(int t=0;t<tri.Length;t+=3)
        {
            int a=tri[t],b=tri[t+1],c=tri[t+2];
            Vector3 normal=Vector3.Cross(v[b]-v[a],v[c]-v[a]).normalized;
            if(Vector3.Dot(normal,eye)<=0)continue;
            var p=proj[a];var q=proj[b];var r=proj[c];
            float area=(q.x-p.x)*(r.y-p.y)-(q.y-p.y)*(r.x-p.x);
            if(Mathf.Abs(area)<.0001f)continue;
            int x0=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(p.x,Mathf.Min(q.x,r.x))));
            int x1=Mathf.Min(pixelWidth-1,Mathf.CeilToInt(Mathf.Max(p.x,Mathf.Max(q.x,r.x))));
            int y0=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(p.y,Mathf.Min(q.y,r.y))));
            int y1=Mathf.Min(pixelHeight-1,Mathf.CeilToInt(Mathf.Max(p.y,Mathf.Max(q.y,r.y))));
            bool glowing=!authored && (int)(uv[a].x*ArenaFighterModel.PaintColumns)==6;
            bool equipment=gearColors!=null&&region[a].x>.5f;
            int w=equipment?gear.width:atlasWidth,h=equipment?gear.height:atlasHeight;
            var pigment=equipment?gearColors:atlas;
            for(int y=y0;y<=y1;y++)
            for(int x=x0;x<=x1;x++)
            {
                float dx=x+.5f-p.x,dy=y+.5f-p.y;
                float wb=(dx*(r.y-p.y)-dy*(r.x-p.x))/area;
                float wc=((q.x-p.x)*dy-(q.y-p.y)*dx)/area;
                float wa=1-wb-wc;
                if(wa<0||wb<0||wc<0)continue;
                float depth=p.z*wa+q.z*wb+r.z*wc;
                int at=y*pixelWidth+x;
                if(depth<=z[at])continue;
                z[at]=depth;
                Vector2 sample=uv[a]*wa+uv[b]*wb+uv[c]*wc;
                int px=Mathf.Clamp((int)(sample.x*w),0,w-1);
                int py=Mathf.Clamp((int)(sample.y*h),0,h-1);
                var n=(normals[a]*wa+normals[b]*wb+normals[c]*wc).normalized;
                float diffuse=Mathf.Clamp01(Vector3.Dot(n,key));
                float rim=Mathf.Clamp01(Vector3.Dot(n,rimDirection));
                Color albedo=pigment[py*w+px];
                Color tone=authored?albedo*(.90f+.13f*diffuse):
                    albedo*(.76f+.36f*diffuse)+new Color(.035f,.047f,.065f)*rim;
                if(glowing)tone=Color.Lerp(albedo,Color.white,.15f);
                tone.a=1;
                pixels[at]=tone;
            }
        }
        var small=new Color32[width*height];
        Color32 ink=new Color32(36,47,51,255);
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int nr=0,ng=0,nb=0,n=0;
            for(int dy=0;dy<Samples;dy++)for(int dx=0;dx<Samples;dx++)
            {
                int xx=x*Samples+dx,yy=y*Samples+dy,at=yy*pixelWidth+xx;
                Color32 color=pixels[at];
                if(color.a==0 && xx>2&&yy>2&&xx<pixelWidth-3&&yy<pixelHeight-3 &&
                    (pixels[at+2].a!=0||pixels[at-2].a!=0||pixels[at+2*pixelWidth].a!=0||pixels[at-2*pixelWidth].a!=0))color=ink;
                if(color.a==0)continue;
                nr+=color.r;ng+=color.g;nb+=color.b;n++;
            }
            if(n>0)small[y*width+x]=new Color32((byte)(nr/n),(byte)(ng/n),(byte)(nb/n),(byte)(255*n/(Samples*Samples)));
        }
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
        texture.SetPixels32(small);texture.Apply();
        return texture;
    }
}

