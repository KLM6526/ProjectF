using System;
using UnityEngine;

public static partial class ArenaFighterModel
{
    sealed partial class Builder
    {
        // Longitudinal anatomical sections, from the occiput to the nose:
        // depth, cheek half-width, crown and lower jaw. This is one continuous
        // skin across cheeks, bridge and jaw, even on the long-snouted cast.
        static Vector4[] SkullSections(string key)
        {
            Vector4 S(float z,float w,float high,float low)=>new(z,w,high,low);
            return key switch
            {
                "bear" => new[]{S(-.199f,.02f,1.75f,1.69f),S(-.142f,.152f,1.885f,1.54f),S(-.02f,.208f,1.930f,1.503f),S(.09f,.210f,1.877f,1.49f),S(.17f,.157f,1.767f,1.509f),S(.267f,.110f,1.713f,1.55f),S(.327f,.072f,1.70f,1.584f),S(.347f,.009f,1.656f,1.636f)},
                "panda"=> new[]{S(-.196f,.013f,1.72f,1.68f),S(-.132f,.162f,1.865f,1.544f),S(-.03f,.224f,1.901f,1.486f),S(.068f,.215f,1.871f,1.478f),S(.150f,.167f,1.790f,1.517f),S(.206f,.125f,1.70f,1.537f),S(.253f,.084f,1.673f,1.569f),S(.287f,.008f,1.637f,1.624f)},
                "hawk" => new[]{S(-.223f,.012f,1.778f,1.754f),S(-.146f,.106f,1.864f,1.604f),S(-.048f,.164f,1.904f,1.521f),S(.023f,.171f,1.882f,1.515f),S(.090f,.149f,1.837f,1.547f),S(.15f,.109f,1.781f,1.592f),S(.199f,.077f,1.750f,1.631f),S(.235f,.010f,1.705f,1.68f)},
                "owl" => new[]{S(-.188f,.014f,1.744f,1.711f),S(-.127f,.145f,1.843f,1.567f),S(-.065f,.19f,1.879f,1.523f),S(.009f,.210f,1.888f,1.49f),S(.079f,.192f,1.866f,1.495f),S(.13f,.153f,1.80f,1.523f),S(.169f,.105f,1.744f,1.563f),S(.2f,.011f,1.671f,1.642f)},
                "deer" => new[]{S(-.168f,.012f,1.761f,1.719f),S(-.094f,.113f,1.862f,1.573f),S(-.011f,.15f,1.905f,1.537f),S(.077f,.146f,1.853f,1.519f),S(.143f,.106f,1.773f,1.537f),S(.235f,.071f,1.698f,1.555f),S(.311f,.061f,1.667f,1.579f),S(.342f,.012f,1.64f,1.615f)},
                "rhino" => new[]{S(-.216f,.023f,1.736f,1.669f),S(-.139f,.178f,1.865f,1.481f),S(-.025f,.211f,1.889f,1.456f),S(.079f,.209f,1.819f,1.475f),S(.158f,.187f,1.764f,1.483f),S(.255f,.169f,1.751f,1.517f),S(.335f,.128f,1.709f,1.537f),S(.371f,.025f,1.639f,1.595f)},
                "tiger" => new[]{S(-.179f,.017f,1.756f,1.703f),S(-.116f,.142f,1.868f,1.544f),S(-.018f,.185f,1.906f,1.505f),S(.069f,.199f,1.849f,1.483f),S(.141f,.156f,1.786f,1.505f),S(.204f,.119f,1.715f,1.54f),S(.268f,.106f,1.683f,1.566f),S(.296f,.01f,1.637f,1.62f)},
                "lion" => new[]{S(-.193f,.015f,1.761f,1.704f),S(-.11f,.146f,1.889f,1.526f),S(-.01f,.183f,1.916f,1.489f),S(.085f,.196f,1.861f,1.477f),S(.155f,.164f,1.787f,1.493f),S(.222f,.116f,1.727f,1.511f),S(.292f,.103f,1.70f,1.551f),S(.322f,.012f,1.65f,1.629f)},
                "shark" => new[]{S(-.247f,.012f,1.715f,1.677f),S(-.145f,.131f,1.83f,1.544f),S(-.045f,.170f,1.871f,1.497f),S(.044f,.201f,1.833f,1.475f),S(.132f,.203f,1.773f,1.51f),S(.221f,.182f,1.728f,1.553f),S(.315f,.124f,1.702f,1.60f),S(.397f,.009f,1.666f,1.647f)},
                "rabbit" => new[]{S(-.158f,.013f,1.745f,1.701f),S(-.107f,.103f,1.857f,1.572f),S(-.022f,.139f,1.895f,1.534f),S(.065f,.152f,1.87f,1.525f),S(.128f,.141f,1.798f,1.514f),S(.191f,.105f,1.708f,1.545f),S(.242f,.07f,1.677f,1.594f),S(.273f,.008f,1.639f,1.625f)},
                "bat" => new[]{S(-.170f,.012f,1.754f,1.711f),S(-.105f,.119f,1.857f,1.565f),S(-.031f,.150f,1.876f,1.529f),S(.042f,.162f,1.841f,1.512f),S(.109f,.142f,1.766f,1.531f),S(.168f,.095f,1.70f,1.55f),S(.231f,.06f,1.678f,1.583f),S(.256f,.008f,1.639f,1.617f)},
                "turtle"=> new[]{S(-.145f,.009f,1.735f,1.692f),S(-.087f,.117f,1.812f,1.564f),S(-.008f,.164f,1.846f,1.522f),S(.069f,.177f,1.832f,1.495f),S(.142f,.165f,1.762f,1.505f),S(.219f,.117f,1.71f,1.526f),S(.281f,.074f,1.69f,1.549f),S(.322f,.008f,1.624f,1.592f)},
                "dragon"=> new[]{S(-.232f,.012f,1.782f,1.726f),S(-.146f,.139f,1.896f,1.574f),S(-.05f,.180f,1.929f,1.509f),S(.045f,.189f,1.867f,1.491f),S(.133f,.155f,1.781f,1.516f),S(.223f,.114f,1.745f,1.537f),S(.339f,.105f,1.715f,1.566f),S(.399f,.012f,1.658f,1.631f)},
                _ => throw new ArgumentOutOfRangeException(nameof(key),key,"Unsculpted species")
            };
        }

