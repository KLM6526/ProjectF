using UnityEngine;

public static partial class ArenaFighterModel
{
    public const int PaintColumns=12;
    const int SwatchSize=128;

    static Vector2 AtlasPoint(int row,Paint paint,float u,float v)
    {
        if(paint==Paint.Forewing || paint==Paint.Hindwing)
            return new Vector2((8f+Mathf.Lerp(.035f,1.965f,v))/PaintColumns,
                (paint==Paint.Hindwing?.5f:0f)+Mathf.Lerp(.004f,.496f,u));
        // Leave a border for bilinear taps and mip filtering at distant capture points.
        const float margin=3.5f/SwatchSize;
        return new Vector2(((int)paint+Mathf.Lerp(margin,1f-margin,u))/PaintColumns,
            (row+Mathf.Lerp(margin,1f-margin,v))/Keys.Length);
    }

    public static Texture2D Sigils()
    {
        var tex=new Texture2D(PaintColumns,Keys.Length,TextureFormat.RGBA32,false)
        {
            name="Luminous enamel",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
        };
        for(int row=0;row<Keys.Length;row++)
        for(int x=0;x<PaintColumns;x++)
            tex.SetPixel(x,row,x==(int)Paint.Light ? Highlight(row) : Color.black);
        tex.Apply();
        return tex;
    }

    struct Pigment
    {
        public float wash, dark, light, ornament;
    }

    static float Ease(float a,float b,float x)
    {
        float k=Mathf.Clamp01((x-a)/(b-a));
        return k*k*(3f-2f*k);
    }
    static float Line(float distance,float width) => 1f-Ease(width*.55f,width,Mathf.Abs(distance));

    // A long, tapered gouache stroke. Its tip catches the light along one edge.
    static float Stroke(float u,float v,float x,float y,float length,float width,float bend)
    {
        float t=(y-v)/length;
        if(t<0||t>1)return 0;
        float curve=x+bend*(t*t-.22f*t);
        float dx=Mathf.Abs(Mathf.Repeat(u-curve+.5f,1f)-.5f);
        float profile=Mathf.Pow(Mathf.Max(0f,Mathf.Sin(t*Mathf.PI)),.72f)*width;
        return 1f-Ease(profile*.72f,profile+.006f,dx);
    }

    static Pigment Brush(Paint p,float u,float v)
    {
        float flow=Mathf.Sin(u*Mathf.PI*2f+.8f*Mathf.Sin(v*4.2f));
        float ribbon=Mathf.Sin(2f*Mathf.PI*(u*3f+v*.55f)+1.3f*flow);
        var a=new Pigment { wash=.28f+.55f*v+.10f*flow+.07f*ribbon };
        if(p==Paint.Fur||p==Paint.Shade||p==Paint.Cream)
        {
            for(int row=0;row<3;row++)
            for(int tuft=0;tuft<6;tuft++)
            {
                float hash=Mathf.Sin(row*1.7f+tuft*2.4f);
                float x=tuft/6f+(row%2)*.083f+hash*.018f;
                float y=1.15f-row*.32f+hash*.076f;
                float bend=.105f*Mathf.Sin(1.16f+tuft*.8f+row*.25f);
                float length=.35f+.08f*hash;
                a.dark=Mathf.Max(a.dark,Stroke(u,v,x,y,length,.059f+.013f*hash,bend)*.55f);
                a.light=Mathf.Max(a.light,Stroke(u,v,x+.023f,y+.035f,length*.76f,.034f,bend*.72f)*.57f);
            }
        }
        else if(p==Paint.Cloth)
        {
            // The crew's woven chevrons follow the hems of sashes and the folds of the mantles.
            float fold=Mathf.Cos(u*8f*Mathf.PI+Mathf.Sin(v*5.2f)*.8f);
            a.wash+=fold*.115f;
            float chevron=Mathf.Abs(Mathf.Repeat(u*4f+.5f,1f)-.5f)*2f;
            a.dark=.72f*Line(v-.24f-.14f*chevron,.052f)+.38f*Line(v-.8f,.036f);
            a.ornament=.88f*Line(v-.25f-.14f*chevron,.018f)+.7f*Line(v-.83f,.015f);
            a.light=.28f*Ease(.36f,.93f,fold)*Ease(.22f,.68f,v);
        }
        else if(p==Paint.Iron||p==Paint.Brass)
        {
            float reflection=Mathf.Repeat(u+.11f*Mathf.Sin(v*5f)+.13f*v,1f);
            a.wash=.27f+.45f*v+.20f*Mathf.Sin(reflection*6.283f);
            a.dark=.42f*Line(reflection-.73f,.095f)+.32f*Line(v-.18f,.038f);
            a.light=.60f*Line(reflection-.28f,.085f)+.55f*Line(v-.81f,.031f);
            a.ornament=.21f*Line(v-.23f,.015f);
        }
        else if(p==Paint.Light||p==Paint.Ink)
        {
            a.wash=.3f+.53f*v+.15f*flow;
            a.light=.37f*Line(v-.80f+.09f*flow,.07f);
        }
        return a;
    }

