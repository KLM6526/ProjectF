using System;
using System.Collections;
using System.Collections.Generic;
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
    string _bindings, _savedBindings;
    bool _hadSavedBindings;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // Batch runs have no focused Game view; without this, keyboard/mouse events are dropped.
        _bg = InputSystem.settings.backgroundBehavior;
        _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        ProgressSave.Sandbox = true; // never touch the developer's own save
        MenuUI.SkipCharacterRestore = true;
        _hadSavedBindings = PlayerPrefs.HasKey("ProjectF.Bindings");
        _savedBindings = PlayerPrefs.GetString("ProjectF.Bindings", "");
        _kb = InputSystem.AddDevice<Keyboard>();
        _mouse = InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Arena");

        var nm = InstanceFinder.NetworkManager;
        nm.TransportManager.Transport.SetPort(17831);
        yield return null; // headless runs may auto-start the server on their own
        if (!nm.IsServerStarted) nm.ServerManager.StartConnection();
        yield return WaitUntil(() => nm.IsServerStarted, "server start");
        nm.ClientManager.StartConnection();
        yield return WaitUntil(() => PlayerHealth.Local != null && Object.FindAnyObjectByType<Boss>() != null, "player and boss spawn");
        _bindings = InputSystem.actions.SaveBindingOverridesAsJson();
        InputSystem.actions.RemoveAllBindingOverrides();
        ContextInput.Invalidate();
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
        InputSystem.actions.LoadBindingOverridesFromJson(_bindings);
        ContextInput.Invalidate();
        if (_hadSavedBindings) PlayerPrefs.SetString("ProjectF.Bindings", _savedBindings);
        else PlayerPrefs.DeleteKey("ProjectF.Bindings");
        yield return null;
    }

    [UnityTest]
    public IEnumerator HostPlaysPhase1Loop()
    {
        var player = PlayerHealth.Local;
        var motor = player.GetComponent<PlayerMotor>();
        var lockOn = player.GetComponent<LockOn>();
        RunManager.Instance.ServerStartRun(); // gameplay buttons are suspended while the lobby menu is up
        yield return null;
        var boss = Object.FindAnyObjectByType<Boss>();
        Assert.IsFalse(boss.IsAwake, "boss starts dormant");
        boss.ServerAwaken(1f);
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
        Assert.AreEqual(RunPhase.Lobby, run.Phase, "sessions open in the lobby");
        run.ServerStartRun();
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

    [UnityTest]
    public IEnumerator SkillsAugmentsAndDownedRevive()
    {
        var player = PlayerHealth.Local;
        var skills = player.GetComponent<PlayerSkills>();
        var augments = player.GetComponent<PlayerAugments>();
        var run = RunManager.Instance;
        run.ServerStartRun();

        // Level 3 = 3 points. Ctrl+Q ranks Q; the second rank asks for a route, 1 picks A.
        run.AddXp(run.Tuning.XpToNext(1) + run.Tuning.XpToNext(2));
        Assert.AreEqual(3, run.Level);
        yield return Press(_kb, new KeyboardState(Key.LeftCtrl, Key.Q), new KeyboardState());
        yield return WaitUntil(() => skills.Rank(SkillSlot.Q) == 1, "rank Q to 1");
        yield return Press(_kb, new KeyboardState(Key.LeftCtrl, Key.Q), new KeyboardState());
        Assert.AreEqual(SkillSlot.Q, skills.PendingRoute, "rank 2 asks for a route");
        yield return Press(_kb, new KeyboardState(Key.Digit1), new KeyboardState());
        yield return WaitUntil(() => skills.Rank(SkillSlot.Q) == 2 && skills.Route(SkillSlot.Q) == 1, "route A locked");
        yield return Press(_kb, new KeyboardState(Key.Q), new KeyboardState());
        Assert.Greater(skills.CooldownLeft(SkillSlot.Q), 0f, "Q cast starts its cooldown");

        // Augment offer arrives at the owner and a pick lands on the server.
        augments.ServerOffer();
        yield return WaitUntil(() => augments.CurrentOffer != null, "augment offer");
        var kind = augments.CurrentOffer[0].kind;
        yield return Press(_kb, new KeyboardState(Key.Digit1), new KeyboardState());
        yield return WaitUntil(() => augments.Count(kind) == 1, "augment picked");

        // Lethal hit downs the player; solo holds Interact (G) to self-revive.
        yield return WaitUntil(() => !player.GetComponent<PlayerMotor>().IsDashing, "Q lunge to finish");
        player.ReceiveHit(99999f);
        yield return WaitUntil(() => player.State == LifeState.Downed, "downed");
        InputSystem.QueueStateEvent(_kb, new KeyboardState(Key.G));
        yield return WaitUntil(() => player.State == LifeState.Alive, "self revive", 8f);
        InputSystem.QueueStateEvent(_kb, new KeyboardState());
    }

    [UnityTest]
    public IEnumerator LobbySwapsToHawkWhoShoots()
    {
        var run = RunManager.Instance;
        var wolf = PlayerHealth.Local;
        run.CmdSelectCharacter(1);
        yield return WaitUntil(() => PlayerHealth.Local && PlayerHealth.Local != wolf, "hawk spawned");
        var rifle = PlayerHealth.Local.GetComponent<RifleWeapon>();
        Assert.IsNotNull(rifle, "hawk carries the rifle");
        run.ServerStartRun();
        yield return null;
        int ammo = rifle.Ammo;
        yield return Press(_mouse, new MouseState().WithButton(MouseButton.Left), new MouseState());
        Assert.Less(rifle.Ammo, ammo, "firing spends ammo");
    }

    IEnumerator PrepareWeaponRange(string hero)
    {
        var run = RunManager.Instance;
        run.CmdSelectCharacter((byte)Roster.IndexOf(hero));
        yield return WaitUntil(() => PlayerHealth.Local && PlayerHealth.Local.GetComponent<RifleWeapon>(), hero + " spawn");
        run.ServerDebugBossRush(1);
        var boss = Object.FindAnyObjectByType<Boss>();
        yield return WaitUntil(() => boss.IsAwake && !ContextInput.Suspended, "live boss range", 12f);
        boss.StopAllCoroutines();
        var motor = PlayerHealth.Local.GetComponent<PlayerMotor>();
        motor.GrantIFrames(30f);
        var brain = motor.Cam.GetComponents<Behaviour>().Single(c => c.GetType().Name == "CinemachineBrain");
        brain.enabled = false;
        bool owl = hero == "Owl";
        var box = boss.GetComponentsInChildren<BossPart>().Single(p => p.name == (owl ? "Core" : "Body"));
        // The north pillar at z=12 lies directly in front of the arena boss.
        // Approach its core from the open northeast aisle for the unobstructed control shot.
        Vector3 outward = owl ? Quaternion.AngleAxis(40f, Vector3.up) * boss.transform.forward : -boss.transform.forward;
        Vector3 stand = owl ? box.Collider.bounds.center + outward * 5f : boss.transform.position + outward * 8f;
        stand.y = 1f;
        motor.Teleport(stand);
        motor.transform.rotation = Quaternion.LookRotation(-outward);
        motor.Cam.position = stand + Vector3.up * 3 + outward * 2;
        motor.Cam.LookAt(box.Collider.bounds.center);
        Physics.SyncTransforms();
        yield return null;
    }

    [UnityTest]
    public IEnumerator HawkRifleHitsReloadsAndFiresOneThreeRoundBurst()
    {
        yield return PrepareWeaponRange("Hawk");
        var rifle = PlayerHealth.Local.GetComponent<RifleWeapon>();
        var skills = rifle.GetComponent<PlayerSkills>();
        var boss = Object.FindAnyObjectByType<Boss>();
        skills.ServerDebugMaxOut(1);
        yield return WaitUntil(() => rifle.ProfileIndex == 1 && rifle.Ammo == 10, "marksman magazine equipped");
        InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Right));
        yield return WaitUntil(() => rifle.Aiming, "hold right click to aim");
        yield return new WaitForSeconds(.2f);
        float hp = boss.Hp;
        var aimAndShoot = new MouseState().WithButton(MouseButton.Right).WithButton(MouseButton.Left);
        yield return Press(_mouse, aimAndShoot, new MouseState());
        yield return WaitUntil(() => boss.Hp < hp && rifle.LastHit == RifleWeapon.Contact.Enemy, "host confirms a body hit");
        Assert.AreEqual(9, rifle.Ammo);
        yield return Press(_kb, new KeyboardState(Key.R), new KeyboardState());
        Assert.IsTrue(rifle.Reloading);
        Assert.AreEqual(9, rifle.Ammo, "rounds are unavailable until reload ends");
        float lastShot = rifle.LastShotTime;
        yield return Press(_mouse, aimAndShoot, new MouseState());
        Assert.AreEqual(lastShot, rifle.LastShotTime, "cannot fire during reload");
        yield return WaitUntil(() => rifle.ReloadProgress > .35f, "reload animation advances");
        Assert.AreEqual(9, rifle.Ammo);
        yield return WaitUntil(() => !rifle.Reloading, "reload completion");
        Assert.AreEqual(10, rifle.Ammo);

        skills.ServerDebugMaxOut(2);
        yield return WaitUntil(() => rifle.ProfileIndex == 2 && rifle.Ammo == 0, "burst profile equipped");
        Assert.IsFalse(rifle.UsesMagazine);
        InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Right));
        yield return null;
        Assert.IsFalse(rifle.Aiming, "burst has no zoom");
        hp = boss.Hp;
        float burstDamage = rifle.Profile.burst * rifle.Profile.damage * skills.DamageScale(SkillSlot.Attack);
        InputSystem.QueueStateEvent(_mouse, aimAndShoot);
        yield return WaitUntil(() => rifle.LastShotTime > lastShot, "first round on trigger press");
        InputSystem.QueueStateEvent(_mouse, new MouseState());
        yield return WaitUntil(() => boss.Hp <= hp - burstDamage + .01f, "three server-accepted rounds from one click");
        yield return new WaitForSeconds(rifle.Profile.interval + .12f);
        Assert.AreEqual(hp - burstDamage, boss.Hp, .01f, "exactly three body hits");
        yield return Press(_kb, new KeyboardState(Key.R), new KeyboardState());
        Assert.IsFalse(rifle.Reloading, "the unlimited profile ignores reload");
    }

    [UnityTest]
    public IEnumerator OwlCrossbowHitsWeakPointAndStopsAtMuzzleCover()
    {
        yield return PrepareWeaponRange("Owl");
        var rifle = PlayerHealth.Local.GetComponent<RifleWeapon>();
        var skills = rifle.GetComponent<PlayerSkills>();
        var motor = rifle.GetComponent<PlayerMotor>();
        var boss = Object.FindAnyObjectByType<Boss>();
        var core = boss.GetComponentsInChildren<BossPart>().Single(p => p.name == "Core");
        Assert.IsTrue(rifle.IsCrossbow);
        Assert.AreEqual(8, rifle.Ammo);
        InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Right));
        yield return WaitUntil(() => rifle.Aiming, "crossbow aim");
        yield return new WaitForSeconds(.25f);
        Assert.IsTrue(skills.Figure.TryGetWeaponMuzzle(out var muzzle), "owl has a model-bound bolt socket");
        Assert.That(Vector3.Distance(muzzle, rifle.MuzzlePosition), Is.LessThan(.001f));
        Physics.SyncTransforms();
        var sight = rifle.Raycast(motor.Cam.position, motor.Cam.forward, 50);
        var flight = rifle.ResolveShot(motor.Cam.forward, 50);
        Assert.AreSame(core, sight.box, $"unobstructed camera ray must reach the core, collision at {sight.point}");
        Assert.AreSame(core, flight.box, $"unobstructed muzzle ray must reach the core, collision at {flight.point}");
        var aimAndShoot = new MouseState().WithButton(MouseButton.Right).WithButton(MouseButton.Left);
        var aiming = new MouseState().WithButton(MouseButton.Right);
        float hp = boss.Hp;
        yield return Press(_mouse, aimAndShoot, aiming);
        yield return WaitUntil(() => boss.Hp < hp && rifle.LastHit == RifleWeapon.Contact.WeakPoint, "bolt weak-point damage and owner hit confirmation");
        Assert.AreEqual(7, rifle.Ammo);
        float hitTime = rifle.LastHitTime;
        yield return new WaitForSeconds(rifle.Profile.interval + .25f);
        var wall = new GameObject("test parapet");
        try
        {
            var cover = wall.AddComponent<BoxCollider>();
            muzzle = rifle.MuzzlePosition;
            Vector3 path = (core.Collider.bounds.center - muzzle).normalized;
            wall.transform.SetPositionAndRotation(muzzle + path * 1.3f, Quaternion.LookRotation(path));
            cover.size = new Vector3(1.8f, 1.05f, .22f);
            Physics.SyncTransforms();
            Assert.AreSame(core, rifle.Raycast(motor.Cam.position, motor.Cam.forward, 50).box, "camera sees the core above cover");
            var blocked = rifle.ResolveShot(motor.Cam.forward, 50);
            Assert.IsNull(blocked.box);
            Assert.That(Vector3.Distance(blocked.point, cover.ClosestPoint(blocked.point)), Is.LessThan(.015f), "bolt terminates on cover");
            hp = boss.Hp;
            yield return Press(_mouse, aimAndShoot, aiming);
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(6, rifle.Ammo);
            Assert.AreEqual(hp, boss.Hp, .001f);
            Assert.AreEqual(hitTime, rifle.LastHitTime, "blocked bolt has no confirmed hit");
        }
        finally { Object.Destroy(wall); }
    }

    [UnityTest]
    public IEnumerator ControlsMenuRebindsAndFlagsSharedKeys()
    {
        var menu = Object.FindAnyObjectByType<KeyBindingsMenu>();
        Assert.IsNotNull(menu, "controls menu in scene");
        yield return Press(_kb, new KeyboardState(Key.Escape), new KeyboardState());
        Assert.IsTrue(KeyBindingsMenu.IsOpen, "Esc opens the controls menu");
        Assert.IsFalse(InputSystem.actions.FindActionMap("Player").enabled, "gameplay input paused");

        var dash = InputSystem.actions.FindAction("Player/Dash");
        menu.StartRebind(dash, "Keyboard&Mouse");
        yield return null;
        yield return Press(_kb, new KeyboardState(Key.Q), new KeyboardState());
        yield return WaitUntil(() => dash.bindings[KeyBindingsMenu.BindingIndex(dash, "Keyboard&Mouse")].effectivePath == "<Keyboard>/q", "dash rebound to Q");
        var shared = KeyBindingsMenu.Usage()["<Keyboard>/q"];
        CollectionAssert.IsSupersetOf(shared, new[] { "Dash", "SkillQ" }, "shared key is allowed and reported");

        InputSystem.actions.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey("ProjectF.Bindings");
        menu.SetOpen(false);
        Assert.IsTrue(InputSystem.actions.FindActionMap("Player").enabled, "gameplay input restored");
    }

    [UnityTest]
    public IEnumerator SharedButtonGoesToTheRelevantAction()
    {
        var lockOn = PlayerHealth.Local.GetComponent<LockOn>();
        Assert.IsNull(lockOn.Target);
        RunManager.Instance.ServerStartRun();
        Object.FindAnyObjectByType<Boss>().ServerAwaken(1f); // a dormant boss can't be locked on
        yield return null;
        // Right mouse is bound to both Aim and LockOn; the wolf can't zoom, so it locks on.
        yield return Press(_mouse, new MouseState().WithButton(MouseButton.Right), new MouseState());
        Assert.IsNotNull(lockOn.Target, "right click locks on for the wolf");
    }

    static IEnumerable<int> RosterIndices() => Enumerable.Range(0, Roster.Keys.Length);

    /// <summary>
    /// Every built character, both routes at max rank: basic attack, right click, dash, then every skill
    /// next to the boss with mobs around. Any logged error fails; something must take damage.
    /// </summary>
    [UnityTest, Timeout(180000)]
    public IEnumerator EveryCharacterPlaysBothRoutes([ValueSource(nameof(RosterIndices))] int index)
    {
        var run = RunManager.Instance;
        if (!run.HasCharacter(index))
        {
            Debug.Log($"{Roster.Keys[index]} not built yet");
            yield break;
        }
        var first = PlayerHealth.Local;
        if (index != 0)
        {
            run.CmdSelectCharacter((byte)index);
            yield return WaitUntil(() => PlayerHealth.Local && PlayerHealth.Local != first, "character spawned");
        }
        var me = PlayerHealth.Local;
        var motor = me.GetComponent<PlayerMotor>();
        var skills = me.GetComponent<PlayerSkills>();
        var boss = Object.FindAnyObjectByType<Boss>();
        run.ServerStartRun();
        boss.ServerAwaken(1f);
        float bossHp = boss.Hp;

        foreach (byte route in new byte[] { 1, 2 })
        {
            skills.ServerDebugMaxOut(route);
            yield return WaitUntil(() => skills.Route(SkillSlot.Q) == route, $"route {route} synced");
            motor.GrantIFrames(1000f);
            yield return WaitUntil(() => !motor.IsDashing, "movement settled");
            motor.Teleport(boss.transform.position + new Vector3(0f, 1f, -6f));
            run.ServerSpawnGruntsNear(me.transform.position, 4, 3f);
            yield return Press(_kb, new KeyboardState(Key.Tab), new KeyboardState()); // lock on so aim points at the boss

            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left));
            yield return new WaitForSeconds(1f);
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Press(_kb, new KeyboardState(Key.Space), new KeyboardState());
            yield return new WaitForSeconds(0.5f);
            InputSystem.QueueStateEvent(_mouse, new MouseState());

            foreach (var slot in new[] { SkillSlot.Q, SkillSlot.E, SkillSlot.C, SkillSlot.Ult })
            {
                bool cast = skills.TryCast(slot);
                Assert.IsTrue(cast || (slot == SkillSlot.E && skills.Kit.eSlotIsDash), $"{Roster.Keys[index]} {slot} route {route} refused (cd {skills.CooldownLeft(slot):0.0}, alive {me.IsAlive})");
                yield return new WaitForSeconds(1.5f);
            }
            yield return new WaitForSeconds(2f);
        }
        Assert.IsTrue(boss.Hp < bossHp || run.Xp > 0 || run.Level > 1, $"{Roster.Keys[index]} dealt no damage");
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
