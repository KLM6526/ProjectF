using System;
using UnityEngine;

public static partial class ArenaFighterModel
{
    sealed partial class Builder
    {
        // Profiles from the back of the skull through the stop, bridge and nose pad.
        // Each entry carries axial position, center height, cheek breadth and crown height.
        static readonly Vector4[] CanidSections={
            new(-.237f,1.719f,.008f,.012f),new(-.183f,1.729f,.144f,.140f),
            new(-.099f,1.745f,.191f,.177f),new(-.009f,1.749f,.207f,.185f),
            new(.087f,1.738f,.179f,.155f),new(.163f,1.708f,.131f,.111f),
            new(.230f,1.681f,.102f,.077f),new(.291f,1.666f,.088f,.058f),
            new(.343f,1.661f,.072f,.045f),new(.376f,1.668f,.049f,.027f)
        };
        static Vector4 CanidSection(float t)
        {
            float p=Mathf.Clamp01(t)*(CanidSections.Length-1);
            int i=Mathf.Min((int)p,CanidSections.Length-2);
            float f=p-i;
            Vector4 a=CanidSections[Mathf.Max(0,i-1)],b=CanidSections[i],c=CanidSections[i+1],
                d=CanidSections[Mathf.Min(CanidSections.Length-1,i+2)];
            return .5f*(2*b+(-a+c)*f+(2*a-5*b+4*c-d)*f*f+(-a+3*b-3*c+d)*f*f*f);
        }
        static Vector3 CanidSkin(float angle,float t,bool fox)
        {
            Vector4 p=CanidSection(t);
            return new Vector3(Mathf.Sin(angle)*p.z*(fox?.91f:1f),p.y+Mathf.Cos(angle)*p.w,p.x*(fox?.93f:1f));
        }

        void Panel(Bone bone,Paint paint,int across,int along,Func<float,float,Vector3> sample,
            Func<float,float,Vector3> facing)
        {
            for(int j=0;j<=along;j++)
            for(int i=0;i<=across;i++)
            {
                float u=(float)i/across,h=(float)j/along;
                Vector3 du=sample(Mathf.Min(1,u+.002f),h)-sample(Mathf.Max(0,u-.002f),h);
                Vector3 dv=sample(u,Mathf.Min(1,h+.002f))-sample(u,Mathf.Max(0,h-.002f));
                Vector3 cross=Vector3.Cross(du,dv);
                Vector3 outside=facing(u,h).normalized;
                Vector3 normal=cross.sqrMagnitude < 1e-22f ? outside : cross/cross.magnitude;
                if(Vector3.Dot(normal,outside)<0)normal=-normal;
                int ix=Point(bone,paint,sample(u,h),normal,u,h);
                if(i>0&&j>0){Triangle(ix-across-2,ix-across-1,ix);Triangle(ix-across-2,ix,ix-1);}
            }
        }
        void Piping(Bone bone,Paint p,Func<float,Vector3> line,Func<float,float> size,int steps=14)
        {
            Vector3 Sample(float u,float h)
            {
                var dir=(line(Mathf.Min(1,h+.003f))-line(Mathf.Max(0,h-.003f))).normalized;
                var right=Vector3.Cross(dir,Mathf.Abs(dir.y)<.84f?Vector3.up:Vector3.forward).normalized;
                var up=Vector3.Cross(dir,right);
                return line(h)+(right*Mathf.Cos(Turn*u)+up*Mathf.Sin(Turn*u))*size(h);
            }
            Loft(bone,p,8,steps,line,Sample);
        }

