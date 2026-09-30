using System.Collections.Generic;
using UnityEngine;

public enum FxEvent { SwingLight, SwingHeavy, HitLight, HitHeavy, Dash, PerfectDodge, Hurt, Telegraph, Slam, Stomp, PartBreak, MobDeath, LevelUp, Roar, Counter, Frenzy, Shot,
    ShotHeavy, ShotTail, ShotBuck, ShotMark, ShotHuge, Aim, Equip, ReloadOut, ReloadIn, ReloadCharge, Explosion, StormHit }

/// <summary>
/// Scene-level presentation: plays an event's sound and VFX locally. Gameplay code calls
/// <see cref="Play"/> and never depends on it existing (tests or scenes without it just stay silent).
/// </summary>
public class Fx : MonoBehaviour
{
    [SerializeField] FxLibrary library;

    static Fx _instance;
    readonly Dictionary<FxEvent, FxEntry> _entries = new();
    AudioSource _sfx;

    public static Material TelegraphMaterial => _instance ? _instance.library.telegraph : null;
    public static Material TracerMaterial => _instance ? _instance.library.tracer : null;

    void Awake()
    {
        _instance = this;
        foreach (var e in library.entries) _entries[e.evt] = e;

        // ponytail: every sound is 2D; add spatial sources if 3-player fights need positional audio.
        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        var bgm = gameObject.AddComponent<AudioSource>();
        bgm.clip = library.bgm;
        bgm.loop = true;
        bgm.volume = library.bgmVolume;
        bgm.Play();
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <param name="scale">Multiplies the VFX prefab's scale (e.g. telegraph radius).</param>
    /// <param name="volume">Multiplies the entry volume (e.g. teammates' shots play quieter).</param>
    public static void Play(FxEvent evt, Vector3 position, Quaternion? rotation = null, float scale = 1f, float volume = 1f)
    {
        if (!_instance || !_instance._entries.TryGetValue(evt, out var e)) return;
        if (e.clips != null && e.clips.Length > 0)
            _instance._sfx.PlayOneShot(e.clips[Random.Range(0, e.clips.Length)], e.volume * volume);
        if (e.vfx)
        {
            var go = Instantiate(e.vfx, position, rotation ?? Quaternion.identity);
            go.transform.localScale *= scale;
        }
    }
}
