using System;
using System.Collections;
using System.Linq;
using FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// End-to-end Phase 1 loop as a host: spawn, take damage, dash, lock on, hit and break boss parts.
/// Any error logged during the run (e.g. a NullReferenceException in Update) fails the test.
/// </summary>
public class Phase1SmokeTests
{
    Keyboard _kb;
    Mouse _mouse;
    InputSettings.BackgroundBehavior _bg;
    InputSettings.EditorInputBehaviorInPlayMode _editorInput;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // Batch runs have no focused Game view; without this, keyboard/mouse events are dropped.
        _bg = InputSystem.settings.backgroundBehavior;
        _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _kb = InputSystem.AddDevice<Keyboard>();
        _mouse = InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Arena");

        var nm = InstanceFinder.NetworkManager;
        yield return null; // headless runs may auto-start the server on their own
        if (!nm.IsServerStarted) nm.ServerManager.StartConnection();
        yield return WaitUntil(() => nm.IsServerStarted, "server start");
        nm.ClientManager.StartConnection();
        yield return WaitUntil(() => PlayerHealth.Local != null && Object.FindAnyObjectByType<Boss>() != null, "player and boss spawn");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        var nm = InstanceFinder.NetworkManager;
        if (nm != null)
        {
            nm.ClientManager.StopConnection();
            nm.ServerManager.StopConnection(true);
        }
        InputSystem.RemoveDevice(_kb);
        InputSystem.RemoveDevice(_mouse);
        InputSystem.settings.backgroundBehavior = _bg;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        yield return null;
    }

    [UnityTest]
    public IEnumerator HostPlaysPhase1Loop()
    {
        var player = PlayerHealth.Local;
        var motor = player.GetComponent<PlayerMotor>();
        var lockOn = player.GetComponent<LockOn>();
        var boss = Object.FindAnyObjectByType<Boss>();
        var parts = boss.GetComponentsInChildren<BossPart>();
        BossPart Part(string n) => parts.First(p => p.name == n);

        // Victim-side hit report reaches server HP. Boss's first attack lands >2s after spawn, so no interference.
        float hp0 = player.Hp;
        player.ReceiveHit(30f);
        yield return WaitUntil(() => Mathf.Approximately(player.Hp, hp0 - 30f), "player damage via ServerRpc");

        // Dash on the new Dash action (Space) spends stamina and grants i-frames.
        yield return Press(_kb, new KeyboardState(Key.Space), new KeyboardState());
        Assert.Less(motor.Stamina, motor.Tuning.maxStamina, "dash should spend stamina");

        // Server-side part hit applies the weak-point multiplier.
        var core = Part("Core");
        float bossHp0 = boss.Hp;
        boss.ApplyHit(core.Index, 100f);
        Assert.AreEqual(bossHp0 - 100f * core.damageMultiplier, boss.Hp, 0.01f, "core multiplier");

        // Exceeding part HP breaks it (and staggers the boss).
        boss.ApplyHit(core.Index, core.breakHp);
        yield return null;
        Assert.IsTrue(core.IsBroken, "core should break");

        // Lock-on (Tab) picks a part that is still intact.
        yield return Press(_kb, new KeyboardState(Key.Tab), new KeyboardState());
        Assert.IsNotNull(lockOn.Target, "lock-on should find a target");
        Assert.IsFalse(lockOn.Target.IsBroken, "must not lock onto a broken part");

        // Stand just outside the locked part and swing: the owner-side hit must reach server HP.
        // Batch frames are fast, so the earlier dash may still be moving the player in game time.
        yield return WaitUntil(() => !motor.IsDashing, "dash to finish");
        var target = lockOn.Target;
        Vector3 outward = Vector3.ProjectOnPlane(target.transform.position - boss.transform.position, Vector3.up);
        if (outward.sqrMagnitude < 0.01f) // centred part (Body): approach from the player's side
            outward = Vector3.ProjectOnPlane(player.transform.position - boss.transform.position, Vector3.up);
        outward.Normalize();
        Vector3 surface = target.Collider.ClosestPoint(target.transform.position + outward * 20f);
        Vector3 stand = surface + outward * 1.2f;
        stand.y = 1f;
        motor.Teleport(stand);
        float bossHp1 = boss.Hp;
        yield return Press(_mouse, new MouseState().WithButton(MouseButton.Left), new MouseState());
        yield return WaitUntil(() => boss.Hp < bossHp1, "melee hit reaches boss HP");
    }

    [UnityTest]
    public IEnumerator WavesSpawnMobsThatFightAndGrantXp()
    {
        var player = PlayerHealth.Local;
        var motor = player.GetComponent<PlayerMotor>();
        var run = RunManager.Instance;
        Assert.IsNotNull(run, "RunManager spawned");
        Assert.AreEqual(RunPhase.Waves, run.Phase);

        yield return WaitUntil(() => Mob.Alive.Count > 0, "first wave spawn");
        var mob = Mob.Alive[0];

        // Stand in the mob's reach: its victim-judged melee must land on the player.
        Vector3 toMob = Vector3.ProjectOnPlane(mob.transform.position, Vector3.up).normalized;
        motor.Teleport(mob.transform.position - toMob * 1.4f + Vector3.up);
        float hp0 = player.Hp;
        yield return WaitUntil(() => player.Hp < hp0, "mob attack damages player", 8f);

        // Killing it grants team XP and returns it to the pool.
        int level0 = run.Level, xp0 = run.Xp;
        mob.ApplyHit(0, 99999f);
        yield return null;
        Assert.IsTrue(run.Level > level0 || run.Xp > xp0, "kill grants XP");
        Assert.IsFalse(Mob.Alive.Contains(mob), "dead mob leaves the alive list");

        run.AddXp(100000);
        Assert.AreEqual(run.Tuning.maxLevel, run.Level, "level caps at max");
    }

    static IEnumerator Press<TState>(InputDevice device, TState down, TState up) where TState : struct, IInputStateTypeInfo
    {
        InputSystem.QueueStateEvent(device, down);
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(device, up);
        yield return null;
    }

    static IEnumerator WaitUntil(Func<bool> condition, string what, float timeout = 5f)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (!condition())
        {
            if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out waiting for {what}");
            yield return null;
        }
    }
}
