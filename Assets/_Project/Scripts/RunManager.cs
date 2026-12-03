using System.Collections;
using System.Linq;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public enum RunPhase : byte { Lobby, Waves, Prep, Boss, Victory, Defeat, TeamBattle }

/// <summary>
/// Server-driven run (design doc 8-1): Lobby → 3 wave stages (augment offer after each) → Prep →
/// Boss (augment offer at phase 2) → Victory/Defeat → results → Lobby. Owns team XP/level, the
/// defeat check, segment-end revives and the meta-currency tally. One per session, spawned by
/// <see cref="ServerSpawner"/>; clients read the synced state (HUD, skills).
/// </summary>
public class RunManager : NetworkBehaviour
{
    public static RunManager Instance { get; private set; }

    [SerializeField] RunTuning tuning;
    [SerializeField] NetworkObject gruntPrefab, shooterPrefab, elitePrefab;
    [Tooltip("Lobby character choices in Roster.Keys order; empty = not built yet.")]
    [SerializeField] NetworkObject[] characterPrefabs;
    [SerializeField] float prepTime = 15f;
    [SerializeField] float resultTime = 8f;

    readonly SyncVar<RunPhase> _phase = new();
    readonly SyncVar<int> _stage = new();
    readonly SyncVar<int> _secondsLeft = new();
    readonly SyncVar<int> _level = new(1);
    readonly SyncVar<int> _xp = new();

    int _kills, _partsBroken; // server, for the currency tally
    Coroutine _run;           // server

    public const int MaxPlayers = 3;

