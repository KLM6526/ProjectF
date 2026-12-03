using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// A QA-only take from the installed game. All movement, attacks and reloads use normal gamepad bindings.
internal static class CombatTake
{
    const int Frames = 272, Rate = 30;

    public static IEnumerator Record(string directory)
    {
        var limit = Time.realtimeSinceStartup + 20f;
        while ((!GuardianMatch.Instance || !GuardianMatch.Instance.Active || !PlayerHealth.Local ||
                !PlayerHealth.Local.GetComponent<PlayerSkills>().Figure || !Camera.main) && Time.realtimeSinceStartup < limit)
            yield return null;
        var player = PlayerHealth.Local;
        if (!player || !Camera.main || !GuardianMatch.Instance || !GuardianMatch.Instance.Active)
        {
            Debug.LogError("[COMBAT TAKE] Cannot start match");
            Application.Quit(2);
            yield break;
        }

        var figure = player.GetComponent<PlayerSkills>().Figure;
        var skin = figure.GetComponentInChildren<SkinnedMeshRenderer>();
        var joints = skin.bones;
        var rifle = player.GetComponent<RifleWeapon>();
        var lockOn = player.GetComponent<LockOn>();
        var camera = Camera.main;
        var warden = TempestWarden.Instance;
        bool raid = GuardianArenaMap.IsTempest;
        if (raid)
        {
            limit = Time.realtimeSinceStartup+65f;
            while ((!warden || !warden.CanBeHit) && Time.realtimeSinceStartup<limit)
            {
                yield return null;
                warden=TempestWarden.Instance;
            }
            Vector3 altar=GuardianArenaMap.WardenAltar;
            var part=warden?warden.PriorityPart(altar+Vector3.back*20f):null;
            var entry=part?part.Collider.bounds.center+Vector3.back*(rifle?17.5f:10.5f):altar;
            entry.y=altar.y;
            var path=new NavMeshPath();
            if (!part || !NavMesh.SamplePosition(entry,out var floor,3,NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(player.transform.position,out var start,4,NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(start.position,floor.position,NavMesh.AllAreas,path) ||
                path.status!=NavMeshPathStatus.PathComplete)
            {
                Debug.LogError("[COMBAT TAKE] Foundry checkpoint or active encounter missing");
                Application.Quit(2);
                yield break;
            }
            player.GetComponent<PlayerMotor>().Teleport(floor.position+Vector3.up*1.08f);
        }
        var cameraObject = new GameObject("Combat QA side camera");
        var detail = cameraObject.AddComponent<Camera>();
        detail.CopyFrom(camera);
        detail.enabled = false;
        detail.fieldOfView = 39f;
        var pixels = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        var target = RenderTexture.GetTemporary(pixels.width, pixels.height, 24);
        var background = InputSystem.settings.backgroundBehavior;
        var oldCaptureRate = Time.captureFramerate;
        var pad = InputSystem.AddDevice<Gamepad>("CombatTakePad");
        Directory.CreateDirectory(directory);
        var record = new StreamWriter(Path.Combine(directory,"motion.csv"),false);
        var bones = new[]{ArenaFighterModel.Bone.LeftThigh,ArenaFighterModel.Bone.LeftShin,ArenaFighterModel.Bone.RightForearm,ArenaFighterModel.Bone.Chest};
        record.WriteLine("frame,phase,x,y,z,ammo,aiming,reloading,lastShot,thighX,thighY,thighZ,thighW,shinX,shinY,shinZ,shinW,armX,armY,armZ,armW,chestX,chestY,chestZ,chestW,targetPart,sightedPart,coreHP,coilHP,lastHit,lastHitTime,playerProvoked,contactRange,facingAngle,lockedPart");
        bool sawDamage=false,localHit=false;
        bool requestedLock=false,dismissedOtherPart=false;
        float previousCore=warden?warden.HpFraction:0,previousCoils=warden?warden.CoilFraction:0;
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Time.captureFramerate = Rate;
            for (int frame=0; frame<Frames; frame++)
            {
                var state = new GamepadState();
                var part=raid?warden.PriorityPart(player.transform.position):null;
                string phase;
                if (frame<22) phase="idle";
                else if (frame<59) {phase="walk";state.leftStick=new Vector2(.41f,.19f);}
                else if (frame<96) {phase="run";state.leftStick=new Vector2(.83f,.54f);}
                else if (frame<133)
                {
                    phase=rifle?"aim-strafe":"strafe";
                    state.leftStick=Vector2.left*.82f;
                    if(rifle) state.leftTrigger=1;
                }
                else if (frame<165)
                {
                    phase=rifle?"fire":"melee";
                    if(rifle) state.leftTrigger=1;
                    state.rightTrigger=(frame-133)%12<4 ? 1 : 0;
                }
                else if (frame<237)
                {
                    phase=rifle?"reload":"skill";
                    if(frame==165) state=state.WithButton(rifle?GamepadButton.DpadDown:GamepadButton.LeftShoulder);
                }
                else
                {
                    phase="dodge";
                    state.leftStick=Vector2.right;
                    if(frame==243) state=state.WithButton(GamepadButton.East);
                }
                if (part)
                {
                    var spot=part.Collider.bounds.center;
                    var eye=camera.transform;
                    Vector3 local=eye.InverseTransformDirection((spot-eye.position).normalized);
                    float yaw=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
                    float pitch=Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
                    state.rightStick=new Vector2(Look(yaw),Look(pitch));
                    Vector3 radial=Vector3.ProjectOnPlane(spot-player.transform.position,Vector3.up);
                    if (frame>=22 && frame<96)
                        state.leftStick=MoveToward(eye,radial)*(frame<59?.44f:.96f);
                    else if (!rifle && frame>=96 && frame<165)
                    {
                        // Melee reads live stick direction at every combo step. Continue
                        // holding toward the coil even while the motor locks for the swing.
                        var tangent=Vector3.Cross(Vector3.up,radial.normalized);
                        var adjustment=radial.normalized*Mathf.Clamp((radial.magnitude-1.7f)*1.4f,-1.7f,1.7f);
                        state.leftStick=MoveToward(eye,frame<111?tangent+adjustment:radial)*.77f;
                    }
                    if (!rifle&&lockOn&&frame>=22&&frame<121)
                    {
                        if (!requestedLock && Mathf.Abs(yaw)<3 && Mathf.Abs(pitch)<3)
                        {
                            state=state.WithButton(GamepadButton.RightStick);
                            requestedLock=true;
                        }
                        else if (!dismissedOtherPart&&lockOn.Target&&lockOn.Target!=part)
                        {
                            state=state.WithButton(GamepadButton.RightStick);
                            dismissedOtherPart=true;
                        }
                    }
                }
                InputSystem.QueueStateEvent(pad,state);
                // Resume on the next Update in batch mode, after the preceding frame's animation and LateUpdate.
                yield return null;
                var p=player.transform.position;
                record.Write(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2:F3},{3:F3},{4:F3},{5},{6},{7},{8:F3}",
                    frame,phase,p.x,p.y,p.z,rifle?rifle.Ammo:-1,rifle&&rifle.Aiming?1:0,rifle&&rifle.Reloading?1:0,rifle?rifle.LastShotTime:-1));
                foreach(var b in bones)
                {
                    var q=joints[(int)b].localRotation;
                    record.Write(string.Format(CultureInfo.InvariantCulture,",{0:F5},{1:F5},{2:F5},{3:F5}",q.x,q.y,q.z,q.w));
                }
                var sight=rifle&&raid?rifle.ResolveShot(camera.transform.forward,
                    Vector3.Distance(player.transform.position,warden.transform.position)+15f).box:null;
                float core=warden?warden.HpFraction:0, coils=warden?warden.CoilFraction:0;
                bool provoked=raid&&warden.IsProvokedBy(player.transform);
                if (frame>=133)
                {
                    sawDamage|=core<previousCore-.00001f||coils<previousCoils-.00001f;
                    localHit|=rifle?rifle.LastHit is RifleWeapon.Contact.WeakPoint or RifleWeapon.Contact.Enemy:provoked;
                }
                previousCore=core;
                previousCoils=coils;
                float contactRange=part?Vector3.Distance(part.Collider.ClosestPoint(p+Vector3.up),p+Vector3.up):-1f;
                float facingAngle=part?Vector3.Angle(player.transform.forward,
                    Vector3.ProjectOnPlane(part.Collider.bounds.center-p,Vector3.up)):-1f;
                record.WriteLine(string.Format(CultureInfo.InvariantCulture,",{0},{1},{2:F2},{3:F2},{4},{5:F3},{6},{7:F3},{8:F2},{9}",
                    part?part.Index:-1,sight&&sight.Owner==warden?sight.Index:-1,core*TempestWarden.CoreHealth,
                    coils*TempestWarden.CoilHealth*2,rifle?rifle.LastHit:RifleWeapon.Contact.None,rifle?rifle.LastHitTime:-1,provoked?1:0,
                    contactRange,facingAngle,lockOn&&lockOn.Target?lockOn.Target.Index:-1));
                // Log the follow camera with its real HUD, and a closer reverse angle of the same live skin.
                GuardianUiCapture.Read(camera,pixels);
                SaveFrame(directory,"play",frame,pixels);
                var forward=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
                var right=Vector3.Cross(Vector3.up,forward);
                var focus=p+Vector3.up*.10f;
                detail.transform.position=focus+right*3.10f+forward*1.65f+Vector3.up*.64f;
                detail.transform.LookAt(focus);
                var previous=RenderTexture.active;
                detail.targetTexture=target;
                detail.Render();
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,pixels.width,pixels.height),0,0,false);
                pixels.Apply(false);
                RenderTexture.active=previous;
                detail.targetTexture=null;
                SaveFrame(directory,"detail",frame,pixels);
            }
            Debug.Log($"[COMBAT TAKE] {figure.ModelKey} {Frames} frames at {Rate} fps, build {Application.buildGUID}");
        }
        finally
        {
            record.Dispose();
            InputSystem.RemoveDevice(pad);
            Time.captureFramerate=oldCaptureRate;
            InputSystem.settings.backgroundBehavior=background;
            detail.targetTexture=null;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
            Object.Destroy(cameraObject);
        }
        if (raid&&(!sawDamage||!localHit))
        {
            Debug.LogError($"[COMBAT TAKE] No confirmed player damage on warden, damaged={sawDamage} localHit={localHit}");
            Application.Quit(2);
        }
        else Application.Quit();
    }

    static float Look(float angle) => Mathf.Abs(angle)<.25f?0:
        Mathf.Sign(angle)*Mathf.Lerp(.16f,1f,Mathf.Clamp01(Mathf.Abs(angle)/32f));

    static Vector2 MoveToward(Transform eye,Vector3 direction)
    {
        var forward=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
        var right=Vector3.Cross(Vector3.up,forward);
        var flat=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
        return new Vector2(Vector3.Dot(flat,right),Vector3.Dot(flat,forward));
    }

    static void SaveFrame(string directory,string view,int frame,Texture2D pixels)
    {
        File.WriteAllBytes(Path.Combine(directory,$"{view}-{frame:D4}.jpg"),pixels.EncodeToJPG(88));
    }
}
