using System;
using System.Collections;
using System.IO;
using System.Linq;
using FishNet;
using UnityEngine;

/// <summary>
/// Command-line control for headless QA and LAN sessions without touching the menu:
///   -host | -connect &lt;ip&gt;      start as host or join
///   -character wolf|hawk|bear|...  pick a character in the lobby (Roster.Keys)
///   -autostart &lt;n&gt;              host starts the run once n players are in
///   -qalog &lt;seconds&gt;            periodic "[QA]" state lines in the player log
///   -shot &lt;path&gt; &lt;seconds&gt;      render the main camera to a PNG (works in -batchmode with graphics)
///   -quit &lt;seconds&gt;             exit after this long
///   -bot                          play the local character with the QA bot (virtual gamepad)
///   -timescale &lt;x&gt;              speed up simulation for long QA runs
///   -bossrush &lt;level&gt;           with -autostart: skip the waves, fight the boss at that team level
/// </summary>
public class CommandLineBoot : MonoBehaviour
{
    string[] _args;

    IEnumerator Start()
    {
        _args = Environment.GetCommandLineArgs();
        if (Has("-soundqa")) StartCoroutine(CombatSoundSet.ValidateInPlayer());
        bool automated = Has("-host") || Has("-connect") || Has("-bot");
        if (automated || Has("-shot")) Application.runInBackground=true;
        if (automated) ProgressSave.Sandbox = true;
        if(automated && Value("-qa-map") is string destination)
        {
            if(destination!=GuardianFrontEnd.Foundry && destination!=GuardianFrontEnd.Ruins)
            {
                Debug.LogError("[BETA QA] Unknown arena "+destination);Application.Quit(2);yield break;
            }
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!=destination)
            {
                // Follow the same loading path as the packaged title screen.
                var front=FindAnyObjectByType<GuardianFrontEnd>();
                if(!front){Debug.LogError("[BETA QA] Missing title menu");Application.Quit(2);yield break;}
                front.ChangeMap(destination);
                yield break;
            }
            Debug.Log("[BETA QA] map="+destination+" build="+Application.buildGUID);
        }
        if(automated && ushort.TryParse(Value("-qa-port"),out var qaPort))
            InstanceFinder.NetworkManager.TransportManager.Transport.SetPort(qaPort);
        if (Has("-frameqa")) StartCoroutine(MeasureFrames());
        if (Value("-character") != null) MenuUI.SkipCharacterRestore = true;
        if (Has("-host"))
        {
            InstanceFinder.ServerManager.StartConnection();
            InstanceFinder.ClientManager.StartConnection();
        }
        else if (Value("-connect") is string address)
            InstanceFinder.ClientManager.StartConnection(address);

        if (Has("-bot") || Has("-raidbot")) gameObject.AddComponent<QaBot>().RaidFocus=Has("-raidbot");
        if (Value("-timescale") is string ts && float.TryParse(ts, out float scale)) Time.timeScale = scale;
        if (Value("-quit") is string q && float.TryParse(q, out float quitAfter)) StartCoroutine(QuitAfter(quitAfter));
        if (Value("-qalog") is string l && float.TryParse(l, out float every)) StartCoroutine(QaLog(every));
        if (Value("-shot") is string shot && float.TryParse(Value("-shot", 2) ?? "5", out float shotAt))
            StartCoroutine(Shot(shot, shotAt));
        if (Value("-foundryviews") is string views && Has("-host"))
            StartCoroutine(FoundryViews(views));

        // Character pick and autostart need the session up first.
        while (!RunManager.Instance || !PlayerHealth.Local) yield return null;
        if (Value("-character") is string c)
        {
            RunManager.Instance.CmdSelectCharacter((byte)Mathf.Max(0, Roster.IndexOf(c)));
            if(Has("-qa-map")) StartCoroutine(CheckSelectedModel(c));
        }

