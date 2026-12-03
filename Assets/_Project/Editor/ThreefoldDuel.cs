using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Bone=ArenaFighterModel.Bone;
using Object=UnityEngine.Object;

/// <summary>Editor-only contact choreography for the raid film. All poses are sampled by absolute time.</summary>
internal sealed class ThreefoldDuel : IDisposable
{
    readonly struct Blow
    {
        public readonly float time;
        public readonly int hero,hand,arm,cut;
        public Blow(float time,int hero,int hand,int arm,int cut)
        {this.time=time;this.hero=hero;this.hand=hand;this.arm=arm;this.cut=cut;}
    }
    static readonly Blow[] Score={
        new(5.15f,0,-1,-1,0), new(5.62f,0,1,1,1), new(6.07f,0,-1,-1,2),
        new(6.51f,0,1,1,0), new(7.00f,0,-1,-1,1),
        new(9.88f,1,1,1,1), new(10.23f,1,-1,-1,2), new(10.56f,1,1,1,0),
        new(10.90f,1,-1,-1,1), new(11.26f,1,1,1,2), new(11.65f,1,-1,-1,0),
        new(13.88f,2,-1,-1,2), new(14.21f,2,1,1,0), new(14.60f,2,-1,-1,1),
        new(23.62f,0,1,-1,2),new(23.94f,1,-1,1,0),new(24.22f,2,1,1,1),new(24.55f,0,1,-1,0)
    };
    sealed class Arm
    {
        public Transform shoulder,elbow,grip,blade;
        public Vector3 edge;
    }
    sealed class Pincer
    {
        public Transform humerus,forearm,ram,piston,shoulder,elbow,wrist,blade;
    }
    readonly ThreefoldRaidMotion[] team;
    readonly Arm[,] hands=new Arm[3,2];
    readonly Pincer[] pincers=new Pincer[2];
    readonly Transform stage,carriage;
    readonly Vector3 origin;
    readonly List<Object> owned=new();
    readonly Material[] paint=new Material[5];
    readonly Mesh wake;
    readonly List<Vector3> inkPoints=new();
    readonly List<int> inkTriangles=new();
    readonly List<Color> inkColors=new();
    readonly Transform wakeRoot;
    readonly Transform owlBow,owlBolt;
    readonly Transform[] owlCuffs=new Transform[2];
    static readonly Vector3 RearPalm=new(.028f,-.102f,-.028f),ForwardPalm=new(-.037f,-.066f,.244f);
    static readonly Vector3 RailExit=new(0,.072f,.579f);
    internal Vector3 Contact { get; private set; }
    internal Vector3 OwlMuzzle=>owlBow.TransformPoint(RailExit);
    internal float Beat { get; private set; }
    internal int Side { get; private set; }
    internal bool Active { get; private set; }

