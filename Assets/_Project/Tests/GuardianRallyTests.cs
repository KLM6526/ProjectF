using System.Collections;
using System.Linq;
using FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class GuardianRallyTests
{
    GuardianMatch _match;
    PlayerMotor _motor;
    Keyboard _keys;
    float _scale;
    string _savedBindings;
    InputSettings.BackgroundBehavior _background;
    InputSettings.EditorInputBehaviorInPlayMode _editorInput;

    IEnumerator Host(string scene)
    {
        _scale = Time.timeScale;
        _background = InputSystem.settings.backgroundBehavior;
        _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        _savedBindings = InputSystem.actions.SaveBindingOverridesAsJson();
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.actions.RemoveAllBindingOverrides();
        ContextInput.Invalidate();
        _keys = InputSystem.AddDevice<Keyboard>();
        ProgressSave.Sandbox = true;
        MenuUI.SkipCharacterRestore = true;
        yield return SceneManager.LoadSceneAsync(scene);
        yield return null;
        var network = InstanceFinder.NetworkManager;
        network.TransportManager.Transport.SetPort(17831);
        network.ServerManager.StartConnection();
        network.ClientManager.StartConnection();
        float end = Time.realtimeSinceStartup + 15;
        while (!GuardianMatch.Instance || !PlayerHealth.Local || !RunManager.Instance)
        {
            Assert.Less(Time.realtimeSinceStartup,end,"Local match did not load");
            yield return null;
        }
        RunManager.Instance.ServerStartRun();
        _match = GuardianMatch.Instance;
        _motor = PlayerHealth.Local.GetComponent<PlayerMotor>();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Restore()
    {
        Time.timeScale = _scale;
        if (_keys != null)
        {
            InputSystem.RemoveDevice(_keys);
            InputSystem.actions.LoadBindingOverridesFromJson(_savedBindings);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            ContextInput.Invalidate();
        }
        var network = InstanceFinder.NetworkManager;
        if (network) { network.ClientManager.StopConnection(); network.ServerManager.StopConnection(true); }
        yield return null;
    }

    IEnumerator Tap(Key key)
    {
        InputSystem.QueueStateEvent(_keys,new KeyboardState(key));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(_keys,new KeyboardState());
        yield return null;
    }

    [UnityTest]
    public IEnumerator ReboundRallyCommitsTwoAlliesToActualCoilsAndCore()
    {
        yield return Host(GuardianArenaMap.FoundryScene);
        var action = InputSystem.actions.FindAction("Player/Rally",true);
        int keyboardIndex = KeyBindingsMenu.BindingIndex(action,"Keyboard&Mouse");
        var previous = (UnityEngine.InputSystem.Controls.KeyControl)InputSystem.FindControl(action.bindings[keyboardIndex].effectivePath);
        Assert.IsNotNull(previous);
        action.ApplyBindingOverride(keyboardIndex,"<Keyboard>/j");
        ContextInput.Invalidate();
        foreach (var enemy in _match.Actors.Where(x => x.IsHero && x.team == 1)) enemy.enabled = false;
        yield return Tap(previous.keyCode);
        Assert.AreEqual(GuardianRally.None,_match.Rally,"Old physical binding was released");
        yield return Tap(Key.J);
        Assert.AreEqual(GuardianRally.Regroup,_match.Rally);
        Assert.AreEqual(2,_match.RallySquadCount);
        Assert.IsTrue(_match.Actors.Where(_match.IsRallied).All(x => x.team == 0 && x.IsHero));
        Assert.IsFalse(_match.IssueRally(),"Repeated calls respect the cooldown");
        Vector3 home = GuardianMatch.Base(0);
        _motor.Teleport(home+new Vector3(12,.1f,11));
        yield return null;
        Assert.Less(Vector3.Distance(_match.RallyPosition,PlayerHealth.Local.transform.position),.1f);
        Time.timeScale=3;
        var boss=TempestWarden.Instance;
        float end=Time.time+26f;
        while (!boss.CanBeHit) { Assert.Less(Time.time,end); yield return null; }
        var chosen = _match.Actors.Where(a=>a.IsHero && a.team==0 && (a.lane==0 || a.lane==3)).ToArray();
        // Keep both other allies eligible for the order, but isolate the encounter from passive power income.
        foreach(var reserve in _match.Actors.Where(a=>a.IsHero && a.team==0 && !chosen.Contains(a)))
        {
            var agent=reserve.GetComponent<NavMeshAgent>();
            agent.Warp(reserve.SpawnPoint);
            agent.enabled=false;
        }
        foreach(var creature in _match.Creatures.ToArray())
            if(creature) creature.TakeDamage(1-creature.team,10000);
        var coils=boss.GetComponentsInChildren<TempestCoil>();
        for(int i=0;i<chosen.Length;i++)
        {
            Vector3 start=coils[i].transform.position + Vector3.forward*2.5f;
            Assert.IsTrue(NavMesh.SamplePosition(start,out var nearby,5,NavMesh.AllAreas));
            Assert.IsTrue(chosen[i].GetComponent<NavMeshAgent>().Warp(nearby.position));
        }
        _motor.Teleport(boss.transform.position+Vector3.forward*15+Vector3.up*.15f);
        _motor.GrantIFrames(40);
        yield return Tap(Key.J);
        Assert.AreEqual(GuardianRally.Raid,_match.Rally);
        Assert.IsTrue(chosen.All(_match.IsRallied),"Nearest two heroes are dispatched");
        Assert.AreEqual(2,_match.RallySquadCount);
        end=Time.time+GuardianMatch.RallyDuration-.4f;
        while (boss.HpFraction>=1f)
        {
            Assert.AreEqual(GuardianRally.Raid,_match.Rally);
            Assert.Less(Time.time,end,"The ordered squad never reached the exposed core");
            yield return null;
        }
        Assert.AreEqual(TempestState.Exposed,boss.State);
        Assert.IsTrue(coils.All(c=>c.IsBroken));
        Debug.Log($"[RALLY QA] rebound key sent {chosen[0].HeroName} and {chosen[1].HeroName} to shatter both coils and strike the core");
        _match.GainPower(1,100);
        Assert.AreEqual(GuardianRally.None,_match.Rally);
        Assert.IsFalse(_match.IssueRally(),"A guardian phase overrides player orders");
        RunManager.Instance.ServerDebugToLobby();
        RunManager.Instance.ServerStartRun();
        Assert.AreEqual(0,_match.RallyCooldownLeft);
        Assert.AreEqual(0,_match.RallySquadCount);
    }

    [UnityTest]
    public IEnumerator RuinsRallyExpiresAndDeathReleasesEscorts()
    {
        yield return Host("GuardianArena");
        foreach(var a in _match.Actors.Where(x=>x.IsHero && (x.team==1 || x.lane>=2))) a.enabled=false;
        Assert.AreEqual(GuardianRally.Regroup,_match.NextRally);
        Assert.IsTrue(_match.IssueRally());
        Time.timeScale=4;
        yield return new WaitForSeconds(GuardianMatch.RallyDuration+.25f);
        Assert.AreEqual(GuardianRally.None,_match.Rally);
        Assert.IsTrue(_match.IssueRally());
        PlayerHealth.Local.ServerTakeDamage(10000);
        yield return null;
        yield return null;
        Assert.AreEqual(GuardianRally.None,_match.Rally);
        Assert.IsFalse(_match.CanIssueRally);
    }

    [UnityTest]
    public IEnumerator ActualArcLanceRewardsAnImpactTimedDash()
    {
        yield return Host(GuardianArenaMap.FoundryScene);
        foreach(var a in _match.Actors.Where(x=>x.IsHero)) a.enabled=false;
        Time.timeScale=4;
        var boss=TempestWarden.Instance;
        var player=PlayerHealth.Local;
        Vector3 altar=boss.transform.position;
        _motor.Teleport(altar+Vector3.forward*10+Vector3.up*.14f);
        float full=player.Hp;
        float timeout=Time.time+42f;
        while (!boss.WarningName.Contains("섬광창"))
        {
            Assert.Less(Time.time,timeout,"Arach did not target the human with its rail attack");
            yield return null;
        }
        Assert.Less(player.Hp,full,"Earlier telegraphs damaged the human standing inside them");
        Time.timeScale=.25f;
        float hp=player.Hp;
        player.transform.rotation=Quaternion.identity;
        Assert.IsTrue(boss.TryEvade(player.transform.position,out _));
        while (Time.time<boss.ImpactAt-.085f) yield return null;
        float stamina=_motor.Stamina;
        InputSystem.QueueStateEvent(_keys,new KeyboardState(Key.Space));
        yield return null;
        yield return null;
        Assert.IsTrue(_motor.IsDashing && _motor.IsInvulnerable,"A native dash should be active as the rail lands");
        Assert.Less(_motor.Stamina,stamina-10,"Dash consumed stamina before impact");
        InputSystem.QueueStateEvent(_keys,new KeyboardState());
        while(Time.time<boss.ImpactAt+.055f) yield return null;
        Assert.AreEqual(hp,player.Hp,"Dash i-frames avoid the rail");
        Assert.AreEqual(stamina,_motor.Stamina,.1f,"Hitting the dash refunded its cost before normal regeneration");
        Debug.Log("[RAID QA] Arc Lance threatened the human and a native dash refunded stamina on impact");
    }
}
