using System.Collections.Generic;
using UnityEngine;

public enum FxEvent { SwingLight, SwingHeavy, HitLight, HitHeavy, Dash, PerfectDodge, Hurt, Telegraph, Slam, Stomp, PartBreak, MobDeath, LevelUp, Roar, Counter, Frenzy, Shot,
    ShotHeavy, ShotTail, ShotBuck, ShotMark, ShotHuge, Aim, Equip, ReloadOut, ReloadIn, ReloadCharge, Explosion, StormHit,
    OwlBolt, OwlVolley, OwlNock, OwlWard, WolfClaw, FoxBlade, WolfDash, FoxDash, WardenWarn, WardenImpact, WardenExpose }

/// <summary>
/// Scene-level presentation: plays an event's sound and VFX locally. Gameplay code calls
/// <see cref="Play"/> and never depends on it existing (tests or scenes without it just stay silent).
/// </summary>
public class Fx : MonoBehaviour
{
    [SerializeField] FxLibrary library;

    static Fx _instance;
    readonly Dictionary<FxEvent, FxEntry> _entries = new();
    AudioSource _sfx, _bgm;
    readonly AudioSource[] _spatial = new AudioSource[12];
    int _nextSource;
    GuardianSoundscape _arenaAudio;

    public static Material TelegraphMaterial => _instance ? _instance.library.telegraph : null;
    public static Material TracerMaterial => _instance ? _instance.library.tracer : null;
    internal static FxLibrary ActiveLibrary => _instance ? _instance.library : null;

    void Awake()
    {
        _instance = this;
        foreach (var e in library.entries) _entries[e.evt] = e;

        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _arenaAudio = GetComponent<GuardianSoundscape>();
        if (_arenaAudio)
        {
            for (int i = 0; i < _spatial.Length; i++)
            {
                var emitter = new GameObject("Combat audio " + i);
                emitter.transform.SetParent(transform, false);
                var source = emitter.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 3.5f;
                source.maxDistance = 35;
                _spatial[i] = source;
            }
        }
        _bgm = gameObject.AddComponent<AudioSource>();
        _bgm.clip = library.bgm;
        _bgm.loop = true;
        _bgm.volume = _arenaAudio ? 0 : library.bgmVolume;
        if (_bgm.clip) _bgm.Play();
    }

    void Update()
    {
        if (!_arenaAudio) return;
        bool fighting = GuardianMatch.Instance && GuardianMatch.Instance.Active;
        float target = fighting ? library.bgmVolume * GuardianSoundscape.MusicGain * GuardianSoundscape.BedGain : 0;
        _bgm.volume = Mathf.MoveTowards(_bgm.volume, target, Time.unscaledDeltaTime * .25f);
    }

    void PlayClip(AudioClip clip, float gain, Vector3 at)
    {
        if (!_arenaAudio) { _sfx.PlayOneShot(clip, gain); return; }
        gain *= GuardianSoundscape.EffectsGain;
        if (gain <= 0) return;
        var local = PlayerHealth.Local;
        float sqrDistance = local ? (local.transform.position - at).sqrMagnitude : 0f;
        if (sqrDistance < 12f) { _sfx.PlayOneShot(clip, gain); return; }
        if (sqrDistance > 40f * 40f) return;
        for (int i = 0; i < _spatial.Length; i++)
        {
            var source = _spatial[_nextSource];
            _nextSource = (_nextSource + 1) % _spatial.Length;
            if (source.isPlaying) continue;
            source.transform.position = at;
            source.clip = clip;
            source.volume = gain;
            source.Play();
            break;
        }
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <param name="scale">Multiplies the VFX prefab's scale (e.g. telegraph radius).</param>
    /// <param name="volume">Multiplies the entry volume (e.g. teammates' shots play quieter).</param>
    public static void Play(FxEvent evt, Vector3 position, Quaternion? rotation = null, float scale = 1f, float volume = 1f, FxEvent? sound = null)
    {
        if (!_instance || !_instance._entries.TryGetValue(evt, out var e)) return;
        var audio = sound.HasValue && _instance._entries.TryGetValue(sound.Value, out var replacement) ? replacement : e;
        if (audio.clips != null && audio.clips.Length > 0)
            _instance.PlayClip(audio.clips[Random.Range(0, audio.clips.Length)], audio.volume * volume, position);
        if (e.vfx)
        {
            var go = Instantiate(e.vfx, position, rotation ?? Quaternion.identity);
            go.transform.localScale *= scale;
        }
    }
}