    internal ThreefoldDuel(Transform stage,Vector3 origin,ThreefoldRaidMotion[] team)
    {
        this.stage=stage;this.origin=origin;this.team=team;
        var warden=Object.FindAnyObjectByType<TempestWarden>(FindObjectsInactive.Include);
        carriage=warden?warden.carriage:null;
        var lit=Shader.Find("Universal Render Pipeline/Lit");
        paint[0]=Metal(lit,"Tempered midnight",new Color(.145f,.205f,.26f),.52f);
        paint[1]=Metal(lit,"Hammered honey bronze",new Color(.86f,.50f,.18f),.55f);
        paint[2]=Metal(lit,"Ivory edge",new Color(.94f,.88f,.69f),.48f);
        paint[3]=Metal(lit,"Verdigris enamel",new Color(.10f,.64f,.61f),.39f);
        paint[4]=Metal(lit,"Furnace vermilion",new Color(.88f,.21f,.14f),.48f);
        for(int hero=0;hero<3;hero++)
        for(int slot=0;slot<2;slot++)
        {
            int side=slot*2-1;
            var fighter=team[hero];
            Bone upper=side<0?Bone.LeftArm:Bone.RightArm,lower=side<0?Bone.LeftForearm:Bone.RightForearm;
            var arm=hands[hero,slot]=new Arm{shoulder=fighter.Joint(upper),elbow=fighter.Joint(lower)};
            arm.grip=Empty("Film grip",arm.elbow);
            arm.grip.localPosition=Palm(fighter.Body.GetComponent<SkinnedMeshRenderer>().sharedMesh,(int)lower);
            if(hero==2)
            {
                // The painted owl's gauntlets share their contour with the feather cape.
                // The staging grip is placed at the original painted palm on the front surface.
                arm.grip.localPosition=new Vector3(side*.030f,-.257f,.09f);
                owlCuffs[slot]=Piece("Owl enamel bracer",BracerMesh(),stage);
            }
            else arm.blade=Piece("Twin tide blade",Blade(hero,side),stage);
        }
        owlBow=Piece("Owl • moonwing arbalest",Moonwing(false),stage);
        owlBolt=Piece("Owl • moonstone bolt",Moonwing(true),owlBow);
        var longMail=LinkMesh(.29f,.20f,1);
        var lowerMail=LinkMesh(.205f,.137f,0);
        var ramMesh=LinkMesh(.093f,.093f,1);
        var rodMesh=LinkMesh(.062f,.055f,2);
        var socketMesh=SocketMesh();
        for(int slot=0;slot<2;slot++)
        {
            int side=slot*2-1;
            var arm=pincers[slot]=new Pincer();
            arm.humerus=Piece("Reactor upper spar",longMail,stage);
            arm.forearm=Piece("Reactor crescent carriage",lowerMail,stage);
            arm.ram=Piece("Bronze hydraulic cylinder",ramMesh,stage);
            arm.piston=Piece("Exposed silver piston",rodMesh,stage);
            arm.shoulder=Piece("Pressure seat",socketMesh,stage);
            arm.elbow=Piece("Elliptic elbow bearing",socketMesh,stage);
            arm.wrist=Piece("Crescent bearing",socketMesh,stage);
            arm.blade=Piece("Furnace tidal sickle",Blade(3,side),stage);
        }
        var wakeObject=new GameObject("Blade edge afterimage");
        owned.Add(wakeObject);wakeRoot=wakeObject.transform;wakeRoot.SetParent(stage,false);
        wake=new Mesh{name="Time sampled sword paths"};wake.MarkDynamic();owned.Add(wake);
        wakeObject.AddComponent<MeshFilter>().sharedMesh=wake;
        var wakeRenderer=wakeObject.AddComponent<MeshRenderer>();
        var flux=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Cinematics/Threefold/ThreefoldFlux.shader");
        var ink=new Material(flux){name="Gouache swordlight",renderQueue=3021};
        owned.Add(ink);wakeRenderer.sharedMaterial=ink;wakeRenderer.shadowCastingMode=ShadowCastingMode.Off;
        wakeRenderer.receiveShadows=false;
    }

    // Grip is derived from the actual sculpt's lower-forearm-weighted palm. The source
    // paintings have different arm spreads, so an identical bracer offset would float.
    static Vector3 Palm(Mesh mesh,int bone)
    {
        var vertices=mesh.vertices;var weights=mesh.boneWeights;
        var samples=new List<Vector3>();
        for(int i=0;i<vertices.Length;i++)
            if(weights[i].boneIndex0==bone&&weights[i].weight0>.58f)samples.Add(vertices[i]);
        Vector3 root=mesh.bindposes[bone].inverse.MultiplyPoint3x4(Vector3.zero);
        if(samples.Count<12)return new Vector3(0,-.218f,.098f);
        samples.Sort((a,b)=>a.y.CompareTo(b.y));
        int begin=samples.Count/12,end=Mathf.Max(begin+1,samples.Count/4);
        Vector3 center=Vector3.zero;
        for(int i=begin;i<end;i++)center+=samples[i];
        return center/(end-begin)-root;
    }

    internal void Sample(float t)
    {
        inkPoints.Clear();inkTriangles.Clear();inkColors.Clear();
        int nearest=Nearest(t,-1,0,0);
        var strike=Score[nearest];
        float distance=Mathf.Abs(t-strike.time);
        Active=distance<.37f;
        Beat=t-strike.time;
        Side=strike.arm;
        for(int hero=0;hero<2;hero++)
        for(int slot=0;slot<2;slot++)
        {
            int hand=slot*2-1;
            int idx=Nearest(t,hero,hand,0);
            var move=Score[idx];
            // The fox meets the wolf across the same boss edge on the final cross.
            bool final=(hero==0&&hand==1||hero==1&&hand==-1)&&Mathf.Abs(t-24.55f)<.32f;
            if(final)move=new Blow(24.55f,hero,hand,hero==0?-1:1,hero);
            PoseHand(hero,hand,t,move,final);
        }
        PoseOwl(t);
        Contact=hands[strike.hero,(strike.hand+1)/2].edge;
        for(int slot=0;slot<2;slot++)PosePincer(slot,t);
        wake.Clear(false);
        if(inkTriangles.Count!=0){wake.SetVertices(inkPoints);wake.SetColors(inkColors);wake.SetTriangles(inkTriangles,0,true);}
    }

