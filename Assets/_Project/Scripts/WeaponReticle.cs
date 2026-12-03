using UnityEngine;
using UnityEngine.UI;

// A four-stroke sight around the existing centre dot, scaled with the HUD.
// Diagonal strokes appear only after the server accepts an impact.
public sealed class WeaponReticle : MaskableGraphic
{
    float gap, hit, load;
    RifleWeapon.Contact contact;
    static readonly Color Outline=new(.06f,.09f,.12f,.86f);
    static readonly Color White=new(.97f,.98f,.91f,.95f);
    static readonly Color Gold=new(1f,.73f,.22f);
    static readonly Color Mint=new(.40f,1f,.77f);

    public static WeaponReticle Install(Transform centre)
    {
        var go=new GameObject("Weapon sight",typeof(RectTransform),typeof(CanvasRenderer),typeof(WeaponReticle));
        var sight=go.GetComponent<WeaponReticle>();
        sight.rectTransform.SetParent(centre,false);
        sight.rectTransform.sizeDelta=new Vector2(80,80);
        sight.raycastTarget=false;
        return sight;
    }

    public void Display(RifleWeapon weapon)
    {
        float kick=Mathf.Clamp01(1f-(Time.time-weapon.LastShotTime)/.17f);
        float spread=(weapon.Aiming?7f:12f)+(weapon.IsCrossbow?6f:9f)*kick*kick;
        float flash=Mathf.Clamp01(1f-(Time.time-weapon.LastHitTime)/.28f);
        float progress=weapon.Reloading ? weapon.ReloadProgress : -1f;
        if (spread==gap && flash==hit && progress==load && contact==weapon.LastHit) return;
        gap=spread;hit=flash;load=progress;contact=weapon.LastHit;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(load>=0)
        {
            var start=new Vector2(-18,-18);
            Segment(vh,start,start+Vector2.right*36,4,Outline);
            if(load>.001f) Segment(vh,start,start+Vector2.right*(36*load),2,Mint);
            return;
        }
        for(int i=0;i<4;i++)
        {
            float theta=i*Mathf.PI*.5f;
            Vector2 dir=new(Mathf.Cos(theta),Mathf.Sin(theta));
            Stroke(vh,dir,gap,7,White);
            if(hit<=0f) continue;
            Color color=contact==RifleWeapon.Contact.WeakPoint?Gold:contact==RifleWeapon.Contact.Ally?Mint:White;
            color.a=hit;
            theta+=Mathf.PI*.25f;
            Stroke(vh,new Vector2(Mathf.Cos(theta),Mathf.Sin(theta)),7f,7f+4f*hit,color);
        }
    }

    static void Stroke(VertexHelper vh,Vector2 dir,float offset,float length,Color color)
    {
        Color outline=Outline; outline.a*=color.a;
        Segment(vh,dir*(offset-1f),dir*(offset+length+1f),4f,outline);
        Segment(vh,dir*offset,dir*(offset+length),2f,color);
    }

    static void Segment(VertexHelper vh,Vector2 a,Vector2 b,float width,Color color)
    {
        Vector2 n=Vector2.Perpendicular((b-a).normalized)*(.5f*width);
        int v=vh.currentVertCount;
        vh.AddVert(a-n,color,Vector2.zero);vh.AddVert(a+n,color,Vector2.zero);
        vh.AddVert(b+n,color,Vector2.zero);vh.AddVert(b-n,color,Vector2.zero);
        vh.AddTriangle(v,v+1,v+2);vh.AddTriangle(v,v+2,v+3);
    }
}
