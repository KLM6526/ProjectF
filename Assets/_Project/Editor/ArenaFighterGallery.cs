using System;
using System.IO;
using System.Net;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Three neutral studio views of every selectable production mesh, exported for art review.</summary>
public static class ArenaFighterGallery
{
    const string LibraryPath="Assets/_Project/Art/Characters/ArenaFigures/ArenaFighterLibrary.asset";
    const string Folder="Builds/FoundryQA/Painted/Heroes";
    const int PanelWidth=480,PanelHeight=576,Caption=64,SheetWidth=PanelWidth*3,SheetHeight=PanelHeight+Caption;
    static readonly Vector3[] Eyes={
        new Vector3(.45f,.12f,1).normalized,new Vector3(1,.075f,0).normalized,new Vector3(-.28f,.11f,-1).normalized
    };
    static readonly string[] Labels={"FRONT 3Q","SIDE","BACK"};
    static readonly string[] Alphabet={
        "0E11111F111111","1E11111E11111E","0F10101010100F","1E11111111111E","1F10101E10101F",
        "1F10101E101010","0F10101711110F","1111111F111111","0E04040404040E","0101010111110E",
        "11121418141211","1010101010101F","111B1515111111","11191915131311","0E11111111110E",
        "1E11111E101010","0E11111115120D","1E11111E141211","0F10100E01011E","1F040404040404",
        "1111111111110E","11111111110A04","11111115151B11","11110A040A1111","11110A04040404",
        "1F01020408101F","1E01010E01011E"
    };

    [MenuItem("ProjectF/Art/Export full cast turnarounds")]
    public static void Export()
    {
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(LibraryPath);
        if(!library)throw new InvalidOperationException("Bake the cast before exporting its studio views.");
        var palette=(Texture2D)library.teams[0].GetTexture("_BaseMap");
        var ink=palette.GetPixels32();
        Directory.CreateDirectory(Folder);
        var gallery=new StringBuilder();
        int columns=4,rows=Mathf.CeilToInt((float)Roster.Keys.Length/columns);
        int tileWidth=SheetWidth/4,tileHeight=SheetHeight/4+24;
        var contact=new Color32[columns*tileWidth*rows*tileHeight];
        Array.Fill(contact,new Color32(31,40,46,255));
        for(int i=0;i<Roster.Keys.Length;i++)
        {
            string key=Roster.Keys[i].ToLowerInvariant();
            int id=ArenaFighterModel.Index(key);
            var mesh=library.models[id];
            var paint=(Texture2D)library.MaterialFor(id,0).GetTexture("_BaseMap");
            bool authored=paint!=palette;
            var colors=authored?HeroSculptBake.ReadPigment(paint):ink;
            var bounds=new Rect[Eyes.Length];
            float scale=float.PositiveInfinity;
            for(int j=0;j<Eyes.Length;j++)
            {
                bounds[j]=ProjectedBounds(mesh,Eyes[j]);
                scale=Mathf.Min(scale,(PanelWidth-56)/bounds[j].width,(PanelHeight-68)/bounds[j].height);
            }
            var page=new Color32[SheetWidth*SheetHeight];
            Array.Fill(page,new Color32(31,40,46,255));
            for(int j=0;j<Eyes.Length;j++)
            {
                Vector3 eye=Eyes[j],right=Vector3.Cross(eye,Vector3.up).normalized,up=Vector3.Cross(right,eye);
                float focusY=bounds[j].yMin+(PanelHeight*.5f-31)/scale;
                var focus=right*bounds[j].center.x+up*focusY;
                Vector3 keyLight=(up*.82f+eye*.73f-right*.56f).normalized;
                Vector3 rim=(up*.54f-eye*.42f+right*.84f).normalized;
                var view=ArenaRosterPortraits.RenderStudio(mesh,colors,paint.width,paint.height,eye,focus,
                    PanelWidth,PanelHeight,scale,keyLight,rim,authored);
                try { Composite(view.GetPixels32(),page,j); }
                finally { Object.DestroyImmediate(view); }
                DrawText(page,SheetWidth,j*PanelWidth+23,24,Labels[j],3,new Color32(208,216,211,255));
            }
            string name=key+".png";
            WritePng(page,SheetWidth,SheetHeight,Path.Combine(Folder,name));
            int left=(i%columns)*tileWidth,bottom=(rows-1-i/columns)*tileHeight;
            for(int y=0;y<SheetHeight/4;y++)
            for(int x=0;x<tileWidth;x++)
            {
                int r=0,g=0,b=0;
                for(int iy=0;iy<4;iy++)
                for(int ix=0;ix<4;ix++)
                {
                    Color32 c=page[(y*4+iy)*SheetWidth+x*4+ix];
                    r+=c.r;g+=c.g;b+=c.b;
                }
                contact[(bottom+24+y)*columns*tileWidth+left+x]=new Color32((byte)(r/16),(byte)(g/16),(byte)(b/16),255);
            }
            DrawText(contact,columns*tileWidth,left+6,bottom+6,key.ToUpperInvariant(),2,new Color32(237,228,205,255));
            string asset="Assets/_Project/Tuning/Kit"+Roster.Keys[i]+".asset";
            var kit=AssetDatabase.LoadAssetAtPath<KitDef>(asset);
            string display=WebUtility.HtmlEncode(kit?kit.characterName:Roster.Keys[i]);
            gallery.Append("<figure><a href=\"").Append(name).Append("\"><img loading=\"lazy\" src=\"").Append(name)
                .Append("\" alt=\"").Append(display).Append(" 정면 사선, 측면, 뒷면\"></a><figcaption>")
                .Append(display).Append("</figcaption></figure>\n");
        }
        WritePng(contact,columns*tileWidth,rows*tileHeight,Path.Combine(Folder,"all-heroes.png"));
        string html="<!doctype html><html lang=\"ko\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>영웅 모델 턴어라운드</title>"+
            "<style>*{box-sizing:border-box}body{max-width:1680px;margin:auto;background:#20292d;color:#f3eee1;font:17px system-ui,sans-serif;padding:4vw}h1{font-size:clamp(27px,4vw,54px);margin:0 0 8px}p{color:#cad0c7;margin:0 0 30px}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,420px),1fr));gap:26px}figure{margin:0}img{display:block;width:100%;height:auto}figcaption{padding:9px 0;font-weight:650}a:focus-visible{outline:3px solid #eaad65;outline-offset:3px}</style>"+
            "<h1>영웅 모델 턴어라운드</h1><p>정면 사선 · 측면 · 뒷면. 이미지를 누르면 원본 크기로 볼 수 있습니다.</p><main>"+gallery+"</main></html>";
        File.WriteAllText(Path.Combine(Folder,"index.html"),html,new UTF8Encoding(false));
        Debug.Log($"[HERO GALLERY] {Roster.Keys.Length} production meshes, {Roster.Keys.Length*Eyes.Length} framed full-body views, {SheetWidth}×{SheetHeight} per character. {Folder}");
    }

