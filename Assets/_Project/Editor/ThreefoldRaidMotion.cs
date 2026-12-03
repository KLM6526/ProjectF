using UnityEngine;
using static ArenaFighterMotion;

internal sealed class ThreefoldRaidMotion
{
    internal enum Role { Wolf, Fox, Owl }
    readonly Role role;
    readonly Transform[] bones;
    readonly Transform body;
    readonly AnimationClip[] clips;
    readonly Vector3 origin;
    readonly float soleOffset;
    internal Vector3 Position { get; private set; }
    internal Transform Body=>body;
    internal Transform Joint(ArenaFighterModel.Bone bone)=>bones[(int)bone];

    readonly struct Key
    {
        public readonly float time;
        public readonly Vector3 point;
        public Key(float t,float x,float y,float z) {time=t;point=new Vector3(x,y,z);}
    }
    // Positions are blocked in stage metres. The furnace looks downstage (+Z).
    static readonly Key[] Wolf = {
        new(0,-2.1f,0,19.4f),new(2.5f,-2.5f,0,16.4f),new(3.8f,-3,0,14.7f),new(4.6f,-3.9f,0,11.7f),
        new(5.0f,-4.6f,.25f,10.9f),new(5.33f,-7.0f,.8f,10.1f),new(5.67f,-7.6f,0,9.8f),
        new(6.10f,-7.5f,0,9.9f),new(6.72f,-5.6f,1.32f,8.5f),new(7.02f,-4.8f,1.25f,7.8f),
        new(7.45f,-4.5f,0,8.2f),new(9.7f,-5.2f,0,9.7f),new(12.4f,-3.15f,0,11.5f),
        new(14.25f,-1.1f,0,12.2f),new(16.8f,-1.1f,0,12.2f),new(18.3f,-2,0,11.3f),
        new(20.2f,-3.7f,0,9.6f),new(21.45f,-4.6f,0,8.8f),new(22.6f,-5.1f,0,8.9f),
        new(23.25f,-3.9f,1.25f,7.3f),new(24.14f,-1.9f,2.1f,5.4f),new(24.55f,-.91f,1.4f,4.9f),
        new(25.1f,-2.9f,.95f,6.4f),new(25.68f,-4,0,7.9f),new(27.7f,-3.4f,0,9.1f),new(30,-3.1f,0,9.1f)};
    static readonly Key[] Fox = {
        new(0,3.7f,0,19.1f),new(3.8f,4.1f,0,15.4f),new(6.1f,6.2f,0,13.9f),new(7.65f,7.5f,0,13.25f),
        new(8.24f,8.75f,.22f,12.4f),new(8.82f,10.6f,1.35f,10.1f),new(9.32f,10.05f,.05f,8.35f),
        new(9.72f,9.2f,0,7.5f),new(10.56f,6.42f,.55f,7.55f),new(10.91f,4.96f,.85f,7.4f),
        new(11.25f,4.45f,1.63f,8.1f),new(11.65f,4.25f,.7f,7.45f),new(12.1f,3.5f,0,8.2f),
        new(13.65f,1.25f,0,11.2f),new(14.52f,1.05f,0,12.0f),new(16.88f,1.05f,0,12.0f),
        new(19.85f,3.95f,0,10.8f),new(21.25f,5.8f,0,8.7f),new(22.5f,5.45f,0,8.0f),
        new(23.5f,4.05f,1.9f,6.2f),new(24.11f,2.12f,2.7f,5.3f),new(24.55f,1.1f,1.7f,4.8f),
        new(25.2f,3.4f,1.12f,6.7f),new(25.8f,3.9f,0,8.4f),new(28.2f,2.8f,0,9.6f),new(30,2.75f,0,9.5f)};
    static readonly Key[] Owl = {
        new(0,.7f,0,21),new(3.8f,.35f,0,17.2f),new(7.3f,1.05f,0,15.8f),new(9.6f,.1f,.45f,15.2f),
        new(11.55f,-.9f,1.35f,14.8f),new(12.9f,-.45f,.65f,13.5f),new(14.1f,0,0,12.72f),
        new(15.45f,0,.58f,12.63f),new(16.86f,0,.2f,12.7f),new(18.08f,0,1.1f,13.0f),
        new(18.75f,.6f,1.85f,12.6f),new(20.2f,.65f,.50f,12.5f),new(21.9f,0,0,12.8f),
        new(23.65f,.1f,1.8f,11.75f),new(24.55f,.2f,2.35f,11.2f),new(25.8f,0,.75f,11.9f),
        new(27.14f,0,0,11.5f),new(30,0,0,10.6f)};

