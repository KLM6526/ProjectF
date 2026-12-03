using UnityEngine;

[DisallowMultipleComponent]
public sealed class GuardianSoundscape : MonoBehaviour
{
    public AudioClip title, capture, lost, assault, defend, victory, defeat, armorBreak, wind;
    public AudioClip wardenRise, wardenQuake, wardenFall;
    public AudioClip regroup, raidCall;
    const string MusicKey = "ProjectF.Arena.Music", EffectsKey = "ProjectF.Arena.Effects";
    static GuardianSoundscape _scene;
    AudioSource _score, _signal, _raid;
    public static float MusicGain { get; private set; } = 1;
    public static float EffectsGain { get; private set; } = 1;
    readonly int[] _owners = { -1, -1, -1 };
    GuardianRules _rules;
    int _lastAttacker = -1, _lastWinner = -1;
    TempestState _wardenState;
    float _duckUntil;
    public static float BedGain => _scene && Time.unscaledTime < _scene._duckUntil ? .50f : 1f;

    void Awake()
    {
        _scene = this;
        MusicGain = Mathf.Clamp01(PlayerPrefs.GetFloat(ProgressSave.PreferenceKey(MusicKey), 1));
        EffectsGain = Mathf.Clamp01(PlayerPrefs.GetFloat(ProgressSave.PreferenceKey(EffectsKey), 1));
        _signal = gameObject.AddComponent<AudioSource>();
        _signal.playOnAwake = false;
        _signal.priority = 24;
        _score = gameObject.AddComponent<AudioSource>();
        _score.playOnAwake = false;
        _score.loop = true;
        _score.priority = 48;
        _score.clip = title;
        _score.volume = 0;
        if (title) _score.Play();
        _raid = new GameObject("아라크 · 공간 음향").AddComponent<AudioSource>();
        _raid.transform.SetParent(transform, false);
        _raid.playOnAwake = false;
        _raid.priority = 16;
        _raid.spatialBlend = .88f;
        _raid.dopplerLevel = 0;
        _raid.rolloffMode = AudioRolloffMode.Linear;
        _raid.minDistance = 7;
        _raid.maxDistance = 48;
    }

    void OnDestroy() { if (_scene == this) _scene = null; }

    public static void SetGain(bool music, float gain)
    {
        gain = Mathf.Clamp01(gain);
        if (music) MusicGain = gain; else EffectsGain = gain;
        PlayerPrefs.SetFloat(ProgressSave.PreferenceKey(music ? MusicKey : EffectsKey), gain);
        PlayerPrefs.Save();
    }

    public static void WindLift() { if (_scene) _scene.Play(_scene.wind); }
    public static void RallyCalled(bool raid) { if (_scene) _scene.Play(raid ? _scene.raidCall : _scene.regroup); }
    public static void WardenImpact(Vector3 origin)
    {
        if (_scene) _scene.PlayRaid(_scene.wardenQuake, origin);
    }

    void PlayRaid(AudioClip clip, Vector3 origin)
    {
        var player = PlayerHealth.Local;
        if (!player || !player.IsAlive || !clip || EffectsGain <= 0) return;
        float distance = (player.transform.position - origin).magnitude;
        if (distance > _raid.maxDistance) return;
        _raid.transform.position = origin + Vector3.up * 2;
        _raid.PlayOneShot(clip, EffectsGain * Mathf.SmoothStep(.92f, 0, distance / _raid.maxDistance));
        if (distance < 28) _duckUntil = Time.unscaledTime + Mathf.Min(clip.length, 1.4f);
    }

    void Play(AudioClip clip)
    {
        if (clip && EffectsGain > 0) _signal.PlayOneShot(clip, .72f * EffectsGain);
    }

    void Update()
    {
        var match = GuardianMatch.Instance;
        bool inBattle = match && match.Active;
        float volume = (inBattle || FoundryIntro.IsPlaying ? 0 : .34f) * MusicGain;
        _score.volume = Mathf.MoveTowards(_score.volume, volume, Time.unscaledDeltaTime * .3f);
        if (!match) return;

        if (_rules != match.Rules)
        {
            _rules = match.Rules;
            _lastAttacker = _lastWinner = -1;
            _wardenState = TempestState.Dormant;
            for (int i = 0; i < _owners.Length; i++) _owners[i] = -1;
        }
        if (_rules.Winner != _lastWinner && _rules.Finished)
            Play(_rules.Winner == 0 ? victory : defeat);
        _lastWinner = _rules.Winner;
        if (!inBattle) return;
        if (_rules.AttackingTeam >= 0 && _rules.AttackingTeam != _lastAttacker)
            Play(_rules.AttackingTeam == 0 ? assault : defend);
        _lastAttacker = _rules.AttackingTeam;
        for (int i = 0; i < _owners.Length; i++)
        {
            int owner = match.Creatures[i] ? match.Creatures[i].team : -1;
            if (_owners[i] != owner)
            {
                if (owner == 0) Play(capture);
                else if (_owners[i] == 0) Play(lost);
                _owners[i] = owner;
            }
        }
        var warden = TempestWarden.Instance;
        if (!warden || warden.State == _wardenState) return;
        AudioClip raidClip = warden.State switch
        {
            TempestState.Guarded when _wardenState != TempestState.Exposed => wardenRise,
            TempestState.Exposed => armorBreak,
            TempestState.Defeated => wardenFall,
            _ => null,
        };
        PlayRaid(raidClip, warden.transform.position);
        _wardenState = warden.State;
    }
}