    public RunTuning Tuning => tuning;
    public RunPhase Phase => _phase.Value;
    public int Stage => _stage.Value;
    public int SecondsLeft => _secondsLeft.Value;
    public int Level => _level.Value;
    public int Xp => _xp.Value;
    public int XpToNext => Level >= tuning.maxLevel ? 0 : tuning.XpToNext(Level);
    public int PlayerCount => Mathf.Max(1, PlayerHealth.All.Count);
    public bool InRun => Phase is RunPhase.Waves or RunPhase.Prep or RunPhase.Boss or RunPhase.TeamBattle;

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
        ServerManager.OnRemoteConnectionState += OnRemoteConnection;
        ServerToLobby();
    }

    public override void OnStopServer() => ServerManager.OnRemoteConnectionState -= OnRemoteConnection;

    // Max 3 players, no joining mid-run (design doc 8-9).
    void OnRemoteConnection(NetworkConnection conn, FishNet.Transporting.RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState != FishNet.Transporting.RemoteConnectionState.Started) return;
        if (InRun || ServerManager.Clients.Count > (GuardianMatch.Instance ? 1 : MaxPlayers))
            ServerManager.Kick(conn, FishNet.Managing.Server.KickReason.Unset);
    }

    void Update()
    {
        if (!IsServerInitialized || !InRun || Phase == RunPhase.TeamBattle) return;
        // Defeat: everyone down or dead at once (design doc 8-1), unless a solo self-revive can still save it.
        if (PlayerHealth.All.Count > 0 && PlayerHealth.All.All(p => !p.IsAlive && !p.CanSelfRevive)) ServerEnd(victory: false);
    }

    public int CharacterCount => characterPrefabs.Length;
    public bool HasCharacter(int index) => index >= 0 && index < characterPrefabs.Length && characterPrefabs[index];

    // ---------- lobby ----------

    /// <summary>Any client: swap your character while in the lobby.</summary>
    [ServerRpc(RequireOwnership = false)]
    public void CmdSelectCharacter(byte index, NetworkConnection conn = null)
    {
        if (Phase != RunPhase.Lobby || conn == null || !HasCharacter(index)) return;
        var current = conn.FirstObject;
        if (current && current.PrefabId == characterPrefabs[index].PrefabId) return;
        Vector3 pos = current ? current.transform.position : Vector3.up;
        Quaternion rot = current ? current.transform.rotation : Quaternion.identity;
        if (current) ServerManager.Despawn(current);
        ServerManager.Spawn(Instantiate(characterPrefabs[index], pos, rot), conn);
    }

    /// <summary>Host only: start the run from the lobby.</summary>
    [ServerRpc(RequireOwnership = false)]
    public void CmdRequestStart(NetworkConnection conn = null)
    {
        if (conn != null && conn.IsHost) ServerStartRun();
    }

    // ---------- flow ----------

    /// <summary>Server: start a run from the lobby (host's Start button, tests).</summary>
    [Server]
    public void ServerStartRun()
    {
        if (Phase != RunPhase.Lobby) return;
        if (GuardianMatch.Instance)
        {
            _phase.Value = RunPhase.TeamBattle;
            _level.Value = tuning.maxLevel;
            GuardianMatch.Instance.Begin();
            return;
        }
        _run = StartCoroutine(Run());
    }

    /// <summary>Server, QA only: end the run now and go back to the lobby.</summary>
    [Server]
    public void ServerDebugToLobby() => ServerToLobby();

    /// <summary>Server, QA only: skip the waves and open the boss fight at the given team level.</summary>
    [Server]
    public void ServerDebugBossRush(int level)
    {
        if (_run != null) StopCoroutine(_run);
        foreach (var mob in Mob.Alive.ToArray()) mob.Despawn(DespawnType.Pool);
        while (Level < level && Level < tuning.maxLevel) AddXp(XpToNext);
        _run = StartCoroutine(BossOnly());
    }

    IEnumerator BossOnly()
    {
        _phase.Value = RunPhase.Prep;
        yield return new WaitForSeconds(3f);
        _phase.Value = RunPhase.Boss;
        var boss = FindAnyObjectByType<Boss>();
        if (boss) boss.ServerAwaken(tuning.Scale(tuning.bossHpScale, PlayerCount));
    }

    IEnumerator Run()
    {
        _kills = _partsBroken = 0;
        _phase.Value = RunPhase.Waves;
        for (int i = 0; i < tuning.stages.Length; i++)
        {
            _stage.Value = i;
            yield return StageLoop(tuning.stages[i]);
            RpcBanner($"WAVE {i + 1} CLEAR");
            HealAlive(0.25f);
            OfferAugments();
        }

        _phase.Value = RunPhase.Prep;
        ReviveDead();
        HealAlive(1f);
        for (float end = Time.time + prepTime; Time.time < end;)
        {
            _secondsLeft.Value = Mathf.CeilToInt(end - Time.time);
            yield return null;
        }

        _phase.Value = RunPhase.Boss;
        ReviveDead();
        var boss = FindAnyObjectByType<Boss>();
        if (boss) boss.ServerAwaken(tuning.Scale(tuning.bossHpScale, PlayerCount));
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
                Spawn(gruntPrefab, Mathf.CeilToInt(st.grunts * scale), Vector3.zero, tuning.spawnRadius);
                Spawn(shooterPrefab, Mathf.CeilToInt(st.shooters * scale), Vector3.zero, tuning.spawnRadius);
            }
            // Elites spread evenly across the stage.
            if (elitesLeft > 0 && Time.time - start >= st.duration * (st.elites - elitesLeft + 0.5f) / st.elites)
            {
                Spawn(elitePrefab, 1, Vector3.zero, tuning.spawnRadius);
                elitesLeft--;
            }
            yield return null;
        }
        _secondsLeft.Value = 0;
    }

    [Server]
    public void ServerBossDefeated() => ServerEnd(victory: true);

    [Server]
    public void ServerBossPhase2(int xp)
    {
        AddXp(xp);
        OfferAugments();
    }

    [Server]
    public void ServerPartBroken(int xp)
    {
        _partsBroken++;
        AddXp(xp);
    }

    [Server]
    public void ServerMobKilled(int xp)
    {
        _kills++;
        AddXp(xp);
    }

    [Server]
    void ServerEnd(bool victory)
    {
        if (!InRun) return;
        if (_run != null) StopCoroutine(_run);
        _phase.Value = victory ? RunPhase.Victory : RunPhase.Defeat;
        int crystals = _kills / 10 + _partsBroken * 10 + (victory ? 100 : 0);
        if (!victory) crystals /= 2;
        RpcResult(victory, crystals);
        StartCoroutine(ReturnToLobby());
    }

    IEnumerator ReturnToLobby()
    {
        yield return new WaitForSeconds(resultTime);
        ServerToLobby();
    }

    /// <summary>Server: clear the arena and reset every run-scoped state.</summary>
    [Server]
    void ServerToLobby()
    {
        if (GuardianMatch.Instance) GuardianMatch.Instance.Clear();
        StopAllCoroutines();
        _run = null;
        foreach (var mob in Mob.Alive.ToArray()) mob.Despawn(DespawnType.Pool);
        var boss = FindAnyObjectByType<Boss>();
        if (boss) boss.ServerReset();
        _level.Value = 1;
        _xp.Value = 0;
        _stage.Value = 0;
        _secondsLeft.Value = 0;
        _phase.Value = RunPhase.Lobby;
        foreach (var p in PlayerHealth.All) ResetPlayer(p);
    }

    static void ResetPlayer(PlayerHealth p)
    {
        if (p.TryGetComponent<PlayerSkills>(out var skills)) skills.ServerResetRun();
        if (p.TryGetComponent<PlayerAugments>(out var aug)) aug.ServerResetRun();
        if (p.TryGetComponent<PlayerBuffs>(out var buffs)) buffs.ServerClear();
        p.ServerRevive(1f);
        p.ServerReturnToSpawn();
    }

    [Server]
    public void ServerTeamResult(bool victory)
    {
        if (Phase == RunPhase.TeamBattle) _phase.Value = victory ? RunPhase.Victory : RunPhase.Defeat;
    }

    // ---------- helpers ----------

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

    void OfferAugments()
    {
        foreach (var p in PlayerHealth.All)
            if (p.TryGetComponent<PlayerAugments>(out var aug)) aug.ServerOffer();
    }

    /// <summary>Stage clears heal a quarter, the prep before the boss tops everyone up (QA: no other sustain).</summary>
    void HealAlive(float fraction)
    {
        foreach (var p in PlayerHealth.All) p.ServerHeal(p.MaxHp * fraction);
    }

    void ReviveDead()
    {
        foreach (var p in PlayerHealth.All)
            if (p.State == LifeState.Dead) p.ServerRevive(0.5f);
    }

    [Server]
    public void ServerSpawnGruntsNear(Vector3 center, int count, float radius) =>
        Spawn(gruntPrefab, Mathf.CeilToInt(count * tuning.Scale(tuning.mobCountScale, PlayerCount)), center, radius);

    void Spawn(NetworkObject prefab, int count, Vector3 center, float radius)
    {
        for (int i = 0; i < count && Mob.Alive.Count < tuning.maxAlive; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            var pos = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            var nob = NetworkManager.GetPooledInstantiated(prefab, pos, Quaternion.LookRotation(center - pos), true);
            ServerManager.Spawn(nob);
        }
    }

    [ObserversRpc]
    void RpcBanner(string text) => Hud.Banner(text);

    [ObserversRpc]
    void RpcResult(bool victory, int crystals)
    {
        int total = ProgressSave.AddCrystals(crystals);
        Hud.Banner(victory ? "VICTORY" : "DEFEAT");
        Hud.Result(victory, crystals, total);
    }
}
