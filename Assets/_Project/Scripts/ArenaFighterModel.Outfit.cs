using System;
using UnityEngine;

public static partial class ArenaFighterModel
{
    sealed partial class Builder
    {
        // A continuous, slightly curved form with a taper at both joints. The width and
        // depth are independent, so exposed paws, a fitted calf and a loose trouser leg read differently.
        void Form(Bone bone,Paint p,Vector3 a,Vector3 b,Vector3 bend,Func<float,Vector2> radius,int sides=16,int steps=10)
        {
            Vector3 Spine(float t)=>Vector3.Lerp(a,b,t)+bend*Mathf.Sin(t*Mathf.PI);
            Vector3 Surface(float u,float h)
            {
                Vector3 axis=(b-a+bend*(Mathf.PI*Mathf.Cos(h*Mathf.PI))).normalized;
                Vector3 right=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;
                if(right.sqrMagnitude<.04f)right=Vector3.ProjectOnPlane(Vector3.forward,axis).normalized;
                Vector3 back=Vector3.Cross(axis,right);
                Vector2 extent=radius(h);
                return Spine(h)+right*(Mathf.Cos(Turn*u)*extent.x)+back*(Mathf.Sin(Turn*u)*extent.y);
            }
            Loft(bone,p,sides,steps,Spine,Surface);
        }

        static float Silhouette(float x,float middle,float width) => Mathf.Exp(-Mathf.Pow((x-middle)/width,2));

        // Sewn geometry follows the wolf reference: pale sleeveless jacket, dark continuous
        // overlap around the collar, turquoise obi, braided waist cord and loose dark trousers.
        void FieldUniform(string key,float bulk)
        {
            const Bone chest=Bone.Chest,pelvis=Bone.Pelvis;
            bool stocky=bulk>1.08f;
            float depth=stocky?1.11f:key=="bat"||key=="deer"?.88f:1;
            Vector3 Core(float t)=>new(0,.833f+.701f*t,-.012f+.013f*Mathf.Sin(t*Mathf.PI));
            Vector2 Shape(float t)
            {
                float w=.19f+.12f*Silhouette(t,.77f,.31f)+.016f*Silhouette(t,.05f,.14f);
                float neck=Mathf.SmoothStep(1,.40f,Mathf.InverseLerp(.79f,1,t));
                return new Vector2(w*neck*bulk,(.141f+.067f*Silhouette(t,.65f,.37f))*depth*neck);
            }
            Vector3 At(float angle,float h,float ease)
            {
                Vector2 radius=Shape(h);
                return Core(h)+new Vector3(Mathf.Sin(angle)*(radius.x+ease),0,Mathf.Cos(angle)*(radius.y+ease));
            }
            Loft(chest,Paint.Fur,30,20,Core,(u,h)=>At(u*Turn,h,0));
            // This pale diamond is the throat fur exposed inside the V neckline.
            Panel(chest,Paint.Cream,16,13,(u,h)=>
            {
                float half=.09f+.69f*Mathf.Sin(Mathf.PI*h*.69f);
                float a=(u*2-1)*half;
                return At(a,Mathf.Lerp(.50f,1,h),.0022f);
            },(u,h)=>Vector3.forward);
            for(int side=-1;side<=1;side+=2)
            {
                int s=side;
                float Seam(float h)=>Mathf.Lerp(s<0?-.90f:-.47f,.73f,h);
                Vector3 Jacket(float u,float v,float extra)
                {
                    float edge=Seam(v);
                    float angle=s*Mathf.Lerp(edge,Mathf.PI+.02f,u);
                    float armhole=.15f*Silhouette(Mathf.Abs(angle),1.56f,.48f);
                    float h=Mathf.Lerp(.055f,.985f-armhole,v);
                    float fold=.004f*Mathf.Sin(angle*9+3*v)*Mathf.Sin(Mathf.PI*v);
                    return At(angle,h,(s<0?.015f:.009f)+fold+extra);
                }
                Vector3 Out(float u,float h)
                {
                    float a=s*Mathf.Lerp(Seam(h),Mathf.PI,u);
                    return new Vector3(Mathf.Sin(a),.15f,Mathf.Cos(a));
                }
                Panel(chest,Paint.Linen,24,18,(u,h)=>Jacket(u,h,0),Out);
                // The ink lapels cross at the sternum before disappearing below the belt.
                Panel(chest,Paint.Ink,5,18,(u,h)=>Jacket(u*(.090f+.019f*h),h,.0030f),
                    (u,h)=>Out(u*.10f,h));
                Piping(chest,Paint.Shade,h=>Jacket(.091f+.019f*h,h,.0043f),h=>.0027f);
                // Shoulder binding faces the camera when the upper arms lift to attack.
                Piping(chest,Paint.Shade,t=>Jacket(t,1,.003f),t=>.0033f,30);
            }
            Hull(chest,Paint.Fur,new(0,1.497f,-.015f),new(.240f*bulk,.201f,.240f*depth));

            Hull(pelvis,Paint.Ink,new(0,.818f,-.01f),new(.469f*bulk,.289f,.335f*depth));
            Vector3 BeltAxis(float h)=>new(0,.867f+.147f*h,0);
            Vector3 Sash(float u,float h)
            {
                float angle=Turn*u;
                float shape=.97f+.045f*Mathf.Sin(h*3*Mathf.PI+.4f*Mathf.Sin(angle*2));
                return BeltAxis(h)+new Vector3(Mathf.Sin(angle)*.221f*bulk*shape,
                    .021f*Mathf.Sin(angle+.7f),Mathf.Cos(angle)*.180f*depth*shape);
            }
            Loft(pelvis,Paint.Cloth,30,10,BeltAxis,Sash);
            for(int strand=0;strand<2;strand++)
            {
                int n=strand;
                Vector3 Cord(float t)
                {
                    float angle=Turn*t, twist=angle*12f+n*Mathf.PI;
                    return new Vector3(Mathf.Sin(angle)*(.224f*bulk+.006f*Mathf.Cos(twist)),
                        .929f+.018f*Mathf.Sin(angle+.2f)+.0068f*Mathf.Sin(twist),
                        Mathf.Cos(angle)*(.184f*depth+.006f*Mathf.Cos(twist)));
                }
                Piping(pelvis,n==0?Paint.Leather:Paint.Shade,Cord,t=>.0095f,90);
            }
            Vector3 clasp=new(.105f*bulk,.939f,.172f*depth);
            Piping(pelvis,Paint.Brass,t=>clasp+new Vector3(.044f*Mathf.Sin(t*Turn),
                .052f*Mathf.Cos(t*Turn),-.018f*Mathf.Sin(t*Turn)),t=>.008f,24);
            for(int strip=0;strip<2;strip++)
            {
                int n=strip;
                Vector3 start=n==0?new(.083f*bulk,.912f,.169f*depth):new(-.158f*bulk,.914f,-.12f);
                Vector3 end=n==0?new(.18f*bulk,.530f,.203f):new(-.247f*bulk,.596f,-.231f);
                Vector3 Axis(float h)=>Vector3.Lerp(start,end,h)+new Vector3(n==0?-.039f:.031f,0,.027f)*Mathf.Sin(h*Mathf.PI);
                Vector3 Cloth(float u,float h)
                {
                    float wave=Mathf.Sin(u*Turn);
                    return Axis(h)+new Vector3(.073f*(1f-.18f*h)*Mathf.Cos(Turn*u),.026f*h*Mathf.Cos(Turn*u),
                        (.012f+.006f*Mathf.Sin(h*3f))*wave);
                }
                Loft(pelvis,Paint.Cloth,12,10,Axis,Cloth);
            }
        }

