using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

/// <summary>
/// The guardian (design doc 8-5). Dormant and invulnerable behind a barrier during the waves; the
/// RunManager awakens it. Server owns HP, part HP, aggro and patterns; clients only get "pattern at X
/// in N seconds" and each client judges the hit against its own player. Phase 2 below half HP adds the
/// sweep ring and periodic summons. Death ends the run (RunManager.ServerBossDefeated).
/// </summary>
public class Boss : Damageable
{
    [SerializeField] BossTuning tuning;

    readonly SyncVar<float> _hp = new();
    readonly SyncVar<float> _maxHp = new();
    readonly SyncVar<bool> _awake = new();
    readonly SyncVar<bool> _phase2 = new();
    readonly SyncList<float> _partHp = new();
    readonly SyncVar<float> _stagger = new(); // 0..1 of the gauge

    BossPart[] _parts;
    Coroutine _ai, _summons;   // server
    Transform _faceTarget;     // server
    readonly List<(float time, NetworkObject attacker, float damage)> _recent = new(); // server, aggro
    NetworkObject _tauntBy;    // server: tank taunt
    float _tauntUntil, _slowUntil, _slowMult = 1f, _warnUntil, _warnExtra;
    readonly Dictionary<NetworkObject, float> _ignoreUntil = new(); // server: decoys
    int _telegraphGen;         // client: bump to cancel in-flight telegraphs
    readonly List<GameObject> _disks = new(); // client: live telegraph visuals
    GameObject _barrier;       // client

    public float Hp => _hp.Value;
    public override float HpFraction => MaxHp > 0f ? _hp.Value / MaxHp : 1f;
    public float MaxHp => _maxHp.Value > 0f ? _maxHp.Value : tuning.maxHp;
    public bool IsAwake => _awake.Value;
    public override bool CanBeHit => _awake.Value;
    public bool InPhase2 => _phase2.Value;
    public BossTuning Tuning => tuning;
    /// <summary>Stagger gauge, 0..1 (HUD).</summary>
    public float StaggerFraction => _stagger.Value;

    protected override void Awake()
    {
        base.Awake();
        _parts = Hurtboxes.Cast<BossPart>().ToArray(); // every boss hurtbox is a part; indices match
        _partHp.OnChange += (op, index, oldHp, newHp, asServer) =>
        {
            if (index < 0 || index >= _parts.Length || _parts[index].breakHp <= 0f) return;
            var part = _parts[index];
            // Client-side pass only, so a host doesn't play it twice.
            if (!asServer && !part.IsBroken && newHp <= 0f)
                Fx.Play(FxEvent.PartBreak, part.transform.position);
            part.SetBroken(newHp <= 0f);
        };
        _awake.OnChange += (prev, next, asServer) =>
        {
            if (asServer) return;
            if (!next && !_barrier) _barrier = Telegraph.Marker(transform.position, tuning.slamRadius, new Color(0.3f, 0.8f, 1f, 0.5f));
            if (next && _barrier) Destroy(_barrier);
        };
    }

    public override void OnStartServer() => ServerReset();

    public override void OnStartClient()
    {
        if (!_awake.Value && !_barrier) _barrier = Telegraph.Marker(transform.position, tuning.slamRadius, new Color(0.3f, 0.8f, 1f, 0.5f));
    }

    // In host mode this also kills the client-side telegraph coroutines, so clear their visuals too.
    public override void OnStopServer()
    {
        StopAllCoroutines();
        ClearTelegraphs();
    }

    public override void OnStopClient()
    {
        ClearTelegraphs();
        if (_barrier) Destroy(_barrier);
    }

    void ClearTelegraphs()
    {
        _telegraphGen++;
        Telegraph.Clear(_disks);
    }

    /// <summary>Server: back to dormant with full HP and intact parts (new run).</summary>
    [Server]
    public void ServerReset()
    {
        StopAllCoroutines();
        _ai = _summons = null;
        _awake.Value = false;
        _phase2.Value = false;
        _maxHp.Value = tuning.maxHp;
        _hp.Value = tuning.maxHp;
        _partHp.Clear();
        foreach (var p in _parts) _partHp.Add(p.breakHp);
        _recent.Clear();
        _stagger.Value = 0f;
        _tauntBy = null;
        _tauntUntil = _slowUntil = _warnUntil = 0f;
        _ignoreUntil.Clear();
        transform.rotation = Quaternion.identity;
    }

