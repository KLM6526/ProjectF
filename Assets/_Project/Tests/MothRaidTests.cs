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

public class MothRaidTests
{
    Mouse mouse;
    string bindings;
    float scale;
    InputSettings.BackgroundBehavior background;
    InputSettings.EditorInputBehaviorInPlayMode editorInput;

    [UnityTearDown]
    public IEnumerator Disconnect()
    {
        Time.timeScale = scale;
        if (mouse != null)
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.actions.LoadBindingOverridesFromJson(bindings);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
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
    public IEnumerator MothHealsFriendlyAIAndDetonatesTheAimedRaidCoil()
    {
        scale = Time.timeScale;
        ProgressSave.Sandbox = true;
        MenuUI.SkipCharacterRestore = true;
        yield return SceneManager.LoadSceneAsync(GuardianArenaMap.FoundryScene);
        yield return null;
        var nm = InstanceFinder.NetworkManager;
        nm.TransportManager.Transport.SetPort(17831);
        nm.ServerManager.StartConnection();
        nm.ClientManager.StartConnection();
        yield return Until(() => RunManager.Instance && GuardianMatch.Instance && TempestWarden.Instance && PlayerHealth.Local, "host");
        var run = RunManager.Instance;
        int index = Roster.IndexOf("Moth");
        Assert.AreEqual(15, index, "Existing roster/save indices stay stable.");
        Assert.IsTrue(run.HasCharacter(index));
        run.CmdSelectCharacter((byte)index);
        yield return Until(() => PlayerHealth.Local && PlayerHealth.Local.GetComponent<MothKit>(), "Moth network prefab");
        var player = PlayerHealth.Local;
        var kit = player.GetComponent<MothKit>();
        var skills = player.GetComponent<PlayerSkills>();
        var motor = player.GetComponent<PlayerMotor>();
        Assert.AreEqual("moth", skills.Figure.ModelKey);
        Assert.IsTrue(skills.Kit.portrait);
        run.ServerStartRun();
        var match = GuardianMatch.Instance;
        foreach (var actor in match.Actors.Where(a => a.IsHero)) actor.enabled = false;
        var patient = match.Actors.First(a => a.team == 0 && a.IsHero);
        patient.TakeDamage(1, 150);
        float hurt = patient.Hp;
        motor.Teleport(patient.transform.position + Vector3.forward);
        motor.GrantIFrames(90);
        skills.ServerDebugMaxOut(2);
        yield return Until(() => skills.Route(SkillSlot.C) == 2, "route B");
        var enemy = match.Actors.First(a => a.team == 1 && a.IsHero);
        enemy.transform.position = patient.transform.position + Vector3.right * 3;
        Physics.SyncTransforms();
        float hostileHp = enemy.Hp;
        Assert.IsTrue(skills.TryCast(SkillSlot.C));
        yield return Until(() => patient.Hp > hurt && enemy.Hp < hostileHp, "C healed a friendly bot and damaged a hostile bot");
        yield return new WaitForSeconds(skills.Kit[SkillSlot.C].duration * 2 + .15f);
        float beforeWing = patient.Hp;
        Assert.IsTrue(skills.TryCast(SkillSlot.E));
        yield return Until(() => patient.Hp > beforeWing, "route B wing-step heals at departure");
        yield return new WaitForSeconds(1.4f);

        skills.ServerDebugMaxOut(1);
        yield return Until(() => skills.Route(SkillSlot.Attack) == 1, "route A");
        var boss = TempestWarden.Instance;
        Time.timeScale = 3;
        yield return Until(() => boss.CanBeHit, "visible raid boss", 25);
        Time.timeScale = 1;
        var coils = boss.GetComponentsInChildren<TempestCoil>();
        Assert.AreEqual(2, coils.Length);
        var coil = coils[0];
        Vector3 outward = Vector3.ProjectOnPlane(coil.transform.position - boss.transform.position, Vector3.up).normalized;
        motor.Teleport(coil.transform.position + outward * 5);
        motor.GrantIFrames(30);
        var brain = motor.Cam.GetComponents<Behaviour>().FirstOrDefault(c => c.GetType().Name == "CinemachineBrain");
        Assert.IsNotNull(brain);
        brain.enabled = false;
        background = InputSystem.settings.backgroundBehavior;
        editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        bindings = InputSystem.actions.SaveBindingOverridesAsJson();
        InputSystem.actions.RemoveAllBindingOverrides();
        ContextInput.Invalidate();
        mouse = InputSystem.AddDevice<Mouse>();
        float beforeBolt = boss.CoilFraction;
        float deadline = Time.realtimeSinceStartup + 5;
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        while (kit.MarkCount < 3)
        {
            Assert.Less(Time.realtimeSinceStartup, deadline, "Two aimed route A needles must place three scales on one coil.");
            FrameCoil(motor.Cam, coil, outward);
            yield return null;
        }
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return null;
        Assert.Less(boss.CoilFraction, beforeBolt);
        Assert.IsTrue(skills.TryCast(SkillSlot.Q));
        yield return Until(() => coil.IsBroken && kit.MarkCount == 0, "Q spends the mark and breaks the aimed coil");
        var remaining = coils.First(c => c != coil);
        outward = Vector3.ProjectOnPlane(remaining.transform.position - boss.transform.position, Vector3.up).normalized;
        motor.Teleport(remaining.transform.position + outward * 5);
        FrameCoil(motor.Cam, remaining, outward);
        float beforeOrbit = boss.CoilFraction;
        Assert.IsTrue(skills.TryCast(SkillSlot.Ult));
        yield return Until(() => boss.CoilFraction < beforeOrbit, "lunar orbit damages another actual raid hurtbox");
        yield return Until(() => remaining.IsBroken && boss.State == TempestState.Exposed, "final beam exposes the core");
    }

    // Aim just outside the coil. Other colliders across the large raid silhouette stay outside this camera ray.
    static void FrameCoil(Transform camera, TempestCoil coil, Vector3 outward)
    {
        Physics.SyncTransforms();
        Bounds bounds = coil.Collider.bounds;
        camera.position = bounds.center + outward * (bounds.extents.magnitude + .3f);
        camera.LookAt(bounds.center, Vector3.up);
    }

    static IEnumerator Until(Func<bool> condition, string state, float seconds = 12)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!condition())
        {
            Assert.Less(Time.realtimeSinceStartup, end, state);
            yield return null;
        }
    }
}