        void CanidHead(bool fox)
        {
            const Bone head=Bone.Head;
            for(int side=-1;side<=1;side+=2)
            {
                int s=side;
                for(int strip=0;strip<2;strip++)
                {
                    int band=strip;
                    float Angle(float u,float h)
                    {
                        // The blue forehead comes down the bridge in a V; the pale cheek sweeps up under each eye.
                        float border=1.68f-.61f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.80f,h))
                            +.11f*Mathf.Sin(h*3*Mathf.PI);
                        return s*(band==0?Mathf.Lerp(0,border,u):Mathf.Lerp(border,Mathf.PI,u));
                    }
                    Panel(head,strip==0?Paint.Fur:Paint.Cream,14,28,
                        (u,h)=>CanidSkin(Angle(u,h),h,fox),
                        (u,h)=>new Vector3(Mathf.Sin(Angle(u,h)),Mathf.Cos(Angle(u,h)),h*.75f-.24f));
                }
                CanidEye(s,fox);
                CanidEar(s,fox);
                float breadth=fox?.92f:1f;
                for(int i=0;i<5;i++)
                {
                    float h=i*.043f;
                    Vector3 baseA=new(s*(.115f+i*.006f)*breadth,1.858f-h,-.110f);
                    Vector3 baseB=new(s*(.183f+i*.002f)*breadth,1.820f-h,.067f-.021f*i);
                    Vector3 point=new(s*(.246f+.036f*Mathf.Sin(i*.83f))*breadth,
                        1.832f-i*.064f,-.207f-.017f*i);
                    Fin(head,i>=2&&i<4?Paint.Cream:Paint.Fur,baseA,baseB,point,.046f);
                }
                // A mouth drawn onto the surface of the white muzzle ends under the cheek.
                Vector3 Lip(float h)
                {
                    float t=Mathf.Lerp(.985f,.526f,h);
                    Vector3 point=CanidSkin(s*(1.92f+.27f*Mathf.Sin(Mathf.PI*h)-.47f*h),t,fox);
                    return point+new Vector3(s*.0018f,-.0007f,.0015f);
                }
                Piping(head,Paint.Ink,Lip,h=>.0012f+.0025f*Mathf.Sin(Mathf.PI*h));
                for(int whisker=0;whisker<4;whisker++)
                {
                    float t=.72f+.052f*(whisker%3),angle=1.46f+(whisker/3)*.16f;
                    var dot=CanidSkin(s*angle,t,fox);
                    Hull(head,Paint.Shade,dot+new Vector3(s*.0018f,0,.001f),new(.006f,.005f,.006f));
                }
            }
            // Taper the lower part of the black leather nose pad, as on the original turnaround.
            Vector3 NoseSpine(float h) => new(0,1.650f+h*.061f,(fox?.341f:.365f)+.014f*Mathf.Sin(h*Mathf.PI));
            Vector3 Nose(float u,float h)
            {
                float r=.001f+Mathf.Sin(h*Mathf.PI)*.45f+.5f*h;
                return NoseSpine(h)+new Vector3(.074f*r*Mathf.Cos(u*Turn),0,.043f*r*Mathf.Sin(u*Turn));
            }
            Loft(head,Paint.Ink,20,9,NoseSpine,Nose);
        }

        void CanidEye(int s,bool fox)
        {
            const Bone head=Bone.Head;
            Vector3 Normal(float u,float h) => new(s*.74f,.20f,.69f);
            Vector3 Base(float u,float h,float offset)
            {
                float z=Mathf.Lerp(.617f,.375f,u);
                float arc=Mathf.Sqrt(Mathf.Max(0,Mathf.Sin(Mathf.PI*u)));
                float angle=Mathf.Lerp(.85f,1.16f,u)+(h-.5f)*arc*.33f;
                return CanidSkin(s*angle,z,fox)+Normal(u,h)*offset;
            }
            // Almond outline lies directly on the sloping temple. The iris is clipped inside both lids.
            Panel(head,Paint.Ink,18,6,(u,v)=>Base(u,v,.0022f),Normal);
            Panel(head,Paint.Cream,16,5,(u,v)=>Base(.072f+.856f*u,.23f+.65f*v,.0033f),Normal);
            void Iris(Paint p,float cx,float cy,float width,float height,float distance)
            {
                Vector3 Disk(float u,float r)
                {
                    float angle=Turn*u;
                    return Base(cx+width*r*Mathf.Sin(angle),cy+height*r*Mathf.Cos(angle),distance);
                }
                Panel(head,p,16,3,Disk,Normal);
            }
            Iris(Paint.Brass,.415f,.555f,.187f,.298f,.0047f);
            Iris(Paint.Ink,.398f,.534f,.071f,.232f,.0058f);
            Iris(Paint.Cream,.362f,.416f,.044f,.077f,.0068f);
            // The curved dark upper lid has a longer outside corner than the lower lid.
            Piping(head,Paint.Shade,t=>Base(t,.04f,.0039f),t=>.0015f+.0045f*Mathf.Sin(t*Mathf.PI));
            Panel(head,Paint.Shade,18,5,(u,v)=>Base(.025f+.973f*u,-.42f+.47f*v,.0055f),Normal);
        }

        void CanidEar(int s,bool fox)
        {
            const Bone head=Bone.Head;
            Vector3 left=new(s*.055f,1.865f,-.023f),right=new(s*.224f,1.786f,-.113f);
            Vector3 tip=new(s*(fox?.267f:.210f),fox?2.165f:2.116f,-.138f);
            Vector3 Ear(float u,float h,float face)
            {
                Vector3 root=Vector3.Lerp(left,right,u);
                Vector3 apex=Vector3.Lerp(root,tip,Mathf.Pow(h,1.05f));
                float cup=Mathf.Sin(u*Mathf.PI)*(1-h);
                apex.z+=face*(.020f*(1-h)+.038f*cup)-.020f*Mathf.Sin(Mathf.PI*h);
                apex.x+=s*(.014f-.034f*u)*Mathf.Sin(h*Mathf.PI);
                return apex;
            }
            for(int face=-1;face<=1;face+=2)
            {
                int f=face;
                Panel(head,Paint.Fur,12,14,(u,h)=>Ear(u,h,f),(u,h)=>new Vector3(s*.15f,.1f,f));
            }
            Panel(head,Paint.Shade,12,12,(u,h)=>
                Ear(.10f+.80f*u,.08f+.80f*h,1)+Vector3.forward*.0016f,(u,h)=>Vector3.forward);
            Panel(head,Paint.Cream,12,12,(u,h)=>
                Ear(.19f+.62f*u,.105f+.70f*h,1)+Vector3.forward*.0031f,(u,h)=>Vector3.forward);
            for(int n=0;n<3;n++)
                Fin(head,Paint.Cream,Ear(.25f+n*.14f,0,1),Ear(.42f+n*.13f,0,1),
                    Ear(.24f+n*.18f,.25f+n*.043f,1)+Vector3.forward*.006f,.008f);
        }
    }
}
