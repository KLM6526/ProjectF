using System.IO;
using System.Security.Cryptography;
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;

public static class GuardianArenaBuild
{
    const string Dir = "Assets/_Project/Prefabs/GuardianArena";
    const string Scene = "Assets/_Project/Scenes/GuardianArena.unity";

    [MenuItem("ProjectF/Setup Guardian Team Arena")]
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Exit Play Mode first.");
        Directory.CreateDirectory(Dir);
        MothHeroBuild.Provision();
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Arena.unity");
        NetworkObject blue = Actor("BlueHero", 0, false), red = Actor("RedHero", 1, false);
        NetworkObject blueGuardian = Actor("BlueGuardian", 0, true), redGuardian = Actor("RedGuardian", 1, true);
        string path = Dir + "/GuardianMatch.prefab";
        var root = new GameObject("GuardianMatch");
        root.AddComponent<NetworkObject>();
        var match = root.AddComponent<GuardianMatch>();
        Phase1CombatSetup.Assign(match, "blueBot", blue);
        Phase1CombatSetup.Assign(match, "redBot", red);
        Phase1CombatSetup.Assign(match, "blueGuardian", blueGuardian);
        Phase1CombatSetup.Assign(match, "redGuardian", redGuardian);
        Phase1CombatSetup.Assign(match, "blueCreature", Actor("BlueCreature", 0, false, true));
        Phase1CombatSetup.Assign(match, "redCreature", Actor("RedCreature", 1, false, true));
        Phase1CombatSetup.Assign(match, "font", AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/UI/Fonts/DoHyeon-Regular.ttf"));
        Phase1CombatSetup.Assign(match, "objectiveMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/TeamBlue.mat"));
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        var matchPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
        var spawner = Object.FindAnyObjectByType<ServerSpawner>();
        var serialized = new SerializedObject(spawner);
        var entries = serialized.FindProperty("entries");
        entries.arraySize = 2; // Keep RunManager, replace the old PvE boss with the team match.
        entries.GetArrayElementAtIndex(1).FindPropertyRelative("prefab").objectReferenceValue = matchPrefab;
        entries.GetArrayElementAtIndex(1).FindPropertyRelative("position").vector3Value = Vector3.zero;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var menu = Object.FindAnyObjectByType<MenuUI>();
        var menuSo = new SerializedObject(menu);
        var host = menuSo.FindProperty("hostButton").objectReferenceValue as Button;
        host.GetComponentInChildren<Text>().text = "솔로 + AI 팀전";
        var join = menuSo.FindProperty("joinButton").objectReferenceValue as Button;
        join.gameObject.SetActive(false);
        var address = menuSo.FindProperty("addressField").objectReferenceValue as InputField;
        address.gameObject.SetActive(false);
        var crystals = menuSo.FindProperty("crystalsText").objectReferenceValue as Text;
        crystals.gameObject.SetActive(false);
        GuardianPresentationSetup.Install(menu);
        foreach (var primitive in Object.FindObjectsByType<Transform>())
            if (primitive.name.StartsWith("Pillar")) primitive.gameObject.SetActive(false);
        GuardianMapBuild.Create();
        ArenaFighterArtBake.Bake();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene);
        GuardianMapBuild.SavePreview();
        TempestFoundryBuild.CreateFromRuins();
        AssetDatabase.SaveAssets();
        FishNet.Editing.RefreshDefaultPrefabsMenu.RebuildDefaultPrefabs();
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(TempestFoundryBuild.ScenePath, true), new EditorBuildSettingsScene(Scene, true),
            new EditorBuildSettingsScene("Assets/_Project/Scenes/Arena.unity", true) };
        Debug.Log("[TEAM BUILD] GuardianArena setup complete");
    }

    static NetworkObject Actor(string name, int team, bool guardian, bool creature = false)
    {
        string path = Dir + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
        if (existing)
        {
            if (!guardian && !creature)
            {
                var contents = PrefabUtility.LoadPrefabContents(path);
                ConfigureNavigation(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                PrefabUtility.UnloadPrefabContents(contents);
            }
            return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
        }
        var go = new GameObject(name);
        go.AddComponent<NetworkObject>();
        go.AddComponent<NetworkTransform>();
        if (!guardian && !creature)
        {
            var cc = go.AddComponent<CharacterController>();
            cc.height = 2; cc.radius = 0.45f;
            ConfigureNavigation(go);
        }
        var body = GameObject.CreatePrimitive(guardian ? PrimitiveType.Cube : creature ? PrimitiveType.Sphere : PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(go.transform, false);
        body.transform.localPosition = guardian ? Vector3.up * 3 : Vector3.zero;
        body.transform.localScale = guardian ? new Vector3(4, 6, 4) : Vector3.one;
        body.GetComponent<Renderer>().sharedMaterial = Phase1CombatSetup.Mat(team == 0 ? "TeamBlue" : "TeamRed",
            team == 0 ? new Color(0.1f, 0.7f, 1f) : new Color(1f, 0.25f, 0.2f));
        body.AddComponent<Hurtbox>();
        var actor = go.AddComponent<GuardianActor>();
        actor.team = team;
        actor.guardian = guardian;
        actor.creature = creature;
        actor.maxHp = guardian ? 300 : creature ? 240 : 160;
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }

    static void ConfigureNavigation(GameObject go)
    {
        go.GetComponent<CharacterController>().enabled = false;
        var agent = go.GetComponent<NavMeshAgent>();
        if (!agent) agent = go.AddComponent<NavMeshAgent>();
        agent.enabled = false; // The server enables navigation after the actor is spawned on the map.
        agent.speed = 5; agent.acceleration = 20; agent.angularSpeed = 500;
        agent.radius = 0.45f; agent.height = 2; agent.baseOffset = 1;
        agent.updateRotation = false;
    }

    [MenuItem("ProjectF/Build Guardian Arena Windows")]
    public static void Build()
    {
        Setup();
        BuildPrepared();
    }

    public static void BuildPrepared()
    {
        const string output = "Builds/TempestFoundry";
        Directory.CreateDirectory(output);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { TempestFoundryBuild.ScenePath, Scene },
            locationPathName = output + "/ProjectF.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Guardian build failed: " + report.summary.result);
        File.Copy("Assets/_Project/Art/UI/Fonts/OFL-DoHyeon.txt", output + "/OFL-DoHyeon.txt", true);
        File.Copy("Docs/Windows/플레이 안내.txt", output + "/플레이 안내.txt", true);
        File.Copy("Docs/Windows/Credits.txt", output + "/Credits.txt", true);
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>("Assets/_Project/Art/Characters/ArenaFigures/ArenaFighterLibrary.asset");
        var fingerprints=new System.Collections.Generic.List<PlayerFile>();
        foreach(string name in new[]{"ProjectF.exe","ProjectF_Data/level0","ProjectF_Data/level1","ProjectF_Data/sharedassets0.assets",
                File.Exists(output+"/GameAssembly.dll")?"GameAssembly.dll":"ProjectF_Data/Managed/ProjectF.dll"})
        {
            using var stream=File.OpenRead(Path.Combine(output,name));
            using var hash=SHA256.Create();
            fingerprints.Add(new PlayerFile { path=name,sha256=System.BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant() });
        }
        var info=new PlayerBuild {
            buildGuid=report.summary.guid.ToString(), finishedUtc=System.DateTime.UtcNow.ToString("o"),
            unity=Application.unityVersion, version=Application.version, target=report.summary.platform.ToString(),
            scenes=new[]{TempestFoundryBuild.ScenePath,Scene}, roster=Roster.Keys, motionClips=library?library.motions.Length:0,
            fingerprints=fingerprints.ToArray()
        };
        File.WriteAllText(Path.Combine(output,"ProjectF-build.json"),JsonUtility.ToJson(info,true));
        if(System.Array.Exists(System.Environment.GetCommandLineArgs(),a=>string.Equals(a,"-exportheromodels",System.StringComparison.OrdinalIgnoreCase)))
        {
            AssetDatabase.SaveAssets();
            ArenaModelExchange.Write();
        }
        Debug.Log($"[TEAM BUILD] SUCCESS {report.summary.totalSize} bytes");
    }

    [MenuItem("ProjectF/Build Internal Windows Beta")]
    public static void BuildInternalBeta()
    {
        CombatSoundForge.Bake();
        HeroModelReview.BakeAndInspect();
        BuildPrepared();
    }

    [System.Serializable] sealed class PlayerBuild
    {
        public string buildGuid,finishedUtc,unity,version,target;
        public string[] scenes,roster;
        public int motionClips;
        public PlayerFile[] fingerprints;
    }

    [System.Serializable] sealed class PlayerFile { public string path,sha256; }
}