    static Color WingPaint(bool hind,float u,float v)
    {
        // Coordinates follow span from the thorax to the tip (u) and across each curved
        // panel from trailing to leading edge (v). Pigment sits on both faces of the membrane.
        Color blue=Parse("333262"),teal=Parse("36bba9"),plum=Parse("875288");
        Color mint=Parse("b7efcf"),amber=Parse("efb775"),ink=Parse("262247");
        float arabesque=.42f+.12f*Mathf.Sin(u*6.7f+.47f)+.07f*Mathf.Sin(u*12f);
        float wash=.20f+.50f*Ease(.02f,.90f,u)+.25f*v;
        Color c=Color.Lerp(blue,teal,wash);
        c=Color.Lerp(c,plum,(1f-Ease(arabesque-.15f,arabesque+.09f,v))*.87f);
        float fringe=Mathf.Min(v,1f-v);
        c=Color.Lerp(c,ink,1f-Ease(.035f,.16f,fringe));
        float vein=Mathf.Abs(Mathf.Sin(Mathf.PI*(v*(2.55f+u*.98f)+.54f*(1f-u)+.17f*Mathf.Sin(u*5f))));
        c=Color.Lerp(c,blue,.59f*Line(vein,.15f)*Ease(.06f,.32f,u));
        c=Color.Lerp(c,mint,.61f*Line(v-arabesque,.026f)+.60f*Line(fringe-.055f,.020f));
        float span=hind?.60f:.68f, across=hind?.48f:.54f;
        float dx=(u-span)/(hind?.124f:.149f);
        float dy=(v-across+.12f*(u-span))/(hind?.175f:.187f);
        float radius=Mathf.Sqrt(dx*dx+dy*dy);
        c=Color.Lerp(c,ink,1f-Ease(.98f,1.1f,radius));
        c=Color.Lerp(c,amber,Line(radius-.84f,.135f));
        c=Color.Lerp(c,mint,(1f-Ease(.32f,.44f,radius))*.92f);
        c=Color.Lerp(c,ink,1f-Ease(.15f,.24f,Mathf.Sqrt((dx-.12f)*(dx-.12f)+(dy+.09f)*(dy+.09f))));
        // Small pale dabs step around the trailing edge like scales.
        for(int i=0;i<6;i++)
        {
            float sx=(u-(.26f+i*.106f))/.022f;
            float sy=(v-(.14f+.025f*Mathf.Sin(i*.9f)))/.044f;
            c=Color.Lerp(c,amber,.8f*(1f-Ease(.68f,1.08f,sx*sx+sy*sy)));
        }
        return c;
    }

