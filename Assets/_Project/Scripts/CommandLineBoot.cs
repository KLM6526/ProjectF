using System;
using System.Collections;
using System.IO;
using System.Linq;
using FishNet;
using UnityEngine;

/// <summary>
/// Command-line control for headless QA and LAN sessions without touching the menu:
///   -host | -connect &lt;ip&gt;      start as host or join
///   -character wolf|hawk          pick a character in the lobby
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
        bool automated = Has("-host") || Has("-connect") || Has("-bot");
        if (automated) ProgressSave.Sandbox = true;
        if (Value("-character") != null) MenuUI.SkipCharacterRestore = true;
        if (Has("-host"))
        {
            InstanceFinder.ServerManager.StartConnection();
            InstanceFinder.ClientManager.StartConnection();
        }
        else if (Value("-connect") is string address)
            InstanceFinder.ClientManager.StartConnection(address);

        if (Has("-bot")) gameObject.AddComponent<QaBot>();
        if (Value("-timescale") is string ts && float.TryParse(ts, out float scale)) Time.timeScale = scale;
        if (Value("-quit") is string q && float.TryParse(q, out float quitAfter)) StartCoroutine(QuitAfter(quitAfter));
        if (Value("-qalog") is string l && float.TryParse(l, out float every)) StartCoroutine(QaLog(every));
        if (Value("-shot") is string shot && float.TryParse(Value("-shot", 2) ?? "5", out float shotAt))
            StartCoroutine(Shot(shot, shotAt));

        // Character pick and autostart need the session up first.
        while (!RunManager.Instance || !PlayerHealth.Local) yield return null;
        if (Value("-character") is string c)
            RunManager.Instance.CmdSelectCharacter((byte)(c.Equals("hawk", StringComparison.OrdinalIgnoreCase) ? 1 : 0));

        if (Value("-autostart") is string a && int.TryParse(a, out int players) && InstanceFinder.IsServerStarted)
        {
            while (PlayerHealth.All.Count < players) yield return null;
            yield return new WaitForSeconds(1f); // let late character swaps settle
            RunManager.Instance.ServerStartRun();
            if (Value("-bossrush") is string lv && int.TryParse(lv, out int level))
                RunManager.Instance.ServerDebugBossRush(level);
        }
    }

    bool Has(string flag) => _args.Any(x => x.Equals(flag, StringComparison.OrdinalIgnoreCase));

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
        }
    }

    IEnumerator Shot(string path, float at)
    {
        yield return new WaitForSeconds(at);
        var cam = Camera.main;
        if (!cam) yield break;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[QA] shot saved {path}");
        Destroy(rt);
        Destroy(tex);
    }
}
