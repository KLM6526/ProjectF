using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class CombatSoundSet
{
    public static readonly FxEvent[] Events =
    {
        FxEvent.OwlBolt, FxEvent.OwlVolley, FxEvent.OwlNock, FxEvent.OwlWard,
        FxEvent.WolfClaw, FxEvent.FoxBlade, FxEvent.WolfDash, FxEvent.FoxDash,
        FxEvent.WardenWarn, FxEvent.WardenImpact, FxEvent.WardenExpose
    };

    public const int Variants = 2;
    public static string ClipName(FxEvent evt, int index) => $"SFX_{evt}_{index+1:00}";

    internal static IEnumerator ValidateInPlayer()
    {
        float deadline = Time.realtimeSinceStartup + 20f;
        while (!Fx.ActiveLibrary && Time.realtimeSinceStartup < deadline) yield return null;
        try
        {
            int clips = Validate(Fx.ActiveLibrary);
            Debug.Log($"[SOUND QA] events={Events.Length} clips={clips} decoded={clips} sampleRate=48000 library={Fx.ActiveLibrary.name}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SOUND QA] FAILED {ex.Message}");
            Application.Quit(5);
        }
    }

    public static int Validate(FxLibrary library)
    {
        if (!library || library.entries == null) throw new InvalidOperationException("The loaded scene has no FX library.");
        var unique = new HashSet<AudioClip>();
        foreach (var evt in Events)
        {
            var entry = Array.Find(library.entries, e => e != null && e.evt == evt);
            if (entry?.clips == null || entry.clips.Length != Variants || entry.volume <= 0f)
                throw new InvalidOperationException($"Missing variations or gain for {evt}.");
            for (int i=0; i<Variants; i++)
            {
                var clip=entry.clips[i];
                string expected=ClipName(evt,i);
                if (!clip || clip.name!=expected || !unique.Add(clip))
                    throw new InvalidOperationException($"Invalid binding for {expected}.");
                if (clip.frequency!=48000 || clip.channels!=1 || clip.samples<4800 || clip.samples>144000)
                    throw new InvalidOperationException($"Invalid format for {expected}.");
                if (clip.loadState!=AudioDataLoadState.Loaded && !clip.LoadAudioData())
                    throw new InvalidOperationException($"Cannot load {expected}.");
                var samples=new float[clip.samples];
                if (!clip.GetData(samples,0)) throw new InvalidOperationException($"Cannot decode {expected}.");
                float peak=0;
                double squares=0,tail=0;
                for (int n=0;n<samples.Length;n++)
                {
                    float value=samples[n];
                    peak=Mathf.Max(peak,Mathf.Abs(value));
                    squares+=value*value;
                    if(n>=samples.Length-960)tail+=value*value;
                }
                if(!(peak>.59f && peak<.72f && squares/samples.Length>.00023 && tail/960<.000014))
                    throw new InvalidOperationException($"Decoded samples fail headroom, energy or tail checks in {expected}.");
            }
        }
        return unique.Count;
    }
}