    static int Nearest(float time,int hero,int hand,int arm)
    {
        int found=0;float best=float.PositiveInfinity;
        for(int i=0;i<Score.Length;i++)
        {
            var b=Score[i];
            if(hero>=0&&hero!=b.hero||hand!=0&&hand!=b.hand||arm!=0&&arm!=b.arm)continue;
            float d=Mathf.Abs(time-b.time);
            if(d<best){best=d;found=i;}
        }
        return found;
    }
    void PoseHand(int hero,int hand,float t,Blow move,bool final)
    {
        var actor=team[hero];var arm=hands[hero,(hand+1)/2];
        Vector3 forward=Vector3.ProjectOnPlane(origin+Vector3.forward*3.7f-actor.Position,Vector3.up).normalized;
        Vector3 right=Vector3.Cross(Vector3.up,forward);
        float dt=t-move.time;
        float weight=1-S(.235f,.42f,Mathf.Abs(dt));
        Vector3 shoulder=arm.shoulder.position;
        float arc=move.cut==0?.20f:move.cut==1?-.13f:.065f;
        Vector3 wind=shoulder+right*(hand*.25f)+Vector3.up*(.09f-arc)-forward*.12f;
        Vector3 hit=shoulder+right*(hand*.075f)+Vector3.up*arc+forward*.48f;
        Vector3 follow=shoulder-right*(hand*.23f)+Vector3.up*(arc-.19f)+forward*.28f;
        Vector3 target=dt<=0?Vector3.Lerp(wind,hit,S(-.205f,-.008f,dt)):Vector3.Lerp(hit,follow,S(.035f,.25f,dt));
        Vector3 common=(team[0].Position+team[1].Position)*.5f+Vector3.up*1.38f+Vector3.back*.28f;
        float contactWeight=final?1-S(.04f,.21f,Mathf.Abs(dt)):0;
        Vector3 bladeContact=Kiss(hero,hand);
        if(final)target=Vector3.Lerp(target,common+(shoulder-common).normalized*bladeContact.magnitude,contactWeight);
        if(weight>0)SolveArm(arm,target,right*hand-Vector3.up*.32f-forward*.32f,weight);
        Vector3 direction=SwingDirection(forward,right,hand,move.cut,dt);
        Vector3 idle=(actor.Body.forward*.43f+actor.Body.right*(hand*.21f)-Vector3.up*.79f).normalized;
        direction=Vector3.Slerp(idle,direction,weight);
        var twist=Quaternion.AngleAxis(hand*(move.cut==2?34f:14f),direction);
        var rotation=Quaternion.LookRotation(direction,twist*Vector3.up);
        if(final&&contactWeight>0)
        {
            var align=Quaternion.FromToRotation(rotation*bladeContact,common-arm.grip.position)*rotation;
            rotation=Quaternion.Slerp(rotation,align,contactWeight);
        }
        arm.blade.SetPositionAndRotation(arm.grip.position,rotation);
        arm.edge=arm.blade.TransformPoint(bladeContact);
        if(weight>.4f&&Mathf.Abs(dt)<.235f)
            SlashTrail(arm.grip.position,forward,right,hand,move.cut,hero,dt,
                hero==1?new Color(1,.55f,.21f):new Color(.22f,.96f,.88f));
    }
    void PoseOwl(float t)
    {
        var owl=team[2];var support=hands[2,0];var grip=hands[2,1];
        var shoulders=(support.shoulder.position+grip.shoulder.position)*.5f;
        var upright=Vector3.up;
        var chestFwd=Vector3.ProjectOnPlane(owl.Body.forward,upright).normalized;
        var chestRight=Vector3.Cross(upright,chestFwd);
        float aim=0,kick=0,spent=0;
        foreach(float release in ThreefoldActionKeys.OwlShots)
        {
            float dt=t-release;
            aim=Mathf.Max(aim,S(-.79f,-.32f,dt)*(1-S(.21f,.57f,dt)));
            kick=Mathf.Max(kick,S(0,.040f,dt)*(1-S(.044f,.19f,dt)));
            spent=Mathf.Max(spent,S(-.001f,.006f,dt)*(1-S(.33f,.50f,dt)));
        }
        float brace=0,lean=0;
        foreach(var b in Score)
        {
            if(b.hero!=2)continue;
            float dt=t-b.time;
            float pulse=S(-.2f,-.03f,dt)*(1-S(.035f,.24f,dt));
            brace=Mathf.Max(brace,pulse);lean+=pulse*b.arm;
        }
        var core=carriage?carriage.TransformPoint(new Vector3(0,1,1.8f)):origin+new Vector3(0,3.2f,1.8f);
        var holding=shoulders+chestRight*.032f+chestFwd*(.110f-.072f*kick)+upright*(-.24f+.168f*aim+.095f*brace+.018f*kick);
        var carry=(chestFwd+chestRight*.10f-upright*.225f).normalized;
        var facing=Vector3.Slerp(carry,(core-holding).normalized,aim);
        var rotation=Quaternion.LookRotation(facing,Quaternion.AngleAxis(12*lean-3.5f*aim,facing)*upright)
            *Quaternion.Euler(-4.8f*kick,0,0);
        // Both palms follow fixed points on the same rigid prop in every frame.
        // Keep the prop inside the intersection of their reach spheres even during the dive clip.
        for(int i=0;i<3;i++)
        {
            holding=WithinReach(grip,holding,rotation*RearPalm);
            holding=WithinReach(support,holding,rotation*ForwardPalm);
        }
        owlBow.SetPositionAndRotation(holding,rotation);
        Vector3 frontHand=owlBow.TransformPoint(ForwardPalm),rearHand=owlBow.TransformPoint(RearPalm);
        SolveArm(grip,rearHand,chestRight*.85f-upright*.75f-chestFwd*.3f,1);
        SolveArm(support,frontHand,-chestRight*.78f-upright*.86f+chestFwd*.10f,1);
        for(int i=0;i<2;i++)
        {
            var a=hands[2,i];var cuff=owlCuffs[i];
            Link(cuff,Vector3.Lerp(a.elbow.position,a.grip.position,.13f),a.grip.position);
            a.edge=owlBow.TransformPoint(new Vector3((i*2-1)*.399f,.058f,.298f));
        }
        owlBolt.gameObject.SetActive(spent<.995f);
        owlBolt.localScale=Vector3.one*(1-spent);
    }
    static Vector3 WithinReach(Arm arm,Vector3 origin,Vector3 offset)
    {
        var from=arm.shoulder.position;
        float reach=Vector3.Distance(from,arm.elbow.position)+Vector3.Distance(arm.elbow.position,arm.grip.position)-.004f;
        return from+Vector3.ClampMagnitude(origin+offset-from,reach)-offset;
    }
    static Vector3 SwingDirection(Vector3 f,Vector3 r,int s,int cut,float dt)
    {
        float high=cut==0?.66f:cut==1?-.39f:.20f;
        var load=(-f*.21f+r*s*.77f+Vector3.up*(cut==1?.84f:.55f)).normalized;
        var hit=(f*.81f+r*s*.42f+Vector3.up*high).normalized;
        var follow=(f*.21f-r*s*.79f+Vector3.up*(cut==0?-.47f:.36f)).normalized;
        return dt<=0?Vector3.Slerp(load,hit,S(-.212f,-.008f,dt)):Vector3.Slerp(hit,follow,S(.035f,.23f,dt));
    }
    static void SolveArm(Arm arm,Vector3 wish,Vector3 pole,float weight)
    {
        Vector3 a=arm.shoulder.position,b=arm.elbow.position,c=arm.grip.position;
        float l1=Vector3.Distance(a,b),l2=Vector3.Distance(b,c);
        if(l1<.001f||l2<.001f)return;
        Vector3 dir=(wish-a).normalized;
        float d=Mathf.Clamp(Vector3.Distance(a,wish),Mathf.Abs(l1-l2)+.001f,l1+l2-.001f);
        float along=(d*d+l1*l1-l2*l2)/(2*d);
        Vector3 bend=Vector3.ProjectOnPlane(pole,dir).normalized;
        Vector3 desired=a+dir*along+bend*Mathf.Sqrt(Mathf.Max(.000001f,l1*l1-along*along));
        var upper=Quaternion.FromToRotation(b-a,desired-a)*arm.shoulder.rotation;
        arm.shoulder.rotation=Quaternion.Slerp(arm.shoulder.rotation,upper,weight);
        var lower=Quaternion.FromToRotation(arm.grip.position-arm.elbow.position,a+dir*d-arm.elbow.position)*arm.elbow.rotation;
        arm.elbow.rotation=Quaternion.Slerp(arm.elbow.rotation,lower,weight);
    }

