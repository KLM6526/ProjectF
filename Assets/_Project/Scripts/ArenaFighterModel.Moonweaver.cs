using System;
using UnityEngine;

public static partial class ArenaFighterModel
{
    sealed partial class Builder
    {
        // A veiled luna moth: the skirt, silk lapels, tapering mask and four separate membranes
        // define the figure. The same joints that carry the other heroes drive her sleeves and wings.
        void Moonweaver()
        {
            MoonDress();
            MoonHood();
            for(int side=-1;side<=1;side+=2)
            {
                MoonSleeve(side);
                MoonLeg(side);
                MoonAntenna(side);
                MoonCompoundEye(side);
                MoonMembrane(side,false);
                MoonMembrane(side,true);
            }
        }

        // A section swept along a Bezier curve. The preferred width direction is projected
        // onto each section to carry the long edge of a lapel or a feather through the bend.
        void MoonSweep(Bone bone,Paint paint,Vector3 start,Vector3 c1,Vector3 c2,Vector3 end,
            Vector3 breadth,Func<float,float> width,Func<float,float> depth,int sides=12,int rings=12)
        {
            Vector3 Spine(float t) => Cubic(start,c1,c2,end,t);
            Vector3 Sample(float u,float t)
            {
                Vector3 axis=(Spine(Mathf.Clamp01(t+.003f))-Spine(Mathf.Clamp01(t-.003f))).normalized;
                Vector3 right=breadth-Vector3.Dot(breadth,axis)*axis;
                if(right.sqrMagnitude<.0001f)
                    right=Vector3.Cross(axis,Mathf.Abs(axis.z)<.84f?Vector3.forward:Vector3.right);
                right.Normalize();
                Vector3 normal=Vector3.Cross(right,axis);
                return Spine(t)+right*(Mathf.Cos(u*Turn)*Mathf.Max(.0007f,width(t)))+
                    normal*(Mathf.Sin(u*Turn)*Mathf.Max(.0007f,depth(t)));
            }
            Loft(bone,paint,sides,rings,Spine,Sample);
        }

        void MoonDress()
        {
            const Bone chest=Bone.Chest,hips=Bone.Pelvis;
            Vector3 Bodice(float t) => new(0,.83f+.70f*t,-.036f+.041f*t);
            Vector3 Silk(float u,float t)
            {
                float a=(u-.5f)*Turn, bust=Mathf.Sin(Mathf.PI*t);
                float waist=.057f*Mathf.Sin(1.30f*Mathf.PI*Mathf.Min(.78f,t));
                float neck=1f-.57f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.77f,1,t));
                return Bodice(t)+new Vector3(Mathf.Sin(a)*(.151f+.123f*t-waist)*neck,0,
                    Mathf.Cos(a)*(.112f+.050f*bust)*neck);
            }
            Loft(chest,Paint.Shade,28,15,Bodice,Silk);

            // Fluted bell, lifted in front for the insect feet and trailing behind in soft folds.
            Vector3 SkirtAxis(float t) => new(0,Mathf.Lerp(.93f,.313f,t),-.025f-.097f*t*t);
            Vector3 Skirt(float u,float t)
            {
                float a=(u-.5f)*Turn,front=Mathf.Cos(a);
                float hem=(.225f*front+.049f*Mathf.Cos(5*a-.52f))*Mathf.Pow(t,1.6f);
                float fold=(.022f*Mathf.Cos(7*a+.87f*t)+.011f*Mathf.Sin(3*a-.27f))*t*t;
                float flare=.143f+.18f*Mathf.SmoothStep(0,1,t);
                return SkirtAxis(t)+new Vector3(Mathf.Sin(a)*(flare+fold),hem,
                    Mathf.Cos(a)*(.117f+.143f*t*t+fold));
            }
            Loft(hips,Paint.Shade,36,14,SkirtAxis,Skirt);
            // The embroidered hem follows the changing height of each silk fold.
            for(int band=0;band<2;band++)
            {
                const int steps=64;
                for(int i=0;i<=steps;i++)
                for(int j=0;j<2;j++)
                {
                    float u=(float)i/steps;
                    float t=(band==0?.911f:.957f)+j*(band==0?.011f:.025f);
                    Vector3 tangential=Skirt(u+.001f,t)-Skirt(u-.001f,t);
                    Vector3 vertical=Skirt(u,t+.001f)-Skirt(u,t-.001f);
                    Vector3 normal=Vector3.Cross(tangential,vertical);
                    normal=normal/Mathf.Max(1e-12f,normal.magnitude);
                    if(Vector3.Dot(normal,Skirt(u,t)-SkirtAxis(t))<0)normal=-normal;
                    int at=Point(hips,band==0?Paint.Brass:Paint.Linen,Skirt(u,t)+normal*.004f,normal,u,j);
                    if(i>0&&j==1){Triangle(at-3,at-2,at);Triangle(at-3,at,at-1);}
                }
            }