        static Vector4 FaceSection(Vector4[] sections,float h)
        {
            float t=Mathf.Clamp01(h)*(sections.Length-1);
            int i=Mathf.Min(Mathf.FloorToInt(t),sections.Length-2);
            t-=i;
            Vector4 a=sections[Mathf.Max(0,i-1)],b=sections[i],c=sections[i+1],d=sections[Mathf.Min(i+2,sections.Length-1)];
            return b+.5f*t*((c-a)+t*((2*a-5*b+4*c-d)+t*(-a+3*b-3*c+d)));
        }
        static Vector3 FacePoint(Vector4[] sections,float angle,float h)
        {
            var r=FaceSection(sections,h);
            float x=Mathf.Sin(angle),y=Mathf.Cos(angle);
            float yMid=Mathf.Lerp(r.w,r.z,.46f);
            float cheek=1+.10f*Mathf.Exp(-Mathf.Pow((y+.20f)/.37f,2));
            return new Vector3(x*r.y*cheek,yMid+(y>0 ? r.z-yMid : yMid-r.w)*y,r.x);
        }
        static Vector3 FaceNormal(Vector4[] sections,float a,float h)
        {
            Vector3 around=FacePoint(sections,a+.002f,h)-FacePoint(sections,a-.002f,h);
            Vector3 along=FacePoint(sections,a,h+.003f)-FacePoint(sections,a,h-.003f);
            Vector3 cross=Vector3.Cross(along,around);
            return cross/Mathf.Max(1e-12f,cross.magnitude);
        }
        void SpeciesPanel(Paint paint,int columns,int rows,Func<float,float,Vector3> position,Func<float,float,Vector3> facing)
        {
            int first=v.Count,stride=columns+1;
            for(int j=0;j<=rows;j++) for(int i=0;i<=columns;i++)
            {
                float u=(float)i/columns,h=(float)j/rows;
                Point(Bone.Head,paint,position(u,h),facing(u,h),u,h);
                if(i==0||j==0) continue;
                int m=first+j*stride+i;
                Triangle(m-stride-1,m-stride,m); Triangle(m-stride-1,m,m-1);
            }
        }
        void SpeciesHead(string key,float bulk)
        {
            var sections=SkullSections(key);
            Vector3 Center(float t){var r=FaceSection(sections,t);return new Vector3(0,Mathf.Lerp(r.w,r.z,.46f),r.x);}
            Loft(Bone.Head,key=="panda"?Paint.Cream:Paint.Fur,32,22,Center,(u,h)=>FacePoint(sections,(u-.5f)*Turn,h));
            // The pale skin transitions higher over the muzzle than at the
            // throat. Its lifted edge follows the same sculpt as the cheek.
            float Angle(float u,float t)
            {
                float side=Mathf.Lerp(1.98f,key=="shark"?1.59f:1.40f,Mathf.SmoothStep(0,1,t));
                return Mathf.Lerp(side,Turn-side,u);
            }
            float H(float t)=>.09f+.90f*t;
            SpeciesPanel(Paint.Cream,24,18,(u,t)=>FacePoint(sections,Angle(u,t),H(t))+FaceNormal(sections,Angle(u,t),H(t))*.0016f,
                (u,t)=>FaceNormal(sections,Angle(u,t),H(t)));
            for(int s=-1;s<=1;s+=2) SpeciesHeadDetails(key,s,sections);
            SpeciesProfile(key,sections);
        }
        // The edge of an almond lens pinches into both lids. Pupils and eye
        // markings use the same tangent plane, so the eyes sit in their sockets.
        void FaceLens(Paint pigment,Vector3 p,Vector3 normal,Vector3 horizontal,float width,float height,float relief,float almond=.8f)
        {
            Vector3 right=Vector3.ProjectOnPlane(horizontal,normal).normalized;
            Vector3 up=Vector3.Cross(normal,right).normalized;
            if(up.y<0)up=-up;
            const int sectors=24,levels=4;
            int hub=Point(Bone.Head,pigment,p+normal*relief,normal,.5f,.5f);
            for(int j=1;j<=levels;j++) for(int i=0;i<=sectors;i++)
            {
                float r=(float)j/levels,a=(float)i/sectors*Turn,x=Mathf.Cos(a),y=Mathf.Sin(a);
                float taper=Mathf.Lerp(1,.28f+.72f*Mathf.Abs(y),almond);
                Vector3 pos=p+right*(x*r*width)+up*(y*taper*r*height)+normal*((1-r*r)*relief);
                Vector3 n=(normal+right*x*r*relief/width+up*y*r*relief/height).normalized;
                int at=Point(Bone.Head,pigment,pos,n,.5f+.47f*x*r,.5f+.47f*y*r);
                if(i==0)continue;
                if(j==1)Triangle(hub,at-1,at);
                else{Triangle(at-sectors-2,at-sectors-1,at);Triangle(at-sectors-2,at,at-1);}
            }
        }
        void FaceStrip(Paint paint,Vector3 a,Vector3 b,Vector3 c,Vector3 d,float start,float middle,float end,float depth)
        {
            Vector3 Spine(float t)=>Cubic(a,b,c,d,t);
            Vector3 initial=(b-a).normalized;
            Vector3 right=Vector3.Cross(initial,Mathf.Abs(initial.z)>.86f?Vector3.up:Vector3.forward).normalized;
            Vector3 Sample(float u,float t)
            {
                float q=1-t,r=Mathf.Max(.0008f,start*q*q+2*middle*t*q+end*t*t);
                Vector3 along=(Spine(Mathf.Min(1,t+.003f))-Spine(Mathf.Max(0,t-.003f))).normalized;
                Vector3 side=Quaternion.FromToRotation(initial,along)*right;
                Vector3 thick=Vector3.Cross(side,along);
                return Spine(t)+side*(r*Mathf.Cos(u*Turn))+thick*(r*depth*Mathf.Sin(u*Turn));
            }
            Loft(Bone.Head,paint,12,10,Spine,Sample);
        }
        // A stroke follows the curved skin itself rather than intersecting the
        // muzzle as a flat decal. Used for tabby stripes, gills and mouth cuts.
        void SkinMark(Vector4[] face,Paint paint,int side,Vector2 from,Vector2 control,Vector2 to,float width,float lift=.003f)
        {
            Vector2 Line(float t){float s=1-t;return s*s*from+2*s*t*control+t*t*to;}
            Vector2 At(float u,float t)
            {
                var p=Line(t);
                p.x+=width*(u-.5f)*2*(.04f+.96f*Mathf.Sin(t*Mathf.PI));
                return new Vector2(p.x*side,p.y);
            }
            SpeciesPanel(paint,3,15,(u,t)=>{var p=At(u,t);return FacePoint(face,p.x,p.y)+FaceNormal(face,p.x,p.y)*lift;},
                (u,t)=>{var p=At(u,t);return FaceNormal(face,p.x,p.y);});
        }

