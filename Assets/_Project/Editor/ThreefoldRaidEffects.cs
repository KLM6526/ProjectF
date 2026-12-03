using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// All motion is an absolute function of shot time and the directed cast's
// position. Seeking, re-exporting a shot or rendering frames out of order
// therefore yields the same effect geometry and contact lighting.
internal sealed class ThreefoldRaidEffects : IDisposable
{
    readonly GameObject host;
    readonly Batch ink,light;
    readonly Light key,reflection;
    const float Tau=2*Mathf.PI;
    static readonly Vector3 Up=Vector3.up;
    static readonly Color Jade=new(.075f,.79f,.73f),Ice=new(.58f,1.10f,.99f);
    static readonly Color Sun=new(1.14f,.49f,.095f),Gold=new(1.28f,.92f,.43f),Coral=new(1.04f,.13f,.18f);
    static readonly Color Iris=new(.57f,.36f,.96f),Indigo=new(.16f,.14f,.45f),Plum=new(.53f,.11f,.35f);
    static readonly Color Celadon=new(.29f,.75f,.94f),Pearl=new(.89f,1.08f,1.14f),Stone=new(.30f,.30f,.39f);

    sealed class Batch : IDisposable
    {
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Material material;
        readonly List<Vector3> points=new(24000);
        readonly List<Color> colors=new(24000);
        readonly List<int> triangles=new(60000);
        Matrix4x4 toLocal;
        public Batch(Transform parent,Shader shader,bool additive)
        {
            var go=new GameObject(additive?"Luminous edges":"Pigment, feathers and masonry");
            go.transform.SetParent(parent,false);
            mesh=new Mesh{name=go.name,indexFormat=IndexFormat.UInt32,hideFlags=HideFlags.DontSave};
            mesh.MarkDynamic(); go.AddComponent<MeshFilter>().sharedMesh=mesh;
            material=new Material(shader){name=go.name,hideFlags=HideFlags.DontSave,renderQueue=additive?3020:3010};
            material.SetFloat("_Source",(float)BlendMode.SrcAlpha);
            material.SetFloat("_Dest",(float)(additive?BlendMode.One:BlendMode.OneMinusSrcAlpha));
            renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        public void Start(Matrix4x4 worldToLocal){points.Clear();colors.Clear();triangles.Clear();toLocal=worldToLocal;}
        public int V(Vector3 at,Color tint,float opacity)
        {
            int n=points.Count;points.Add(toLocal.MultiplyPoint3x4(at));
            tint.a=Mathf.Clamp01(opacity);colors.Add(tint);return n;
        }
        public void Tri(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
        public void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(a,c,d);}
        public void Draw()
        {
            renderer.enabled=triangles.Count>0;mesh.Clear(false);
            if(!renderer.enabled)return;
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(triangles,0,true);
        }
        public void Dispose(){Object.DestroyImmediate(mesh);Object.DestroyImmediate(material);}
    }

