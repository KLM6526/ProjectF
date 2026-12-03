using System.Collections;
using System.Linq;
using FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.AI;

public class GuardianArenaTests
{
    Mouse _mouse;
    Keyboard _keyboard;
    string _bindings;
    InputSettings.BackgroundBehavior _background;
    InputSettings.EditorInputBehaviorInPlayMode _editorInput;

    [Test]
    public void CaptureRequiresTheCorrectFloor()
    {
        Vector3 high = GuardianArenaMap.Points[1];
        Assert.IsTrue(GuardianArenaMap.NearObjective(high + Vector3.up, high));
        Assert.IsFalse(GuardianArenaMap.NearObjective(new Vector3(0, 1, 0), high));
        Assert.IsFalse(GuardianArenaMap.NearObjective(high + Vector3.right * 5, high));
    }

    [Test]
    public void CreatureUpgradesSpendOnlyAvailablePower()
    {
        var rules = new GuardianRules();
        Assert.IsFalse(rules.SpendPower(0, 20));
        rules.AddPower(0, 30);
        Assert.IsTrue(rules.SpendPower(0, 20));
        Assert.AreEqual(10, rules.Power[0]);
        Assert.IsFalse(rules.SpendPower(0, 20));
        Assert.IsFalse(rules.SpendPower(0, -1));
        rules.AddPower(0, 100);
        Assert.IsFalse(rules.SpendPower(0, 20), "No upgrades during rampage");
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        var nm = InstanceFinder.NetworkManager;
        if (nm)
        {
            nm.ClientManager.StopConnection();
            nm.ServerManager.StopConnection(true);
        }
        if (_mouse != null)
        {
            InputSystem.RemoveDevice(_mouse);
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            InputSystem.actions.LoadBindingOverridesFromJson(_bindings);
            ContextInput.Invalidate();
        }
        yield return null;
    }

    void ConfigureInput()
    {
        _background = InputSystem.settings.backgroundBehavior;
        _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _bindings = InputSystem.actions.SaveBindingOverridesAsJson();
        InputSystem.actions.RemoveAllBindingOverrides();
        ContextInput.Invalidate();
        _mouse = InputSystem.AddDevice<Mouse>();
        _keyboard = InputSystem.AddDevice<Keyboard>();
    }

