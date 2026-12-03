using System;
using UnityEngine;
using UnityEngine.Rendering;
using static ArenaFighterMotion;

/// <summary>Installs a skinned model on the existing network actor. All motion is in place and all collisions remain on the actor.</summary>
[DisallowMultipleComponent]
public sealed class ArenaFighterVisual : MonoBehaviour
{
    public ArenaFighterLibrary library;
    static readonly Mesh[] FallbackMeshes=new Mesh[ArenaFighterModel.Keys.Length];
    static readonly Material[] FallbackTeams=new Material[2], TrailInk=new Material[2];
    static AnimationClip[] fallbackMotions;
    static readonly string[] MotionNames=Enum.GetNames(typeof(Move));
    static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColor=Shader.PropertyToID("_EmissionColor");
    ArenaFighterLibrary source;
    GuardianActor actor;
    PlayerHealth health;
    PlayerMotor motor;
    RifleWeapon rifle;
    Animation animator;
    Transform model;
    SkinnedMeshRenderer skin;
    ArenaBladeWake wake;
    readonly Transform[] bones=new Transform[ArenaFighterModel.Pivots.Length];
    float actionUntil, upperUntil, moveSpeed, lastHp, flashUntil, modelScale;
    bool flashLit;
    int team, index, combo;
    Vector3 lastPosition, planarVelocity;
    Move current;
    Move? currentUpper;
    MaterialPropertyBlock flash;
    public string ModelKey=>ArenaFighterModel.Keys[index];
    Move IdleMotion => ModelKey == "moth" ? Move.MothHover : Move.Idle;
    bool CarriesRangedWeapon => ModelKey=="hawk" || ModelKey=="owl";
    Move WeaponCarry => ModelKey=="owl" ? Move.OwlCarry : Move.HawkCarry;
    Move WeaponAim => ModelKey=="owl" ? Move.OwlAim : Move.HawkAim;
    Move WeaponShot => ModelKey=="owl" ? Move.OwlShot : Move.HawkShot;
    Move WeaponReload => ModelKey=="owl" ? Move.OwlReload : Move.HawkReload;

    public bool TryGetWeaponMuzzle(out Vector3 position)
    {
        position=default;
        var grip=bones[(int)ArenaFighterModel.Bone.RightForearm];
        if(!grip || !ArenaRangedSockets.TryGet(ModelKey,out var local,out _))return false;
        position=grip.TransformPoint(local);
        return true;
    }

    public bool ReadyForInspection => skin && animator && skin.sharedMesh;

    public SkinnedMeshRenderer CreateInspectionFigure(Transform studio)
    {
        if (!ReadyForInspection) return null;
        // Clone only the animated visual hierarchy. It contains the live fighter's bound mesh,
        // team material and idle clip, including fallback art on older prefabs.
        var copy = Instantiate(model.gameObject, studio, false);
        copy.name = ModelKey;
        copy.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        copy.transform.localScale = Vector3.one;
        copy.SetActive(true);
        foreach (var effect in copy.GetComponentsInChildren<MeshRenderer>(true)) effect.enabled = false;
        var motion = copy.GetComponent<Animation>();
        motion.cullingType = AnimationCullingType.AlwaysAnimate;
        motion.Stop();
        motion.Play(IdleMotion.ToString());
        if(CarriesRangedWeapon)
        {
            var carry=motion[MotionNames[(int)WeaponCarry]];
            carry.layer=1;
            carry.AddMixingTransform(copy.transform.Find("Pelvis/Chest"),true);
            motion.Play(carry.name,PlayMode.StopSameLayer);
        }
        var figure = copy.GetComponent<SkinnedMeshRenderer>();
        figure.SetPropertyBlock(null);
        figure.updateWhenOffscreen = true;
        return figure;
    }

