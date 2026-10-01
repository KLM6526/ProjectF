using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

/// <summary>
/// Wave mob. Server runs a straight-line chase AI and picks attacks; like the boss, clients only get
/// "attack here in N seconds" and each judges hits against its own player. Pooled by the RunManager.
/// </summary>
public class Mob : Damageable
{
    [SerializeField] MobTuning tuning;

    /// <summary>Server-side registry for separation and the alive cap.</summary>
    public static readonly List<Mob> Alive = new();

    readonly SyncVar<float> _hp = new();
    readonly List<GameObject> _disks = new(); // client
    int _gen;                                 // client: bump to cancel telegraphs

    Transform _target;                        // server
    float _nextAttack, _nextRetarget, _stunUntil;
    bool _attacking;
    Transform _taunter;                       // server: skill taunts and decoys
    float _tauntUntil, _slowUntil, _slowMult = 1f;
    bool _sleeping;

    public MobTuning Tuning => tuning;
    public float Hp => _hp.Value;
    public override float HpFraction => tuning.maxHp > 0f ? _hp.Value / tuning.maxHp : 1f;

    public override void OnStartServer()
    {
        _hp.Value = tuning.maxHp;
        _attacking = false;
        _target = null;
        _nextAttack = Time.time + Random.Range(0.5f, 1.5f);
        _stunUntil = _tauntUntil = _slowUntil = 0f;
        _taunter = null;
        _sleeping = false;
        Alive.Add(this);
    }

    public override void OnStopServer()
    {
        Alive.Remove(this);
        StopAllCoroutines();
    }

    public override void OnStopClient()
    {
        _gen++;
        Telegraph.Clear(_disks);
    }

    [Server]
    public override void ApplyHit(int index, float damage, NetworkObject attacker = null)
    {
        if (_hp.Value <= 0f || !TryGetHurtbox(index, out var box)) return;
        if (_sleeping)
        {
            _sleeping = false; // sleep breaks on damage (owl dart)
            _stunUntil = Time.time;
        }
        _hp.Value -= damage * box.damageMultiplier * TakenMultiplier;
        if (_hp.Value > 0f) return;

        if (RunManager.Instance) RunManager.Instance.ServerMobKilled(tuning.xp);
        RpcDie(transform.position);
        Despawn(DespawnType.Pool);
    }

    protected override void Update()
    {
        base.Update();
        if (!IsServerInitialized || _attacking || Time.time < _stunUntil) return;

        if (Time.time >= _nextRetarget)
        {
            _nextRetarget = Time.time + 0.5f;
            _target = Taunted ? _taunter : Nearest();
        }
        if (!_target) return;

        Vector3 to = _target.position - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (dist > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 540f * Time.deltaTime);

        if (dist > tuning.attackRange)
        {
            float speed = tuning.moveSpeed * (Time.time < _slowUntil ? _slowMult : 1f);
            Vector3 step = to / dist * speed + Separation() * 2f;
            transform.position += step * Time.deltaTime;
        }
        else if (Time.time >= _nextAttack) StartCoroutine(Attack());
    }

    IEnumerator Attack()
    {
        _attacking = true;
        if (tuning.ranged)
        {
            yield return new WaitForSeconds(tuning.windup);
            if (_target)
            {
                Vector3 origin = transform.position + Vector3.up * 1.4f;
                RpcShoot(origin, _target.position - origin, tuning.projectileSpeed, tuning.damage);
            }
        }
        else
        {
            Vector3 center = transform.position + transform.forward * (tuning.attackRange * 0.6f);
            RpcMelee(center, tuning.attackRadius, tuning.windup, tuning.damage);
            yield return new WaitForSeconds(tuning.windup);
        }
        _nextAttack = Time.time + tuning.cooldown;
        _attacking = false;
    }

    [Server]
    public void Stun(float seconds) => _stunUntil = Mathf.Max(_stunUntil, Time.time + seconds);

    /// <summary>Server: can't act until hit or the time runs out.</summary>
    [Server]
    public void Sleep(float seconds)
    {
        Stun(seconds);
        _sleeping = true;
    }

    /// <summary>Server: move slower for a while. The strongest slow wins.</summary>
    [Server]
    public void Slow(float mult, float seconds)
    {
        _slowMult = Time.time < _slowUntil ? Mathf.Min(_slowMult, mult) : mult;
        _slowUntil = Mathf.Max(_slowUntil, Time.time + seconds);
    }

    /// <summary>Server: chase this transform (a taunting player or a decoy) for a while.</summary>
    [Server]
    public void Taunt(Transform by, float seconds)
    {
        _taunter = by;
        _tauntUntil = Time.time + seconds;
        _target = by;
    }

    /// <summary>Server: shove along the ground (knockback, pulls).</summary>
    [Server]
    public void Push(Vector3 offset)
    {
        offset.y = 0f;
        transform.position += offset;
    }

    bool Taunted => Time.time < _tauntUntil && _taunter && !(_taunter.TryGetComponent<PlayerHealth>(out var p) && !p.IsAlive);

    Transform Nearest()
    {
        Transform best = null;
        float bestSq = float.MaxValue;
        foreach (var p in PlayerHealth.All)
        {
            if (!p.IsAlive) continue;
            float sq = (p.transform.position - transform.position).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = p.transform; }
        }
        return best;
    }

    // ponytail: O(n²) over live mobs, fine at the 60 cap; use a spatial grid if the cap grows.
    Vector3 Separation()
    {
        Vector3 push = Vector3.zero;
        foreach (var m in Alive)
        {
            if (m == this) continue;
            Vector3 d = transform.position - m.transform.position;
            d.y = 0f;
            float sq = d.sqrMagnitude;
            if (sq > 0.0001f && sq < 1.2f) push += d / sq;
        }
        return Vector3.ClampMagnitude(push, 1f);
    }

    [ObserversRpc]
    void RpcMelee(Vector3 center, float radius, float warn, float damage)
    {
        if (!isActiveAndEnabled) return; // died and went back to the pool before this arrived
        int gen = _gen;
        StartCoroutine(Telegraph.Run(center, radius, warn, damage, () => gen != _gen, _disks));
    }

    [ObserversRpc]
    void RpcShoot(Vector3 origin, Vector3 direction, float speed, float damage) =>
        Projectile.Fire(origin, direction, speed, damage);

    [ObserversRpc]
    void RpcDie(Vector3 position) => Fx.Play(FxEvent.MobDeath, position + Vector3.up);
}