    void PosePincer(int slot,float t)
    {
        var arm=pincers[slot];
        int s=slot*2-1;
        var move=Score[Nearest(t,-1,0,s)];
        if(s>0&&Mathf.Abs(t-24.55f)<.245f)move=new Blow(24.55f,1,-1,1,1);
        float dt=t-move.time;
        float reach=1-S(.185f,.47f,Mathf.Abs(dt));
        var target=hands[move.hero,(move.hand+1)/2].edge;
        var root=carriage?carriage.TransformPoint(new Vector3(s*2.18f,1.38f,2.20f)):origin+new Vector3(s*2.18f,6.28f,2.20f);
        var idle=origin+new Vector3(s*(4.75f+.17f*Mathf.Sin(t*2.3f)),2.67f+.26f*Mathf.Sin(t*2.2f+s),6.48f);
        idle=Vector3.Lerp(idle,origin+new Vector3(s*5.32f,.52f,5.63f),S(25.12f,26.67f,t));
        var toward=(target-root).normalized;
        var cross=Vector3.Cross(Vector3.up,toward).normalized*s;
        var ready=target+cross*1.18f+Vector3.up*(move.cut==1?-.47f:1.13f)-toward*.67f;
        var recoil=target-cross*.69f+Vector3.up*(move.cut==0?.54f:.87f)-toward*.36f;
        var contact=dt<=0?Vector3.Lerp(ready,target,S(-.204f,-.007f,dt)):
            Vector3.Lerp(target,recoil,S(.029f,.21f,dt));
        var enemyEdge=Vector3.Lerp(idle,contact,reach);
        // Aim across the hero's blade so the silhouettes intersect at the metallic edges.
        var direction=(toward*.63f-cross*.62f+Vector3.down*(move.cut==1?.23f:.73f)).normalized;
        var idleDir=(Vector3.forward*.48f+Vector3.down*.79f+Vector3.right*s*.44f).normalized;
        var rot=Quaternion.LookRotation(Vector3.Slerp(idleDir,direction,reach),Vector3.Slerp(Vector3.up,cross,.61f));
        arm.blade.rotation=rot;
        var wrist=enemyEdge-rot*Kiss(3,s);
        arm.blade.position=wrist;
        if(Mathf.Abs(dt)<.006f&&Vector3.Distance(arm.blade.TransformPoint(Kiss(3,s)),target)>.025f)
            throw new InvalidOperationException("A raid-film blade missed its authored contact at "+move.time);
        var axis=(wrist-root).normalized;
        float length=Vector3.Distance(root,wrist);
        float upper=Mathf.Clamp(length*.55f+.74f,3.17f,7.82f);
        float lower=Mathf.Max(length-upper+.44f,upper*.89f);
        float arc=Mathf.Clamp((length*length+upper*upper-lower*lower)/(2*Mathf.Max(.05f,length)),.15f,upper-.01f);
        Vector3 pole=Vector3.ProjectOnPlane(Vector3.right*s+.38f*Vector3.up-.21f*Vector3.forward,axis).normalized;
        Vector3 elbow=root+axis*arc+pole*Mathf.Sqrt(Mathf.Max(.02f,upper*upper-arc*arc));
        Link(arm.humerus,root,elbow);Link(arm.forearm,elbow,wrist);
        var offset=Vector3.Cross(axis,pole)*.22f;
        Vector3 pin=Vector3.Lerp(root,elbow,.63f)+offset,shoe=Vector3.Lerp(elbow,wrist,.44f)+offset;
        var split=Vector3.Lerp(pin,shoe,.55f);
        Link(arm.ram,pin,split);Link(arm.piston,split,shoe);
        Joint(arm.shoulder,root,pole,.56f);Joint(arm.elbow,elbow,pole,.405f);Joint(arm.wrist,wrist,pole,.265f);
    }
    static void Link(Transform piece,Vector3 a,Vector3 b)
    {
        var axis=b-a;piece.SetPositionAndRotation(a,Quaternion.LookRotation(axis,Mathf.Abs(axis.normalized.y)>.96f?Vector3.forward:Vector3.up));
        piece.localScale=new Vector3(1,1,axis.magnitude);
    }
    static void Joint(Transform part,Vector3 at,Vector3 direction,float size)
    {
        part.SetPositionAndRotation(at,Quaternion.LookRotation(direction));part.localScale=Vector3.one*size;
    }
    void SlashTrail(Vector3 grip,Vector3 forward,Vector3 right,int side,int cut,int hero,float dt,Color tint)
    {
        int start=inkPoints.Count;
        float radius=Kiss(hero,side).magnitude;
        for(int i=0;i<=9;i++)
        {
            float u=i/9f;float moment=dt-(1-u)*.105f;
            Vector3 direction=SwingDirection(forward,right,side,cut,moment);
            float fade=Mathf.Sin(Mathf.PI*u)*(.48f+.25f*u);
            var root=grip+direction*(radius*.64f);
            var tip=grip+direction*(radius*1.10f);
            inkPoints.Add(wakeRoot.InverseTransformPoint(root));inkPoints.Add(wakeRoot.InverseTransformPoint(tip));
            tint.a=fade*.13f;inkColors.Add(tint);tint.a=fade;inkColors.Add(tint);
            if(i==0)continue;
            int j=start+i*2;inkTriangles.Add(j-2);inkTriangles.Add(j);inkTriangles.Add(j-1);
            inkTriangles.Add(j-1);inkTriangles.Add(j);inkTriangles.Add(j+1);
        }
    }
    static float S(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

    Material Metal(Shader shader,string name,Color color,float sheen)
    {
        var m=new Material(shader){name=name};m.SetColor("_BaseColor",color);
        m.SetFloat("_Smoothness",sheen);m.SetFloat("_Metallic",.46f);owned.Add(m);return m;
    }
    Transform Empty(string name,Transform parent)
    {
        var go=new GameObject(name);go.transform.SetParent(parent,false);owned.Add(go);return go.transform;
    }
    Transform Piece(string name,Mesh mesh,Transform parent)
    {
        var tr=Empty(name,parent);tr.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        tr.gameObject.AddComponent<MeshRenderer>().sharedMaterials=paint;return tr;
    }
    static Vector3 Spine(int kind,int s,float t)
    {
        float length=kind==3?2.42f:kind==2?.79f:kind==1?1.04f:.96f;
        float curve=kind==3?.91f:kind==2?.32f:kind==1?.36f:.21f;
        return new Vector3(s*curve*(.58f*Mathf.Sin(Mathf.PI*t)-1.16f*t*t*t),0,
            length*(.105f+t-.105f*t*t*t));
    }
    static float Breadth(int k,float t)=>((k==3?.31f:k==2?.116f:.082f)*
        (.48f+.82f*Mathf.Sin(Mathf.PI*t))*Mathf.Sqrt(Mathf.Max(0,1-t)))+.001f;
    static Vector3 Kiss(int kind,int side)=>Spine(kind,side,.76f)+Vector3.right*side*Breadth(kind,.76f);

    sealed class Forge
    {
        public readonly List<Vector3> points=new();
        readonly List<int>[] groups={new(),new(),new(),new(),new()};
        public void Loft(int n,int rows,Func<int,float,Vector3> point,Func<int,float,int> shade,Func<float,Vector3> center)
        {
            int start=points.Count;
            for(int j=0;j<=rows;j++)
            for(int i=0;i<n;i++)points.Add(point(i,(float)j/rows));
            for(int j=0;j<rows;j++)
            for(int i=0;i<n;i++)
            {
                int a=start+j*n+i,b=start+j*n+(i+1)%n,c=b+n,d=a+n;
                int p=shade(i,(j+.5f)/rows);
                var outwards=(points[a]+points[b]+points[c]+points[d])*.25f-center((j+.5f)/rows);
                Face(a,b,c,p,outwards);Face(a,c,d,p,outwards);
            }
            for(int end=0;end<=1;end++)
            {
                int hub=points.Count;points.Add(center(end));int rim=start+end*rows*n;
                var outward=center(end)-center(end==0?.02f:.98f);
                for(int i=0;i<n;i++)Face(hub,rim+i,rim+(i+1)%n,shade(i,end),outward);
            }
        }
        public void Sweep(Func<float,Vector3> axis,Vector3 face,Func<float,Vector2> profile,
            Func<int,float,int> pigment,int rows=12,int slices=12)
        {
            Loft(slices,rows,(i,t)=>
            {
                Vector3 length=(axis(Mathf.Min(1,t+.003f))-axis(Mathf.Max(0,t-.003f))).normalized;
                Vector3 normal=Vector3.ProjectOnPlane(face,length).normalized;
                if(normal.sqrMagnitude<.001f)normal=Vector3.ProjectOnPlane(Vector3.right,length).normalized;
                var width=Vector3.Cross(length,normal).normalized;var r=profile(t);
                float a=2*Mathf.PI*i/slices;
                return axis(t)+width*(Mathf.Cos(a)*r.x)+normal*(Mathf.Sin(a)*r.y);
            },pigment,axis);
        }
        void Face(int a,int b,int c,int p,Vector3 outside)
        {
            if(Vector3.Dot(Vector3.Cross(points[b]-points[a],points[c]-points[a]),outside)<0)(b,c)=(c,b);
            groups[p].Add(a);groups[p].Add(b);groups[p].Add(c);
        }
        public Mesh Mesh(string name)
        {
            var mesh=new Mesh{name=name};mesh.SetVertices(points);mesh.subMeshCount=groups.Length;
            for(int i=0;i<groups.Length;i++)mesh.SetTriangles(groups[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }

    Mesh Moonwing(bool bolt)
    {
        var f=new Forge();
        Vector3 V(float x,float y,float z)=>new(x,y,z);
        void Stroke(Vector3 a,Vector3 b,float width,float depth,int ink,Vector3 face)
        {
            f.Sweep(t=>Vector3.Lerp(a,b,t),face,t=>new Vector2(width,depth),(i,t)=>ink,2,12);
        }
        if(bolt)
        {
            Stroke(V(0,.073f,-.055f),V(0,.073f,.541f),.011f,.011f,2,Vector3.up);
            f.Sweep(t=>V(0,.073f,.504f+t*.09f),Vector3.up,
                t=>new Vector2(.034f,.024f)*Mathf.Lerp(1,.015f,t),(i,t)=>i%2==0?2:3,4,6);
            for(int s=-1;s<=1;s+=2)
                f.Sweep(t=>V(s*.013f*(1-t),.087f-.014f*t,-.062f+.089f*t),Vector3.up,
                    t=>new Vector2(.019f,.023f)*(1.02f-t),(i,t)=>3,5,8);
        }
        else
        {
            // Fixed moon-owl effigy. Its horizontal wing silhouette remains legible in profile
            // and three-quarter views even as the two hands rise and fall together.
            f.Sweep(t=>V(0,.006f-.058f*(1-S(0,.43f,t)),-.328f+.884f*t),Vector3.up,
                t=>new Vector2(.044f+.041f*Mathf.Pow(1-t,3)+.029f*Mathf.Sin(t*Mathf.PI),
                    .038f+.061f*Mathf.Pow(1-t,3)),(i,t)=>t<.055f||t>.916f?1:i>6?0:3,26);
            for(int s=-1;s<=1;s+=2)
            {
                Stroke(V(s*.034f,.050f,-.105f),V(s*.034f,.057f,.566f),.012f,.013f,2,Vector3.up);
                Vector3 Arc(float t)=>V(s*(.036f+.447f*t),.058f+.036f*Mathf.Sin(t*Mathf.PI),
                    .390f+.028f*Mathf.Sin(t*Mathf.PI)-.210f*t*t);
                f.Sweep(Arc,Vector3.up,t=>new Vector2(.070f*(1-.72f*t),.043f*(1-.67f*t)),
                    (i,t)=>t<.15f||t>.83f?1:i<3?2:i<8?3:0,18);
                for(int j=0;j<3;j++)
                {
                    float baseT=.34f+j*.177f;var basePt=Arc(baseT);
                    f.Sweep(t=>basePt+V(s*(.081f+.030f*j)*t,.013f*t,-(.142f-.028f*j)*t),
                        Vector3.up,t=>new Vector2(.025f,.018f)*Mathf.Lerp(1,.03f,t),
                        (i,t)=>i<5?2:1,8,8);
                }
                Stroke(Arc(1),V(s*.015f,.065f,-.076f),.006f,.006f,3,Vector3.up);
                // Owl-eye lunettes catch the edge light above the middle of the stock.
                f.Sweep(t=>V(s*(.045f+.028f*t),.066f+.020f*Mathf.Sin(Mathf.PI*t),.335f),
                    Vector3.up,t=>new Vector2(.037f,.035f)*(.45f+.55f*Mathf.Sin(Mathf.PI*t)),
                    (i,t)=>t>.68f?3:1,9);
            }
            f.Sweep(t=>V(.014f*t,-.013f-.182f*t,-.019f-.063f*t),Vector3.forward,
                t=>new Vector2(.034f,.043f)*(1-.19f*t),(i,t)=>t>.87f||t>.25f&&t<.35f?1:0,12);
            f.Sweep(t=>V(0,-.043f-.105f*Mathf.Sin(t*Mathf.PI),-.018f+.147f*t),
                Vector3.right,t=>new Vector2(.011f,.014f),(i,t)=>1,16);
            f.Sweep(t=>V(0,-.045f-.058f*t,.062f-.016f*Mathf.Sin(t*2.1f)),
                Vector3.right,t=>new Vector2(.012f,.012f)*(1-.41f*t),(i,t)=>2,8);
            f.Sweep(t=>V(0,-.046f-.015f*Mathf.Sin(Mathf.PI*t),.14f+.17f*t),
                Vector3.up,t=>new Vector2(.052f,.033f)*(.83f+.17f*Mathf.Sin(Mathf.PI*t)),(i,t)=>t<.14f||t>.84f?1:0);
            // The closed talons clasp the lower furniture. No hand ever contacts the painted chord.
            for(int hand=0;hand<2;hand++)
            {
                bool front=hand==0;float s=front?-1:1;
                var p=front?ForwardPalm:RearPalm;
                f.Sweep(t=>p+V(s*(.019f-.034f*t),-.012f+.020f*t,(t-.5f)*.104f),Vector3.up,
                    t=>new Vector2(.040f,.030f)*(.64f+.36f*Mathf.Sin(Mathf.PI*t)),(i,t)=>0,10);
                for(int j=0;j<3;j++)
                {
                    float z=(j-1)*.031f;
                    f.Sweep(t=>p+V(s*(-.003f-.044f*t),.012f-.027f*Mathf.Sin(Mathf.PI*t),z+.010f*t),
                        Vector3.forward,t=>new Vector2(.010f,.013f)*(1-.64f*t),(i,t)=>t>.69f?2:1,8,8);
                }
            }
        }
        var mesh=f.Mesh(bolt?"Moonflint • loaded quarrel":"Moonwing • glazed stock and feather prod");
        owned.Add(mesh);return mesh;
    }
    Mesh BracerMesh()
    {
        var f=new Forge();
        Vector3 Axis(float t)=>Vector3.forward*t;
        f.Loft(14,12,(i,t)=>
        {
            float a=i*2*Mathf.PI/14;
            float r=.063f*(1-.30f*t)*(.94f+.055f*Mathf.Sin(6*Mathf.PI*t));
            return Axis(t)+new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,0);
        },(i,t)=>t<.10f||t>.89f||t>.41f&&t<.49f?1:i<4?3:0,Axis);
        var mesh=f.Mesh("Nightwatch enamel bracer");owned.Add(mesh);return mesh;
    }

    Mesh Blade(int kind,int s)
    {
        var f=new Forge();
        const int count=8;
        // Octagonal section with two ivory bevels, a dark hammered body and a raised enamel spine.
        float[] span={1,.72f,.11f,-.56f,-1,-.56f,.11f,.72f};
        float[] ridge={0,.51f,1,.46f,0,-.46f,-1,-.51f};
        int[] pigments={2,kind==3?4:3,1,0,0,1,kind==3?4:3,2};
        f.Loft(count,28,(i,t)=>Spine(kind,s,t)+new Vector3(s*span[i]*Breadth(kind,t),
            (kind==3?.088f:.025f)*ridge[i]*(1-.92f*t),0),
            (i,t)=>pigments[i],t=>Spine(kind,s,t));
        float g=kind==3?2.6f:1f;
        void Sleeve(float a,float b,float radius,int p)
        {
            Vector3 Axis(float t)=>Vector3.forward*Mathf.Lerp(a*g,b*g,t);
            f.Loft(16,4,(i,t)=>Axis(t)+new Vector3(Mathf.Cos(i*Mathf.PI/8),Mathf.Sin(i*Mathf.PI/8),0)*
                (radius*g*(.95f+.085f*Mathf.Sin(Mathf.PI*t))),(i,t)=>p,Axis);
        }
        Sleeve(-.18f,.115f,.046f,0);
        for(int i=0;i<4;i++)Sleeve(-.15f+i*.049f,-.134f+i*.049f,.051f,i%2==0?1:3);
        Sleeve(.06f,.129f,.086f,1);Sleeve(-.20f,-.162f,.062f,1);
        if(kind==0||kind==3)
        {
            Vector3 Axis(float t)=>new(s*g*(.019f+.13f*Mathf.Sin(Mathf.PI*t*.81f)),0,g*(.11f+.39f*t));
            f.Loft(12,12,(i,t)=>Axis(t)+new Vector3(Mathf.Cos(i*Mathf.PI/6)*.054f*g,
                Mathf.Sin(i*Mathf.PI/6)*.027f*g,0)*(1-.98f*t),(i,t)=>i<6?1:2,Axis);
        }
        var mesh=f.Mesh("Chased crescent "+kind);owned.Add(mesh);return mesh;
    }
    Mesh LinkMesh(float wide,float narrow,int baseInk)
    {
        var f=new Forge();Vector3 Axis(float t)=>new(0,0,t);
        f.Loft(16,20,(i,t)=>
        {
            float a=i*Mathf.PI/8;float collar=.04f+.96f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.48f);
            float r=Mathf.Lerp(wide,narrow,t)*(.85f+.18f*collar+.09f*Mathf.Sin(4*Mathf.PI*t));
            return new Vector3(Mathf.Sin(a)*r,Mathf.Cos(a)*r*.84f,t);
        },(i,t)=>t<.09f||t>.90f||t>.39f&&t<.45f?1:(i==4||i==12)?4:baseInk,Axis);
        var mesh=f.Mesh("Stepped armature casting");owned.Add(mesh);return mesh;
    }
    Mesh SocketMesh()
    {
        var f=new Forge();Vector3 Axis(float t)=>new(0,0,(t-.5f)*.94f);
        f.Loft(24,10,(i,t)=>
        {
            float a=i*Mathf.PI/12;float r=.44f+.55f*Mathf.Sin(t*Mathf.PI);
            return Axis(t)+new Vector3(Mathf.Sin(a)*r,Mathf.Cos(a)*r,0);
        },(i,t)=>t<.12f||t>.88f?4:t<.26f||t>.74f?1:0,Axis);
        var mesh=f.Mesh("Inlaid bronze bearing");owned.Add(mesh);return mesh;
    }
    public void Dispose()
    {
        for(int i=owned.Count-1;i>=0;i--)if(owned[i])Object.DestroyImmediate(owned[i]);
        owned.Clear();
    }
}
