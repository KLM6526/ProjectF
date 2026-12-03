using UnityEngine;

// Shallow anatomical planes registered to the original front painting. Displace the
// unsplit sculpt so both sides of a UV seam retain the same nose and eyelid normals.
internal readonly struct HeroFaceSculpt
{
    readonly Vector2 dims, leftEye, rightEye, nose;
    readonly float pixelsPerMetre;
    readonly bool beak;
    internal bool Enabled=>pixelsPerMetre>0;

    HeroFaceSculpt(Vector2 dims,Vector2 leftEye,Vector2 rightEye,Vector2 nose,float scale,bool beak=false)
    {
        this.dims=dims;this.leftEye=leftEye;this.rightEye=rightEye;this.nose=nose;
        pixelsPerMetre=scale;this.beak=beak;
    }

    internal static HeroFaceSculpt For(string key)=>key switch
    {
        "wolf"=>new(new(622,1003),new(287,130),new(336,130),new(312,164),496),
        "fox" =>new(new(410,978),new(231,146),new(272,146),new(252,179),490),
        "owl" =>new(new(493,947),new(248,127),new(302,127),new(275,155),514,true),
        _=>default
    };

    static float Lobe(float x,float y,float width,float height)
    {
        x/=width;y/=height;
        return Mathf.Exp(-.5f*(x*x+y*y));
    }

    float Depth(float x,float y)
    {
        var eye=x<nose.x?leftEye:rightEye;
        float dx=(x-eye.x)*(x<nose.x?-1:1);
        float dy=y-eye.y;
        float socket=Lobe(dx,dy,beak?17:14,beak?15:9);
        float lid=Lobe(dx,dy+6+dx*.47f,beak?20:16,beak?5.2f:3.7f);
        float cheek=Lobe(dx-11,dy-15+dx*.16f,beak?14:17,beak?11:7);
        float bridge=Lobe(x-nose.x,y-(nose.y-11),beak?5.6f:8,beak?14:12);
        float tip=Lobe(x-nose.x,y-nose.y,beak?5:10,beak?10:5.8f);
        return -.005f*socket+.008f*lid+.0055f*cheek+.006f*bridge+(beak?.012f:.008f)*tip;
    }

    internal void Shape(Vector2 front,ref Vector3 position,ref Vector3 normal)
    {
        float x=front.x*dims.x-.5f,y=(1-front.y)*dims.y-.5f;
        if(normal.z<=0 || Mathf.Abs(x-nose.x)>79 || y<leftEye.y-35 || y>nose.y+33)return;
        float gate=Mathf.SmoothStep(0,1,Mathf.Clamp01(normal.z/.72f));
        position.z+=Depth(x,y)*gate;
        // Front projection runs right-to-left in model X and top-to-bottom in Y.
        float sx=(Depth(x+1,y)-Depth(x-1,y))*.5f*pixelsPerMetre*gate;
        float sy=(Depth(x,y+1)-Depth(x,y-1))*.5f*pixelsPerMetre*gate;
        normal=new Vector3(normal.x+normal.z*sx,normal.y+normal.z*sy,normal.z).normalized;
    }
}