        if (Value("-autostart") is string a && int.TryParse(a, out int players) && InstanceFinder.IsServerStarted)
        {
            while (PlayerHealth.All.Count < players) yield return null;
            yield return new WaitForSeconds(1f); // let late character swaps settle
            RunManager.Instance.ServerStartRun();
            if (Value("-combat-take") is string takeDirectory)
                yield return CombatTake.Record(takeDirectory);
            if (Value("-bossrush") is string lv && int.TryParse(lv, out int level))
                RunManager.Instance.ServerDebugBossRush(level);
            if (Value("-rounds") is string count && int.TryParse(count,out int rounds) && rounds > 0)
                StartCoroutine(PlayRounds(rounds));
            if(Has("-raidbot")) StartCoroutine(RaidProgress(Value("-foundryviews")));
        }
    }

    IEnumerator CheckSelectedModel(string key)
    {
        float end=Time.realtimeSinceStartup+20;
        ArenaFighterVisual view=null;
        while(Time.realtimeSinceStartup<end)
        {
            var me=PlayerHealth.Local;
            if(me&&me.TryGetComponent(out view)&&view.ReadyForInspection&&view.ModelKey==key)break;
            yield return null;
        }
        if(!view||!view.ReadyForInspection||view.ModelKey!=key)
        {
            Debug.LogError("[BETA QA] Selected model failed to load: "+key);
            Application.Quit(2);yield break;
        }
        var figure=view.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var material=figure.sharedMaterial;
        var pigment=material.GetTexture("_BaseMap");
        var relief=material.GetTexture("_BumpMap");
        var surface=material.GetTexture("_SurfaceMap");
        if(!pigment||!relief||!surface||pigment.width!=2048||relief.width!=2048||surface.width!=1024)
        {
            Debug.LogError("[BETA QA] Incomplete character materials for "+key);
            Application.Quit(2);yield break;
        }
        Debug.Log($"[BETA QA] hero={key} vertices={figure.sharedMesh.vertexCount} pigment={pigment.width} normal={relief.width} surface={surface.width}");
    }

    IEnumerator RaidProgress(string folder)
    {
        bool exposed=false,finished=false;
        while(GuardianMatch.Instance && GuardianMatch.Instance.Active)
        {
            yield return new WaitForSeconds(.15f);
            var boss=TempestWarden.Instance;
            if(!boss) continue;
            if(!exposed && boss.State==TempestState.Exposed && boss.SecondsLeft < TempestWarden.ExposureTime)
            {
                exposed=true;
                if(folder!=null) GuardianUiCapture.Save(Camera.main,Path.Combine(folder,"raid-stagger.png"));
            }
            if(!finished && boss.State==TempestState.Defeated)
            {
                finished=true;
                Debug.Log($"[RAID QA] native raid claimant={boss.LastClaimTeam}, exposed={exposed}");
                if(folder!=null)
                {
                    GuardianUiCapture.Save(Camera.main,Path.Combine(folder,"raid-collapse.png"));
                    yield return new WaitForSeconds(1.2f);
                    GuardianUiCapture.Save(Camera.main,Path.Combine(folder,"raid-landing.png"));
                    yield return new WaitForSeconds(TempestWarden.CollapseTime);
                    GuardianUiCapture.Save(Camera.main,Path.Combine(folder,"raid-recovery.png"));
                }
                yield break;
            }
        }
    }

    IEnumerator PlayRounds(int count)
    {
        for (int round=1;round<=count;round++)
        {
            while (RunManager.Instance && RunManager.Instance.Phase == RunPhase.TeamBattle) yield return null;
            if (!RunManager.Instance || !GuardianMatch.Instance || !GuardianMatch.Instance.Rules.Finished)
            {
                Debug.LogError("[MATCH QA] round ended without a result");
                Application.Quit(2); yield break;
            }
            var rules=GuardianMatch.Instance.Rules;
            Debug.Log($"[MATCH QA] round={round} winner={rules.Winner} wounds={rules.Wounds[0]},{rules.Wounds[1]}");
            while (RunManager.Instance.Phase != RunPhase.Lobby) yield return null;
            if (GuardianMatch.Instance.Actors.Count != 0)
            {
                Debug.LogError("[MATCH QA] lobby retained combatants"); Application.Quit(2); yield break;
            }
            Debug.Log($"[MATCH QA] round={round} clean lobby");
            if (round<count) { yield return new WaitForSeconds(1); RunManager.Instance.ServerStartRun(); }
        }
        Debug.Log("[MATCH QA] requested rounds complete");
        Application.Quit();
    }

    bool Has(string flag) => _args.Any(x => x.Equals(flag, StringComparison.OrdinalIgnoreCase));

    IEnumerator MeasureFrames()
    {
        while (!GuardianMatch.Instance || !GuardianMatch.Instance.Active) yield return null;
        yield return new WaitForSecondsRealtime(5f);
        // A hidden player can tick extremely fast without presenting a backbuffer.
        // Render into a real full-size target and force GPU completion for each sample.
        var cam=Camera.main;
        var target=new RenderTexture(Screen.width,Screen.height,24);
        var probe=new Texture2D(1,1,TextureFormat.RGB24,false);
        var samples=new System.Collections.Generic.List<float>(240);
        var oldTarget=cam.targetTexture;
        var oldActive=RenderTexture.active;
        try
        {
            for(int i=0;i<250;i++)
            {
                yield return null;
                var since=Time.realtimeSinceStartupAsDouble;
                cam.targetTexture=target;
                cam.Render();
                RenderTexture.active=target;
                probe.ReadPixels(new Rect(0,0,1,1),0,0,false);
                RenderTexture.active=oldActive;
                cam.targetTexture=oldTarget;
                if(i>=10) samples.Add((float)((Time.realtimeSinceStartupAsDouble-since)*1000));
            }
        }
        finally
        {
            if(cam) cam.targetTexture=oldTarget;
            RenderTexture.active=oldActive;
            target.Release(); Destroy(target); Destroy(probe);
        }
        samples.Sort();
        Debug.Log($"[FRAME QA] synchronized world camera, {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}, samples={samples.Count}, " +
            $"mean={samples.Average():F2}ms median={samples[samples.Count/2]:F2}ms p95={samples[(int)(samples.Count*.95f)]:F2}ms");
    }

    string Value(string flag, int offset = 1)
    {
        int i = Array.FindIndex(_args, x => x.Equals(flag, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + offset < _args.Length ? _args[i + offset] : null;
    }

    IEnumerator QuitAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        Application.Quit();
    }

    IEnumerator QaLog(float every)
    {
        while (true)
        {
            yield return new WaitForSeconds(every);
            var run = RunManager.Instance;
            var me = PlayerHealth.Local;
            string character = me && me.TryGetComponent<PlayerSkills>(out var s) && s.Kit ? s.Kit.characterName : "-";
            Debug.Log($"[QA] server={InstanceFinder.IsServerStarted} client={InstanceFinder.IsClientStarted} " +
                      $"players={PlayerHealth.All.Count} me={character} state={(me ? me.State.ToString() : "-")} " +
                      $"phase={(run ? run.Phase.ToString() : "-")} stage={(run ? run.Stage : -1)} level={(run ? run.Level : 0)} " +
                      $"mobs={FindObjectsByType<Mob>().Length}");
            var team = GuardianMatch.Instance;
            if (team && team.Active && me && Camera.main && Has("-raidbot"))
            {
                var eye=Camera.main.transform;
                Debug.Log($"[RAID VIEW] player={me.transform.position:F2} camera={eye.position:F2} forward={eye.forward:F2} boss={(TempestWarden.Instance ? TempestWarden.Instance.State.ToString() : "-")}");
            }
            if (team)
                Debug.Log($"[TEAM QA] active={team.Active} power={team.Rules.Power[0]},{team.Rules.Power[1]} " +
                          $"wounds={team.Rules.Wounds[0]},{team.Rules.Wounds[1]} winner={team.Rules.Winner} " +
                          $"bots={team.Actors.Count(x => x.IsHero && x.Alive)} " +
                          $"creatures={team.Creatures.Count(x => x && x.Alive)}");
        }
    }

    IEnumerator Shot(string path, float at)
    {
        yield return new WaitForSeconds(at);
        var cam = Camera.main;
        if (!cam) yield break;
        GuardianUiCapture.Save(cam,path);
    }

    IEnumerator FoundryViews(string directory)
    {
        while (!GuardianMatch.Instance || !GuardianMatch.Instance.Active || !Camera.main) yield return null;
        if (!GuardianArenaMap.IsTempest) yield break;
        Directory.CreateDirectory(directory);
        yield return new WaitForSeconds(23);
        var go = new GameObject("QA composition camera");
        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        camera.CopyFrom(Camera.main);
        camera.enabled = false;
        void View(string name, Vector3 eye, Vector3 target, float fov)
        {
            camera.transform.position = eye;
            camera.transform.LookAt(target);
            camera.fieldOfView = fov;
            SaveWorldFrame(camera, Path.Combine(directory,name+".png"));
        }
        var altar = GuardianArenaMap.WardenAltar;
        View("foundry",new Vector3(-91,104,-143),new Vector3(8,3,0),65);
        View("south-gate",new Vector3(-10,3.1f,-92),new Vector3(3,7,-18),55);
        View("west-gallery",new Vector3(-73,11,-20),new Vector3(-42,11,12),58);
        View("canyon-spillway",new Vector3(-106,12,-36),new Vector3(-148,19,-57),56);
        View("arach",altar+new Vector3(-22,6,-16),altar+Vector3.up*6.4f,46);
        View("raid-cover",altar+new Vector3(-26,5,-21),altar+new Vector3(-6.8f,6.3f,7.4f),51);
        var player=PlayerHealth.Local;
        if(player)
        {
            var p=player.transform.position;
            var front=player.transform.forward; var side=player.transform.right;
            View("fighter",p+front*4+side*2+Vector3.up*1.3f,p+Vector3.up*.28f,43);
            if (Has("-raidphoto"))
            {
                player.GetComponent<PlayerMotor>().Teleport(altar+new Vector3(0,1,-16));
                yield return new WaitForSeconds(2f);
                SaveWorldFrame(Camera.main,Path.Combine(directory,"raid-player.png"));
            }
        }
        Destroy(go);
    }

    static void SaveWorldFrame(Camera cam,string path)
    {
        var oldTarget = cam.targetTexture;
        var oldActive = RenderTexture.active;
        var rt = new RenderTexture(1280, 720, 24);
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log($"[QA] world shot saved {path}");
        }
        finally
        {
            cam.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            rt.Release();
            Destroy(rt);
            Destroy(tex);
        }
    }
}
