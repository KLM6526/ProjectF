using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Melee combo. Hit detection runs on the owner for instant feel (hitstop, shake, flash);
/// the server re-checks range and rate, then applies damage from its own copy of the combo table.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public class PlayerCombat : NetworkBehaviour
{
    [Tooltip("Visual stand-in for a weapon; pokes forward during the active window.")]
    [SerializeField] Transform weapon;

    // Server-side validation slack for latency and client-authoritative position drift.
    const float RangeTolerance = 2f;
    const float MinHitInterval = 0.15f;

    PlayerMotor _motor;
    LockOn _lockOn;
    CharacterController _cc;
    CinemachineImpulseSource _impulse;
    InputAction _attack;
    Vector3 _weaponRest;

    int _step = -1;           // -1 = idle
    float _t;                 // time into current step, frozen during hitstop
    float _hitstopUntil;
    bool _queued, _hitDone, _pendingStart;
    float _lastServerHit;     // server only

    AttackStep[] Combo => _motor.Tuning.combo;

    void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _lockOn = GetComponent<LockOn>();
        _cc = GetComponent<CharacterController>();
        _impulse = GetComponent<CinemachineImpulseSource>();
        if (weapon) _weaponRest = weapon.localPosition;
    }

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        _attack = InputSystem.actions.FindAction("Player/Attack");
        _motor.Dashed += Cancel;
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

        if (_attack.WasPressedThisFrame())
        {
            if (_step < 0) _pendingStart = true;
            else _queued = true;
        }
        if (_step < 0)
        {
            // Pressed mid-dash: the dash still owns movement and facing, so start the swing when it ends.
            if (!_pendingStart || _motor.IsDashing) return;
            _pendingStart = false;
            StartStep(0);
        }

        if (Time.time < _hitstopUntil) return;
        _t += Time.deltaTime;
        var a = Combo[_step];

        if (_t < a.windup)
            _cc.Move(transform.forward * (a.lungeSpeed * Time.deltaTime));
        else if (!_hitDone)
        {
            _hitDone = true;
            TryHit(a);
        }

        if (weapon)
            weapon.localPosition = _weaponRest + (_t >= a.windup && _t < a.windup + a.active + 0.05f ? Vector3.forward * 0.6f : Vector3.zero);

        // A buffered press chains early (after chainDelay) instead of waiting out the full recovery.
        // The last step only loops back to the opener once fully recovered.
        bool last = _step + 1 >= Combo.Length;
        float end = a.windup + a.active + a.recovery;
        if (_queued && _t >= (last ? end : a.windup + a.active + a.chainDelay)) StartStep(last ? 0 : _step + 1);
        else if (_t >= end) Cancel();
    }

    void StartStep(int step)
    {
        _step = step;
        _t = 0f;
        _queued = false;
        _hitDone = false;
        _motor.Locked = true;
        // Face the lock-on target, else move input, else where the camera looks (usually the boss).
        Vector3 dir = _lockOn && _lockOn.Target
            ? Vector3.ProjectOnPlane(_lockOn.Target.transform.position - transform.position, Vector3.up)
            : _motor.WishDir.sqrMagnitude > 0.01f
                ? _motor.WishDir
                : Vector3.ProjectOnPlane(_motor.Cam.forward, Vector3.up);
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }

    void Cancel()
    {
        _step = -1;
        _queued = false;
        _motor.Locked = false;
        if (weapon) weapon.localPosition = _weaponRest;
    }

    void TryHit(AttackStep a)
    {
        Vector3 center = transform.position + Vector3.up + transform.forward * (a.range * 0.5f);
        bool heavy = _step == Combo.Length - 1;
        Fx.Play(heavy ? FxEvent.SwingHeavy : FxEvent.SwingLight, center, transform.rotation);
        Hurtbox best = null;
        float bestDist = float.MaxValue;
        foreach (var col in Physics.OverlapSphere(center, a.radius))
        {
            if (!col.TryGetComponent<Hurtbox>(out var box) || box.IsBroken) continue;
            float d = (col.ClosestPoint(center) - center).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = box; }
        }
        if (best == null) return;

        // Local feedback first; the server decides the actual damage.
        _hitstopUntil = Time.time + a.hitstop;
        if (_impulse) _impulse.GenerateImpulse(a.shake);
        best.Flash(a.hitstop, _motor.Tuning.targetShake);
        Fx.Play(heavy ? FxEvent.HitHeavy : FxEvent.HitLight, best.Collider.ClosestPoint(center));
        CmdHit(best.Owner.NetworkObject, best.Index, _step);
    }

    [ServerRpc]
    void CmdHit(NetworkObject targetObject, int boxIndex, int step)
    {
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target)) return;
        if (step < 0 || step >= Combo.Length) return;
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken) return;
        if (Time.time - _lastServerHit < MinHitInterval) return;

        var a = Combo[step];
        Vector3 closest = box.Collider.ClosestPoint(transform.position);
        if (Vector3.Distance(closest, transform.position) > a.range + a.radius + RangeTolerance) return;

        _lastServerHit = Time.time;
        target.ApplyHit(boxIndex, a.damage);
    }
}