        void FieldLimbs(string key,int s,float bulk)
        {
            Bone arm=s<0?Bone.LeftArm:Bone.RightArm,hand=s<0?Bone.LeftForearm:Bone.RightForearm;
            Bone leg=s<0?Bone.LeftThigh:Bone.RightThigh,shin=s<0?Bone.LeftShin:Bone.RightShin;
            bool paw=key=="wolf"||key=="fox"||key=="tiger"||key=="lion"||key=="bear"||key=="panda"||key=="rabbit";
            float shoulderX=.269f*bulk;
            float muscle=key=="rabbit"||key=="bat"||key=="deer"?.83f:bulk;
            Paint fur=key=="panda"?Paint.Ink:Paint.Fur;
            Vector3 shoulder=new(s*shoulderX,1.429f,-.016f),elbow=new(s*.386f,1.121f,.029f);
            Vector3 wrist=new(s*.419f,.931f,.115f);
            Form(arm,fur,shoulder,elbow,new(s*.034f,-.013f,-.014f),t=>new Vector2(
                (.057f+.053f*Silhouette(t,.23f,.30f)+.027f*Silhouette(t,.62f,.25f))*muscle,
                (.061f+.060f*Silhouette(t,.27f,.30f)+.037f*Silhouette(t,.63f,.23f))*muscle));
            for(int lockId=0;lockId<3;lockId++)
            {
                float n=lockId*.043f;
                Fin(arm,fur,shoulder+new Vector3(s*.028f,.017f,-.086f+n),
                    shoulder+new Vector3(s*.079f,-.058f,-.085f+n),
                    shoulder+new Vector3(s*(.143f-n*.25f),-.088f+.013f*lockId,-.075f+n),.025f);
            }
            Form(hand,fur,elbow,wrist,new(s*.012f,0,-.012f),
                t=>Vector2.one*(.057f+.038f*Silhouette(t,.35f,.33f))*muscle);
            // A dark cuff under a teal silk band, with a pointed brass guard on the outer forearm.
            Vector3 cuffA=Vector3.Lerp(elbow,wrist,.21f),cuffB=Vector3.Lerp(elbow,wrist,.89f);
            Form(hand,Paint.Leather,cuffA,cuffB,Vector3.zero,t=>Vector2.one*(.088f-.012f*t)*muscle);
            Form(hand,Paint.Cloth,Vector3.Lerp(cuffA,cuffB,.17f),Vector3.Lerp(cuffA,cuffB,.78f),Vector3.zero,
                t=>Vector2.one*(.091f-.008f*t)*muscle);
            Vector3 guard=(cuffA+cuffB)*.5f+new Vector3(s*.075f*muscle,0,.017f);
            Fin(hand,Paint.Brass,guard+new Vector3(-s*.011f,.056f,-.052f),guard+new Vector3(s*.004f,.059f,.050f),
                guard+new Vector3(s*.019f,-.090f,.025f),.023f);
            Form(hand,fur,wrist,new(s*.425f,.833f,.153f),new(s*.005f,0,.006f),t=>new Vector2(
                (.054f+.027f*Mathf.Sin(Mathf.PI*t))*.99f,(.051f+.027f*Mathf.Sin(Mathf.PI*t))*.94f));
            for(int finger=0;finger<3;finger++)
            {
                float dx=(finger-1)*.036f;
                Vector3 root=new(s*.425f+dx,.862f,.164f);
                Vector3 tip=root+new Vector3(dx*.28f,-.08f+.011f*Mathf.Abs(finger-1),.050f);
                Form(hand,Paint.Leather,root,tip,new(0,-.004f,.021f),t=>Vector2.one*Mathf.Lerp(.025f,.015f,t),10,6);
                Fin(hand,Paint.Cream,tip+new Vector3(-.011f,.012f,.006f),tip+new Vector3(.011f,.012f,.006f),
                    tip+new Vector3(dx*.2f,-.012f,.037f),.012f);
            }
            Vector3 hip=new(s*.152f,.842f,0),knee=new(s*.173f,.431f,.048f);
            Form(leg,Paint.Ink,hip,knee,new(s*.012f,-.014f,-.009f),t=>new Vector2(
                (.095f+.057f*Silhouette(t,.42f,.40f)-.026f*t)*bulk,
                (.094f+.053f*Silhouette(t,.44f,.48f)-.019f*t)*bulk),20,12);
            // Compression at the knee and a backward hock produce a planted digitigrade profile.
            Vector3 hock=new(s*.181f,.252f,-.064f),ankle=new(s*.179f,.098f,.011f);
            Form(shin,Paint.Cloth,knee,hock,new(s*.005f,0,.002f),
                t=>Vector2.one*(.077f-.012f*t+.013f*Mathf.Sin(t*Mathf.PI*3))*muscle,16,11);
            Form(shin,Paint.Linen,hock,ankle,new(0,-.011f,-.009f),t=>
                new Vector2(.067f-.003f*t+.005f*Mathf.Sin(t*Mathf.PI*4),.079f-.012f*t)*muscle,16,11);
            Vector3 foot=new(s*.181f,.043f,.152f);
            Form(shin,fur,ankle,foot,new(0,-.006f,-.006f),t=>new Vector2(
                (.053f+.038f*Mathf.Sin(Mathf.PI*t*.75f))*muscle,.043f+.012f*Mathf.Sin(t*Mathf.PI)));
            int toes=paw?3:2;
            for(int n=0;n<toes;n++)
            {
                float dx=(n-(toes-1)*.5f)*.048f;
                Vector3 root=foot+new Vector3(dx,.002f,-.044f),point=foot+new Vector3(dx*1.17f,-.004f,.044f-.009f*Mathf.Abs(dx)/.05f);
                Form(shin,fur,root,point,new(0,.014f,0),t=>new Vector2(.030f+.004f*Mathf.Sin(Mathf.PI*t),.019f+.011f*Mathf.Sin(Mathf.PI*t)),10,6);
                Fin(shin,Paint.Ink,point+new Vector3(-.014f,.011f,-.004f),point+new Vector3(.014f,.011f,-.004f),
                    point+new Vector3(dx*.14f,-.012f,.037f),.012f);
            }
        }
    }
}
