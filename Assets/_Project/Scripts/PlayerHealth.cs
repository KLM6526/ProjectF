using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public enum LifeState : byte { Alive, Downed, Dead }

/// <summary>
/// HP, shield and the down/revive cycle (design doc 8-6) live on the server. Whether an attack connects
/// is decided by the victim's client (dodged on your screen = dodged), which then reports the damage.
/// Downed: crawl for bleedTime; an ally holding Interact within reviveRange for reviveTime brings you
/// back at reviveHpFraction. Solo players get one self-revive per run. Bleeding out = dead until the
/// current run segment ends (RunManager calls <see cref="ServerRevive"/>).
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public class PlayerHealth : NetworkBehaviour
{
    public static PlayerHealth Local { get; private set; }
    /// <summary>Every spawned player on this peer (server and clients).</summary>
    public static readonly List<PlayerHealth> All = new();
    /// <summary>Server: a shield on this player was broken by damage (reflect bubbles, feather storm).</summary>
    public static event System.Action<PlayerHealth> ServerShieldBroken;
    /// <summary>Server: HP damage this player just took, after buffs and shields (lion's oath).</summary>
    public static event System.Action<PlayerHealth, float> ServerDamaged;

    [SerializeField] float maxHp = 150f;
    [SerializeField] float bleedTime = 15f;
    [SerializeField] float reviveTime = 3f;
    [SerializeField] float reviveRange = 2f;
    [SerializeField] float reviveHpFraction = 0.3f;
    [SerializeField] int soloSelfRevives = 1;

    // Healer passive (character design doc, section 2): revive twice as fast, up at half HP.
    const float HealerReviveSpeed = 2f, HealerReviveHp = 0.5f;

    readonly SyncVar<float> _hp = new();
    readonly SyncVar<float> _shield = new();
    readonly SyncVar<LifeState> _state = new();
    readonly SyncVar<float> _reviveProgress = new();
    readonly SyncVar<float> _bleedLeft = new();

    PlayerMotor _motor;
    CharacterKit _kit;
    PlayerBuffs _buffs;
    CinemachineImpulseSource _impulse;
    InputAction _interact;
    float _shieldUntil, _bleedEnd, _lastReviveTick; // server
    int _selfRevivesLeft;                            // server
    float _reviveSendAt;                             // owner
    Vector3 _spawnPoint;                             // owner

    public float Hp => _hp.Value;
    public float MaxHp => maxHp * MaxHpMult * (GuardianMatch.Instance ? GuardianMatch.Instance.heroHealthMultiplier : 1f);
    public float Shield => _shield.Value;
    public LifeState State => _state.Value;
    public bool IsAlive => _state.Value == LifeState.Alive;
    public bool LastDeathWasNeutral { get; private set; }
    public float ReviveProgress => _reviveProgress.Value;
    public float BleedLeft => _bleedLeft.Value;
    /// <summary>Server: a downed solo player who still has a self-revive can get up on their own.</summary>
    public bool CanSelfRevive => State == LifeState.Downed && All.Count == 1 && _selfRevivesLeft > 0;
    /// <summary>Server-side augment multiplier on max HP.</summary>
    public float MaxHpMult { get; set; } = 1f;

    void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _kit = GetComponent<CharacterKit>();
        _buffs = GetComponent<PlayerBuffs>();
        _impulse = GetComponent<CinemachineImpulseSource>();
        _state.OnChange += OnStateChanged;
    }

    void OnStateChanged(LifeState prev, LifeState next, bool asServer)
    {
        if (asServer) return;
        // Downed crawls, dead can't act; the motor is only simulated by the owner anyway.
        _motor.Crawling = next != LifeState.Alive;
        _motor.Locked = next == LifeState.Dead;
        if (IsOwner && next == LifeState.Downed) Hud.Banner("DOWNED");
        if (IsOwner && next == LifeState.Alive && prev != LifeState.Alive) Hud.Banner("REVIVED");
    }

    public override void OnStartNetwork() => All.Add(this);
    public override void OnStopNetwork() => All.Remove(this);

    public override void OnStartServer()
    {
        _hp.Value = MaxHp;
        _state.Value = LifeState.Alive;
        _selfRevivesLeft = soloSelfRevives;
    }

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        Local = this;
        _spawnPoint = transform.position;
        _interact = InputSystem.actions.FindAction("Player/Interact");
        ContextInput.Register("Interact", () => ReviveTarget() != null);
    }

    public override void OnStopClient()
    {
        if (Local == this) Local = null;
        if (IsOwner) ContextInput.Unregister("Interact");
    }

    /// <summary>Called on the owner's client when a boss or mob attack resolves over this player.</summary>
    /// <param name="from">Where the attack came from, when known (guard stances block by direction).</param>
    public void ReceiveHit(float damage, Vector3? from = null, bool neutralSource = false)
    {
        if (!IsAlive) return;
        if (_motor.IsInvulnerable)
        {
            // Dashed through the hit: just-dodge reward (design doc 8-11).
            _motor.RefundStamina(_motor.Tuning.perfectDodgeRefund);
            Fx.Play(FxEvent.PerfectDodge, transform.position + Vector3.up);
            Hud.Banner("PERFECT DODGE");
            return;
        }
        if (_kit) damage = _kit.InterceptHit(damage, from);
        if (damage <= 0f) return;
        if (_impulse) _impulse.GenerateImpulse(_motor.Tuning.hurtShake);
        Fx.Play(FxEvent.Hurt, transform.position);
        CmdTakeDamage(damage, neutralSource);
    }

    void Update()
    {
        if (IsServerInitialized) ServerTick();
        if (IsOwner && _interact != null && ContextInput.Held(_interact)) OwnerRevive();
    }

    // ---------- server ----------

    [ServerRpc]
    void CmdTakeDamage(float damage, bool neutralSource) => ServerTakeDamage(damage, neutralSource);

    /// <summary>Server: take a hit (owner-judged hits arrive here; skills can share damage directly).</summary>
    [Server]
    public void ServerTakeDamage(float damage, bool neutralSource = false)
    {
        if (!IsAlive) return;
        // Co-op: trust the client, only clamp obvious garbage.
        damage = Mathf.Clamp(damage, 0f, MaxHp);
        if (_buffs) damage *= _buffs.TakenMult;
        if (Time.time < _shieldUntil && _shield.Value > 0f)
        {
            float absorbed = Mathf.Min(_shield.Value, damage);
            _shield.Value -= absorbed;
            damage -= absorbed;
            if (_shield.Value <= 0f) ServerShieldBroken?.Invoke(this);
        }
        _hp.Value = Mathf.Max(_buffs && _buffs.Unkillable ? 1f : 0f, _hp.Value - damage);
        if (_hp.Value <= 0f)
        {
            LastDeathWasNeutral = neutralSource;
            ServerDown();
        }
        if (damage > 0f) ServerDamaged?.Invoke(this, damage);
    }

    [ServerRpc]
    public void CmdGainShield(float amount, float duration) => ServerGainShield(amount, duration);

    /// <summary>Server: add to the shield (stacks while active, capped at max HP) and refresh its timer.</summary>
    [Server]
    public void ServerGainShield(float amount, float duration)
    {
        if (!IsAlive) return;
        _shield.Value = Mathf.Min(MaxHp, (Time.time < _shieldUntil ? _shield.Value : 0f) + Mathf.Max(0f, amount));
        _shieldUntil = Mathf.Max(_shieldUntil, Time.time + duration);
    }

    /// <summary>Server: push a downed player's revive along (skills); full = back up at hpFraction.</summary>
    [Server]
    public void ServerAddReviveProgress(float fraction, float hpFraction)
    {
        if (_state.Value != LifeState.Downed) return;
        _lastReviveTick = Time.time;
        _reviveProgress.Value += fraction;
        if (_reviveProgress.Value >= 1f) ServerRevive(hpFraction);
    }

    [Server]
    public void ServerHeal(float amount)
    {
        if (IsAlive) _hp.Value = Mathf.Min(MaxHp, _hp.Value + amount);
    }

    [Server]
    void ServerDown()
    {
        _state.Value = GuardianMatch.Instance && GuardianMatch.Instance.Active ? LifeState.Dead : LifeState.Downed;
        _hp.Value = 0f;
        _shield.Value = 0f;
        _reviveProgress.Value = 0f;
        _bleedEnd = Time.time + bleedTime;
    }

    /// <summary>Server: back on your feet at a fraction of max HP (revive, segment end).</summary>
    [Server]
    public void ServerRevive(float hpFraction)
    {
        LastDeathWasNeutral = false;
        _state.Value = LifeState.Alive;
        _hp.Value = MaxHp * hpFraction;
        _reviveProgress.Value = 0f;
        _bleedLeft.Value = 0f;
    }

    [Server]
    public void ServerReturnToSpawn() => TargetReturnToSpawn(Owner);

    [FishNet.Object.TargetRpc]
    void TargetReturnToSpawn(FishNet.Connection.NetworkConnection conn) => _motor.Teleport(_spawnPoint);

    void ServerTick()
    {
        if (_state.Value != LifeState.Downed) return;
        _bleedLeft.Value = Mathf.Max(0f, _bleedEnd - Time.time);
        // Progress decays if nobody is reviving (a tick arrives ~10x/second while someone holds).
        if (Time.time - _lastReviveTick > 0.3f && _reviveProgress.Value > 0f)
            _reviveProgress.Value = Mathf.Max(0f, _reviveProgress.Value - Time.deltaTime / reviveTime);
        if (Time.time >= _bleedEnd && _reviveProgress.Value <= 0f)
            _state.Value = LifeState.Dead;
    }

    [ServerRpc(RequireOwnership = false)]
    void CmdReviveTick(float dt, NetworkObject reviver)
    {
        if (_state.Value != LifeState.Downed || reviver == null) return;
        bool self = reviver == NetworkObject;
        if (self)
        {
            if (All.Count > 1 || _selfRevivesLeft <= 0) return;
        }
        else
        {
            if (!reviver.TryGetComponent<PlayerHealth>(out var r) || !r.IsAlive) return;
            if ((r.transform.position - transform.position).sqrMagnitude > (reviveRange + 1f) * (reviveRange + 1f)) return;
        }
        _lastReviveTick = Time.time;
        float speed = reviver.TryGetComponent<PlayerAugments>(out var aug) ? aug.ReviveSpeedMult : 1f;
        var kit = reviver.TryGetComponent<PlayerSkills>(out var skills) ? skills.Kit : null;
        bool healer = kit && kit.role == Role.Healer;
        if (kit) speed *= (healer ? HealerReviveSpeed : 1f) * kit.reviveSpeed;
        _reviveProgress.Value += Mathf.Clamp(dt, 0f, 0.5f) * speed / reviveTime;
        if (_reviveProgress.Value < 1f) return;
        if (self) _selfRevivesLeft--;
        ServerRevive(healer ? HealerReviveHp : reviveHpFraction);
    }

    // ---------- owner ----------

    /// <summary>Owner: who Interact would revive right now — nearest downed ally in range, or yourself when solo.</summary>
    PlayerHealth ReviveTarget()
    {
        if (State == LifeState.Downed) return All.Count == 1 ? this : null;
        if (!IsAlive) return null;
        PlayerHealth target = null;
        float best = reviveRange * reviveRange;
        foreach (var p in All)
        {
            if (p == this || p.State != LifeState.Downed) continue;
            float sq = (p.transform.position - transform.position).sqrMagnitude;
            if (sq <= best) { best = sq; target = p; }
        }
        return target;
    }

    /// <summary>Owner holding Interact: revive the nearest downed ally in range, or yourself when solo.</summary>
    void OwnerRevive()
    {
        if (Time.time < _reviveSendAt) return;
        var target = ReviveTarget();
        if (!target) return;

        const float interval = 0.1f;
        _reviveSendAt = Time.time + interval;
        target.CmdReviveTick(interval, NetworkObject);
    }
}