    public ThreefoldRaidEffects(Transform parent)
    {
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Cinematics/Threefold/ThreefoldFlux.shader");
        if(!shader)throw new InvalidOperationException("Threefold flux shader missing");
        host=new GameObject("세 갈래의 맹세 · 공간 효과"){hideFlags=HideFlags.DontSave};
        host.transform.SetParent(parent,false);
        ink=new Batch(host.transform,shader,false);light=new Batch(host.transform,shader,true);
        key=Lamp("Impact contact");reflection=Lamp("Cast reflection");
    }
    Light Lamp(string name)
    {
        var g=new GameObject(name);g.transform.SetParent(host.transform,false);
        var lamp=g.AddComponent<Light>();lamp.type=LightType.Point;lamp.shadows=LightShadows.None;lamp.enabled=false;return lamp;
    }
    static void Illuminate(Light l,Vector3 p,Color c,float power,float range)
    {
        if(power<=.025f || l.enabled && power<=l.intensity)return;
        l.enabled=true;l.transform.position=p;l.color=c;l.intensity=power;l.range=range;
    }
    public void Dispose(){ink.Dispose();light.Dispose();if(host)Object.DestroyImmediate(host);}
    static float Ramp(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
    static float Tide(float t,float a,float b,float attack=.17f,float release=.22f)=>
        Ramp(a,a+attack,t)*(1-Ramp(b-release,b,t));
    static Vector3 Horizontal(Vector3 v){v.y=0;return v.sqrMagnitude>.0001f?v.normalized:Vector3.forward;}
    static Vector3 Radial(float a)=>new(Mathf.Cos(a),0,Mathf.Sin(a));
    static float Hash(int i,int salt)=>Mathf.Repeat(Mathf.Sin(i*18.381f+salt*5.713f)*417.318f,1);
    static Vector3 Bezier(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
    {
        float q=1-t;return q*q*q*a+3*q*q*t*b+3*t*t*q*c+t*t*t*d;
    }

    // Pigmented, lenticular cross section and a finer raised luminous rib.
    // This remains visible from either edge when the camera circles the cast.
    void Ribbon(Func<float,Vector3> curve,Vector3 pole,float width,Color body,Color rim,float alpha,int divisions=24,bool pointed=true)
    {
        if(alpha<.008f||width<.001f)return;
        int prior=-1,priorGlow=-1;
        for(int j=0;j<=divisions;j++)
        {
            float u=(float)j/divisions;
            var at=curve(u);
            var tangent=(curve(Mathf.Min(1,u+.005f))-curve(Mathf.Max(0,u-.005f))).normalized;
            Vector3 axis=Vector3.Cross(tangent,pole);
            if(axis.sqrMagnitude<.005f)axis=Vector3.Cross(tangent,Mathf.Abs(tangent.z)>.8f?Vector3.right:Vector3.forward);
            axis.Normalize();var face=Vector3.Cross(axis,tangent).normalized;
            float shape=pointed?.025f+.975f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(u*Mathf.PI)),.59f):1;
            float r=width*shape;
            int b=ink.V(at-axis*r,body,alpha*.22f);
            ink.V(at+face*r*.24f,body,alpha*.81f);ink.V(at+axis*r,rim,alpha*.47f);
            ink.V(at-face*r*.24f,body,alpha*.60f);
            int g=light.V(at+axis*r*.58f-face*r*.065f,rim,alpha*.37f);
            light.V(at+axis*r*.73f+face*r*.055f,rim,alpha*.74f);
            light.V(at+axis*r*.85f-face*r*.065f,rim,alpha*.22f);
            if(j>0)
            {
                for(int k=0;k<4;k++)ink.Quad(prior+k,prior+(k+1)%4,b+(k+1)%4,b+k);
                light.Quad(priorGlow,priorGlow+1,g+1,g);light.Quad(priorGlow+1,priorGlow+2,g+2,g+1);
            }
            prior=b;priorGlow=g;
        }
    }
    void Crystal(Vector3 center,Vector3 length,float width,Color color,Color edge,float alpha,bool glow=true)
    {
        float size=length.magnitude;
        if(size<.0005f||alpha<.012f)return;
        Vector3 axis=length/size,side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Up).normalized;
        Vector3 face=Vector3.Cross(axis,side);
        int root=ink.V(center-length*.53f,color,alpha*.65f),tip=ink.V(center+length*.53f,edge,alpha);
        int k=0;
        for(int i=0;i<5;i++)
        {
            float a=Tau*i/5;
            int v=ink.V(center-length*.12f+width*(side*Mathf.Cos(a)+face*Mathf.Sin(a)),
                Color.Lerp(color,edge,.13f+.36f*Mathf.Max(0,Mathf.Sin(a+.42f))),alpha*.88f);
            if(i==0)k=v;
        }
        for(int i=0;i<5;i++){ink.Tri(root,k+i,k+(i+1)%5);ink.Tri(tip,k+(i+1)%5,k+i);}
        if(glow)
        {
            int g=light.V(center+length*.53f,edge,alpha*.70f);
            light.V(center+side*width*.33f,edge,alpha*.73f);light.V(center-side*width*.20f,edge,alpha*.29f);
            light.Tri(g,g+1,g+2);
        }
    }
    void Arc(Vector3 c,float r,float start,float sweep,float height,float width,Color pigment,Color edge,float alpha,int count=28)
    {
        Ribbon(u=>c+Radial(start+u*sweep)*r+Up*(height*Mathf.Sin(u*Mathf.PI)),Up,width,pigment,edge,alpha,count,false);
    }
    void Flash(Vector3 p,float age,float radius,Color hue,Color edge,int seed,int count=29)
    {
        if(age<0||age>1.75f)return;
        float a=1-Ramp(.45f,1.75f,age);
        for(int i=0;i<count;i++)
        {
            float delay=Hash(i,seed+4)*.18f,t=age-delay;
            if(t<0)continue;
            float az=Tau*Hash(i,seed+2),lift=.13f+1.17f*Hash(i,seed+7);
            Vector3 dir=(Radial(az)+Up*lift).normalized;
            float speed=radius*(.53f+1.38f*Hash(i,seed+14));
            Vector3 travel=dir*speed*(1-Mathf.Exp(-1.91f*t));
            Vector3 pos=p+travel-Up*(1.78f*t*t);
            if(pos.y<.04f)continue;
            float fade=a*(1-Ramp(.61f+delay,.99f+delay,t));
            Vector3 vector=dir*speed*Mathf.Exp(-1.9f*t)-Up*(2.3f*t);
            Crystal(pos,vector.normalized*(.095f+.54f*Hash(i,seed+18))*(1-.47f*t),.021f+.057f*Hash(i,seed),
                i%4==0?Stone:hue,i%4==0?Sun:edge,fade,i%4!=0);
        }
    }
    void Front(Vector3 p,float age,float radius,Color shade,Color bright,int count=9)
    {
        if(age<0||age>1.65f)return;
        float progress=Mathf.Clamp01(age/1.65f),r=radius*(1-Mathf.Pow(1-progress,1.45f));
        float opacity=(1-Ramp(.38f,1,progress))*Ramp(0,.05f,progress);
        for(int i=0;i<count;i++)
        {
            float start=i*Tau/count+.06f;
            Arc(p+Up*.12f,Mathf.Max(.16f,r),start,Tau/count*.83f,.23f*(1-progress),.22f*(1-progress)+.025f,shade,bright,opacity,10);
            Arc(p+Up*.18f,Mathf.Max(.13f,r*.945f),start+.12f,Tau/count*.43f,.06f,.042f,shade,bright,opacity*.72f,8);
        }
    }
    void Feather(Vector3 root,Vector3 tip,float width,Color body,Color edge,float opacity)
    {
        if(opacity<.01f)return;
        Vector3 axis=tip-root,wing=Vector3.Cross(axis,Mathf.Abs(axis.normalized.y)>.90f?Vector3.forward:Up).normalized;
        Vector3 curl=Vector3.Cross(wing,axis.normalized)*width*.62f;
        Vector3 Spine(float t)=>Vector3.Lerp(root,tip,t)+curl*Mathf.Sin(t*Mathf.PI);
        Ribbon(Spine,wing,width*.083f,body,edge,opacity,10);
        int previous=-1;
        for(int i=0;i<=12;i++)
        {
            float t=i/12f,w=width*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.77f);
            Vector3 at=Spine(t);
            float serration=(i%3==1?.71f:1);
            int v=ink.V(at-wing*w*serration,body,opacity*.64f);
            ink.V(at+curl*.16f,edge,opacity*.88f);ink.V(at+wing*w*(i%3==2?.66f:.88f)+axis*.027f,body,opacity*.60f);
            if(previous>=0){ink.Quad(previous,previous+1,v+1,v);ink.Quad(previous+1,previous+2,v+2,v+1);}
            previous=v;
        }
    }

    void Ward(Vector3 c,float radius,float t,float power)
    {
        if(power<=.01f)return;
        const int petals=10;
        c.y+=.10f;
        for(int i=0;i<petals;i++)
        {
            float angle=i*Tau/petals+t*.19f;
            Vector3 Shell(float u,float side)
            {
                float h=.042f+1.43f*u;
                float sweep=angle+.46f*u+side*.217f*Mathf.Pow(Mathf.Sin(Mathf.PI*u),.75f);
                return c+radius*(Radial(sweep)*Mathf.Cos(h)+Up*Mathf.Sin(h)*.94f);
            }
            int previous=-1;
            for(int j=0;j<=14;j++)
            {
                float u=j/14f;
                float veil=power*(.08f+.085f*Mathf.Sin(u*Mathf.PI)+.065f*(1-u));
                int a=ink.V(Shell(u,-1),Iris,veil);ink.V(Shell(u,0),Celadon,veil*.61f);ink.V(Shell(u,1),Jade,veil);
                if(j>0){ink.Quad(previous,previous+1,a+1,a);ink.Quad(previous+1,previous+2,a+2,a+1);}
                previous=a;
            }
            Ribbon(u=>Shell(u,-1),Radial(angle),.018f+.011f*radius,Jade,Ice,power*.76f,18);
            Ribbon(u=>Shell(u,1),Radial(angle),.014f+.006f*radius,Iris,Pearl,power*.55f,18);
            var a0=Shell(.18f,-.55f);
            Feather(a0,Shell(.55f,.20f),.12f+.02f*radius,Jade,Ice,power*.64f);
            Arc(c,radius,angle+.04f,Tau/petals*.73f,.045f,.071f,Jade,Ice,power*.66f,10);
        }
    }
    void GuidedBolt(Vector3 hand,Vector3 target,float age,float duration,float lift,Color tint,Color edge,float strength)
    {
        if(age<0||age>duration+.115f)return;
        Vector3 forward=Horizontal(target-hand),side=Vector3.Cross(Up,forward);
        float u=Mathf.Clamp01(age/duration),travel=Mathf.SmoothStep(0,1,u);
        float fade=1-Ramp(duration,duration+.115f,age);
        Vector3 Stroke(float d)=>Bezier(hand,hand+forward*1.5f+Up*lift+side*.62f,
            Vector3.Lerp(hand,target,.72f)+Up*(lift*.46f)-side*.75f,target,d);
        float trail=Mathf.Max(0,travel-.24f);
        Ribbon(v=>Stroke(Mathf.Lerp(trail,travel,v)),side,.16f*strength,tint,edge,fade,28);
        Ribbon(v=>Stroke(Mathf.Lerp(Mathf.Max(0,travel-.45f),travel,v))+side*.075f*Mathf.Sin(v*Mathf.PI),Up,.047f,tint,edge,fade*.82f,23);
        Vector3 p=Stroke(travel);Vector3 d=p-Stroke(Mathf.Max(0,travel-.025f));
        Crystal(p,d.normalized*.63f*strength,.15f*strength,tint,edge,fade);
        Illuminate(reflection,p,tint,3.6f*fade,5.3f);
    }
    void Slash(Vector3 feet,Vector3 contact,float phase,float amplitude,int handed,Color pigment,Color edge,float arrival)
    {
        if(phase<0||phase>1)return;
        Vector3 body=feet+Up*1.16f,forward=Horizontal(contact-body),side=Vector3.Cross(Up,forward)*handed;
        float opacity=Ramp(0,.13f,phase)*(1-Ramp(.72f,1,phase));
        float end=Mathf.Clamp01(phase/arrival);
        for(int i=0;i<3;i++)
        {
            float q=i*.18f;
            Vector3 a=body-side*(1.46f+q)-forward*.47f+Up*(.94f+q);
            Vector3 b=body-side*1.77f+forward*1.48f+Up*(2.04f+q);
            Vector3 c=Vector3.Lerp(body,contact,.64f)+side*1.18f+Up*(.84f+q);
            Vector3 d=contact+Up*(q-.19f)+side*q*.71f;
            Ribbon(v=>Bezier(a,b,c,d,Mathf.Lerp(Mathf.Max(0,end-.76f),end,v)),side,
                amplitude*(i==1?.23f:.104f),pigment,edge,opacity*(i==1?1:.82f),25);
        }
    }
    void FoxStream(Vector3 fox,Vector3 toward,float t,float color)
    {
        if(color<=.01f)return;
        Vector3 travel=Horizontal(toward-fox),right=Vector3.Cross(Up,travel);
        for(int i=0;i<3;i++)
        {
            float s=i-1;
            Vector3 root=fox+Up*(.68f+i*.15f)-travel*.17f;
            Vector3 end=root-travel*(3.5f+i*.52f)+right*s*1.2f+Up*(.24f+.32f*s);
            Ribbon(u=>Bezier(root,root-travel*.78f+right*s*.35f+Up*.52f,
                end+travel*.85f+right*.55f*Mathf.Sin(t*5.8f+i)+Up*.5f,end,u),right,.13f+(i==1?.065f:0),
                i==1?Sun:Coral,i==1?Gold:Sun,color,20);
        }
        for(int i=0;i<7;i++)
        {
            float t0=Mathf.Repeat(t*1.30f+i*.143f,1),s=(i%2)*2-1;
            Vector3 p=fox-travel*(.76f+3*t0)+Up*(.4f+.72f*t0)+right*s*(.25f+t0*.79f);
            Crystal(p,travel*.27f+Up*.19f,.046f,Coral,Gold,color*Mathf.Sin(t0*Mathf.PI));
        }
    }
    void CoreFracture(Vector3 core,Vector3 group,float power,float t)
    {
        if(power<=.01f)return;
        Vector3 face=Horizontal(group-core),side=Vector3.Cross(Up,face);
        for(int i=0;i<7;i++)
        {
            float yaw=Tau*i/7+.29f;
            Vector3 radial=side*Mathf.Cos(yaw)+Up*Mathf.Sin(yaw);
            Vector3 turn=side*(-Mathf.Sin(yaw))+Up*Mathf.Cos(yaw);
            Vector3 a=core+face*.63f+radial*.12f;
            Vector3 b=core+face*.59f+radial*.46f+turn*.073f;
            Vector3 c=core+face*.42f+radial*.63f-turn*.05f;
            Vector3 d=core+face*.11f+radial*(.90f+.13f*Hash(i,10));
            float flicker=.76f+.24f*Mathf.Sin(t*13f+i);
            Ribbon(u=>u<.42f?Vector3.Lerp(a,b,u/.42f):u<.67f?Vector3.Lerp(b,c,(u-.42f)/.25f):
                Vector3.Lerp(c,d,(u-.67f)/.33f),face,.037f,Sun,Gold,power*flicker,20);
        }
    }

    public void Sample(float t,Vector3 wolf,Vector3 fox,Vector3 owl,Vector3 coilA,Vector3 coilB,Vector3 core,Vector3 owlMuzzle)
    {
        Matrix4x4 matrix=host.transform.worldToLocalMatrix;
        ink.Start(matrix);light.Start(matrix);key.enabled=false;reflection.enabled=false;
        Vector3 group=(wolf+fox+owl)/3, towardHeroes=Horizontal(group-core);
        Vector3 right=Vector3.Cross(Up,towardHeroes);
        float floor=Mathf.Min(coilA.y,coilB.y)-1.40f;
        Vector3 ground=new(core.x,floor,core.z);
        Vector3 ward=(group+2*owl)/3;
        ward.y=Mathf.Min(owl.y,Mathf.Min(wolf.y,fox.y));
        float radius=Mathf.Clamp(Mathf.Max(Vector3.Distance(ward,wolf),Vector3.Distance(ward,fox))+.80f,2.5f,6.4f);
        // Copper arcs ascend around the two ground magnets on awakening.
        float awaken=Tide(t,.02f,3.9f,.72f,.44f);
        if(awaken>0)
        {
            for(int k=0;k<2;k++)
            {
                Vector3 coil=k==0?coilA:coilB;
                for(int i=0;i<4;i++)
                {
                    float a=(i*.25f+t*.26f+k*.10f)*Tau;
                    Arc(coil-Up*.57f,.76f+.18f*Mathf.Sin(t*3+i),a,.99f,.42f,.056f,Coral,Gold,awaken,16);
                }
                for(int i=0;i<11;i++)
                {
                    float u=Mathf.Repeat(.28f*t+Hash(i,k+11),1);
                    Vector3 p=coil+Radial(Tau*Hash(i,k+3)+u)*(1.04f-.65f*u)+Up*(-.3f+u*2.3f);
                    Crystal(p,Up*(.10f+.16f*u),.028f,Sun,Gold,awaken*Mathf.Sin(u*Mathf.PI));
                }
            }
            Illuminate(key,core+towardHeroes*.52f,Sun,(2.2f+.65f*Mathf.Sin(t*4))*awaken,7);
        }
        // The claw paints three crossing paths down into the hero's guard.
        float claw=Tide(t,4.55f,5.51f,.27f,.30f);
        if(claw>0)
            for(int i=0;i<3;i++)
            {
                Vector3 target=wolf+Up*.22f+right*(i-1)*.39f;
                Vector3 start=target-towardHeroes*4.6f+Up*(5.12f+i*.18f)+right*1.3f;
                float cut=Ramp(4.66f,5.15f,t);
                Ribbon(u=>Bezier(start,start+Up*.4f,target-towardHeroes*.73f+Up*1.8f,target,
                    Mathf.Lerp(Mathf.Max(0,cut-.82f),cut,u)),right,i==1?.22f:.10f,Plum,Sun,claw,24);
            }
        Vector3 block=wolf+Up*1.02f-towardHeroes*.43f;
        float parry=Tide(t,4.98f,5.78f,.08f,.42f);
        if(parry>0)
        {
            Ribbon(u=>block+right*((u-.5f)*1.7f)+Up*(.82f*Mathf.Sin(u*Mathf.PI)-.17f)-towardHeroes*.14f*Mathf.Sin(u*Mathf.PI),
                towardHeroes,.12f,Jade,Ice,parry,22);
            Illuminate(reflection,block,Jade,3.0f*parry,4.5f);
        }
        Flash(block,t-5.15f,2.9f,Jade,Ice,17,23);
        Front(new Vector3(wolf.x,floor,wolf.z),t-5.15f,3.05f,Plum,Sun,7);
        Slash(wolf,coilA,(t-6.24f)/1.14f,1,1,Jade,Ice,.76f/1.14f);
        Flash(coilA,t-7.0f,4.25f,Sun,Ice,31,34);
        float running=Tide(t,7.72f,10.85f,.34f,.28f);
        FoxStream(fox,coilB,t,running*.89f);
        for(int i=0;i<2;i++)
        {
            float hit=i==0?10.90f:11.65f;
            Slash(fox,coilB,(t-hit+.53f)/.84f,i==0?.84f:1.12f,i==0?-1:1,Coral,Gold,.53f/.84f);
            Flash(coilB,t-hit,i==0?3.2f:4.4f,Coral,Gold,41+i*7,i==0?22:33);
            Illuminate(key,coilB,Sun,Tide(t,hit,hit+.57f,.036f,.43f)*5,6);
        }
        float waveAge=t-13.15f;
        float waveSize=Mathf.Clamp(Vector3.Distance(ground,ward)*1.20f,7.2f,20.5f);
        Front(ground,waveAge*.79f,waveSize,Plum,Sun,14);
        Flash(ground+Up*.18f,waveAge,6.8f,Stone,Gold,66,33);
        float warding=Tide(t,14.04f,16.48f,.53f,.65f);
        Ward(ward,radius,t,warding);
        if(warding>0)Illuminate(reflection,ward+Up*1.3f,Celadon,warding*2.9f,radius*1.26f);
        var wardContact=ward+Horizontal(ground-ward)*radius*.94f+Up*(.38f+radius*.14f);
        Flash(wardContact,t-14.60f,2.85f,Celadon,Ice,83,24);
        float revealed=Tide(t,16.86f,20.72f,.55f,.78f);
        if(revealed>0)
        {
            for(int i=0;i<3;i++)
            {
                float start=t*.47f+Tau*i/3;
                Ribbon(u=>core+towardHeroes*.14f+(right*Mathf.Cos(start+u*1.48f)+Up*Mathf.Sin(start+u*1.48f))*
                    (1.21f+.09f*Mathf.Sin(u*Mathf.PI)),towardHeroes,.066f,Sun,Gold,revealed*.78f,19);
            }
            Illuminate(key,core+towardHeroes*.73f,Gold,revealed*2.1f,5.4f);
        }
        for(int i=0;i<16;i++)
        {
            float life=t-16.88f-Hash(i,34)*.47f;
            if(life<0||life>2.5f)continue;
            float u=life/2.5f;
            var r=Radial(Tau*Hash(i,21)+2*u);
            Vector3 p=core+r*Mathf.Lerp(1.13f,2.64f,u)+Up*(.6f+u*1.98f+.22f*Mathf.Sin(i));
            Crystal(p,r*.09f+Up*.21f,.055f,Sun,Gold,Mathf.Sin(u*Mathf.PI)*.76f);
        }
        GuidedBolt(owlMuzzle,core,t-18.75f,.45f,1.25f,Celadon,Pearl,.86f);
        Flash(core,t-19.20f,2.2f,Celadon,Ice,110,18);
        CoreFracture(core,group,Tide(t,19.19f,25.72f,.34f,.70f)*(.69f+.31f*Ramp(21,24.45f,t)),t);
        float surge=Tide(t,20.02f,23.42f,.28f,.48f);
        if(surge>0)
        {
            FoxStream(fox,core,t,surge*.78f);
            for(int i=0;i<2;i++)
            {
                float s=i*2-1;
                Vector3 aim=Horizontal(core-wolf),wing=Vector3.Cross(Up,aim);
                Ribbon(u=>wolf+Up*(.79f+u*.54f)-aim*(u*2.88f)+wing*s*(.22f+.49f*Mathf.Sin(u*Mathf.PI)),
                    wing,.12f,Jade,Ice,surge*.72f,17);
            }
        }
        float finale=(t-23.63f)/1.24f;
        Slash(wolf,core,finale,1.18f,1,Jade,Ice,.92f/1.24f);
        Slash(fox,core,(t-23.77f)/1.10f,1.02f,-1,Coral,Gold,.78f/1.10f);
        GuidedBolt(owlMuzzle,core,t-23.86f,.69f,2.15f,Iris,Pearl,1.47f);
        float blast=t-24.55f;
        Flash(core,blast,8.7f,Sun,Gold,100,72);
        Flash(core,blast-.16f,6.0f,Jade,Pearl,101,38);
        Front(ground,blast+.02f,10.8f,Jade,Gold,12);
        if(blast>=0&&blast<1.2f)
        {
            float p=1-blast/1.2f;
            for(int i=0;i<7;i++)
            {
                float a=i*Tau/7+.2f;
                Vector3 dir=(right*Mathf.Cos(a)+Up*Mathf.Sin(a)+towardHeroes*.24f).normalized;
                Ribbon(u=>core+dir*(u*(1+4.8f*blast))+
                    towardHeroes*.34f*Mathf.Sin(u*Mathf.PI)+Up*.20f*u*u,Vector3.Cross(dir,towardHeroes),
                    .13f*p,Sun,Gold,p*.74f,15);
            }
            Illuminate(key,core+Up*.45f,Sun,8.6f*p*p,11);
        }
        float quiet=Tide(t,25.20f,30.01f,.63f,1.10f);
        if(quiet>0)
            for(int i=0;i<23;i++)
            {
                float f=Mathf.Repeat(t*.19f+Hash(i,19),1),a=Tau*Hash(i,45)+f*1.96f;
                Vector3 pos=Vector3.Lerp(core,group,Hash(i,77)*.72f)+Radial(a)*(1.3f+2.55f*Hash(i,67))+Up*(3.4f-3.1f*f);
                float opacity=Mathf.Sin(f*Mathf.PI)*quiet*.69f;
                if(i%5==0)
                    Feather(pos,pos+Radial(a+.84f)*.27f+Up*.21f,.073f,Celadon,Ice,opacity);
                else Crystal(pos,Radial(a)*.055f+Up*.12f,.025f,Sun,Gold,opacity);
            }
        ink.Draw();light.Draw();
    }
}
