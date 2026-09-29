using System;
using UnityEngine;

[Serializable]
public class FxEntry
{
    public FxEvent evt;
    [Tooltip("One is picked at random per play.")]
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Tooltip("Self-destroying particle prefab. Optional.")]
    public GameObject vfx;
}

/// <summary>Sound and VFX per gameplay event. Wired by the setup menu; tweak freely in the inspector.</summary>
[CreateAssetMenu(menuName = "ProjectF/Fx Library")]
public class FxLibrary : ScriptableObject
{
    public FxEntry[] entries;
    public AudioClip bgm;
    [Range(0f, 1f)] public float bgmVolume = 0.2f;
    [Tooltip("Ground decal material for boss attack telegraphs.")]
    public Material telegraph;
    [Tooltip("Line material for rifle tracers.")]
    public Material tracer;
}
