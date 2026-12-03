using System.Collections;
using FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class FoundryTraversalTests
{
    [UnityTest]
    public IEnumerator BothFactionsReachEveryObjectiveAndAllTenUpdraftsDeliverThePlayer()
    {
        ProgressSave.Sandbox = true;
        MenuUI.SkipCharacterRestore = true;
        yield return SceneManager.LoadSceneAsync(GuardianArenaMap.FoundryScene);
        yield return null;
        Assert.IsTrue(GuardianArenaMap.IsTempest);
        var manager = InstanceFinder.NetworkManager;
        manager.TransportManager.Transport.SetPort(17831);
        manager.ServerManager.StartConnection();
        manager.ClientManager.StartConnection();
        float limit = Time.realtimeSinceStartup + 15;
        while (!PlayerHealth.Local || !GuardianMatch.Instance || !RunManager.Instance)
        {
            Assert.Less(Time.realtimeSinceStartup, limit, "Foundry session failed to start");
            yield return null;
        }
        var vents = Object.FindObjectsByType<FoundryWindVent>();
        Assert.AreEqual(10, vents.Length);
        Assert.Greater(Vector3.Distance(GuardianArenaMap.Base(0),GuardianArenaMap.Base(1)),200);
        var match = GuardianMatch.Instance;
        var path = new NavMeshPath();
        for (int team = 0; team < 2; team++)
        {
            void Reach(Vector3 destination)
            {
                Assert.IsTrue(NavMesh.CalculatePath(GuardianArenaMap.Base(team), destination, NavMesh.AllAreas, path));
                Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"Team {team} cannot reach {destination}");
            }
            foreach (Vector3 objective in match.Points) Reach(objective);
            Reach(GuardianArenaMap.WardenAltar);
        }
        var motor = PlayerHealth.Local.GetComponent<PlayerMotor>();
        motor.Teleport(vents[0].transform.position + Vector3.up);
        yield return null;
        Assert.IsFalse(motor.RidingWind, "Lobby should not launch fighters");
        RunManager.Instance.ServerStartRun();
        Assert.AreEqual(8, match.Points[1].y);
        motor.GrantIFrames(25);
        int crown=0,relay=0,balcony=0;
        foreach (var vent in vents)
        {
            motor.Teleport(vent.transform.position + Vector3.up);
            limit = Time.realtimeSinceStartup + 5;
            while (!motor.RidingWind)
            {
                Assert.Less(Time.realtimeSinceStartup, limit, "Lift did not launch");
                yield return null;
            }
            float apex = 0;
            while (motor.RidingWind)
            {
                Assert.Less(Time.realtimeSinceStartup, limit, "Lift did not release");
                apex = Mathf.Max(apex,motor.transform.position.y);
                yield return null;
            }
            Assert.Greater(apex, 7f);
            Assert.Less(Vector3.Distance(motor.transform.position,vent.landing + Vector3.up), .45f);
            Assert.AreEqual(1, vent.Departures);
            if(vent.landing.y>7) crown++; else if(vent.landing.y>0) balcony++; else relay++;
        }
        Assert.AreEqual(4,crown); Assert.AreEqual(4,relay); Assert.AreEqual(2,balcony);
        Debug.Log($"[FOUNDRY QA] 8 complete NavMesh routes, 10 physical rides: {relay} relays, {crown} crown, {balcony} raid balcony");
        limit=Time.realtimeSinceStartup+10;
        while(!TempestWarden.Instance.CanBeHit)
        {
            Assert.Less(Time.realtimeSinceStartup,limit,"Raid failed to awaken");
            yield return null;
        }
        motor.Teleport(GuardianArenaMap.WardenAltar+new Vector3(0,1,-16));
        yield return new WaitForSeconds(2.5f);
        var eye=motor.transform.position+Vector3.up*.65f;
        var view=Camera.main.transform.position-eye;
        Assert.Greater(view.magnitude,3);
        Assert.IsFalse(Physics.SphereCast(eye,.22f,view.normalized,out _,view.magnitude,
            LayerMask.GetMask("ArenaStructure"),QueryTriggerInteraction.Ignore),"Raid camera entered balcony geometry");
        Debug.Log($"[FOUNDRY QA] raid camera maintained unobstructed sightline at south balcony, range={view.magnitude:F2}m");
        motor.Teleport(GuardianArenaMap.WardenAltar + Vector3.down * 10);
        yield return null;
        yield return new WaitForSeconds(.25f);
        var spawn=GuardianArenaMap.Base(0)+new Vector3(0,1,6);
        Assert.Less(Vector3.Distance(motor.transform.position,spawn),1f,"A fall below the map returns the owner to the friendly base");
        Assert.Less(Vector3.Distance(Camera.main.transform.position,spawn),18f,"The follow camera returns with the player");
        Assert.IsTrue(PlayerHealth.Local.IsAlive);
        RunManager.Instance.ServerDebugToLobby();
        Assert.IsFalse(match.Active);
    }

    static readonly string[] TeamScenes={GuardianArenaMap.FoundryScene,"GuardianArena"};

    [UnityTest]
    public IEnumerator FoxIllusionStaysLocalAndStopsAtWallsAndLedges([ValueSource(nameof(TeamScenes))] string scene)
    {
        Debug.Log("[BLINK QA] loading " + scene);
        ProgressSave.Sandbox=true;
        MenuUI.SkipCharacterRestore=true;
        yield return SceneManager.LoadSceneAsync(scene);
        yield return null;
        var manager=InstanceFinder.NetworkManager;
        manager.TransportManager.Transport.SetPort(17831);
        manager.ServerManager.StartConnection();
        manager.ClientManager.StartConnection();
        float limit=Time.realtimeSinceStartup+15;
        while(!PlayerHealth.Local || !RunManager.Instance || !GuardianMatch.Instance)
        {
            Assert.Less(Time.realtimeSinceStartup,limit,"Host failed to start in "+scene);
            yield return null;
        }
        RunManager.Instance.CmdSelectCharacter((byte)Roster.IndexOf("Fox"));
        while(!PlayerHealth.Local || !PlayerHealth.Local.GetComponent<FoxKit>())
        {
            Assert.Less(Time.realtimeSinceStartup,limit,"Fox failed to spawn in "+scene);
            yield return null;
        }
        var player=PlayerHealth.Local;
        var fox=player.GetComponent<FoxKit>();
        Debug.Log("[BLINK QA] spawned fox in " + scene);
        var motor=player.GetComponent<PlayerMotor>();
        float range=player.GetComponent<PlayerSkills>().Kit[SkillSlot.E].range;
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            var origin=new Vector3(scene==GuardianArenaMap.FoundryScene?96f:43f,19f,0);
            floor.transform.position=origin-Vector3.up*1.5f;
            floor.transform.localScale=new Vector3(5,1,24);
            wall.transform.position=origin+new Vector3(0,1,3);
            wall.transform.localScale=new Vector3(5,5,.12f);
            wall.SetActive(false);
            void CastAt(Vector3 at)
            {
                motor.Teleport(at);
                player.transform.rotation=Quaternion.LookRotation(Vector3.back);
                Physics.SyncTransforms();
                Assert.IsTrue(fox.Cast(SkillSlot.E));
                Assert.That(player.transform.position.x,Is.EqualTo(at.x).Within(.03f));
                Assert.That(player.transform.position.y,Is.EqualTo(at.y).Within(.17f));
            }
            CastAt(origin);
            Assert.That(player.transform.position.z,Is.EqualTo(range).Within(.08f),"Open-floor blink lost its configured range.");
            wall.SetActive(true);
            CastAt(origin);
            Assert.That(player.transform.position.z,Is.InRange(1.5f,2.65f),"Blink crossed the thin wall or stopped at its origin.");
            wall.SetActive(false);
            CastAt(origin+Vector3.forward*10);
            Assert.That(player.transform.position.z,Is.InRange(11f,12f),"Blink left its elevated platform.");
        }
        finally
        {
            Object.Destroy(floor);
            Object.Destroy(wall);
        }
    }

    [UnityTearDown]
    public IEnumerator Disconnect()
    {
        var manager = InstanceFinder.NetworkManager;
        if (manager) { manager.ClientManager.StopConnection(); manager.ServerManager.StopConnection(true); }
        yield return null;
    }
}