    [UnityTest]
    public IEnumerator CreaturesCanBeSelectedUpgradedDestroyedAndRecaptured()
    {
        ProgressSave.Sandbox = true;
        MenuUI.SkipCharacterRestore = true;
        yield return SceneManager.LoadSceneAsync("GuardianArena");
        yield return null;
        var nm = InstanceFinder.NetworkManager;
        nm.TransportManager.Transport.SetPort(17831);
        nm.ServerManager.StartConnection();
        nm.ClientManager.StartConnection();
        float deadline = Time.realtimeSinceStartup + 10;
        while (!PlayerHealth.Local || !GuardianMatch.Instance || !RunManager.Instance)
        {
            Assert.Less(Time.realtimeSinceStartup, deadline);
            yield return null;
        }
        RunManager.Instance.ServerStartRun();
        var match = GuardianMatch.Instance;
        foreach (var hero in match.Actors.Where(a => a.IsHero))
        {
            hero.enabled = false;
            hero.GetComponent<CharacterController>().enabled = false;
            hero.transform.position = GuardianMatch.Base(hero.team) + Vector3.up;
        }
        var motor = PlayerHealth.Local.GetComponent<PlayerMotor>();
        motor.GrantIFrames(100);
        motor.Teleport(match.Points[0] + Vector3.up);
        yield return new WaitForSeconds(6);
        Assert.IsNotNull(match.Creatures[0]);
        Assert.AreEqual(0, match.Creatures[0].team);
        Assert.Greater(match.Rules.Power[0], 0);
        Assert.IsFalse(match.SelectCreature(-1, GuardianCreatureKind.Sentry));
        Assert.IsFalse(match.SelectCreature(1, GuardianCreatureKind.Sentry), "Only nearby owned point");
        ConfigureInput();
        var interact = InputSystem.actions.FindAction("Player/Interact");
        interact.ApplyBindingOverride(KeyBindingsMenu.BindingIndex(interact, "Keyboard&Mouse"), "<Keyboard>/g");
        ContextInput.Invalidate();
        yield return null;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.G));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        Assert.IsTrue(match.SelectionOpen, "Interact opens creature choices");
        Assert.IsTrue(ContextInput.Suspended, "Combat pauses while choosing");
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
        yield return null;
        yield return null;
        Assert.Less(motor.WishDir.sqrMagnitude, 0.001f, "Selection pauses movement input");
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        match.GainPower(0, 30);
        int before = match.Rules.Power[0];
        Assert.IsTrue(match.SelectCreature(0, GuardianCreatureKind.Collector));
        Assert.AreEqual(2, match.Creatures[0].creatureTier);
        Assert.AreEqual(4, match.Creatures[0].PowerPerSecond);
        Assert.AreEqual(before - 20, match.Rules.Power[0]);
        Assert.IsFalse(match.SelectCreature(0, GuardianCreatureKind.Collector), "No third tier");
        match.GainPower(0, 30);
        Assert.IsTrue(match.SelectCreature(0, GuardianCreatureKind.Sentry));
        Assert.AreEqual(GuardianCreatureKind.Sentry, match.Creatures[0].creatureKind);
        Assert.AreEqual(1, match.Actors.Count(a => a.creature));
        var invader = match.Actors.First(a => a.IsHero && a.team == 1);
        motor.Teleport(GuardianMatch.Base(0) + Vector3.up);
        invader.transform.position = match.Points[0] + Vector3.up;
        yield return new WaitForSeconds(6);
        Assert.AreEqual(0, match.Creatures[0].team, "Living creature protects ownership");
        Assert.Less(invader.Hp, invader.maxHp, "Sentry defends the point");
        match.Creatures[0].TakeDamage(1, 10000);
        Assert.IsNull(match.Creatures[0]);
        yield return new WaitForSeconds(6);
        Assert.AreEqual(1, match.Creatures[0].team, "Destroyed creature allows recapture");
        Assert.IsFalse(match.SelectCreature(0, GuardianCreatureKind.Sentry));
        RunManager.Instance.ServerDebugToLobby();
        Assert.IsTrue(match.Creatures.All(c => !c), "Reset clears all creatures");
    }
    [Test]
    public void PowerWoundsAndContestedCapture()
    {
        var rules = new GuardianRules();
        Assert.IsFalse(rules.Vulnerable(1));
        Assert.IsFalse(rules.Wound(1));
        Assert.AreEqual(0.4f, GuardianRules.Capture(0.4f, 2, 2, 10));
        Assert.AreEqual(1, GuardianRules.Capture(0, 1, 0, 5));
        Assert.AreEqual(-1, GuardianRules.Capture(1, 0, 2, 10));
        for (int i = 0; i < 3; i++)
        {
            Assert.IsTrue(rules.AddPower(0, 100));
            Assert.IsFalse(rules.AddPower(1, 100), "No second rampage during the first");
            Assert.IsTrue(rules.Vulnerable(1));
            Assert.IsFalse(rules.Vulnerable(0));
            Assert.IsTrue(rules.Wound(1));
        }
        Assert.AreEqual(0, rules.Winner);
        Assert.IsFalse(rules.AddPower(1, 100));
    }

    [UnityTest]
    public IEnumerator SoloHostCanPlayWinAndRestart()
    {
        ProgressSave.Sandbox = true;
        MenuUI.SkipCharacterRestore = true;
        yield return SceneManager.LoadSceneAsync("GuardianArena");
        yield return null;
        var nm = InstanceFinder.NetworkManager;
        nm.TransportManager.Transport.SetPort(17831);
        nm.ServerManager.StartConnection();
        nm.ClientManager.StartConnection();
        float deadline = Time.realtimeSinceStartup + 10;
        while (!PlayerHealth.Local || !GuardianMatch.Instance || !RunManager.Instance)
        {
            Assert.Less(Time.realtimeSinceStartup, deadline, "Host spawn timed out");
            yield return null;
        }
        var run = RunManager.Instance;
        run.ServerStartRun();
        var match = GuardianMatch.Instance;
        Assert.AreEqual(RunPhase.TeamBattle, run.Phase);
        Assert.AreEqual(9, match.Actors.Count(a => a.IsHero));
        Assert.IsFalse(match.Guardians[1].CanBeHit);
        PlayerHealth.Local.GetComponent<PlayerMotor>().GrantIFrames(100);
        float combatDeadline = Time.realtimeSinceStartup + 35;
        while (!match.Actors.Any(a => a.IsHero && a.Hp < a.maxHp))
        {
            Assert.Less(Time.realtimeSinceStartup, combatDeadline, "AI bots never fought");
            yield return null;
        }
        Assert.IsTrue(match.Actors.Any(a => a.IsHero && Vector3.Distance(a.SpawnPoint, a.transform.position) > 1), "AI should leave spawn");
        // Isolate capture and native melee while keeping network objects and the gameplay input pipeline.
        foreach (var actor in match.Actors.Where(a => a.IsHero))
        {
            actor.enabled = false;
            actor.GetComponent<CharacterController>().enabled = false;
            actor.transform.position = GuardianMatch.Base(actor.team) + Vector3.up;
        }
        var navigator = match.Actors.First(a => a.IsHero);
        var agent = navigator.GetComponent<NavMeshAgent>();
        navigator.transform.position = GuardianMatch.Base(0) + new Vector3(0, 1, 6);
        agent.enabled = true;
        Assert.IsTrue(agent.isOnNavMesh);
        agent.isStopped = false;
        Assert.IsTrue(agent.SetDestination(match.Points[1]));
        deadline = Time.realtimeSinceStartup + 25;
        while (Vector3.Distance(navigator.transform.position, match.Points[1] + Vector3.up) > 1.5f)
        {
            Assert.Less(Time.realtimeSinceStartup, deadline, "Bot failed to climb central ramp");
            yield return null;
        }
        Assert.Greater(navigator.transform.position.y, 6, "Native navigation reaches the high terrace");
        agent.enabled = false;
        navigator.transform.position = GuardianMatch.Base(0) + Vector3.up;
        var playerMotor = PlayerHealth.Local.GetComponent<PlayerMotor>();
        playerMotor.Teleport(new Vector3(0, 0.1f, -29));
        var controller = PlayerHealth.Local.GetComponent<CharacterController>();
        deadline = Time.realtimeSinceStartup + 15;
        while (PlayerHealth.Local.transform.position.z < 0)
        {
            Assert.Less(Time.realtimeSinceStartup, deadline, "Player controller cannot climb the ramp");
            controller.Move(new Vector3(0, -8, 6) * Time.deltaTime);
            yield return null;
        }
        Assert.Greater(PlayerHealth.Local.transform.position.y, 5.8f);
        playerMotor.Cam.position = new Vector3(0, 14, -12);
        playerMotor.Cam.LookAt(match.Points[1]);
        var aim = (Vector3)typeof(CharacterKit).GetMethod("AimPoint",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(PlayerHealth.Local.GetComponent<CharacterKit>(), new object[] { 20f });
        Assert.AreEqual(6, aim.y, 0.15f, "Ground skills aim at the elevated surface");
        foreach (var creature in match.Creatures.ToArray())
            if (creature) creature.TakeDamage(1 - creature.team, 10000);
        match.Rules.EndRampage();
        PlayerHealth.Local.GetComponent<PlayerMotor>().Teleport(match.Points[0] + Vector3.up);
        int powerBefore = match.Rules.Power[0];
        yield return new WaitForSeconds(7);
        Assert.Greater(match.Rules.Power[0], powerBefore, "Captured objective grants power");
        var enemy = match.Actors.First(a => a.team == 1 && a.IsHero);
        Assert.AreEqual(400, enemy.maxHp, "Team hero health is scaled once");
        float hpBeforeHit = enemy.Hp;
        enemy.ApplyHit(0, 100, PlayerHealth.Local.NetworkObject);
        Assert.AreEqual(hpBeforeHit - 30, enemy.Hp, 0.01f, "Player damage is reduced only against heroes");
        enemy.ResetHealth();
        foreach (var box in enemy.GetComponentsInChildren<Hurtbox>()) box.Collider.enabled = true;
        enemy.transform.position = match.Points[0] + new Vector3(0, 1, 2.4f);
        PlayerHealth.Local.transform.rotation = Quaternion.identity;
        ConfigureInput();
        yield return null;
        Assert.IsFalse(ContextInput.Suspended, "Match input must be active");
        Assert.IsTrue(InputSystem.actions.FindAction("Player/Attack").enabled, "Attack input must be enabled");
        InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left));
        yield return new WaitForSeconds(0.6f);
        InputSystem.QueueStateEvent(_mouse, new MouseState());
        Assert.Less(enemy.Hp, enemy.maxHp, "Native player attack must damage enemy AI");
        enemy.ResetHealth();
        PlayerHealth.Local.GetComponent<PlayerCombat>().Cancel();
        float attackStarted = Time.time;
        while (enemy.Alive)
        {
            Assert.Less(Time.time - attackStarted, 14, "Basic attack TTK became too long");
            PlayerHealth.Local.GetComponent<PlayerMotor>().Teleport(match.Points[0]);
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left));
            yield return new WaitForSeconds(0.07f);
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return new WaitForSeconds(0.07f);
        }
        float ttk = Time.time - attackStarted;
        Assert.Greater(ttk, 4, "Hero should survive a brief basic attack burst");
        Debug.Log($"[TTK QA] native basic attack vs 400HP hero: {ttk:0.00}s");
        enemy.ResetHealth();
        enemy.TakeDamage(1, 1000);
        Assert.AreEqual(enemy.maxHp, enemy.Hp, "Friendly fire blocked");
        enemy.TakeDamage(0, 1000);
        Assert.IsFalse(enemy.Alive);
        Assert.GreaterOrEqual(match.Rules.Power[0], powerBefore + 10);
        for (int i = 0; i < 3; i++)
        {
            match.GainPower(0, 100);
            Assert.IsTrue(match.Guardians[1].CanBeHit);
            match.Guardians[1].TakeDamage(0, 10000);
        }
        Assert.AreEqual(RunPhase.Victory, run.Phase);
        run.ServerDebugToLobby();
        Assert.AreEqual(0, match.Actors.Count);
        run.ServerStartRun();
        Assert.AreEqual(9, match.Actors.Count(a => a.IsHero));
        Assert.AreEqual(0, match.Rules.Wounds[1]);
        Assert.AreEqual(PlayerHealth.Local.MaxHp, PlayerHealth.Local.Hp);
        match.respawnSeconds = 0.25f;
        PlayerHealth.Local.ServerTakeDamage(10000);
        Assert.AreEqual(LifeState.Dead, PlayerHealth.Local.State, "Team mode uses respawn instead of co-op revive");
        yield return new WaitForSeconds(0.5f);
        Assert.IsTrue(PlayerHealth.Local.IsAlive, "Player must respawn");
        Assert.AreEqual(PlayerHealth.Local.MaxHp, PlayerHealth.Local.Hp);
        Assert.Less(Vector3.Distance(PlayerHealth.Local.transform.position,
            GuardianMatch.Base(0) + new Vector3(0, 1, 6)), 2, "Respawn at own base");
        Assert.IsTrue(match.Active, "Player death must not end the team match");
        nm.ClientManager.StopConnection();
        nm.ServerManager.StopConnection(true);
        yield return null;
    }
}