    public static Texture2D Palette(bool red,Texture2D swatches=null,Texture2D membranes=null)
    {
        int width=PaintColumns*SwatchSize,height=Keys.Length*SwatchSize;
        var pixels=new Color32[width*height];
        var tex=new Texture2D(width,height,TextureFormat.RGBA32,true)
        {
            name=red?"Ember painted vestments":"Tide painted vestments",filterMode=FilterMode.Trilinear,
            wrapMode=TextureWrapMode.Clamp,anisoLevel=2
        };
        var bases=new Color[Keys.Length,PaintColumns];
        Color shade=Parse("2d2749"),brass=Parse("e5aa64"),light=Parse("fff0bf");
        for(int row=0;row<Keys.Length;row++)
        {
            Color fur=Parse(Skin[row]);
            bases[row,0]=row==Index("wolf") ? Parse("637390") : fur;
            bases[row,1]=Color.Lerp(fur,Parse("232142"),.65f);
            bases[row,2]=Parse(Trim[row]);
            bases[row,3]=Parse("364b65");
            bases[row,4]=Parse(red?"da5843":"1ba99b");
            bases[row,5]=brass; bases[row,6]=Highlight(row);bases[row,7]=Parse("28233a");
            bases[row,10]=Parse("eadcc8"); bases[row,11]=Parse("674835");
        }
        for(int slot=0;slot<PaintColumns;slot++)
        for(int y=0;y<SwatchSize;y++)
        for(int x=0;x<SwatchSize;x++)
        {
            float u=Mathf.Clamp01((x-3f)/(SwatchSize-7f)),v=Mathf.Clamp01((y-3f)/(SwatchSize-7f));
            Paint p=(Paint)slot;
            if(p==Paint.Forewing||p==Paint.Hindwing) continue;
            var a=Brush(p,u,v);
            bool metal=p==Paint.Iron||p==Paint.Brass, fabric=p==Paint.Cloth||p==Paint.Linen;
            float sx=Mathf.Lerp(.02f,.48f,u)+(fabric||metal?.5f:0);
            float sy=Mathf.Lerp(.02f,.48f,v)+(fabric||p==Paint.Fur||p==Paint.Cream||p==Paint.Shade?.5f:0);
            Color study=swatches?swatches.GetPixelBilinear(sx,sy):Color.gray;
            float reference=fabric?.79f:metal?.57f:p==Paint.Leather?.32f:.49f;
            float brushValue=Mathf.Clamp(study.grayscale/ reference,.46f,1.49f);
            for(int row=0;row<Keys.Length;row++)
            {
                    Color b=bases[row,slot];
                    Color shadow=Color.Lerp(b*.65f,shade,p==Paint.Brass?.40f:.36f);
                    Color highlight=Color.Lerp(b,light,p==Paint.Iron?.32f:.43f);
                    Color color=Color.Lerp(shadow,b*1.035f,a.wash);
                    color=Color.Lerp(color,shadow*.81f,a.dark);
                    color=Color.Lerp(color,highlight,a.light);
                    color=Color.Lerp(color,brass,a.ornament);
                    if(swatches && p!=Paint.Light && p!=Paint.Ink)
                    {
                        Color painted=b*Mathf.Lerp(.63f,1.15f,v*.37f+.48f)*brushValue;
                        if(p==Paint.Leather || p==Paint.Linen || p==Paint.Brass)
                            painted=Color.Lerp(painted,study,p==Paint.Brass?.49f:.69f);
                        color=Color.Lerp(color,painted,p==Paint.Cloth?.65f:.83f);
                    }
                color.a=1;
                pixels[(row*SwatchSize+y)*width+slot*SwatchSize+x]=color;
            }
        }
        // The entire height of two columns belongs to the signature wings. Both
        // teams use the same membrane painting. The upper/lower edge maps to v.
        int wingLeft=8*SwatchSize, spanPixels=height/2;
        for(int y=0;y<height;y++)
        for(int x=0;x<2*SwatchSize;x++)
        {
            bool hind=y>=spanPixels;
            float span=Mathf.InverseLerp(.004f,.496f,(y%spanPixels)/(float)height);
            float chord=Mathf.InverseLerp(.035f,1.965f,x/(float)SwatchSize);
            var pigment=membranes ? membranes.GetPixelBilinear(Mathf.Lerp(.006f,.994f,span),
                (hind?0:.5f)+Mathf.Lerp(.008f,.492f,chord)) : WingPaint(hind,span,chord);
            pixels[y*width+wingLeft+x]=pigment;
        }
        tex.SetPixels32(pixels);tex.Apply();
        return tex;
    }
}
