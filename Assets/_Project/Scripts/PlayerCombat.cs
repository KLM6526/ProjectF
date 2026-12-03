using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Melee basic attack with route tables (design doc 8-8): 0 = base combo, 1 = flurry (route A / frenzy),
/// 2 = charged strike (route B, hold to charge). Hit detection runs on the owner for instant feel
/// (hitstop, shake, flash); the server re-checks table, range and rate, then applies its own numbers.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public class PlayerCombat : NetworkBehaviour
{
    [Tooltip("Visual stand-in for a weapon; pokes forward during the active window.")]
    [SerializeField] Transform weapon;

    // Server-side validation slack for latency and client-authoritative position drift.
    const float RangeTolerance = 2f;
    const float MinHitInterval = 0.08f;

    PlayerMotor _motor;
    PlayerSkills _skills;
    CharacterKit _kit;
    PlayerAugments _augments;
    LockOn _lockOn;
    CharacterController _cc;
    CinemachineImpulseSource _impulse;
    PlayerBuffs _buffs;
    InputAction _attack, _rankUp;
    Vector3 _weaponRest;

    int _step = -1;           // -1 = idle
    byte _table;
    float _t;                 // time into current step, frozen during hitstop
    float _hitstopUntil;
    bool _queued, _hitDone, _pendingStart, _pendingCharged, _chargeCued;
    float _pressStart = -1f;  // route B: when the attack button went down (-1 = not charging)
    float _charge;            // route B: charge built so far (kit charge speed applies)
    float _lastServerHit;     // server only

    /// <summary>0..1 while charging (route B), else 0. For HUD/feedback.</summary>
    public float ChargeProgress => _pressStart < 0f ? 0f : Mathf.Clamp01(_charge / _motor.Tuning.chargeTime);

    AttackStep[] Table(byte table) => table switch
    {
        1 => _motor.Tuning.comboFlurry,
        2 => _motor.Tuning.routeBCharge ? new[] { _motor.Tuning.chargedStrike } : _motor.Tuning.comboB,
        _ => _motor.Tuning.combo,
    };

    bool RouteB => _skills && _skills.Route(SkillSlot.Attack) == 2;

    void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _skills = GetComponent<PlayerSkills>();
        _kit = GetComponent<CharacterKit>();
        _augments = GetComponent<PlayerAugments>();
        _lockOn = GetComponent<LockOn>();
        _cc = GetComponent<CharacterController>();
        _impulse = GetComponent<CinemachineImpulseSource>();
        _buffs = GetComponent<PlayerBuffs>();
        if (weapon) _weaponRest = weapon.localPosition;
    }

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        _attack = InputSystem.actions.FindAction("Player/Attack");
        _rankUp = InputSystem.actions.FindAction("Player/RankUp");
        _motor.Dashed += Cancel;
        ContextInput.Register("Attack", () => true);
        var cam = FindAnyObjectByType<CinemachineCamera>();
        if (!cam.TryGetComponent<CinemachineImpulseListener>(out _))
            cam.gameObject.AddComponent<CinemachineImpulseListener>();
    }

    public override void OnStopClient()
    {
        if (IsOwner) _motor.Dashed -= Cancel;
    }

    void Update()
    {
        if (!IsOwner) return;

        bool chargeRoute = RouteB && _motor.Tuning.routeBCharge;
        // Ctrl+click invests a skill point (PlayerSkills), so it must not also swing.
        if (!_rankUp.IsPressed() && ContextInput.Pressed(_attack) && !_motor.Crawling && !(_kit && _kit.BlocksBasicAttack))
        {
            if (_step >= 0) _queued = true;
            else if (chargeRoute) { _pressStart = Time.time; _charge = 0f; _chargeCued = false; }
            else _pendingStart = true;
        }
        if (_pressStart >= 0f)
        {
            _charge += Time.deltaTime * (_kit ? _kit.ChargeSpeed : 1f);
            bool charged = _charge >= _motor.Tuning.chargeTime;
            if (charged && !_chargeCued)
            {
                _chargeCued = true;
                Fx.Play(FxEvent.PerfectDodge, transform.position + Vector3.up);
            }
            if (!_attack.IsPressed())
            {
                _pressStart = -1f;
                if (charged) _pendingCharged = true;
                else _pendingStart = true;
            }
        }

        if (_step < 0)
        {
            // Pressed mid-dash: the dash still owns movement and facing, so start the swing when it ends.
            if (_motor.IsDashing || !(_pendingStart || _pendingCharged)) return;
            byte table = _pendingCharged || (RouteB && !_motor.Tuning.routeBCharge) ? (byte)2
                : _kit && _kit.UseAlternateCombo ? (byte)1 : (byte)0;
            StartStep(table, 0);
            _pendingStart = _pendingCharged = false;
        }

        if (Time.time < _hitstopUntil) return;
        _t += Time.deltaTime * (_kit ? _kit.AttackSpeed : 1f) * (_augments ? _augments.AttackSpeedMult : 1f) *
              (_buffs ? _buffs.AttackSpeedMult : 1f);
        var combo = Table(_table);
        var a = combo[_step];

        if (_t < a.windup)
            _cc.Move(transform.forward * (a.lungeSpeed * Time.deltaTime));
        else if (!_hitDone)
        {
            _hitDone = true;
            TryHit(a, _step == combo.Length - 1 || (_table == 2 && _motor.Tuning.routeBCharge));
        }

        if (weapon)
            weapon.localPosition = _weaponRest + (_t >= a.windup && _t < a.windup + a.active + 0.05f ? Vector3.forward * 0.6f : Vector3.zero);

        // A buffered press chains early (after chainDelay) instead of waiting out the full recovery.
        // The last step only loops back to the opener once fully recovered.
        bool last = _step + 1 >= combo.Length;
        float end = a.windup + a.active + a.recovery;
        bool chargedStep = _table == 2 && _motor.Tuning.routeBCharge;
        if (_queued && !chargedStep && _t >= (last ? end : a.windup + a.active + a.chainDelay))
            StartStep(_table, last ? 0 : _step + 1);
        else if (_t >= end)
        {
            bool queued = _queued;
            Cancel();
            _pendingStart = queued; // after a charged strike, a buffered click opens a normal combo
        }
    }

    void StartStep(byte table, int step)
    {
        _table = table;
        _step = step;
        _t = 0f;
        _queued = false;
        _hitDone = false;
        _motor.Locked = true;
        if (_skills && _skills.Figure)
        {
            var attack = Table(table)[step];
            float speed = (_kit ? _kit.AttackSpeed : 1f) * (_augments ? _augments.AttackSpeedMult : 1f)
                * (_buffs ? _buffs.AttackSpeedMult : 1f);
            _skills.Figure.Swing(step, (attack.windup + attack.active + attack.recovery) / Mathf.Max(.1f, speed));
        }
        // Face the lock-on target, else move input, else where the camera looks (usually the boss).
        Vector3 dir = _lockOn && _lockOn.Target
            ? Vector3.ProjectOnPlane(_lockOn.Target.transform.position - transform.position, Vector3.up)
            : _motor.WishDir.sqrMagnitude > 0.01f
                ? _motor.WishDir
                : Vector3.ProjectOnPlane(_motor.Cam.forward, Vector3.up);
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }

    /// <summary>Owner: abort the current swing (dash, skills).</summary>
    public void Cancel()
    {
        _step = -1;
        _queued = false;
        _pendingStart = _pendingCharged = false;
        _pressStart = -1f;
        _motor.Locked = false;
        if (weapon) weapon.localPosition = _weaponRest;
    }

    public void Shake(float force)
    {
        if (_impulse) _impulse.GenerateImpulse(force);
    }

    void TryHit(AttackStep a, bool heavy)
    {
        float reach = _kit ? _kit.ReachMult : 1f;
        Vector3 center = transform.position + Vector3.up + transform.forward * (a.range * 0.5f * reach);
        var swing = heavy ? FxEvent.SwingHeavy : FxEvent.SwingLight;
        Fx.Play(swing, center, transform.rotation, sound: _kit is WolfKit ? FxEvent.WolfClaw :
            _kit is FoxKit ? FxEvent.FoxBlade : swing);
        if (_kit) _kit.OwnerOnSwing(_table, _step, _step == Table(_table).Length - 1);
        Hurtbox best = null;
        float bestDist = float.MaxValue;
        foreach (var col in Physics.OverlapSphere(center, a.radius * reach))
        {
            if (!col.TryGetComponent<Hurtbox>(out var box) || !box.Hittable) continue;
            float d = (col.ClosestPoint(center) - center).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = box; }
        }
        if (best == null) return;

        // Local feedback first; the server decides the actual damage.
        _hitstopUntil = Time.time + a.hitstop;
        Shake(a.shake);
        best.Flash(a.hitstop, _motor.Tuning.targetShake);
        Fx.Play(heavy ? FxEvent.HitHeavy : FxEvent.HitLight, best.Collider.ClosestPoint(center));
        if (_kit) _kit.OwnerOnBasicHit();
        CmdHit(best.Owner.NetworkObject, best.Index, _table, _step);
    }

    [ServerRpc]
    void CmdHit(NetworkObject targetObject, int boxIndex, byte table, int step)
    {
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target)) return;
        if (_kit ? !_kit.ServerAllowsTable(table) : table != 0) return;
        var combo = Table(table);
        if (step < 0 || step >= combo.Length) return;
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken) return;
        if (Time.time - _lastServerHit < MinHitInterval) return;

        var a = combo[step];
        Vector3 closest = box.Collider.ClosestPoint(transform.position);
        float reach = _kit ? _kit.ReachMult : 1f;
        if (Vector3.Distance(closest, transform.position) > (a.range + a.radius) * reach + RangeTolerance) return;

        _lastServerHit = Time.time;
        float damage = a.damage;
        if (_skills) damage *= _skills.DamageScale(SkillSlot.Attack);
        if (table == 2 && _motor.Tuning.routeBCharge && box is BossPart part && part.breakHp > 0f) damage *= _motor.Tuning.chargedPartBonus;
        DamageRules.PlayerHit(gameObject, target, boxIndex, damage, a.stagger);
        if (_kit) _kit.ServerOnBasicHit(target);
    }
}
