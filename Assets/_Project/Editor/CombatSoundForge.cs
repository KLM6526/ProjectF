using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CombatSoundForge
{
    const string AudioRoot="Assets/_Project/Art/Audio";
    const string Clips=AudioRoot+"/Combat/";

    [MenuItem("ProjectF/Art/Bake Combat Sounds")]
    public static void Bake()
    {
        string root=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        var start=new ProcessStartInfo
        {
            FileName=Environment.GetEnvironmentVariable("PROJECTF_AUDIO_PYTHON") ?? "python",
            Arguments="-u \""+Path.Combine(root,AudioRoot,"Source~","combat_sound.py")+"\"",
            WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true
        };
        using (var run=Process.Start(start))
        {
            if(run==null) throw new InvalidOperationException("Cannot start combat sound renderer.");
            run.WaitForExit();
            if(run.ExitCode!=0)throw new InvalidOperationException("Combat sound renderer exited with "+run.ExitCode);
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(var evt in CombatSoundSet.Events)
        for(int i=0;i<CombatSoundSet.Variants;i++)
        {
            string path=Clips+CombatSoundSet.ClipName(evt,i)+".wav";
            var importer=AssetImporter.GetAtPath(path) as AudioImporter;
            if(!importer)throw new FileNotFoundException("Missing combat audio importer",path);
            var settings=importer.defaultSampleSettings;
            if(settings.compressionFormat==AudioCompressionFormat.PCM &&
               settings.loadType==AudioClipLoadType.DecompressOnLoad &&
               settings.sampleRateSetting==AudioSampleRateSetting.PreserveSampleRate &&
               settings.preloadAudioData && !importer.loadInBackground)continue;
            settings.compressionFormat=AudioCompressionFormat.PCM;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData=true;
            importer.defaultSampleSettings=settings;
            importer.loadInBackground=false;
            importer.SaveAndReimport();
        }
        string[] libraries=AssetDatabase.FindAssets("t:FxLibrary",new[]{"Assets/_Project"});
        if(libraries.Length==0) throw new InvalidOperationException("No scene FX libraries found.");
        foreach(var guid in libraries)
        {
            var library=AssetDatabase.LoadAssetAtPath<FxLibrary>(AssetDatabase.GUIDToAssetPath(guid));
            Bind(library);
            CombatSoundSet.Validate(library);
        }
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("[CombatSoundForge] Baked 22 mono combat sounds at 48000 Hz.");
    }

    public static void Bind(FxLibrary library)
    {
        var entries=new List<FxEntry>(library.entries ?? Array.Empty<FxEntry>());
        foreach(var evt in CombatSoundSet.Events)
        {
            var entry=entries.FirstOrDefault(e=>e.evt==evt);
            if(entry==null)
            {
                entry=new FxEntry{evt=evt,volume=DefaultGain(evt)};
                entries.Add(entry);
            }
            entry.clips=new AudioClip[CombatSoundSet.Variants];
            for(int i=0;i<entry.clips.Length;i++)
            {
                string path=Clips+CombatSoundSet.ClipName(evt,i)+".wav";
                entry.clips[i]=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(!entry.clips[i])throw new FileNotFoundException("Missing authored combat clip.",path);
            }
        }
        library.entries=entries.ToArray();
        EditorUtility.SetDirty(library);
    }

    static float DefaultGain(FxEvent evt)=>evt switch
    {
        FxEvent.OwlNock=>.43f, FxEvent.OwlBolt=>.61f, FxEvent.OwlWard=>.68f,
        FxEvent.FoxBlade=>.62f, FxEvent.FoxDash=>.63f, FxEvent.WolfDash=>.65f,
        FxEvent.WardenWarn=>.93f, FxEvent.WardenImpact=>.93f, FxEvent.WardenExpose=>.91f,
        _=>.76f
    };
}