    /// <summary>Server: wake up for the raid, HP scaled to the player count (design doc 8-7).</summary>
    [Server]
    public void ServerAwaken(float hpScale)
    {
        _maxHp.Value = tuning.maxHp * hpScale;
        _hp.Value = _maxHp.Value;
        _awake.Value = true;
        RpcBanner("GUARDIAN AWAKENS");
        _ai = StartCoroutine(AiLoop(1.5f));
    }

    [Server]
    public override void ApplyHit(int partIndex, float damage, NetworkObject attacker = null)
    {
        if (!_awake.Value || _hp.Value <= 0f || partIndex < 0 || partIndex >= _parts.Length) return;
        var part = _parts[partIndex];
        if (part.IsBroken) return;

        float dealt = damage * part.damageMultiplier * TakenMultiplier;
        _hp.Value = Mathf.Max(0f, _hp.Value - dealt);
        if (attacker) _recent.Add((Time.time, attacker, dealt));

        if (_hp.Value <= 0f)
        {
            Interrupt("DEFEATED");
            if (_summons != null) StopCoroutine(_summons);
            if (RunManager.Instance) RunManager.Instance.ServerBossDefeated();
            return;
        }

        if (!_phase2.Value && _hp.Value <= _maxHp.Value * tuning.phase2Threshold)
        {
            _phase2.Value = true;
            Interrupt("PHASE 2");
            _ai = StartCoroutine(AiLoop(2f));
            _summons = StartCoroutine(Summons());
            if (RunManager.Instance) RunManager.Instance.ServerBossPhase2(tuning.phase2Xp);
            return;
        }

        if (part.breakHp > 0f)
        {
            _partHp[partIndex] -= damage;
            if (_partHp[partIndex] <= 0f)
            {
                Interrupt("STAGGER");
                _ai = StartCoroutine(AiLoop(tuning.staggerTime));
                if (RunManager.Instance) RunManager.Instance.ServerPartBroken(tuning.partBreakXp);
            }
        }
    }

    [Server]
    void Interrupt(string banner)
    {
        if (_ai != null) StopCoroutine(_ai);
        _ai = null;
        RpcInterrupt(banner);
    }

    /// <summary>Server: fill the stagger gauge; full = groggy (patterns stop, takes extra damage).</summary>
    [Server]
    public void ServerAddStagger(float amount)
    {
        if (!_awake.Value || _hp.Value <= 0f || amount <= 0f) return;
        _stagger.Value = Mathf.Min(1f, _stagger.Value + amount / tuning.staggerMax);
        if (_stagger.Value < 1f) return;
        _stagger.Value = 0f;
        Interrupt("GROGGY");
        MarkVulnerable(1f + tuning.groggyBonus, tuning.groggyTime);
        _ai = StartCoroutine(AiLoop(tuning.groggyTime));
    }

    /// <summary>Server: target this player for the next patterns (tank taunt).</summary>
    [Server]
    public void ServerTaunt(NetworkObject by, float seconds)
    {
        _tauntBy = by;
        _tauntUntil = Time.time + seconds;
        if (by) _faceTarget = by.transform;
    }

    /// <summary>Server: don't pick this player while others are available (decoys).</summary>
    [Server]
    public void ServerIgnore(NetworkObject who, float seconds) => _ignoreUntil[who] = Time.time + seconds;

    /// <summary>Server: longer pauses between patterns (mult above 1) for a while.</summary>
    [Server]
    public void ServerSlow(float mult, float seconds)
    {
        _slowMult = Time.time < _slowUntil ? Mathf.Max(_slowMult, mult) : mult;
        _slowUntil = Mathf.Max(_slowUntil, Time.time + seconds);
    }

    /// <summary>Server: telegraphs warn this much longer for a while (owl foresight).</summary>
    [Server]
    public void ServerExtendWarnings(float extra, float seconds)
    {
        _warnExtra = extra;
        _warnUntil = Time.time + seconds;
    }

    float Warn(float warn) => warn + (Time.time < _warnUntil ? _warnExtra : 0f);

