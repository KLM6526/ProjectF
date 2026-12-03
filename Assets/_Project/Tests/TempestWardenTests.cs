using System.Collections;
using System.Linq;
using FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public class TempestWardenTests
{
    [Test]
    public void PatternFootprintsAndEscapeRespectHeightAndSafeCentre()
    {
        Vector3 altar = new(56, 4, 0), marked = altar + Vector3.forward * 7;
        var bolt = new TempestAttack(TempestPattern.LightningRod, altar, marked);
        Assert.IsTrue(bolt.Contains(marked + Vector3.up));
        Assert.IsFalse(bolt.Contains(altar));
        Assert.IsFalse(bolt.Contains(marked + Vector3.up * 5));
        Assert.IsFalse(bolt.Contains(bolt.Escape(marked)));
        var highBolt=new TempestAttack(TempestPattern.LightningRod,altar,marked+Vector3.up*8);
        Assert.IsTrue(highBolt.Contains(marked+Vector3.up*9));
        Assert.IsFalse(highBolt.Contains(marked+Vector3.up));
        var ring = new TempestAttack(TempestPattern.InductionRing, altar, marked);
        Assert.IsFalse(ring.Contains(altar));
        Assert.IsTrue(ring.Contains(marked));
        Assert.IsFalse(ring.Contains(ring.Escape(marked)));
        var lance = new TempestAttack(TempestPattern.ArcLance, altar, marked);
        Assert.IsTrue(lance.Contains(marked));
        Assert.IsFalse(lance.Contains(altar - Vector3.forward));
        Assert.IsFalse(lance.Contains(marked + Vector3.right * 2));
        Assert.IsFalse(lance.Contains(lance.Escape(marked)));
        var cross = new TempestAttack(TempestPattern.CrossDischarge,altar,marked);
        Assert.IsTrue(cross.Contains(altar-Vector3.right*9));
        Assert.IsTrue(cross.Contains(marked));
        Assert.IsFalse(cross.Contains(altar+new Vector3(6,0,6)));
        Assert.IsFalse(cross.Contains(cross.Escape(altar)));
    }

    float _oldScale = 1;
    Mouse _mouse;
    InputSettings.BackgroundBehavior _background;
    InputSettings.EditorInputBehaviorInPlayMode _editorInput;
    string _bindings;

    [UnityTearDown]
    public IEnumerator Disconnect()
    {
        Time.timeScale = _oldScale;
        if (_mouse != null)
        {
            InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            InputSystem.actions.LoadBindingOverridesFromJson(_bindings);
            ContextInput.Invalidate();
        }
        var nm = InstanceFinder.NetworkManager;
        if (nm)
        {
            nm.ClientManager.StopConnection();
            nm.ServerManager.StopConnection(true);
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator RealMatchTelegraphsCanBeDodgedAndCoilsUnlockCoreAndReward()
    {
        _oldScale = Time.timeScale;
        ProgressSave.Sandbox = true;
        MenuUI.SkipCharacterRestore = true;
        yield return SceneManager.LoadSceneAsync(GuardianArenaMap.FoundryScene);
        yield return null;
        var nm = InstanceFinder.NetworkManager;
        nm.TransportManager.Transport.SetPort(17831);
        nm.ServerManager.StartConnection();
        nm.ClientManager.StartConnection();
        float end = Time.realtimeSinceStartup + 15;
        while (!TempestWarden.Instance || !PlayerHealth.Local || !GuardianMatch.Instance || !RunManager.Instance)
        {
            Assert.Less(Time.realtimeSinceStartup, end, "Warden is a live scene network object");
            yield return null;
        }
        RunManager.Instance.ServerStartRun();
        var match = GuardianMatch.Instance;
        var boss = TempestWarden.Instance;
        var p = PlayerHealth.Local;
        var motor = p.GetComponent<PlayerMotor>();
        Assert.AreEqual(TempestState.Dormant, boss.State);
        foreach (var a in match.Actors.Where(a => a.IsHero)) a.enabled = false;
        Time.timeScale = 3f;
        var patient = match.Actors.First(a => a.team == 0 && a.IsHero && a.BotRole == Role.Tank);
        var medic = match.Actors.First(a => a.team == 0 && a.IsHero && a.BotRole == Role.Healer);
        patient.TakeDamage(1, 115);
        float hurt = patient.Hp;
        var kit = p.GetComponent<CharacterKit>();
        const System.Reflection.BindingFlags inherited = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        typeof(CharacterKit).GetMethod("HealBotsNear", inherited).Invoke(kit, new object[] {patient.transform.position, 3f, 12f});
        Assert.AreEqual(hurt + 12f, patient.Hp, 0.01f, "Player healing zones restore allied bots");
        var victim = match.Actors.First(a => a.team == 1 && a.IsHero);
        float hostileHp = victim.Hp;
        typeof(CharacterKit).GetMethod("ServerAreaDamage", inherited).Invoke(kit, new object[] {victim.transform.position, 2f, 100f});
        Assert.Less(victim.Hp, hostileHp, "Ground skills deal damage to the hostile hero roster");
        medic.enabled = true;
        yield return new WaitForSeconds(7.2f);
        Assert.Greater(patient.Hp, hurt + 12f, "An autonomous support recognizes an injured teammate");
        medic.enabled = false;
        Vector3 altar = boss.transform.position;
        motor.Teleport(altar + Vector3.forward * 7 + Vector3.up * 0.15f);
        while (string.IsNullOrEmpty(boss.WarningName))
        {
            Assert.Less(Time.realtimeSinceStartup, end + 15, "First attack never charged");
            yield return null;
        }
        Assert.IsTrue(boss.TryEvade(p.transform.position, out var safe));
        Assert.IsFalse(boss.TryEvade(safe, out _));
        float hp = p.Hp;
        motor.Teleport(safe + Vector3.up * 0.1f);
        yield return new WaitForSeconds(1.6f);
        Assert.AreEqual(hp, p.Hp, 0.01f, "A locked warning can be dodged on foot");
        var coils = boss.GetComponentsInChildren<TempestCoil>();
        Assert.AreEqual(2, coils.Length);
        var body = boss.GetComponentsInChildren<Hurtbox>().First(b => b is not TempestCoil);
        var surfaces=boss.model.GetComponentsInChildren<MeshRenderer>();
        Bounds silhouette=surfaces[0].bounds;
        foreach(var surface in surfaces) silhouette.Encapsulate(surface.bounds);
        Assert.That(silhouette.size.y,Is.InRange(12.8f,15.8f),"Raid height is measured from the visible meshes");
        Assert.That(Mathf.Max(silhouette.size.x,silhouette.size.z),Is.InRange(18f,23f),"Full-size raid footprint");
        Debug.Log($"[GIANT QA] visible bounds {silhouette.size}, guarded core height {body.transform.position.y-altar.y:F2}m");
        Assert.Greater(body.transform.position.y-altar.y,6f);
        foreach(var coil in coils) Assert.That(coil.transform.position.y-altar.y,Is.InRange(1f,2f));
        boss.ApplyHit(body.Index, 50, p.NetworkObject);
        float armoredDamage = 1f - boss.HpFraction;
        _background=InputSystem.settings.backgroundBehavior;
        _editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _bindings=InputSystem.actions.SaveBindingOverridesAsJson();
        InputSystem.actions.RemoveAllBindingOverrides();
        ContextInput.Invalidate();
        _mouse=InputSystem.AddDevice<Mouse>();
        Time.timeScale=1f;
        motor.GrantIFrames(15);
        foreach (var coil in coils)
            yield return StrikeFromGround(p,coil,altar.y,()=>coil.IsBroken);
        Assert.AreEqual(TempestState.Exposed, boss.State);
        Assert.IsTrue(coils.All(c => c.IsBroken && !c.Collider.enabled));
        yield return new WaitForSeconds(TempestWarden.GroundingTime+.15f);
        Assert.Less(body.transform.position.y-altar.y,2.05f,"Suspension drops the core into normal melee reach");
        float beforeMelee=boss.HpFraction;
        yield return StrikeFromGround(p,body,altar.y,()=>boss.HpFraction<beforeMelee);
        Debug.Log($"[GIANT QA] both coils and exposed core struck through native mouse attack; core height {body.transform.position.y-altar.y:F2}m");
        float before = boss.HpFraction;
        boss.ApplyHit(body.Index, 50, p.NetworkObject);
        Assert.Greater(before - boss.HpFraction, armoredDamage * 4);
        Time.timeScale=3f;
        yield return new WaitForSeconds(boss.SecondsLeft + .2f);
        Assert.AreEqual(TempestState.Guarded, boss.State);
        Assert.IsTrue(coils.All(c => !c.IsBroken && c.Collider.enabled));
        float toEnrage=(boss.HpFraction-.42f)*TempestWarden.CoreHealth/.22f;
        if(toEnrage>0) boss.ApplyHit(body.Index,toEnrage,p.NetworkObject);
        Assert.IsTrue(boss.Enraged,"The damaged furnace enters its final pattern cycle");
        motor.GrantIFrames(25f);
        motor.Teleport(altar+Vector3.forward*8f+Vector3.up*.15f);
        float lastCall=Time.time+23f;
        while(!boss.WarningName.Contains("십자"))
        {
            Assert.Less(Time.time,lastCall,"Enraged boss never issued its cross discharge");
            yield return null;
        }
        // Capture power can be full when the neutral prize is secured. It must survive the phase change once.
        match.GainPower(1, 100);
        bool inspectCollapse = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-raidvisibility") >= 0;
        void CaptureCollapse(string frame)
        {
            if (!inspectCollapse) return;
            var folder = System.IO.Path.GetFullPath("Builds/ReleaseQA/RaidVisibility");
            System.IO.Directory.CreateDirectory(folder);
            GuardianUiCapture.Save(Camera.main, System.IO.Path.Combine(folder, frame + ".png"));
        }
        CaptureCollapse("before");
        boss.ApplyHit(body.Index, 10000, p.NetworkObject);
        Assert.AreEqual(0, boss.LastClaimTeam);
        Assert.AreEqual(TempestState.Defeated, boss.State);
        Assert.IsTrue(boss.model.gameObject.activeSelf,"Defeat plays a visible collapse before clearing");
        CaptureCollapse("impact");
        Assert.IsFalse(boss.CanBeHit);
        boss.ApplyHit(body.Index, 10000, p.NetworkObject);
        match.Rules.EndRampage();
        yield return new WaitForSeconds(1.2f);
        CaptureCollapse("landing");
        Assert.AreEqual(TempestWarden.PowerReward, match.Rules.Power[0]);
        yield return new WaitForSeconds(TempestWarden.CollapseTime);
        Assert.IsFalse(boss.model.gameObject.activeSelf);
        CaptureCollapse("settled");
        RunManager.Instance.ServerDebugToLobby();
        RunManager.Instance.ServerStartRun();
        Assert.AreEqual(TempestState.Dormant, boss.State);
        Assert.AreEqual(-1, boss.LastClaimTeam);
        Assert.AreEqual(0, match.Rules.Power[0]);
    }

    IEnumerator StrikeFromGround(PlayerHealth player,Hurtbox part,float floor,System.Func<bool> landed)
    {
        var motor=player.GetComponent<PlayerMotor>();
        var combat=player.GetComponent<PlayerCombat>();
        var lockOn=player.GetComponent<LockOn>();
        combat.Cancel();
        Vector3 probe=part.transform.position-Vector3.forward*12;
        probe.y=floor+1;
        Physics.SyncTransforms();
        Vector3 foot=part.Collider.ClosestPoint(probe)-Vector3.forward*1.28f;
        foot.y=floor+.12f;
        motor.Teleport(foot);
        player.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(part.transform.position-foot,Vector3.up));
        typeof(LockOn).GetMethod("SetTarget",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
            .Invoke(lockOn,new object[]{part});
        float end=Time.time+4.5f;
        while(!landed())
        {
            Assert.Less(Time.time,end,"Ground melee missed "+part.name);
            InputSystem.QueueStateEvent(_mouse,new MouseState().WithButton(MouseButton.Left));
            yield return new WaitForSeconds(.12f);
            InputSystem.QueueStateEvent(_mouse,new MouseState());
            yield return new WaitForSeconds(.12f);
        }
        combat.Cancel();
    }
}