            for(int s=-1;s<=1;s+=2)
            {
                Vector3 P(float x,float y,float z) => new(s*x,y,z);
                // Broad ivory surplice meets under the rib cage, leaving a midnight keyhole at the neck.
                MoonSweep(chest,Paint.Linen,P(.092f,1.514f,.043f),P(.239f,1.412f,.113f),
                    P(.124f,1.257f,.171f),P(-.124f,1.061f,.155f),Vector3.right,
                    t=>.039f+.057f*Mathf.Sin(Mathf.PI*t),t=>.017f+.015f*Mathf.Sin(Mathf.PI*t));
                MoonSweep(chest,Paint.Brass,P(.092f,1.502f,.067f),P(.179f,1.431f,.154f),
                    P(.078f,1.261f,.191f),P(-.141f,1.074f,.173f),Vector3.right,t=>.008f,t=>.007f,8,11);
                // Teal side gores have a paler, pointed silk lining at the hem.
                MoonSweep(hips,Paint.Cloth,P(.068f,.96f,.114f),P(.263f,.94f,.127f),
                    P(.326f,.50f,.138f),P(.273f,.305f,.118f),new Vector3(s,.1f,-.30f),
                    t=>(.079f+.066f*Mathf.Sin(Mathf.PI*t))*(1f-.96f*t*t),t=>.038f*(1f-.94f*t),16);
                MoonSweep(hips,Paint.Brass,P(.110f,.881f,.151f),P(.160f,.756f,.191f),
                    P(.264f,.527f,.199f),P(.271f,.323f,.127f),Vector3.right,
                    t=>.009f*(1-.80f*t),t=>.006f,7,11);
                // A swallowtail stole on the rear is visible from the chase camera.
                MoonSweep(chest,Paint.Cloth,P(.096f,1.485f,-.103f),P(.204f,1.254f,-.211f),
                    P(.135f,.80f,-.323f),P(.358f,.43f,-.354f),
                    new Vector3(s,.15f,.16f),t=>(.087f+.061f*Mathf.Sin(Mathf.PI*t))*(1f-.96f*t*t),
                    t=>.036f*(1-.86f*t),14,16);
                MoonSweep(chest,Paint.Linen,P(.069f,1.475f,-.117f),P(.090f,1.219f,-.259f),
                    P(.163f,.701f,-.334f),P(.352f,.428f,-.356f),Vector3.right,
                    t=>.014f*(1f-.91f*t),t=>.008f*(1-.80f*t),8);
            }
            // The leather sash is fitted to the narrow waist with a wrapped brass line.
            Vector3 Belt(float t) => new(0,.914f+.139f*t,-.021f);
            Vector3 Wrap(float u,float t)
            {
                float a=(u-.5f)*Turn;
                return Belt(t)+new Vector3(Mathf.Sin(a)*(.165f-.015f*t),.029f*Mathf.Sin(a),
                    Mathf.Cos(a)*(.143f+.014f*Mathf.Sin(t*Mathf.PI)));
            }
            Loft(chest,Paint.Leather,24,4,Belt,Wrap);
            Fin(chest,Paint.Brass,new(-.038f,1.017f,.144f),new(.039f,1.014f,.144f),new(0,.94f,.161f),.015f);
            Fin(chest,Paint.Light,new(-.014f,1.002f,.161f),new(.015f,1.001f,.160f),new(.003f,.963f,.170f),.007f);
            // A short, segmented abdomen connects the visible wing roots.
            MoonSweep(Bone.Tail,Paint.Fur,new(0,.855f,-.121f),new(0,.844f,-.280f),
                new(0,.70f,-.345f),new(0,.52f,-.34f),Vector3.right,
                t=>(.067f+.066f*Mathf.Sin(Mathf.PI*t))*(1-.92f*t*t),t=>.066f*(1-.89f*t),16);
        }

        void MoonHood()
        {
            const Bone head=Bone.Head;
            // An open, pointed silk hood. Its leading hem arches over the brow and drops
            // beside both cheekbones; the triangular hollow reveals the moon mask.
            Vector3 HoodAxis(float t)=>new(0,1.482f+.58f*t,-.047f-.061f*t*t);
            Vector3 Hood(float u,float t)
            {
                float a=(u-.5f)*Turn,front=Mathf.Max(0,Mathf.Cos(a));
                float narrow=.98f-.95f*Mathf.Pow(t,2.22f);
                float lower=Mathf.Lerp(.145f,.238f,Mathf.Sin(t*Mathf.PI));
                var c=HoodAxis(t);
                float recessed=.145f*front*front*(1-t);
                return c+new Vector3(Mathf.Sin(a)*lower*narrow,
                    .252f*front*front*(1-t)*(1-t),Mathf.Cos(a)*(.189f-.024f*t)*narrow-recessed);
            }
            Loft(head,Paint.Cloth,32,16,HoodAxis,Hood);
            // A moon in couched bronze thread sits on the nape. Its curve follows the hood's curvature.
            void Embroider(Paint pigment,Func<float,Vector2> needle,float width)
            {
                Vector3 Line(float h)
                {
                    Vector2 st=needle(h);
                    return Hood(st.x,st.y)+new Vector3(Mathf.Sin((st.x-.5f)*Turn)*.003f,0,-.005f);
                }
                Vector3 Thread(float u,float h)
                {
                    Vector3 tangent=(Line(Mathf.Clamp01(h+.001f))-Line(Mathf.Clamp01(h-.001f))).normalized;
                    var across=Vector3.Cross(Vector3.back,tangent).normalized;
                    float taper=.05f+.95f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(h*Mathf.PI)),.64f);
                    return Line(h)+taper*(across*(width*Mathf.Cos(u*Turn))+Vector3.back*(.004f*Mathf.Sin(u*Turn)));
                }
                Loft(head,pigment,8,15,Line,Thread);
            }
            Embroider(Paint.Brass,h=>
            {
                float a=Mathf.Lerp(45f,315f,h)*Mathf.Deg2Rad;
                return new Vector2(.066f*Mathf.Cos(a),.53f+.139f*Mathf.Sin(a));
            },.012f);
            for(int s=-1;s<=1;s+=2)
                Embroider(Paint.Linen,h=>new Vector2(s*(.04f+.142f*h),.29f+.11f*h+.026f*Mathf.Sin(h*Mathf.PI)),.006f);
            // Sculpted tapered faceplate with a narrow jaw, high temples and a central raised brow.
            Vector3 MaskAxis(float t)=>new(0,1.535f+.337f*t,.100f+.024f*Mathf.Sin(Mathf.PI*t));
            Vector3 Mask(float u,float t)
            {
                float a=(u-.5f)*Turn;
                float width=(.056f+.161f*Mathf.Pow(Mathf.Sin(t*Mathf.PI*.81f),.82f))*(1-.25f*t);
                float z=.041f+.086f*Mathf.Sin(t*Mathf.PI);
                return MaskAxis(t)+new Vector3(Mathf.Sin(a)*width,0,Mathf.Cos(a)*z);
            }
            Loft(head,Paint.Cream,32,14,MaskAxis,Mask);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 P(float x,float y,float z)=>new(s*x,y,z);
                MoonSweep(head,Paint.Brass,P(.009f,1.909f,.048f),P(.108f,1.890f,.168f),
                    P(.209f,1.824f,.169f),P(.216f,1.566f,.009f),Vector3.up,
                    t=>(.014f+.013f*Mathf.Sin(Mathf.PI*t))*(1-.86f*t),t=>.011f*(1-.83f*t),9);
                // Small paired palps and sweep of cheek scales preserve the insect jaw beneath the compound eyes.
                MoonSweep(head,Paint.Fur,P(.157f,1.710f,.188f),P(.152f,1.672f,.211f),P(.082f,1.636f,.220f),
                    P(.044f,1.594f,.192f),new Vector3(s,.42f,0),
                    t=>(.012f+.010f*Mathf.Sin(t*Mathf.PI))*(1-.94f*t),t=>.009f*(1-.9f*t),10,10);
                MoonSweep(head,Paint.Brass,P(.029f,1.663f,.245f),P(.016f,1.639f,.257f),P(.059f,1.609f,.241f),
                    P(.070f,1.629f,.227f),Vector3.right,t=>.009f*(1-.88f*t),t=>.007f*(1-.86f*t),9,10);
                // Pale feathery scales turn outward around the throat in a moth's ruff.
                for(int i=0;i<3;i++)
                {
                    float z=.096f-i*.066f;
                    MoonSweep(Bone.Chest,i==1?Paint.Fur:Paint.Cream,P(.087f,1.54f,z),P(.157f,1.55f,z+.01f),
                        P(.259f+i*.018f,1.47f,z-.025f),P(.240f+i*.026f,1.399f+i*.016f,z-.046f),
                        Vector3.forward,t=>(.049f+.026f*Mathf.Sin(Mathf.PI*t))*(1-.97f*t*t),
                        t=>(.031f+.012f*Mathf.Sin(Mathf.PI*t))*(1-.93f*t),10,8);
                }
            }
            Fin(head,Paint.Brass,new(-.046f,1.839f,.158f),new(.045f,1.840f,.158f),new(0,1.729f,.268f),.011f);
            Fin(head,Paint.Fur,new(-.019f,1.778f,.244f),new(.018f,1.778f,.244f),new(0,1.607f,.186f),.014f);
        }

        void MoonCompoundEye(int side)
        {
            // Closed almond sections follow the brow; the dark upper rim and small lower crescent read in profile.
            Vector3 P(float x,float y,float z)=>new(side*x,y,z);
            void Lens(Paint paint,float width,float depth,float dz,float height,float inset)
            {
                Vector3 A(float t)=>Cubic(P(.022f+inset,1.729f+height,.229f+dz),P(.063f,1.737f+height,.251f+dz),
                    P(.140f,1.763f+height,.223f+dz),P(.19f-inset,1.797f+height,.152f+dz),t);
                Vector3 Surface(float u,float t)
                {
                    float bell=.008f+.992f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.72f);
                    return A(t)+new Vector3(.22f*side*Mathf.Sin(u*Turn)*depth,
                        Mathf.Cos(u*Turn)*width,Mathf.Sin(u*Turn)*depth)*bell;
                }
                Loft(Bone.Head,paint,16,14,A,Surface);
            }
            Lens(Paint.Shade,.060f,.022f,.008f,0,0);
            Lens(Paint.Iron,.047f,.017f,.023f,.002f,.005f);
            Lens(Paint.Light,.032f,.014f,.035f,.001f,.013f);
            MoonSweep(Bone.Head,Paint.Ink,P(.101f,1.775f,.275f),P(.095f,1.764f,.277f),
                P(.085f,1.746f,.279f),P(.079f,1.731f,.276f),Vector3.right,
                t=>.008f*Mathf.Sin(t*Mathf.PI),t=>.004f,8,7);
        }

        void MoonAntenna(int side)
        {
            Vector3 P(float x,float y,float z)=>new(side*x,y,z);
            Vector3 a=P(.104f,1.884f,.018f),b=P(.176f,2.085f,.031f),c=P(.337f,2.205f,-.042f),d=P(.349f,2.321f,-.179f);
            MoonSweep(Bone.Head,Paint.Brass,a,b,c,d,Vector3.right,t=>.018f*(1-.9f*t),t=>.014f*(1-.9f*t),10,15);
            for(int n=0;n<8;n++)
            {
                float t=.12f+.103f*n, leaf=Mathf.Sin(t*Mathf.PI);
                Vector3 root=Cubic(a,b,c,d,t);
                Vector3 end=root+P(.052f+.081f*leaf,.029f+.052f*t,-.025f-.030f*leaf);
                MoonSweep(Bone.Head,n%3==0?Paint.Cream:Paint.Fur,root,
                    root+P(.021f,-.003f,.001f),end+P(-.012f,-.045f,.003f),end,Vector3.up,
                    h=>(.006f+.007f*leaf)*(1-.95f*h),h=>.006f*(1-.94f*h),7,5);
            }
        }

        void MoonSleeve(int side)
        {
            Vector3 P(float x,float y,float z)=>new(side*x,y,z);
            Bone arm=side<0?Bone.LeftArm:Bone.RightArm, hand=side<0?Bone.LeftForearm:Bone.RightForearm;
            MoonSweep(arm,Paint.Fur,P(.269f,1.452f,0),P(.324f,1.44f,-.013f),P(.362f,1.25f,.007f),
                P(.398f,1.101f,.045f),Vector3.right,t=>.056f-.021f*t,t=>.062f-.024f*t);
            // Curved sleeves bell out away from the wrist into a hanging pointed banner.
            MoonSweep(arm,Paint.Linen,P(.247f,1.448f,-.007f),P(.313f,1.471f,-.022f),
                P(.365f,1.308f,-.063f),P(.423f,1.199f,-.116f),Vector3.forward,
                t=>(.099f+.043f*Mathf.Sin(t*Mathf.PI))*(1-.93f*t*t),t=>.056f*(1-.88f*t));
            MoonSweep(hand,Paint.Cloth,P(.389f,1.133f,.036f),P(.43f,1.091f,.053f),
                P(.472f,.997f,.078f),P(.45f,.906f,.139f),Vector3.right,
                t=>.044f+.047f*t,t=>.042f+.031f*t);
            MoonSweep(hand,Paint.Cloth,P(.417f,1.059f,.014f),P(.501f,.991f,-.035f),
                P(.541f,.84f,-.083f),P(.488f,.747f,-.090f),Vector3.right,
                t=>(.046f+.032f*Mathf.Sin(t*Mathf.PI))*(1-.94f*t*t),t=>.024f*(1-.92f*t));
            MoonSweep(hand,Paint.Leather,P(.44f,.946f,.126f),P(.448f,.928f,.127f),P(.458f,.912f,.137f),
                P(.456f,.889f,.143f),Vector3.right,t=>.076f-.016f*t,t=>.061f-.011f*t,12,4);
            // Slim chitin palm and three articulated, tapered fingers instead of a spherical hand.
            MoonSweep(hand,Paint.Fur,P(.455f,.915f,.139f),P(.451f,.882f,.165f),
                P(.466f,.858f,.180f),P(.471f,.829f,.196f),Vector3.right,
                t=>.036f+.016f*Mathf.Sin(t*Mathf.PI),t=>.022f+.008f*Mathf.Sin(t*Mathf.PI),12,9);
            for(int n=0;n<3;n++)
            {
                float x=.472f+(n-1)*.032f;
                MoonSweep(hand,Paint.Cream,P(x,.848f,.183f),P(x+.007f,.808f,.213f),
                    P(x+(n-1)*.008f,.808f,.248f),P(x+(n-1)*.015f-.008f,.830f+(n==1?-.012f:0),.254f),
                    Vector3.right,t=>.013f*(1-.90f*t),t=>.011f*(1-.91f*t),8,6);
            }
        }

        void MoonLeg(int side)
        {
            Vector3 P(float x,float y,float z)=>new(side*x,y,z);
            Bone thigh=side<0?Bone.LeftThigh:Bone.RightThigh,shin=side<0?Bone.LeftShin:Bone.RightShin;
            MoonSweep(thigh,Paint.Leather,P(.122f,.858f,-.02f),P(.159f,.746f,.004f),P(.160f,.56f,.024f),
                P(.171f,.42f,.037f),Vector3.right,t=>.060f-.028f*t,t=>.059f-.026f*t);
            MoonSweep(shin,Paint.Fur,P(.170f,.451f,.033f),P(.177f,.363f,.041f),
                P(.171f,.245f,-.071f),P(.171f,.167f,-.062f),Vector3.right,t=>.046f-.023f*t,t=>.048f-.022f*t);
            MoonSweep(shin,Paint.Brass,P(.173f,.178f,-.068f),P(.168f,.144f,-.044f),
                P(.187f,.09f,.064f),P(.190f,.071f,.126f),Vector3.right,
                t=>.030f-.015f*t,t=>.035f-.021f*t);
            MoonSweep(shin,Paint.Iron,P(.19f,.086f,.092f),P(.191f,.061f,.142f),
                P(.208f,.056f,.182f),P(.201f,.068f,.205f),Vector3.right,t=>.037f*(1-.94f*t),t=>.023f*(1-.95f*t),10,7);
        }

        void MoonMembrane(int side,bool hind)
        {
            Bone wing=side<0?Bone.LeftWing:Bone.RightWing;
            Vector3 P(float x,float y,float z)=>new(side*x,y,z);
            Vector3 root=hind?P(.137f,1.363f,-.177f):P(.140f,1.427f,-.129f);
            Vector3 tip=hind?P(.901f,.28f,-.480f):P(1.245f,2.224f,-.367f);
            Vector3 Edges(float u,bool high)
            {
                if(!hind&&high)return Cubic(root,P(.345f,1.865f,-.138f),P(.829f,2.245f,-.270f),tip,u);
                if(!hind)
                {
                    var notch=P(.851f,1.495f,-.387f);
                    return u<.64f?Cubic(root,P(.36f,1.295f,-.203f),P(.642f,1.275f,-.348f),notch,u/.64f):
                        Cubic(notch,P(1.045f,1.567f,-.416f),P(1.110f,1.802f,-.38f),tip,(u-.64f)/.36f);
                }
                var bend=high?P(.923f,1.264f,-.394f):P(.571f,.841f,-.413f);
                if(high)return u<.49f?Cubic(root,P(.406f,1.376f,-.243f),P(.814f,1.493f,-.348f),bend,u/.49f):
                    Cubic(bend,P(.989f,.978f,-.438f),P(.696f,.54f,-.509f),tip,(u-.49f)/.51f);
                return u<.49f?Cubic(root,P(.199f,1.140f,-.330f),P(.293f,.833f,-.39f),bend,u/.49f):
                    Cubic(bend,P(.719f,.857f,-.401f),P(.642f,.396f,-.495f),tip,(u-.49f)/.51f);
            }
            Vector3 Position(float u,float h,int facing)
            {
                var lo=Edges(u,false);var hi=Edges(u,true);
                float span=Mathf.Sin(u*Mathf.PI);
                float scallop=Mathf.Sin(Mathf.PI*(hind?5:6)*u);
                lo.y+=.045f*span*scallop*scallop;
                Vector3 pos=Vector3.Lerp(lo,hi,h);
                pos.z+=Mathf.Sin(Mathf.PI*h)*span*(.077f+.012f*facing)-.012f*span;
                return pos;
            }
            const int spanSteps=32,chordSteps=11;
            for(int facing=-1;facing<=1;facing+=2)
            for(int i=0;i<=spanSteps;i++)
            for(int j=0;j<=chordSteps;j++)
            {
                float u=(float)i/spanSteps,h=(float)j/chordSteps,safe=Mathf.Clamp(u,.008f,.992f);
                Vector3 width=Position(safe+.002f,h,facing)-Position(safe-.002f,h,facing);
                Vector3 height=Position(safe,Mathf.Clamp01(h+.003f),facing)-Position(safe,Mathf.Clamp01(h-.003f),facing);
                Vector3 n=Vector3.Cross(width,height);
                n=n/Mathf.Max(1e-13f,n.magnitude);
                if(n.z*facing<0)n=-n;
                int at=Point(wing,hind?Paint.Hindwing:Paint.Forewing,Position(u,h,facing),n,u,h);
                if(i==0||j==0)continue;
                Triangle(at-chordSteps-2,at-chordSteps-1,at);
                Triangle(at-chordSteps-2,at,at-1);
            }
            // The warm leading rib carries the painting between front and back throughout the wing beat.
            Vector3 edgeTip=Edges(.96f,true);
            Vector3 leading1=hind?P(.299f,1.395f,-.204f):P(.335f,1.834f,-.141f);
            Vector3 leading2=hind?P(.682f,1.471f,-.309f):P(.820f,2.221f,-.269f);
            if(hind)edgeTip=Edges(.42f,true);
            MoonSweep(wing,Paint.Brass,root,leading1,leading2,edgeTip,Vector3.up,
                t=>(hind?.013f:.019f)*(1-.86f*t),t=>(hind?.009f:.013f)*(1-.88f*t),8,14);
        }
    }
}