    public static ArenaFighterVisual Attach(GuardianActor actor,string heroKey=null)
    {
        var view=actor.GetComponent<ArenaFighterVisual>();
        if(!view)view=actor.gameObject.AddComponent<ArenaFighterVisual>();
        view.actor=actor;
        var key=actor.guardian?(actor.team==0?"guardian":"emberguard"):actor.creature?(actor.ranged?"sentry":"collector"):heroKey??"wolf";
        view.Install(key,actor.team);
        return view;
    }
    public static ArenaFighterVisual Attach(PlayerSkills player)
    {
        var view=player.GetComponent<ArenaFighterVisual>();
        if(!view)view=player.gameObject.AddComponent<ArenaFighterVisual>();
        view.health=player.GetComponent<PlayerHealth>();
        view.rifle=player.GetComponent<RifleWeapon>();
        view.motor=player.GetComponent<PlayerMotor>();
        string key=player.Kit ? player.Kit.name : "KitWolf";
        view.Install(key.StartsWith("Kit",StringComparison.Ordinal)?key.Substring(3).ToLowerInvariant():"wolf",0);
        return view;
    }
    void Install(string key,int side)
    {
        team=Mathf.Clamp(side,0,1);
        index=ArenaFighterModel.Index(key);
        if(animator)
        {
            skin.sharedMesh=GetMesh(index);
            var bind=skin.sharedMesh.bindposes;
            AlignFeet();
            if(source && source.MaterialFor(index,team))skin.sharedMaterial=source.MaterialFor(index,team);
            for(int i=0;i<bones.Length;i++)bones[i].localPosition=JointOffset(i,bind);
            Show(true);
            return;
        }
        source=library;
        // Preserve the geometry component for host hurtbox flash and any legacy aim/weapon references.
        var previous=GetComponentsInChildren<MeshRenderer>(true);
        Material sourceMaterial=null;
        foreach(var original in previous)
        {
            bool originalWeapon=original.name=="Weapon"||original.name=="Rifle"||(health && original.transform.parent==transform && original.name=="Cube");
            if(original.transform!=transform && original.name!="Body" && !originalWeapon)continue;
            if(!sourceMaterial)sourceMaterial=original.sharedMaterial;
            original.forceRenderingOff=true;
        }
        model=new GameObject("Arena Figure").transform;
        model.SetParent(transform,false);
        model.localPosition=actor && actor.guardian?Vector3.zero:Vector3.down;
        if(actor && actor.guardian && team==1)model.localRotation=Quaternion.Euler(0,180,0);
        modelScale=actor && actor.guardian?2.9f:1;
        model.localScale=Vector3.one*modelScale;
        var selected=GetMesh(index);
        var rest=selected.bindposes;
        for(int i=0;i<bones.Length;i++)
        {
            int parent=ArenaFighterModel.Parents[i];
            var bone=new GameObject(((ArenaFighterModel.Bone)i).ToString()).transform;
            bone.SetParent(parent<0?model:bones[parent],false);
            bone.localPosition=JointOffset(i,rest);
            bones[i]=bone;
        }
        skin=model.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=selected;
        AlignFeet();
        skin.bones=bones;
        skin.rootBone=bones[0];
        skin.localBounds=new Bounds(new Vector3(0,1.02f,0),new Vector3(2.7f,2.65f,2.8f));
        skin.quality=SkinQuality.Bone4;
        skin.shadowCastingMode=ShadowCastingMode.On;
        Material mat=source?source.MaterialFor(index,team):null;
        if(!mat)
        {
            if(!FallbackTeams[team]) FallbackTeams[team]=PaletteMaterial(sourceMaterial,team);
            mat=FallbackTeams[team];
        }
        skin.sharedMaterial=mat;
        animator=model.gameObject.AddComponent<Animation>();
        animator.playAutomatically=false;
        // The active camera can change at spawn, on respawn, and in the fitting room.
        // The gameplay muzzle and rendered rig need a current pose at all three times.
        animator.cullingType=AnimationCullingType.AlwaysAnimate;
        var clips=source?source.motions:fallbackMotions??=ArenaFighterMotion.MakeClips();
        foreach(var clip in clips)if(clip)animator.AddClip(clip,clip.name);
        for(int i=0;i<MotionNames.Length;i++)
        {
            var state=animator[MotionNames[i]];
            if(state==null)
            {
                fallbackMotions??=ArenaFighterMotion.MakeClips();
                animator.AddClip(fallbackMotions[i],MotionNames[i]);
                state=animator[MotionNames[i]];
            }
            if(!UpperBody((Move)i))continue;
            state.layer=1;
            state.AddMixingTransform(bones[(int)ArenaFighterModel.Bone.Chest],true);
        }
        current=IdleMotion;
        animator.Play(MotionNames[(int)current]);
        animator[MotionNames[(int)current]].normalizedTime=(Mathf.Abs(transform.position.x*0.213f+transform.position.z*.137f))%1f;
        if(CarriesRangedWeapon)PlayUpper(WeaponCarry,Duration[(int)WeaponCarry],0);
        flash=new MaterialPropertyBlock();
        if(!TrailInk[team])
        {
            TrailInk[team]=new Material(source && source.teams[team]?source.teams[team]:mat){name="Arena action light "+team};
            TrailInk[team].mainTexture=null;
            TrailInk[team].SetTexture("_BaseMap",Texture2D.whiteTexture);
            TrailInk[team].SetTexture("_EmissionMap",Texture2D.whiteTexture);
            Color tint=team==0?new Color(.48f,1f,.94f):new Color(1f,.56f,.3f);
            TrailInk[team].SetColor(BaseColor,tint);
            TrailInk[team].SetColor(EmissionColor,tint*1.8f);
            TrailInk[team].EnableKeyword("_EMISSION");
        }
        wake=model.gameObject.AddComponent<ArenaBladeWake>();
        wake.Setup(TrailInk[team]);
        lastPosition=transform.position;
        lastHp=health?health.Hp:0;
        if(motor)motor.Dashed+=OnDodge;
    }

