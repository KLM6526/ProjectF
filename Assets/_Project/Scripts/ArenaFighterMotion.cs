using UnityEngine;
using static ArenaFighterModel;

/// <summary>In-place animation curves shared by the arena rig. Impact keys occur before recovery.</summary>
public static class ArenaFighterMotion
{
    public enum Move
    {
        Idle, Run, Dodge, JabR, HookL, Slam, Shot, Cast, Ward, Rally, Ultimate, Hurt, Down,
        MothHover, MothSail, MothNeedle, MothVeil, MothEclipse, OwlShot,
        Walk, StrafeLeft, StrafeRight, Backpedal, HawkAim, HawkShot, HawkReload, OwlAim, OwlReload, CastLeft, CastRight, HawkCarry, OwlCarry
    }
    public static readonly float[] Duration = {2.15f,.60f,.28f,.38f,.40f,.62f,.32f,.57f,.68f,.72f,1.02f,.30f,.65f,1.6f,.62f,.36f,.70f,1.27f,.32f,
        .94f,.66f,.66f,.76f,1.8f,.25f,1.8f,1.8f,1.8f,.39f,.39f,2.15f,2.15f};
    static bool Loops(Move move) => move is Move.Idle or Move.Walk or Move.Run or Move.StrafeLeft or Move.StrafeRight or
        Move.Backpedal or Move.MothHover or Move.MothSail or Move.HawkAim or Move.OwlAim or Move.HawkCarry or Move.OwlCarry;
    public static bool UpperBody(Move move) => move is Move.HawkCarry or Move.HawkAim or Move.HawkShot or Move.HawkReload or
        Move.OwlCarry or Move.OwlAim or Move.OwlShot or Move.OwlReload or Move.CastLeft or Move.CastRight;
    public static AnimationClip[] MakeClips()
    {
        var clips=new AnimationClip[Duration.Length];
        var paths=new string[Pivots.Length];
        for(int b=0;b<paths.Length;b++)
            paths[b]=(Parents[b]<0?"":paths[Parents[b]]+"/")+(Bone)b;
        for(int m=0;m<clips.Length;m++)
        {
            var move=(Move)m;
            var wrap=Loops(move)?WrapMode.Loop:WrapMode.ClampForever;
            var clip=new AnimationClip { name=move.ToString(),legacy=true,frameRate=60,wrapMode=wrap };
            int frames=Mathf.CeilToInt(Duration[m]*clip.frameRate);
            for(int b=0;b<Pivots.Length;b++)
            {
                var curves=new[]{new AnimationCurve(),new AnimationCurve(),new AnimationCurve(),new AnimationCurve()};
                var hips=new[]{new AnimationCurve(),new AnimationCurve(),new AnimationCurve()};
                Quaternion last=Quaternion.identity;
                for(int f=0;f<=frames;f++)
                {
                    float t=(float)f/frames;
                    Quaternion q=Quaternion.Euler(Pose(move,(Bone)b,t,out float vertical));
                    if(Quaternion.Dot(last,q)<0) q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
                    float sec=t*Duration[m];
                    last=q;
                    curves[0].AddKey(sec,q.x); curves[1].AddKey(sec,q.y);
                    curves[2].AddKey(sec,q.z); curves[3].AddKey(sec,q.w);
                    if(b==0)
                    {
                        Vector3 hip=Pivots[0]+HipTravel(move,t)+Vector3.up*vertical;
                        for(int axis=0;axis<3;axis++)hips[axis].AddKey(sec,hip[axis]);
                    }
                }
                for(int axis=0;axis<4;axis++) clip.SetCurve(paths[b],typeof(Transform),"localRotation."+"xyzw"[axis],curves[axis]);
                if(b==0)
                    for(int axis=0;axis<3;axis++)clip.SetCurve(paths[b],typeof(Transform),"localPosition."+"xyz"[axis],hips[axis]);
            }
            clip.EnsureQuaternionContinuity();
            clips[m]=clip;
        }
        return clips;
    }