        void SpeciesEar(int s,Vector3 a,Vector3 b,Vector3 c,Vector3 tip,float width,float depth,
            Paint outer,Paint inner,float round=.68f)
        {
            Vector3 Mirror(Vector3 p)=>new(p.x*s,p.y,p.z);
            Vector3 Axis(float t)=>Mirror(Cubic(a,b,c,tip,t));
            Vector3 Surface(float angle,float t)
            {
                Vector3 along=(Axis(Mathf.Min(1,t+.004f))-Axis(Mathf.Max(0,t-.004f))).normalized;
                Vector3 right=Vector3.Cross(along,Vector3.forward).normalized;
                Vector3 forward=Vector3.Cross(right,along).normalized;
                float profile=.005f+.18f*(1-t)+Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),round);
                float cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);
                // The raised helix curls over the hollow concha.
                float hollow=sn<0?sn:(.26f+1.90f*cs*cs)*sn;
                return Axis(t)+right*(width*profile*cs)+forward*(depth*profile*hollow);
            }
            Loft(Bone.Head,outer,18,13,Axis,(u,h)=>Surface(Turn*u,h));
            SpeciesPanel(inner,12,12,(u,h)=>Surface(Mathf.Lerp(.48f,Mathf.PI-.48f,u),.13f+.75f*h)+Vector3.forward*.0024f,
                (u,h)=>(Vector3.forward+.50f*(Surface(Mathf.Lerp(.48f,Mathf.PI-.48f,u),.13f+.75f*h)-Axis(.13f+.75f*h))).normalized);
        }
        void CurvedAntler(int s)
        {
            Vector3 V(float x,float y,float z)=>new(x*s,y,z);
            FaceStrip(Paint.Cream,V(.098f,1.835f,-.03f),V(.135f,1.989f,-.035f),V(.299f,2.087f,-.140f),V(.306f,2.216f,-.258f),.041f,.030f,.002f,.82f);
            FaceStrip(Paint.Cream,V(.146f,1.958f,-.055f),V(.176f,2.03f,-.034f),V(.223f,2.019f,.093f),V(.261f,2.105f,.103f),.027f,.018f,.001f,.78f);
            FaceStrip(Paint.Cream,V(.261f,2.097f,-.155f),V(.305f,2.149f,-.134f),V(.318f,2.15f,-.038f),V(.344f,2.237f,-.031f),.022f,.014f,.001f,.80f);
            FaceStrip(Paint.Brass,V(.096f,1.841f,-.029f),V(.11f,1.866f,-.034f),V(.116f,1.89f,-.039f),V(.121f,1.90f,-.043f),.041f,.043f,.036f,.86f);
        }
        void SpeciesHeadDetails(string key,int s,Vector4[] f)
        {
            Vector3 V(float x,float y,float z)=>new(s*x,y,z);
            bool owl=key=="owl",shark=key=="shark",bird=owl||key=="hawk";
            float angle=key=="rabbit"||key=="deer"||key=="turtle"?1.24f:key=="rhino"||shark?1.39f:1.09f;
            float h=key=="hawk"?.575f:shark?.59f:.545f;
            Vector3 eye=FacePoint(f,s*angle,h);
            Vector3 n=Vector3.Slerp(FaceNormal(f,s*angle,h),V(.37f,.10f,.92f).normalized,.43f).normalized;
            float width=bird?.052f:key=="rhino"||shark?.029f:.045f;
            float height=owl?.058f:key=="rabbit"?.029f:shark?.0125f:.022f;
            if(owl){eye=V(.093f,1.736f,.151f);n=V(.28f,.07f,.958f).normalized;width=.055f;}
            Vector3 tangent=Vector3.ProjectOnPlane(V(1,owl?.08f:shark?.025f:.185f,-.09f),n).normalized;
            if(key=="panda")
                FaceLens(Paint.Ink,eye-n*.004f,n,Vector3.ProjectOnPlane(V(1,-.48f,0),n),.081f,.061f,.010f,.45f);
            if(owl)
            {
                FaceLens(Paint.Shade,eye-n*.019f,n,tangent,.106f,.127f,.017f,.23f);
                FaceLens(Paint.Cream,eye-n*.011f,n,tangent,.097f,.114f,.021f,.24f);
                for(int i=0;i<5;i++)
                {
                    float yy=1.795f-i*.045f;
                    Fin(Bone.Head,i%2==0?Paint.Cream:Paint.Fur,V(.109f,yy+.04f,.146f),V(.189f,yy+.014f,.091f),
                        V(.193f+.02f*Mathf.Sin(i*.9f),yy-.061f,.038f),.018f);
                }
            }
            eye+=n*(owl?.013f:key=="panda"?.011f:.006f);
            FaceLens(Paint.Ink,eye,n,tangent,width*1.22f,height*1.39f,.008f,owl?.18f:.86f);
            if(!shark)
            {
                FaceLens(owl?Paint.Brass:Paint.Cream,eye+n*.004f,n,tangent,width,height,.007f,owl?.19f:.90f);
                float iris=owl?.040f:height*.83f;
                FaceLens(Paint.Brass,eye+n*.009f-tangent*.003f,n,tangent,iris*.86f,iris,.0045f,.15f);
                FaceLens(Paint.Ink,eye+n*.013f-tangent*.003f,n,tangent,iris*(key=="dragon"||key=="tiger"?.24f:.51f),iris*.78f,.003f,.15f);
            }
            FaceLens(Paint.Cream,eye+n*.017f-tangent*.011f+Vector3.up*.006f,n,tangent,.0043f,.0053f,.0018f,.05f);
            FaceStrip(key=="rhino"||key=="shark"||key=="dragon"?Paint.Fur:Paint.Shade,
                eye-tangent*(width*1.07f)+Vector3.up*height*.38f+n*.004f,
                eye-tangent*width*.25f+Vector3.up*height*1.54f+n*.013f,
                eye+tangent*width*.78f+Vector3.up*height*1.7f+n*.003f,
                eye+tangent*width*1.52f+Vector3.up*height*.63f-n*.011f,.003f,.016f,.0015f,.70f);

            const Paint fur=Paint.Fur,cream=Paint.Cream,ink=Paint.Ink,shade=Paint.Shade;
            switch(key)
            {
                case "bear":
                case "panda":
                    bool panda=key=="panda";
                    SpeciesEar(s,new(.127f,1.801f,-.061f),new(.157f,1.833f,-.079f),new(.212f,1.89f,-.066f),
                        new(.213f,panda?1.981f:1.962f,-.054f),panda?.076f:.062f,.045f,panda?ink:fur,shade,.47f);
                    Fin(Bone.Head,panda?cream:fur,V(.14f,1.717f,.047f),V(.183f,1.731f,-.038f),V(.216f,1.582f,-.057f),.036f);
                    SkinMark(f,shade,s,new(2.02f,.91f),new(2.08f,.74f),new(1.76f,.64f),.045f);
                    break;
                case "hawk":
                    for(int i=0;i<4;i++)
                        Fin(Bone.Head,i==0?cream:i==2?shade:fur,V(.095f,1.845f-i*.047f,.103f),V(.154f,1.833f-i*.043f,-.023f),
                            V(.212f-i*.012f,1.798f-i*.058f,-.196f),.029f);
                    SkinMark(f,shade,s,new(1.18f,.62f),new(1.38f,.48f),new(1.70f,.25f),.115f);
                    break;
                case "owl":
                    Fin(Bone.Head,shade,V(.068f,1.858f,.053f),V(.169f,1.810f,-.082f),V(.233f,1.990f,-.116f),.039f);
                    Fin(Bone.Head,cream,V(.102f,1.84f,.049f),V(.177f,1.82f,-.024f),V(.210f,1.941f,-.071f),.022f);
                    break;
                case "deer":
                    SpeciesEar(s,new(.106f,1.782f,-.044f),new(.165f,1.845f,-.082f),new(.248f,1.862f,-.103f),
                        new(.336f,1.946f,-.122f),.068f,.043f,fur,cream);
                    CurvedAntler(s);
                    SkinMark(f,cream,s,new(.91f,.74f),new(.83f,.59f),new(.98f,.40f),.064f);
                    break;
                case "rhino":
                    SpeciesEar(s,new(.120f,1.798f,-.068f),new(.166f,1.857f,-.094f),new(.198f,1.91f,-.113f),
                        new(.215f,1.995f,-.099f),.057f,.040f,fur,shade);
                    for(int i=0;i<2;i++)
                        SkinMark(f,shade,s,new(.77f,.26f+i*.13f),new(1.41f,.32f+i*.13f),new(2.17f,.27f+i*.13f),.038f);
                    break;
                case "tiger":
                case "lion":
                    SpeciesEar(s,new(.125f,1.794f,-.074f),new(.152f,1.836f,-.074f),new(.197f,1.87f,-.059f),
                        new(.198f,1.949f,-.043f),.061f,.040f,fur,shade,.52f);
                    for(int i=0;i<3;i++)
                        Fin(Bone.Head,i==1?fur:cream,V(.132f,1.719f-i*.044f,.088f),V(.180f,1.745f-i*.049f,-.036f),
                            V(.245f-i*.012f,1.650f-i*.061f,-.09f),.032f);
                    if(key=="tiger")
                    {
                        for(int i=0;i<4;i++)
                            SkinMark(f,ink,s,new(.35f+i*.135f,.29f+i*.059f),new(.83f+i*.14f,.37f+i*.065f),
                                new(1.29f+i*.15f,.22f+i*.072f),.080f-i*.009f);
                        SkinMark(f,ink,s,new(1.63f,.66f),new(1.88f,.56f),new(1.86f,.41f),.084f);
                    }
                    break;
                case "rabbit":
                    SpeciesEar(s,new(.077f,1.825f,-.044f),new(.104f,1.951f,-.054f),
                        new(s<0?.22f:.114f,s<0?2.166f:2.204f,s<0?-.111f:.014f),
                        new(s<0?.301f:.136f,s<0?2.191f:2.287f,s<0?-.193f:.051f),
                        .068f,.043f,fur,shade,.76f);
                    Fin(Bone.Head,cream,V(.085f,1.646f,.179f),V(.129f,1.658f,.102f),V(.159f,1.541f,.079f),.018f);
                    break;
                case "bat":
                    SpeciesEar(s,new(.096f,1.767f,-.032f),new(.145f,1.857f,-.081f),new(.225f,1.993f,-.093f),
                        new(.260f,2.152f,-.057f),.091f,.061f,fur,cream,.98f);
                    FaceStrip(shade,V(.109f,1.797f,.006f),V(.123f,1.858f,.033f),V(.192f,1.922f,-.015f),V(.201f,2.024f,-.043f),.024f,.013f,.001f,.47f);
                    Fin(Bone.Head,cream,V(.049f,1.604f,.237f),V(.087f,1.617f,.195f),V(.071f,1.552f,.231f),.012f);
                    break;
                case "shark":
                    SkinMark(f,ink,s,new(1.97f,.998f),new(1.84f,.76f),new(2.03f,.44f),.108f,.0035f);
                    for(int i=0;i<4;i++)
                    {
                        float a=1.95f,t=.58f+i*.077f;
                        Vector3 p=FacePoint(f,a*s,t)+FaceNormal(f,a*s,t)*.005f;
                        Fin(Bone.Head,cream,p+V(0,.002f,.012f),p+V(.003f,.002f,-.012f),p+V(.001f,-.018f,-.001f),.003f);
                    }
                    for(int i=0;i<3;i++)
                        SkinMark(f,shade,s,new(1.14f,.27f+i*.065f),new(1.63f,.30f+i*.06f),new(2.05f,.26f+i*.065f),.055f,.004f);
                    break;
                case "turtle":
                    SkinMark(f,cream,s,new(1.48f,.63f),new(1.28f,.44f),new(1.58f,.11f),.075f);
                    SkinMark(f,shade,s,new(1.97f,.95f),new(2.06f,.73f),new(1.81f,.56f),.034f);
                    break;
                case "dragon":
                    FaceStrip(cream,V(.12f,1.828f,-.037f),V(.16f,1.946f,-.063f),V(.241f,1.951f,-.217f),V(.290f,2.083f,-.302f),.064f,.043f,.001f,.74f);
                    for(int i=0;i<3;i++)
                        Fin(Bone.Head,i==1?cream:shade,V(.131f,1.796f-i*.069f,.027f),V(.153f,1.840f-i*.069f,-.081f),
                            V(.240f-i*.012f,1.857f-i*.092f,-.183f-i*.020f),.028f);
                    SkinMark(f,shade,s,new(2.02f,.975f),new(1.96f,.75f),new(1.77f,.61f),.044f);
                    break;
            }
        }
        void SpeciesProfile(string key,Vector4[] face)
        {
            const Paint fur=Paint.Fur,cream=Paint.Cream,shade=Paint.Shade,ink=Paint.Ink;
            const Bone head=Bone.Head;
            if(key=="bear"||key=="panda"||key=="tiger"||key=="lion"||key=="rabbit"||key=="deer"||key=="bat")
            {
                var r=FaceSection(face,.919f);
                float w=key=="bear"?.070f:key=="lion"?.062f:key=="panda"?.055f:key=="tiger"?.054f:key=="deer"?.042f:.032f;
                Vector3 nose=new(0,r.z-.018f,r.x+.013f);
                // A broad bridge and two folded nostril wings meet in a
                // tapered philtrum. The center is flatter than either wing.
                Vector3 Axis(float t)=>nose+new Vector3(0,(t-.54f)*w*.78f,.017f*Mathf.Sin(t*Mathf.PI));
                Vector3 Skin(float u,float t)
                {
                    float a=(u-.5f)*Turn;
                    float radius=Mathf.Max(.035f,Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.49f)*(.36f+.88f*t));
                    return Axis(t)+new Vector3(Mathf.Sin(a)*w*radius,0,Mathf.Cos(a)*w*.47f*radius);
                }
                Loft(head,ink,18,10,Axis,Skin);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 wing=nose+new Vector3(s*w*.52f,.007f,w*.46f);
                    FaceLens(shade,wing,new Vector3(.23f*s,.19f,.954f).normalized,
                        new Vector3(s,-.24f,0),w*.22f,w*.10f,.0016f);
                    SkinMark(face,ink,s,new(2.16f,.96f),new(2.18f,.83f),new(1.91f,.68f),.035f,.0037f);
                }
            }
            if(key=="hawk"||key=="owl")
            {
                bool hawk=key=="hawk";
                var root=hawk?new Vector3(0,1.719f,.145f):new Vector3(0,1.700f,.148f);
                FaceStrip(shade,root+new Vector3(0,-.044f,.015f),root+new Vector3(0,-.044f,.102f),
                    root+new Vector3(0,-.047f,hawk?.151f:.101f),root+new Vector3(0,-.029f,hawk?.164f:.115f),.065f,.044f,.002f,.42f);
                FaceStrip(Paint.Brass,root,root+new Vector3(0,.016f,.091f),
                    root+new Vector3(0,.018f,hawk?.220f:.142f),root+new Vector3(0,-.064f,hawk?.200f:.135f),hawk?.083f:.066f,.069f,.003f,.69f);
                if(hawk)
                {
                    FaceStrip(ink,new(0,1.725f,.322f),new(0,1.727f,.34f),new(0,1.698f,.357f),new(0,1.652f,.344f),.022f,.020f,.001f,.65f);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var cere=new Vector3(.048f*s,1.739f,.229f);
                        var n=new Vector3(.55f*s,.68f,.48f).normalized;
                        FaceLens(cream,cere,n,Vector3.right,.028f,.018f,.006f);
                        FaceLens(ink,cere+n*.006f,n,Vector3.right,.012f,.0065f,.002f);
                    }
                    for(int i=-1;i<=1;i++)
                        Fin(head,i==0?cream:fur,new(i*.045f-.047f,1.857f,.017f),new(i*.045f+.048f,1.868f,-.060f),
                            new(i*.070f,1.902f-.015f*Mathf.Abs(i),-.256f+.030f*Mathf.Abs(i)),.025f);
                }
            }
            if(key=="rhino")
            {
                FaceStrip(cream,new(0,1.702f,.277f),new(0,1.798f,.305f),new(0,1.867f,.346f),new(0,1.979f,.332f),.077f,.058f,.002f,.84f);
                FaceStrip(shade,new(0,1.745f,.142f),new(0,1.798f,.154f),new(0,1.837f,.164f),new(0,1.878f,.145f),.053f,.028f,.001f,.92f);
            }
            if(key=="rhino"||key=="turtle"||key=="dragon")
            {
                for(int s=-1;s<=1;s+=2)
                {
                    float theta=s*(key=="rhino"?1.14f:.96f);
                    var p=FacePoint(face,theta,.87f);var n=FaceNormal(face,theta,.87f);
                    FaceLens(shade,p+n*.003f,n,new Vector3(s,.1f,-.3f),.023f,.013f,.005f);
                    FaceLens(ink,p+n*.008f,n,new Vector3(s,.1f,-.3f),.014f,.0065f,.001f);
                }
            }
            if(key=="rabbit")
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 tooth=new(.016f*s,1.59f,.241f);
                    FaceStrip(cream,tooth,tooth+new Vector3(.002f*s,0,.016f),tooth+new Vector3(0,-.031f,.019f),
                        tooth+new Vector3(.001f*s,-.038f,.012f),.017f,.021f,.014f,.52f);
                }
            if(key=="shark")
                Fin(head,shade,new(0,1.807f,.057f),new(0,1.813f,-.173f),new(0,2.050f,-.209f),.035f);
            if(key=="bat")
                Fin(head,shade,new(-.041f,1.665f,.232f),new(.041f,1.665f,.232f),new(0,1.742f,.244f),.015f);
            if(key=="turtle")
            {
                FaceStrip(cream,new(0,1.655f,.227f),new(0,1.686f,.276f),new(0,1.671f,.329f),
                    new(0,1.607f,.333f),.061f,.048f,.0025f,.57f);
                for(int i=-1;i<=1;i++)
                    Fin(head,fur,new(i*.064f-.035f,1.798f,.050f),new(i*.064f+.035f,1.793f,.058f),new(i*.049f,1.843f-i*i*.011f,-.043f),.014f);
            }
            if(key=="dragon")
            {
                for(int i=0;i<3;i++)
                {
                    float z=.09f-i*.073f;
                    Fin(head,i==2?cream:shade,new(-.038f,1.819f+.022f*i,z),new(.038f,1.819f+.022f*i,z),
                        new(0,1.903f+.045f*i,z-.098f),.022f);
                }
            }
            if(key=="lion")
            {
                // The thick mane falls with gravity. The far side is combed
                // behind the ear; the hero's left falls in a longer sweep.
                for(int s=-1;s<=1;s+=2) for(int layer=0;layer<2;layer++)
                for(int i=0;i<5;i++)
                {
                    float t=i/4f,y=1.87f-.258f*t;
                    Vector3 a=new(s*(.098f+.028f*t),y+.042f,-.143f+layer*.115f);
                    Vector3 b=new(s*(.175f+.016f*t),y+.016f,-.025f+layer*.095f);
                    Vector3 end=new(s*(.282f+.057f*Mathf.Sin(t*Mathf.PI)-.055f*t),y-.070f-.142f*t-.057f*layer-(s<0?.031f:0),
                        -.236f+.164f*t+layer*.117f);
                    Fin(head,layer==0?shade:i%3==0?cream:fur,a,b,end,.056f-layer*.014f);
                }
                for(int i=-2;i<=2;i++)
                {
                    float x=i*.072f;
                    Fin(head,i%2==0?fur:shade,new(x-.060f,1.858f,-.092f),new(x+.06f,1.867f,-.09f),
                        new(x*.88f-.067f,1.68f-.027f*Mathf.Abs(i),-.270f),.047f);
                }
                Fin(head,cream,new(-.065f,1.541f,.189f),new(.072f,1.542f,.192f),new(.012f,1.431f,.166f),.025f);
            }
        }
    }
}
