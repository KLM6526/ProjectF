using System;
using System.Collections;
using System.Linq;
using FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class GuardianFrontEndTests
{
    bool _sandbox, _skip;

    [SetUp]
    public void IsolateProgress()
    {
        _sandbox = ProgressSave.Sandbox;
        _skip = MenuUI.SkipCharacterRestore;
        ProgressSave.Sandbox = MenuUI.SkipCharacterRestore = true;
    }

    [UnityTearDown]
    public IEnumerator StopSession()
    {
        var net = InstanceFinder.NetworkManager;
        if (net)
        {
            net.ClientManager.StopConnection();
            net.ServerManager.StopConnection(true);
        }
        yield return null;
        ProgressSave.Sandbox = _sandbox;
        MenuUI.SkipCharacterRestore = _skip;
    }

    static IEnumerator Until(Func<bool> condition, string message)
    {
        float deadline = Time.realtimeSinceStartup + 22;
        while (!condition())
        {
            Assert.Less(Time.realtimeSinceStartup, deadline, message);
            yield return null;
        }
    }

    [Test]
    public void InvalidBindingDataLeavesWorkingControlsIntact()
    {
        var actions = ScriptableObject.CreateInstance<InputActionAsset>();
        try
        {
            var dash = actions.AddActionMap("Player").AddAction("Dash", binding: "<Keyboard>/space");
            dash.ApplyBindingOverride(0, "<Keyboard>/j");
            string valid = actions.SaveBindingOverridesAsJson();
            var restore = typeof(KeyBindingsMenu).GetMethod("RestoreBindings",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            bool Load(string json) => (bool)restore.Invoke(null, new object[] { actions, json });
            Assert.IsFalse(Load("{broken"));
            Assert.AreEqual("<Keyboard>/j", dash.bindings[0].effectivePath);
            actions.RemoveAllBindingOverrides();
            Assert.IsTrue(Load(valid));
            Assert.AreEqual("<Keyboard>/j", dash.bindings[0].effectivePath);
        }
        finally { UnityEngine.Object.DestroyImmediate(actions); }
    }

    [UnityTest]
    public IEnumerator MapButtonsHeroPickerAndReturnWorkInBothScenes()
    {
        yield return SceneManager.LoadSceneAsync(GuardianFrontEnd.Foundry);
        yield return null;
        var ui = UnityEngine.Object.FindAnyObjectByType<GuardianFrontEnd>();
        Assert.IsNotNull(ui);
        Assert.IsFalse(ui.foundryButton.interactable);
        ui.ruinsButton.onClick.Invoke();
        yield return Until(() => SceneManager.GetActiveScene().name == GuardianFrontEnd.Ruins, "Load ruins");
        yield return null;
        ui = UnityEngine.Object.FindAnyObjectByType<GuardianFrontEnd>();
        Assert.IsFalse(ui.ruinsButton.interactable);
        ui.foundryButton.onClick.Invoke();
        yield return Until(() => SceneManager.GetActiveScene().name == GuardianFrontEnd.Foundry, "Load foundry again");
        yield return null;
        ui = UnityEngine.Object.FindAnyObjectByType<GuardianFrontEnd>();
        var sound = UnityEngine.Object.FindAnyObjectByType<GuardianSoundscape>();
        foreach (var clip in new[] { sound.title, sound.capture, sound.lost, sound.assault, sound.defend,
                     sound.victory, sound.defeat, sound.wind, sound.armorBreak, sound.wardenRise, sound.wardenQuake,
                     sound.wardenFall, sound.regroup, sound.raidCall })
        {
            Assert.IsNotNull(clip);
            Assert.Greater(clip.length, .7f);
        }
        Assert.AreEqual(Roster.Keys.Length, ui.rosterPortraits.Length);
        Assert.GreaterOrEqual(Roster.IndexOf("Moth"), 0, "New hero has a real roster slot");
        foreach (var portrait in ui.rosterPortraits) Assert.IsNotNull(portrait.sprite, "Selectable heroes need their portrait");
        foreach (var kit in ui.rosterKits)
        foreach (var skill in kit.skills) Assert.IsNotNull(skill.icon, kit.characterName + " · " + skill.name);
        InstanceFinder.NetworkManager.TransportManager.Transport.SetPort(17831);
        void Press(string path) => ui.transform.Find(path).GetComponent<Button>().onClick.Invoke();
        Press("Connect/Host");
        yield return Until(() => PlayerHealth.Local && GuardianMatch.Instance && ui.lobbyGroup.isActiveAndEnabled, "Enter hero lobby");
        Press("Lobby/Hawk");
        yield return Until(() => ui.heroTitle.text.StartsWith("매"), "Hawk card matches playable character");
        Assert.AreSame(ui.rosterPortraits[Roster.IndexOf("Hawk")].sprite, ui.selectedPortrait.sprite);
        StringAssert.Contains("조준", ui.heroKit.text);
        StringAssert.Contains("장전", ui.heroKit.text);
        Press("Lobby/Owl");
        yield return Until(() => PlayerHealth.Local && PlayerHealth.Local.TryGetComponent<OwlKit>(out _) &&
            ui.selectedPortrait.sprite == ui.rosterPortraits[Roster.IndexOf("Owl")].sprite, "Owl crossbow is selected");
        StringAssert.Contains("조준", ui.heroKit.text);
        StringAssert.Contains("장전", ui.heroKit.text);
        ui.openBuild.onClick.Invoke();
        ui.chooseB.onClick.Invoke();
        StringAssert.Contains("탄약 무제한", ui.heroKit.text);
        StringAssert.DoesNotContain("장전", ui.heroKit.text);
        StringAssert.DoesNotContain("조준", ui.heroKit.text);
        Press("Lobby/Moth");
        yield return Until(() => PlayerHealth.Local && PlayerHealth.Local.GetComponent<PlayerSkills>().Kit == ui.rosterKits[Roster.IndexOf("Moth")] &&
            ui.selectedPortrait.sprite == ui.rosterPortraits[Roster.IndexOf("Moth")].sprite, "Sixteenth hero is playable with a distinct portrait");
        var chosen = PlayerHealth.Local.GetComponent<PlayerSkills>();
        Assert.AreEqual(1, GuardianFrontEnd.RouteFor(chosen.Kit));
        ui.openBuild.onClick.Invoke();
        Assert.IsTrue(ui.BuildOpen);
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-uishots") >= 0)
        {
            yield return null;
            string folder = System.IO.Path.GetFullPath("Builds/FoundryQA");
            System.IO.Directory.CreateDirectory(folder);
            GuardianUiCapture.Save(Camera.main, System.IO.Path.Combine(folder, "loadout.png"));
        }
        for (int i = 0; i < chosen.Kit.skills.Length; i++)
        {
            Assert.AreEqual(chosen.Kit.skills[i].routeA.description, ui.routeDetails[i].text);
            Assert.AreEqual(chosen.Kit.skills[i].routeB.description, ui.routeDetails[5 + i].text);
        }
        ui.chooseB.onClick.Invoke();
        Assert.IsFalse(ui.BuildOpen);
        Assert.AreEqual(2, GuardianFrontEnd.RouteFor(chosen.Kit));
        foreach(var kit in ui.rosterKits) Assert.IsNotNull(kit.turnaround,kit.name+" has a turnaround to inspect");
        var inspection=ui.Inspection;
        var gameplayCamera=Camera.main;
        var actor=chosen.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Press("Lobby/Inspect hero");
        yield return Until(()=>inspection.IsOpen && inspection.Figure,"Open the live fighter turntable through the lobby button");
        Assert.AreSame(actor.sharedMesh,inspection.Figure.sharedMesh);
        Assert.AreSame(actor.sharedMaterial,inspection.Figure.sharedMaterial);
        Assert.AreNotSame(actor.rootBone,inspection.Figure.rootBone);
        Assert.IsTrue(inspection.Figure.GetComponent<Animation>().IsPlaying("MothHover"));
        Assert.IsFalse(ui.lobbyGroup.interactable);
        var initial=inspection.Figure.transform.localRotation;
        Press("Hero inspection/Fitting room/Turn right");
        Assert.That(Quaternion.Angle(initial,inspection.Figure.transform.localRotation),Is.EqualTo(30).Within(.1f));
        var inspected=inspection.Figure.transform.parent.GetComponentInChildren<Camera>();
        Assert.IsNotNull(inspected.targetTexture);
        bool shots=Array.IndexOf(Environment.GetCommandLineArgs(),"-uishots")>=0;
        if(shots)
        {
            yield return null;
            inspected.Render();
            GuardianUiCapture.Save(gameplayCamera,System.IO.Path.GetFullPath("Builds/FoundryQA/hero-model.png"));
        }
        Press("Hero inspection/Fitting room/Art");
        Assert.IsTrue(inspection.ShowingArt);
        Assert.IsFalse(inspected.enabled);
        if(shots)
        {
            yield return null;
            GuardianUiCapture.Save(gameplayCamera,System.IO.Path.GetFullPath("Builds/FoundryQA/hero-turnaround.png"));
        }
        Press("Hero inspection/Fitting room/Model");
        Assert.IsTrue(inspected.enabled);
        Press("Hero inspection/Fitting room/Back");
        Assert.IsFalse(inspection.IsOpen);
        Assert.IsTrue(ui.lobbyGroup.interactable);
        Assert.AreSame(gameplayCamera,Camera.main);
        Assert.AreSame(chosen.Kit,PlayerHealth.Local.GetComponent<PlayerSkills>().Kit);
        Assert.AreEqual(2,GuardianFrontEnd.RouteFor(chosen.Kit));
        yield return null;
        Assert.IsFalse(inspected,"Offscreen camera disposed before match");
        Press("Lobby/Start");
        yield return Until(() => GuardianMatch.Instance && GuardianMatch.Instance.Active, "Start match with selected hero");
        for (int i = 0; i < chosen.Kit.skills.Length; i++)
        {
            Assert.AreEqual(PlayerSkills.MaxRank, chosen.Rank((SkillSlot)i));
            Assert.AreEqual(2, chosen.Route((SkillSlot)i));
        }
        yield return Until(() => GuardianMatch.Instance.CanIssueRally, "Live input after cinematic");
        bool HasHudText(string text) => GameObject.Find("가디언 전장 HUD") is GameObject overlay &&
            overlay.GetComponentsInChildren<Text>().Any(label => label.enabled && label.text.Contains(text));
        yield return Until(() => HasHudText("내게 집결"), "Rally hint is rendered");
        Assert.IsTrue(GuardianMatch.Instance.IssueRally());
        yield return Until(() => HasHudText("전술 지시   /") && HasHudText("아군 2명"), "Active two-ally order displayed");
        ui.GetComponent<KeyBindingsMenu>().SetOpen(true);
        yield return null;
        ui.leaveSession.onClick.Invoke();
        Assert.IsTrue(GuardianMatch.Instance.Active, "First exit click must allow cancellation");
        ui.leaveSession.onClick.Invoke();
        yield return Until(() => !InstanceFinder.IsClientStarted && !InstanceFinder.IsServerStarted && ui.titleGroup.isActiveAndEnabled, "Disconnect to map menu");
        Press("Connect/Host");
        yield return Until(() => PlayerHealth.Local && GuardianMatch.Instance && ui.lobbyGroup.isActiveAndEnabled, "Re-enter same scene");
    }
}