    public ThreefoldRaidMotion(Role role,Transform stage,Vector3 origin,ArenaFighterLibrary art)
    {
        this.role=role; this.origin=origin; clips=art.motions;
        int id=ArenaFighterModel.Index(role.ToString().ToLowerInvariant());
        body=new GameObject(role.ToString()).transform; body.SetParent(stage,false);
        var mesh=art.models[id];
        soleOffset=mesh.bounds.min.y*1.12f;
        var inverse=mesh.bindposes;
        bones=new Transform[inverse.Length];
        for(int b=0;b<bones.Length;b++)
        {
            int parent=ArenaFighterModel.Parents[b];
            var joint=bones[b]=new GameObject(((ArenaFighterModel.Bone)b).ToString()).transform;
            joint.SetParent(parent<0?body:bones[parent],false);
            var pivot=inverse[b].inverse.MultiplyPoint3x4(Vector3.zero);
            joint.localPosition=parent<0?pivot:pivot-inverse[parent].inverse.MultiplyPoint3x4(Vector3.zero);
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=mesh; skin.sharedMaterial=art.MaterialFor(id,0);
        skin.bones=bones; skin.rootBone=bones[0]; skin.quality=SkinQuality.Bone4; skin.updateWhenOffscreen=true;
        skin.localBounds=new Bounds(Vector3.up,new Vector3(5,5,5));
        body.localScale=Vector3.one*1.12f;
    }

    static Vector3 Track(Key[] keys,float t)
    {
        for(int i=1;i<keys.Length;i++)
        {
            if(t>keys[i].time) continue;
            var a=keys[i-1];var b=keys[i];
            var prev=keys[Mathf.Max(0,i-2)];var next=keys[Mathf.Min(i+1,keys.Length-1)];
            float duration=b.time-a.time, u=Mathf.InverseLerp(a.time,b.time,t),u2=u*u,u3=u2*u;
            var m=(b.point-prev.point)*duration/(b.time-prev.time);
            var n=(next.point-a.point)*duration/(next.time-a.time);
            var position=(2*u3-3*u2+1)*a.point+(u3-2*u2+u)*m+(-2*u3+3*u2)*b.point+(u3-u2)*n;
            position.y=Mathf.Max(0,position.y);
            return position;
        }
        return keys[keys.Length-1].point;
    }

    internal void Sample(float t)
    {
        Key[] keys=role==Role.Wolf?Wolf:role==Role.Fox?Fox:Owl;
        var p=Track(keys,t);var velocity=(Track(keys,t+.025f)-Track(keys,t-.025f))/.05f;
        var focus=(role==Role.Wolf?new Vector3(-4.3f,0,6.9f):new Vector3(4.3f,0,6.9f));
        if(role==Role.Owl||t>12)focus=new Vector3(0,0,3.4f);
        Vector3 facing=Vector3.ProjectOnPlane(focus-p,Vector3.up).normalized;
        if(t>27.6f) facing=Vector3.Slerp(facing,new Vector3(.43f,0,.9f),S(27.6f,29.1f,t));
        Position=origin+p;
        body.SetPositionAndRotation(Position-Vector3.up*soleOffset,Quaternion.LookRotation(facing,Vector3.up));
        Move move=velocity.magnitude>.65f?Move.Run:Move.Idle;
        float phase=t*(move==Move.Run?1.46f:.72f)+(int)role*.25f;
        void Action(float start,float end,Move use,float a=0,float b=1)
        {
            if(t<start||t>=end)return;
            move=use; phase=Mathf.Lerp(a,b,Mathf.InverseLerp(start,end,t));
        }
        if(role==Role.Wolf)
        {
            Action(4.36f,5.04f,Move.Ward,.02f,.73f);Action(5.04f,5.85f,Move.Dodge);
            Action(6.12f,7.18f,Move.HookL);Action(7.18f,7.58f,Move.JabR);
            Action(13.95f,16.45f,Move.Ward,.15f,.72f);
            Action(21.75f,22.9f,Move.Ward,.05f,.55f);Action(23.1f,24.98f,Move.Slam);
            Action(25,25.72f,Move.Dodge);Action(25.72f,26.45f,Move.Ward,.2f,.8f);
        } else if(role==Role.Fox)
        {
            Action(7.65f,8.4f,Move.Ward,.03f,.43f);Action(8.4f,9.43f,Move.Dodge);
            Action(10.32f,11.15f,Move.JabR);Action(11.18f,11.96f,Move.HookL);
            Action(14.05f,16.5f,Move.Ward,.08f,.7f);
            Action(22.7f,23.72f,Move.Dodge);Action(23.72f,24.9f,Move.HookL);Action(25.03f,25.85f,Move.Dodge);
        } else
        {
            Action(6.05f,7.4f,Move.Shot);Action(9.28f,11.8f,Move.Cast);
            Action(12.75f,16.75f,Move.Ward,.03f,.82f);Action(17.62f,19.35f,Move.Shot,.04f,.96f);
            Action(21.65f,24.4f,Move.Ultimate,.03f,.67f);Action(24.4f,25.57f,Move.Shot);
        }
        var clip=clips[(int)move];
        clip.SampleAnimation(body.gameObject,Mathf.Repeat(phase,1)*clip.length);
        if(role==Role.Owl)
        {
            float spread=Arc(9.25f,12.8f,t)+Arc(13,16.95f,t)+Arc(17.1f,20.65f,t)+Arc(22,26.25f,t);
            bones[(int)ArenaFighterModel.Bone.LeftWing].localRotation*=Quaternion.Euler(-12*spread,25*spread,-37*spread);
            bones[(int)ArenaFighterModel.Bone.RightWing].localRotation*=Quaternion.Euler(-12*spread,-25*spread,37*spread);
        }
        if(role!=Role.Owl)
        {
            float slash=role==Role.Wolf?Arc(6.45f,7.38f,t):Arc(10.35f,11.08f,t);
            slash+=Arc(23.65f,24.9f,t);
            bones[(int)ArenaFighterModel.Bone.Chest].localRotation*=Quaternion.Euler(12*slash,24*slash*(role==Role.Fox?-1:1),0);
        }
        ThreefoldActionKeys.Apply(role,t,bones);
        if(role==Role.Fox)
        {
            // The tucked somersault rotates about the hips on the sampled jump arc.
            var hip=bones[(int)ArenaFighterModel.Bone.Pelvis];
            var center=hip.position;
            body.rotation*=Quaternion.Euler(-360*S(8.36f,9.4f,t),360*S(10.96f,11.74f,t),19*Arc(23.1f,24.66f,t));
            body.position+=center-hip.position;
        }
    }
    internal static float S(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    internal static float Arc(float a,float b,float t)=>Mathf.Sin(Mathf.PI*Mathf.InverseLerp(a,b,t));
}
