using System;
using System.Collections;
using System.IO;
using System.Linq;
using FishNet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.Media;
using Unity.Collections;
#endif

public class FoundryCinematicTests
{
    [UnityTest]
    public IEnumerator ThreeShotsReturnTheCameraAndSkipStartsExactlyOneRound()
    {
        ProgressSave.Sandbox=true;
        MenuUI.SkipCharacterRestore=true;
        yield return SceneManager.LoadSceneAsync(GuardianArenaMap.FoundryScene);
        yield return null;
        var net=InstanceFinder.NetworkManager;
        net.TransportManager.Transport.SetPort(17831);
        net.ServerManager.StartConnection();
        net.ClientManager.StartConnection();
        float end=Time.realtimeSinceStartup+10;
        while(!PlayerHealth.Local || !TempestWarden.Instance || !RunManager.Instance || !GuardianMatch.Instance)
        {
            Assert.Less(Time.realtimeSinceStartup,end);
            yield return null;
        }
        var director=UnityEngine.Object.FindAnyObjectByType<FoundryIntro>();
        Assert.AreEqual(3,director.shots.Length);
        Assert.AreEqual(FoundryIntro.Duration,director.overture.length,.06f);
        int finished=0;
        Assert.IsTrue(FoundryIntro.TryPlay(()=>finished++));
        Assert.IsFalse(FoundryIntro.TryPlay(()=>finished++));
        Assert.AreEqual(RunPhase.Lobby,RunManager.Instance.Phase);
        var seen=new bool[3];
#if UNITY_EDITOR
        if(Environment.GetCommandLineArgs().Contains("-foundryfilm"))
        {
            director.EditorSampling=true;
            yield return Export(director,seen);
            director.EditorSampling=false;
        }
#endif
        end=Time.realtimeSinceStartup+12;
        while(FoundryIntro.IsPlaying)
        {
            Assert.Less(Time.realtimeSinceStartup,end);
            seen[FoundryIntro.CurrentShot]=true;
            yield return null;
        }
        Assert.That(seen,Is.All.True);
        Assert.AreEqual(1,finished);
        Assert.IsFalse(TempestWarden.Instance.model.gameObject.activeSelf);
        Assert.IsTrue(FoundryIntro.TryPlay(()=>{finished++;RunManager.Instance.ServerStartRun();}));
        FoundryIntro.Skip(); FoundryIntro.Skip();
        Assert.AreEqual(2,finished);
        Assert.AreEqual(RunPhase.TeamBattle,RunManager.Instance.Phase);
        Assert.AreEqual(9,GuardianMatch.Instance.Actors.Count(a=>a.IsHero));
        yield return null;
        Assert.IsNull(GameObject.Find("출전 시네마틱"));
        Debug.Log("[CINEMA QA] three shots, uninterrupted lobby, restored camera, single start after skip");
    }

#if UNITY_EDITOR
    static IEnumerator Export(FoundryIntro director,bool[] seen)
    {
        const int rate=30,width=1280,height=720;
        string directory=Path.GetFullPath("Builds/FoundryQA");
        Directory.CreateDirectory(directory);
        string file=Path.Combine(directory,"ProjectF_폭풍주조소_출전.mp4");
        var video=new VideoTrackAttributes { frameRate=new MediaRational(rate), width=width,height=height,includeAlpha=false };
        var clip=director.overture;
        var audio=new AudioTrackAttributes { sampleRate=new MediaRational(clip.frequency),channelCount=(ushort)clip.channels };
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
        var music=new float[clip.samples*clip.channels];
        Assert.IsTrue(clip.GetData(music,0),"Original cinematic cue must be readable");
        int stride=clip.frequency/rate*clip.channels, frames=Mathf.RoundToInt(FoundryIntro.Duration*rate);
        try
        {
            using(var encoder=new MediaEncoder(file,video,audio))
            using(var packet=new NativeArray<float>(stride,Allocator.Persistent))
            {
                for(int frame=0;frame<frames;frame++)
                {
                    director.SampleForExport(frame/(float)rate);
                    seen[FoundryIntro.CurrentShot]=true;
                    GuardianUiCapture.Read(Camera.main,texture);
                    if(frame==36 || frame==105 || frame==182)
                        File.WriteAllBytes(Path.Combine(directory,$"cinema-{FoundryIntro.CurrentShot+1}.png"),texture.EncodeToPNG());
                    Assert.IsTrue(encoder.AddFrame(texture),"Video frame "+frame);
                    NativeArray<float>.Copy(music,frame*stride,packet,0,stride);
                    Assert.IsTrue(encoder.AddSamples(packet),"Audio block "+frame);
                    yield return null;
                }
            }
            Debug.Log($"[CINEMA QA] exported {frames} frames at {rate}fps, {clip.channels} channels {clip.frequency}Hz, {new FileInfo(file).Length} bytes");
        }
        finally { UnityEngine.Object.Destroy(texture); }
    }
#endif

    [UnityTearDown]
    public IEnumerator Disconnect()
    {
        var nm=InstanceFinder.NetworkManager;
        if(nm) {nm.ClientManager.StopConnection();nm.ServerManager.StopConnection(true);}
        yield return null;
    }
}