    static float Pulse(float t,float peak)
    {
        float q=t<peak?t/peak:(1-t)/(1-peak);
        return Mathf.SmoothStep(0,1,Mathf.Clamp01(q));
    }
    // Contact, compression, passing, toe-off and swing. Opposite legs sample half a cycle apart.
    static readonly float[] WalkHip={-27,-17,0,17,25,14,-11,-29};
    static readonly float[] WalkKnee={10,20,8,5,22,54,48,23};
    static readonly float[] RunHip={-50,-27,9,31,43,16,-29,-57};
    static readonly float[] RunKnee={23,36,14,9,49,88,76,42};
    static float Stride(float phase,float[] keys)
    {
        float sample=Mathf.Repeat(phase,1f)*8;
        int i=(int)sample;
        float u=sample-i;
        float a=keys[(i+7)%8],b=keys[i%8],c=keys[(i+1)%8],d=keys[(i+2)%8];
        return b+.5f*u*((c-a)+u*((2*a-5*b+4*c-d)+u*(3*b-a-3*c+d)));
    }
    static Vector3 HipTravel(Move move,float t)
    {
        float turn=t*2*Mathf.PI;
        switch(move)
        {
            case Move.Idle: return new Vector3(.016f*Mathf.Sin(turn),0,0);
            case Move.Walk: return new Vector3(-.043f*Mathf.Cos(turn),0,-.023f*Mathf.Sin(turn*2));
            case Move.Run: return new Vector3(-.030f*Mathf.Cos(turn),0,.042f*Mathf.Sin(turn*2));
            case Move.StrafeLeft: case Move.StrafeRight: return Vector3.right*(move==Move.StrafeRight?1:-1)*.052f*Mathf.Cos(turn);
            case Move.Backpedal: return Vector3.right*.025f*Mathf.Cos(turn);
            case Move.Dodge: return Vector3.forward*(.17f*Pulse(t,.42f));
            case Move.JabR: case Move.HookL: case Move.Slam:
                float wind=Pulse(Mathf.Clamp01(t/.31f),.57f),hit=Pulse(Mathf.Clamp01((t-.14f)/.86f),.23f);
                return new Vector3((move==Move.HookL?-1:1)*.046f*(wind-hit),0,-.065f*wind+.14f*hit);
            case Move.Hurt: return Vector3.back*.11f*Pulse(t,.18f);
            default: return Vector3.zero;
        }
    }
    static Vector3 Pose(Move move,Bone b,float t,out float vertical)
    {
        float wave=Mathf.Sin(t*2*Mathf.PI);
        bool left=b==Bone.LeftArm||b==Bone.LeftForearm||b==Bone.LeftThigh||b==Bone.LeftShin||b==Bone.LeftWing;
        float s=left?-1:1;
        bool upper=b==Bone.LeftArm||b==Bone.RightArm, fore=b==Bone.LeftForearm||b==Bone.RightForearm;
        bool thigh=b==Bone.LeftThigh||b==Bone.RightThigh,shin=b==Bone.LeftShin||b==Bone.RightShin;
        bool wing=b==Bone.LeftWing||b==Bone.RightWing;
        Vector3 rot=upper?new Vector3(-8,0,6*s):fore?new Vector3(-15,0,0):Vector3.zero;
        vertical=0;
        switch(move)
        {
            case Move.MothHover:
            case Move.MothSail:
                bool moving=move==Move.MothSail;
                vertical=(moving?.052f:.024f)*wave;
                if(wing)rot=new(4*wave,s*(moving?24+24*wave:12+14*wave),s*(4+8*wave));
                if(upper)rot=new(-14+5*wave,0,s*(14+3*wave));
                if(fore)rot.x=-26;
                if(b==Bone.Chest)rot.x=moving?11:2*wave;
                if(thigh)rot.x=moving?s*25*wave:-5;
                if(shin)rot.x=moving?18+18*s*wave:7;
                break;
            case Move.MothNeedle:
            case Move.MothVeil:
            case Move.MothEclipse:
                bool eclipse=move==Move.MothEclipse, veil=move==Move.MothVeil;
                float flare=Pulse(t,eclipse?.54f:.30f);
                if(wing)rot=new(-15*flare,s*(eclipse?-36:veil?49:24)*flare,s*(eclipse?29:19)*flare);
                if(upper)rot=new(-(eclipse?118:veil?65:left?26:91)*flare,0,s*(eclipse?63:veil?37:16)*flare);
                if(fore)rot.x=-17-29*flare;
                if(b==Bone.Chest)rot=new((eclipse?-16:9)*flare,veil?0:16*flare,0);
                if(b==Bone.Head)rot.x=(eclipse?-13:-5)*flare;
                if(thigh)rot.x=-13*flare;
                if(shin)rot.x=20*flare;
                vertical=(eclipse?.15f:.035f)*flare;
                break;
            case Move.Idle:
                vertical=-.024f+.022f*wave;
                if(b==Bone.Chest)rot=new(3+3.5f*wave,-5+3*wave,2*wave);
                if(b==Bone.Head)rot=new(-2-3*wave,5+4*Mathf.Cos(t*2*Mathf.PI),-wave);
                if(thigh)rot=new(left?-11:5,0,s*(2+wave));
                if(shin)rot.x=left?15+3*wave:8-2*wave;
                if(upper)rot=new((left?-18:-12)+5*wave,s*5,s*(8+3*wave));
                if(fore)rot.x=(left?-36:-29)-5*wave;
                if(b==Bone.Tail)rot=new(5*wave,13*Mathf.Sin(t*2*Mathf.PI-.35f),0);
                if(wing)rot.z=s*(5+4*wave);
                break;
            case Move.Walk: case Move.Run: case Move.Backpedal:
                bool run=move==Move.Run,back=move==Move.Backpedal;
                float phase=(back?1-t:t)+(left?0:.5f);
                float swing=Stride(phase,run?RunHip:WalkHip),knee=Stride(phase,run?RunKnee:WalkKnee);
                vertical=(run?-.095f:-.045f)-(run?.060f:.032f)*Mathf.Sin(t*4*Mathf.PI);
                if(thigh)rot=new(swing*(back?.75f:1),0,s*(run?4:2));
                if(shin)rot.x=knee*(back?.72f:1);
                if(upper)rot=new(-swing*(run?.94f:.82f)-(run?15:6),0,s*(run?10:6));
                if(fore)rot.x=(run?-60:-28)+swing*.43f;
                float counter=Mathf.Cos(phase*2*Mathf.PI)*s;
                if(b==Bone.Chest) rot=new(back?-5:run?16:6,(run?13:10)*counter,(run?5:3)*counter);
                if(b==Bone.Head)rot=new(back?3:run?-11:-4,-5*counter,-2*counter);
                if(wing)rot.z=s*(11+7*wave);
                if(b==Bone.Tail)rot=new(run?16:7,19*Mathf.Sin(t*2*Mathf.PI-.55f),0);
                break;
            case Move.StrafeRight: case Move.StrafeLeft:
                float side=move==Move.StrafeRight?1:-1;
                float footPhase=t+((s==side)?0:.5f);
                float footwave=Mathf.Cos(footPhase*2*Mathf.PI);
                vertical=-.085f-.035f*Mathf.Cos(t*4*Mathf.PI);
                if(thigh)rot=new(-17-12*Mathf.Max(0,-footwave),side*7,side*footwave*27+s*4);
                if(shin)rot.x=18+31*Mathf.Max(0,-Mathf.Sin(footPhase*2*Mathf.PI));
                if(upper)rot=new(-21+12*footwave,0,s*17-side*8);
                if(fore)rot.x=-43;
                if(b==Bone.Chest)rot=new(7,side*9,-side*(9+3*wave));
                if(b==Bone.Head)rot=new(-4,-side*7,side*5);
                if(b==Bone.Tail)rot=new(10,-side*(15+8*wave),0);
                break;
            case Move.Dodge:
                float dash=Pulse(t,.34f),plant=Pulse(Mathf.Clamp01((t-.5f)/.5f),.48f);
                vertical=-.26f*dash-.095f*plant;
                if(b==Bone.Chest)rot=new(44*dash+14*plant,-17*dash,-13*dash);
                if(b==Bone.Head)rot=new(-24*dash,9*dash,6*dash);
                if(thigh)rot.x=(left?-69:32)*dash+(left?14:-34)*plant;
                if(shin)rot.x=(left?70:45)*dash+30*plant;
                if(upper)rot=new((left?48:-39)*dash,0,s*21*dash);
                if(fore)rot.x=-22-(left?19:46)*dash;
                if(wing)rot.z=30*s*dash;
                if(b==Bone.Tail)rot.x=32*dash;
                break;
            case Move.JabR:case Move.HookL:case Move.Slam:
                bool heavy=move==Move.Slam,active=heavy||((move==Move.HookL)==left);
                float wind=Pulse(Mathf.Clamp01(t/.29f),.58f);
                float blow=Pulse(Mathf.Clamp01((t-.13f)/.87f),.19f);
                float swingSide=move==Move.HookL?-1:1;
                if(upper)rot=active?new(-10+40*wind-(heavy?112:83)*blow,10*s*wind-21*s*blow,(heavy?12:18)*s*wind+8*s*blow):new(-28-10*blow,0,8*s);
                if(fore)rot.x=active?-20-45*wind+18*blow:-48;
                if(b==Bone.Chest)rot=new(4+(heavy?28:17)*blow-(heavy?19:11)*wind,(heavy?15:41)*swingSide*(wind-blow),9*swingSide*blow);
                if(b==Bone.Head)rot.y=13*swingSide*(blow-wind);
                if(thigh)rot.x=(left?-30:19)*blow-(left?10:20)*wind;
                if(shin)rot.x=(left?32:11)*blow+26*wind;
                if(b==Bone.Tail)rot.y=18*swingSide*(blow-wind);
                vertical=-.095f*wind-.08f*blow;
                break;
            case Move.Shot:
                float shot=Pulse(t,.22f);
                if(upper)rot=new(-61+(left?0:15)*shot,left?19:-9,left?-8:6);
                if(fore)rot=new(left?-38:-18-14*shot,0,0);
                if(b==Bone.Chest)rot=new(-5*shot,-10-6*shot,0);
                if(b==Bone.Head)rot.y=10;
                break;
            case Move.OwlShot: case Move.OwlAim: case Move.OwlReload: case Move.OwlCarry:
            case Move.HawkShot: case Move.HawkAim: case Move.HawkReload: case Move.HawkCarry:
                bool owl=move is Move.OwlShot or Move.OwlAim or Move.OwlReload or Move.OwlCarry;
                bool carry=move is Move.OwlCarry or Move.HawkCarry;
                bool loading=move is Move.OwlReload or Move.HawkReload;
                bool firing=move is Move.OwlShot or Move.HawkShot;
                float recoil=firing?Pulse(t,owl?.18f:.14f):0;
                float breath=loading||firing?0:wave;
                float open=loading?Mathf.SmoothStep(0,1,t/.26f)*(1-Mathf.SmoothStep(0,1,(t-.7f)/.30f)):0;
                float seat=loading?Pulse(Mathf.Clamp01((t-.35f)/.42f),.48f):0;
                float close=loading?Pulse(Mathf.Clamp01((t-.71f)/.22f),.40f):0;
                // The measured two-hand grips are in body space. Keep all
                // shouldering yaw on the chest so the moving legs can own the pelvis.
                if(b==Bone.Chest)rot=new((owl?-3:-6)*recoil+(carry?18+2*breath:.85f*breath)+10*open-3*close,
                    (owl?52:43)-(carry?14:0)-13*open,(carry?8:0)+8*open);
                if(b==Bone.Head)rot=new(2+2*recoil+13*open-(carry?12:0),-(owl?47:43)+(carry?13:0)+16*open,1.5f-4*open-(carry?6:0));
                if(upper)rot=owl?
                    (left?new(-40.53f,3.03f,-2.69f):new(-76.95f,-41.15f,-48.40f)):
                    (left?new(-61.337f,2.465f,7.185f):new(-85.143f,-38.320f,-41.221f));
                if(fore)rot=owl?
                    (left?new(-52.68f,9.75f,8.07f):new(23.18f,16.37f,70.52f)):
                    (left?new(-28.659f,-8.398f,-6.826f):new(33.303f,17.368f,61.084f));
                if(upper&&left)rot+=new Vector3(37*open-19*seat,13*open+(owl?18:-12)*seat, -17*open+9*seat);
                if(fore&&left)rot+=new Vector3((owl?-14:27)*open-39*seat-15*close,10*seat,12*open);
                if(upper&&!left)rot+=new Vector3(15*open,-5*open,9*open);
                if(fore&&!left)rot+=new Vector3(-7*open,4*open,-8*open);
                if(thigh)rot.x=left?-9:9;
                if(shin)rot.x=left?14:8;
                vertical=-.018f*recoil;
                break;
            case Move.CastLeft: case Move.CastRight:
                bool leading=(move==Move.CastLeft)==left;
                float gather=Pulse(Mathf.Clamp01(t/.34f),.65f);
                float toss=Pulse(Mathf.Clamp01((t-.18f)/.82f),.22f);
                float turn=move==Move.CastLeft?-1:1;
                if(upper)rot=new(leading?-22+24*gather-78*toss:-30+18*toss,turn*(18*gather-12*toss),s*(17+18*gather+8*toss));
                if(fore)rot.x=leading?-22-43*gather+12*toss:-42-10*toss;
                if(b==Bone.Chest)rot=new(-6*gather+12*toss,turn*(27*gather-28*toss),-turn*6*toss);
                if(b==Bone.Head)rot.y=turn*(-13*gather+12*toss);
                if(wing)rot.z=s*(8+20*toss);
                if(b==Bone.Tail)rot.y=turn*(24*gather-19*toss);
                break;
            case Move.Cast:case Move.Ward:case Move.Rally:case Move.Ultimate:
                bool grand=move==Move.Ultimate, guard=move==Move.Ward;
                float power=Pulse(t,grand?.46f:.35f);
                if(upper)rot=new(-(guard?48:grand?100:64)*power,(guard?23:-10)*s*power,(guard?-20:grand?57:30)*s*power);
                if(fore)rot.x=-14-(guard?64:27)*power;
                if(b==Bone.Chest)rot=new((grand?-14:guard?14:-7)*power,move==Move.Cast?22*power:0,0);
                if(b==Bone.Head)rot.x=(grand?-10:5)*power;
                if(wing)rot.z=s*(grand?44:23)*power;
                if(b==Bone.Tail)rot.x=24*power;
                if(thigh)rot.x=-11*power;
                if(shin)rot.x=18*power;
                vertical=(grand?.07f:-.04f)*power;
                break;
            case Move.Hurt:
                float hit=Pulse(t,.2f);
                if(b==Bone.Chest)rot=new(-27*hit,-22*hit,13*hit);
                if(b==Bone.Head)rot=new(-12*hit,8*hit,-7*hit);
                if(upper)rot+=new Vector3(-13*hit,0,s*30*hit);
                if(fore)rot.x-=22*hit;
                if(thigh)rot.x=(left?-30:10)*hit;
                if(shin)rot.x=(left?42:16)*hit;
                vertical=-.095f*hit;
                break;
            case Move.Down:
                float down=Mathf.SmoothStep(0,1,t);
                if(b==Bone.Pelvis)rot.x=15*down;
                if(b==Bone.Chest)rot.x=29*down;
                if(b==Bone.Head)rot.x=21*down;
                if(thigh)rot.x=-62*down;
                if(shin)rot.x=81*down;
                if(upper)rot.x=-42*down;
                vertical=-.43f*down;
                break;
        }
        return rot;
    }
}
