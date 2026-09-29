using System.Collections;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public enum RunPhase : byte { Lobby, Waves, Prep, Boss, Victory, Defeat }

/// <summary>
/// Server-driven run: wave stages, team XP/level, phase. One per session, spawned by <see cref="ServerSpawner"/>.
/// Clients read the synced state (HUD, skills).
/// </summary>
public class RunManager : NetworkBehaviour
{
    public static RunManager Instance { get; private set; }

    [SerializeField] RunTuning tuning;
    [SerializeField] NetworkObject gruntPrefab, shooterPrefab, elitePrefab;

    readonly SyncVar<RunPhase> _phase = new();
    readonly SyncVar<int> _stage = new();
    readonly SyncVar<int> _secondsLeft = new();
    readonly SyncVar<int> _level = new(1);
    readonly SyncVar<int> _xp = new();

    public RunTuning Tuning => tuning;
    public RunPhase Phase => _phase.Value;
    public int Stage => _stage.Value;
    public int SecondsLeft => _secondsLeft.Value;
    public int Level => _level.Value;
    public int Xp => _xp.Value;
    public int XpToNext => Level >= tuning.maxLevel ? 0 : tuning.XpToNext(Level);
    public int PlayerCount => Mathf.Max(1, PlayerHealth.All.Count);

    void Awake()
    {
        _level.OnChange += (prev, next, asServer) =>
        {
            if (asServer || next <= prev) return;
            var me = PlayerHealth.Local;
            if (me) Fx.Play(FxEvent.LevelUp, me.transform.position + Vector3.up);
            Hud.Banner($"LEVEL {next}");
        };
    }

    public override void OnStartNetwork() => Instance = this;

    public override void OnStopNetwork()
    {
        if (Instance == this) Instance = null;
    }

    public override void OnStartServer()
    {
        _level.Value = 1;
        _xp.Value = 0;
        StartCoroutine(Run());
    }

    [Server]
    public void AddXp(int amount)
    {
        if (Level >= tuning.maxLevel) return;
        int xp = _xp.Value + amount, level = Level;
        while (level < tuning.maxLevel && xp >= tuning.XpToNext(level))
        {
            xp -= tuning.XpToNext(level);
            level++;
        }
        _xp.Value = level >= tuning.maxLevel ? 0 : xp;
        _level.Value = level;
    }

    IEnumerator Run()
    {
        _phase.Value = RunPhase.Waves;
        for (int i = 0; i < tuning.stages.Length; i++)
        {
            _stage.Value = i;
            yield return StageLoop(tuning.stages[i]);
        }
        _phase.Value = RunPhase.Boss;
    }

    IEnumerator StageLoop(WaveStage st)
    {
        float start = Time.time, end = start + st.duration, nextSpawn = start;
        int elitesLeft = st.elites;
        while (Time.time < end)
        {
            _secondsLeft.Value = Mathf.CeilToInt(end - Time.time);
            if (Time.time >= nextSpawn)
            {
                nextSpawn += st.spawnInterval;
                float scale = tuning.Scale(tuning.mobCountScale, PlayerCount);
                Spawn(gruntPrefab, Mathf.CeilToInt(st.grunts * scale));
                Spawn(shooterPrefab, Mathf.CeilToInt(st.shooters * scale));
            }
            // Elites spread evenly across the stage.
            if (elitesLeft > 0 && Time.time - start >= st.duration * (st.elites - elitesLeft + 0.5f) / st.elites)
            {
                Spawn(elitePrefab, 1);
                elitesLeft--;
            }
            yield return null;
        }
        _secondsLeft.Value = 0;
    }

    void Spawn(NetworkObject prefab, int count)
    {
        for (int i = 0; i < count && Mob.Alive.Count < tuning.maxAlive; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            var pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * tuning.spawnRadius;
            var nob = NetworkManager.GetPooledInstantiated(prefab, pos, Quaternion.LookRotation(-pos), true);
            ServerManager.Spawn(nob);
        }
    }
}