    /// <summary>Taunt first; else weighted by damage dealt in the aggro window, plus a floor so nobody is ignored.</summary>
    PlayerHealth PickTarget(List<PlayerHealth> alive)
    {
        if (Time.time < _tauntUntil && _tauntBy && _tauntBy.TryGetComponent<PlayerHealth>(out var taunter) && taunter.IsAlive)
            return taunter;
        var picks = alive.Where(p => !(_ignoreUntil.TryGetValue(p.NetworkObject, out float until) && Time.time < until)).ToList();
        if (picks.Count > 0) alive = picks;
        _recent.RemoveAll(r => Time.time - r.time > tuning.aggroWindow || r.attacker == null);
        float Weight(PlayerHealth p) => 20f + _recent.Where(r => r.attacker == p.NetworkObject).Sum(r => r.damage);
        float total = alive.Sum(Weight), roll = Random.value * total;
        foreach (var p in alive)
        {
            roll -= Weight(p);
            if (roll <= 0f) return p;
        }
        return alive[alive.Count - 1];
    }

    IEnumerator AiLoop(float delay)
    {
        yield return new WaitForSeconds(delay);
        while (true)
        {
            var alive = PlayerHealth.All.Where(p => p.IsAlive).ToList();
            var target = alive.Count > 0 ? PickTarget(alive) : null;
            _faceTarget = target ? target.transform : null;
            yield return new WaitForSeconds(tuning.idleTime * (_phase2.Value ? tuning.phase2IdleMult : 1f) *
                                            (Time.time < _slowUntil ? _slowMult : 1f));

            float roll = Random.value;
            if (_phase2.Value && roll < 0.3f)
            {
                RpcTelegraph(transform.position, tuning.sweepRadius, Warn(tuning.sweepWarn), tuning.sweepDamage, 2);
                yield return new WaitForSeconds(Warn(tuning.sweepWarn) + 0.5f);
            }
            else if (!target || roll < 0.6f)
            {
                RpcTelegraph(transform.position, tuning.slamRadius, Warn(tuning.slamWarn), tuning.slamDamage, 0);
                yield return new WaitForSeconds(Warn(tuning.slamWarn) + 0.5f);
            }
            else
            {
                for (int i = 0; i < tuning.stompCount; i++)
                {
                    if (!target || !target.IsAlive) break; // target went down or left mid-pattern
                    RpcTelegraph(target.transform.position, tuning.stompRadius, Warn(tuning.stompWarn), tuning.stompDamage, 1);
                    yield return new WaitForSeconds(tuning.stompInterval);
                }
                yield return new WaitForSeconds(Warn(tuning.stompWarn));
            }
        }
    }

    // Phase 2: grunts crawl out around the boss (also the late-game XP source, design doc 8-5).
    IEnumerator Summons()
    {
        while (true)
        {
            yield return new WaitForSeconds(tuning.summonInterval);
            if (RunManager.Instance) RunManager.Instance.ServerSpawnGruntsNear(transform.position, tuning.summonCount, tuning.sweepRadius);
        }
    }

    protected override void Update()
    {
        base.Update();
        if (!IsServerInitialized || _faceTarget == null || _ai == null) return;
        Vector3 dir = Vector3.ProjectOnPlane(_faceTarget.position - transform.position, Vector3.up);
        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), tuning.turnSpeed * Time.deltaTime);
    }

    /// <param name="kind">0 slam, 1 stomp, 2 sweep ring.</param>
    [ObserversRpc]
    void RpcTelegraph(Vector3 center, float radius, float warn, float damage, byte kind)
    {
        int gen = _telegraphGen;
        StartCoroutine(Telegraph.Run(center, radius, warn, damage, () => gen != _telegraphGen, _disks,
            FxEvent.Telegraph, kind == 1 ? FxEvent.Stomp : FxEvent.Slam,
            kind == 2 ? tuning.sweepSafeRadius : 0f));
    }

    [ObserversRpc]
    void RpcInterrupt(string banner)
    {
        _telegraphGen++;
        Hud.Banner(banner);
    }

    [ObserversRpc]
    void RpcBanner(string banner) => Hud.Banner(banner);
}