    void AlignFeet()
    {
        if(health||(actor&&actor.IsHero))
            model.localPosition=Vector3.down*(1+skin.sharedMesh.bounds.min.y);
    }

    Vector3 JointOffset(int bone,Matrix4x4[] bind)
    {
        int parent=ArenaFighterModel.Parents[bone];
        Vector3 Center(int id)=>id<bind.Length?bind[id].inverse.MultiplyPoint3x4(Vector3.zero):ArenaFighterModel.RigPivot(index,id);
        return Center(bone)-(parent<0?Vector3.zero:Center(parent));
    }

    Mesh GetMesh(int id)
    {
        if(source && id<source.models.Length && source.models[id])return source.models[id];
        if(!FallbackMeshes[id])FallbackMeshes[id]=ArenaFighterModel.Make(id);
        return FallbackMeshes[id];
    }
    public static Material PaletteMaterial(Material original,int team,Texture2D swatches=null,Texture2D membranes=null)
    {
        var mat=original ? new Material(original) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name=team==0?"Tide Regiment":"Ember Regiment";
        var atlas=ArenaFighterModel.Palette(team==1,swatches,membranes);
        mat.SetTexture("_BaseMap",atlas);
        mat.SetTexture("_EmissionMap",ArenaFighterModel.Sigils());
        mat.SetColor(EmissionColor,new Color(.94f,.98f,1f)*.58f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor(BaseColor,Color.white);
        mat.SetFloat("_Smoothness",.17f);
        mat.SetFloat("_Metallic",0f);
        return mat;
    }
    void ClearUpper()
    {
        if(!currentUpper.HasValue)return;
        // CrossFade can leave two upper states active during a transition.
        foreach(AnimationState state in animator)if(state.layer==1)state.enabled=false;
        currentUpper=null;
        upperUntil=0;
    }
    AnimationState StartState(Move next,float duration,float blend)
    {
        string name=MotionNames[(int)next];
        var state=animator[name];
        state.time=0f;
        state.speed=state.length/Mathf.Max(.025f,duration);
        if(blend>0)animator.CrossFade(name,blend,PlayMode.StopSameLayer);
        else animator.Play(name,PlayMode.StopSameLayer);
        return state;
    }
    void Play(Move next,float duration,float blend)
    {
        if(!animator)return;
        ClearUpper();
        current=next;
        StartState(next,duration,blend);
        actionUntil=Time.time+duration;
    }
    void PlayUpper(Move next,float duration,float blend)
    {
        currentUpper=next;
        StartState(next,duration,blend);
        upperUntil=Time.time+duration;
    }
    public void Strike(bool ranged)
    {
        if(!animator)return;
        if(ranged)
        {
            if(CarriesRangedWeapon)
            {
                PlayUpper(WeaponShot,Duration[(int)WeaponShot],.024f);
                return;
            }
            if(ModelKey=="moth")Play(Move.MothNeedle,.30f,.035f);
            else if(health || (actor && actor.IsHero))PlayUpper(combo++%2==0?Move.CastRight:Move.CastLeft,.39f,.04f);
            else Play(Move.Shot,.27f,.035f);
            wake.Play(ArenaBladeWake.Shape.Shot,.15f);
        }
        else Swing(combo++%3,.4f);
    }
    public void Swing(int step,float seconds)
    {
        var move=step%3==0?Move.JabR:step%3==1?Move.HookL:Move.Slam;
        Play(move,seconds,.04f);
        if(wake)wake.Play(move==Move.HookL?ArenaBladeWake.Shape.Left:move==Move.Slam?ArenaBladeWake.Shape.Heavy:ArenaBladeWake.Shape.Right,seconds);
    }
    public void Cast(SkillSlot slot)
    {
        if(!animator)return;
        Move move=slot==SkillSlot.Ult?Move.Ultimate:slot==SkillSlot.C?Move.Ward:slot==SkillSlot.E?Move.Rally:Move.Cast;
        if(ModelKey=="moth")
            move=slot==SkillSlot.Ult?Move.MothEclipse:slot==SkillSlot.Q?Move.MothNeedle:Move.MothVeil;
        Play(move,Duration[(int)move],.075f);
        wake.Play(slot==SkillSlot.Ult?ArenaBladeWake.Shape.Halo:slot==SkillSlot.C?ArenaBladeWake.Shape.Ward:ArenaBladeWake.Shape.Spiral,Duration[(int)move]);
    }
    public void Hurt()
    {
        if(!animator)return;
        flashUntil=Time.time+.085f;
        if(Time.time>=actionUntil)Play(Move.Hurt,.25f,.035f);
    }
    void OnDodge() { Play(Move.Dodge,Duration[(int)Move.Dodge],.025f); wake.Play(ArenaBladeWake.Shape.Dash,.22f); }
    public void Show(bool show)
    {
        if(!model)return;
        model.gameObject.SetActive(show);
        lastPosition=transform.position;
        ClearUpper();
        actionUntil=0;
        planarVelocity=Vector3.zero;
        if(!show) { wake.Clear(); }
        else
        {
            current=IdleMotion;
            moveSpeed=0;
            animator.Play(MotionNames[(int)current]);
            if(CarriesRangedWeapon)PlayUpper(WeaponCarry,Duration[(int)WeaponCarry],0);
        }
    }
    void LateUpdate()
    {
        if(!model||!model.gameObject.activeInHierarchy)return;
        float dt=Time.deltaTime;
        if(dt<=0)return;
        Vector3 delta=transform.position-lastPosition;
        lastPosition=transform.position;
        delta.y=0;
        // A spawn or blink changes the origin, not the gait speed.
        var measured=delta.magnitude>Mathf.Max(1.2f,dt*21f)?Vector3.zero:Vector3.ClampMagnitude(delta/dt,14f);
        planarVelocity=Vector3.Lerp(planarVelocity,measured,1-Mathf.Exp(-15*dt));
        moveSpeed=planarVelocity.magnitude;
        if(health)
        {
            if(health.Hp<lastHp)Hurt();
            lastHp=health.Hp;
            if(!health.IsAlive)
            {
                if(current!=Move.Down)Play(Move.Down,.5f,.10f);
            }
            else if(current==Move.Down)actionUntil=0;
        }
        bool lit=Time.time<flashUntil;
        if(lit!=flashLit)
        {
            flashLit=lit;
            if(lit) {flash.SetColor(BaseColor,new Color(1.8f,1.55f,1.34f));skin.SetPropertyBlock(flash);}
            else skin.SetPropertyBlock(null);
        }
        bool construct=actor&&actor.creature;
        if(construct)
        {
            int expected=ArenaFighterModel.Index(actor.creatureKind==GuardianCreatureKind.Sentry?"sentry":"collector");
            if(expected!=index) { index=expected; skin.sharedMesh=GetMesh(index); }
            float scale=actor.creatureTier>1?1.28f:1;
            if(!Mathf.Approximately(scale,modelScale)){modelScale=scale;model.localScale=Vector3.one*scale;}
            model.localPosition=Vector3.up*(-1+.055f*Mathf.Sin(Time.time*2.8f+transform.position.x));
        }
        if(Time.time<actionUntil || (health && !health.IsAlive))return;
        Move cycle=Locomotion();
        if(current!=cycle)
        {
            var previous=animator[MotionNames[(int)current]];
            float phase=previous.wrapMode==WrapMode.Loop?Mathf.Repeat(previous.normalizedTime,1):0;
            current=cycle;
            var state=StartState(cycle,Duration[(int)cycle],.105f);
            state.normalizedTime=phase;
        }
        float speed=cycle switch
        {
            Move.Run or Move.MothSail => Mathf.Clamp(moveSpeed/5.0f,.76f,1.70f),
            Move.Walk => Mathf.Clamp(moveSpeed/2.1f,.54f,1.45f),
            Move.StrafeLeft or Move.StrafeRight or Move.Backpedal => Mathf.Clamp(moveSpeed/3.15f,.62f,1.55f),
            _ => 1f
        };
        animator[MotionNames[(int)cycle]].speed=speed;
        if(CarriesRangedWeapon)
        {
            if(rifle && rifle.Reloading)
            {
                if(currentUpper!=WeaponReload)PlayUpper(WeaponReload,Duration[(int)WeaponReload],.06f);
                var reload=animator[MotionNames[(int)WeaponReload]];
                reload.speed=0;
                reload.normalizedTime=rifle.ReloadProgress;
            }
            else if(currentUpper!=WeaponShot || Time.time>=upperUntil)
            {
                var posture=rifle && rifle.Aiming?WeaponAim:WeaponCarry;
                if(currentUpper!=posture)PlayUpper(posture,Duration[(int)posture],.1f);
            }
        }
        else if(currentUpper.HasValue && Time.time>=upperUntil)ClearUpper();
    }
    Move Locomotion()
    {
        if(moveSpeed<.28f)return IdleMotion;
        if(ModelKey=="moth")return Move.MothSail;
        Vector3 local=transform.InverseTransformDirection(planarVelocity);
        if(Mathf.Abs(local.x)>Mathf.Abs(local.z)*1.22f)
            return local.x>0?Move.StrafeRight:Move.StrafeLeft;
        if(local.z<-.6f*moveSpeed)return Move.Backpedal;
        return moveSpeed>(current==Move.Run?2.8f:3.25f)?Move.Run:Move.Walk;
    }
    void OnDestroy() { if(motor)motor.Dashed-=OnDodge; }
}