    static Rect ProjectedBounds(Mesh mesh,Vector3 eye)
    {
        Vector3 right=Vector3.Cross(eye,Vector3.up).normalized,up=Vector3.Cross(right,eye);
        Vector2 lo=Vector2.one*float.PositiveInfinity,hi=Vector2.one*float.NegativeInfinity;
        foreach(var p in mesh.vertices)
        {
            var q=new Vector2(Vector3.Dot(right,p),Vector3.Dot(up,p));
            lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);
        }
        var rect=Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        if(!(rect.width>.1f&&rect.height>.1f&&rect.width<8&&rect.height<8))throw new InvalidDataException("Invalid model bounds: "+mesh.name);
        return rect;
    }

    static void Composite(Color32[] figure,Color32[] page,int panel)
    {
        int visible=0;
        for(int y=0;y<PanelHeight;y++)
        for(int x=0;x<PanelWidth;x++)
        {
            float u=(x+.5f)/PanelWidth,v=(y+.5f)/PanelHeight;
            Color wash=Color.Lerp(new Color(.72f,.76f,.75f),new Color(.88f,.86f,.79f),.23f+.53f*v+.18f*(1-u));
            float dx=(u-.5f)/.30f,dy=(y-29f)/8f;
            wash*=1f-.17f*Mathf.Exp(-dx*dx-dy*dy);
            Color32 pixel=figure[y*PanelWidth+x];
            if(pixel.a!=0)
            {
                visible++;
                if(x<4||y<4||x>PanelWidth-5||y>PanelHeight-5)throw new InvalidDataException("Gallery camera clipped a limb or weapon.");
            }
            Color composite=Color.Lerp(wash,pixel,pixel.a/255f);
            if(x==0&&panel>0)composite*=.78f;
            composite.a=1;
            page[(y+Caption)*SheetWidth+panel*PanelWidth+x]=composite;
        }
        if(visible<PanelWidth*PanelHeight*.02f)throw new InvalidDataException("Gallery camera rendered an empty figure.");
    }

    static void DrawText(Color32[] target,int stride,int left,int bottom,string label,int size,Color32 color)
    {
        foreach(char ch in label)
        {
            string glyph=ch>='A'&&ch<='Z'?Alphabet[ch-'A']:ch=='3'?Alphabet[26]:null;
            if(glyph!=null)for(int row=0;row<7;row++)
            {
                int bits=Convert.ToInt32(glyph.Substring(row*2,2),16);
                for(int col=0;col<5;col++)
                {
                    if((bits&(1<<(4-col)))==0)continue;
                    for(int y=0;y<size;y++)for(int x=0;x<size;x++)target[(bottom+(6-row)*size+y)*stride+left+col*size+x]=color;
                }
            }
            left+=6*size;
        }
    }
    static void WritePng(Color32[] pixels,int w,int h,string path)
    {
        var texture=new Texture2D(w,h,TextureFormat.RGB24,false);
        try
        {
            texture.SetPixels32(pixels);texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(texture); }
    }
}
