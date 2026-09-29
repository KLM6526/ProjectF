using System;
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
    [Serializable]
    public struct AttackStep
    {
        public float damage;
        public float windup, active, recovery;
        public float range, radius;
        public float lungeSpeed;
        public float hitstop;
        public float shake;
    }

    [SerializeField] AttackStep[] combo =
    {
        new() { damage = 40, windup = 0.10f, active = 0.08f, recovery = 0.20f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.05f, shake = 0.3f },
        new() { damage = 50, windup = 0.10f, active = 0.08f, recovery = 0.22f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.06f, shake = 0.4f },
        new() { damage = 90, windup = 0.18f, active = 0.10f, recovery = 0.35f, range = 2.8f, radius = 1.3f, lungeSpeed = 7f, hitstop = 0.12f, shake = 1.0f },
    };
    [Tooltip("Visual stand-in for a weapon; pokes forward during the active window.")]
    [SerializeField] Transform weapon;

    // Server-side validation slack for latency and client-authoritative position drift.
    const float RangeTolerance = 2f;
    const float MinHitInterval = 0.15f;

    PlayerMotor _motor;
    CharacterController _cc;
    CinemachineImpulseSource _impulse;
    InputAction _attack;
    Vector3 _weaponRest;

    int _step = -1;           // -1 = idle
    float _t;                 // time into current step, frozen during hitstop
    float _hitstopUntil;
    bool _queued, _hitDone;
    float _lastServerHit;     // server only

    void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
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
            if (_step < 0) StartStep(0);
            else _queued = true;
        }
        if (_step < 0) return;

        if (Time.time < _hitstopUntil) return;
        _t += Time.deltaTime;
        var a = combo[_step];

        if (_t < a.windup)
            _cc.Move(transform.forward * (a.lungeSpeed * Time.deltaTime));
        else if (!_hitDone)
        {
            _hitDone = true;
            TryHit(a);
        }

        if (weapon)
            weapon.localPosition = _weaponRest + (_t >= a.windup && _t < a.windup + a.active + 0.05f ? Vector3.forward * 0.6f : Vector3.zero);

        if (_t >= a.windup + a.active + a.recovery)
        {
            if (_queued && _step + 1 < combo.Length) StartStep(_step + 1);
            else Cancel();
        }
    }

    void StartStep(int step)
    {
        _step = step;
        _t = 0f;
        _queued = false;
        _hitDone = false;
        _motor.Locked = true;
        // Face move input if any, otherwise where the camera looks (usually the boss).
        Vector3 dir = _motor.WishDir.sqrMagnitude > 0.01f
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
        BossPart best = null;
        float bestDist = float.MaxValue;
        foreach (var col in Physics.OverlapSphere(center, a.radius))
        {
            if (!col.TryGetComponent<BossPart>(out var part) || part.IsBroken) continue;
            float d = (col.ClosestPoint(center) - center).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = part; }
        }
        if (best == null) return;

        // Local feedback first; the server decides the actual damage.
        _hitstopUntil = Time.time + a.hitstop;
        if (_impulse) _impulse.GenerateImpulse(a.shake);
        best.Flash();
        CmdHit(best.Boss.NetworkObject, best.Index, _step);
    }

    [ServerRpc]
    void CmdHit(NetworkObject bossObject, int partIndex, int step)
    {
        if (bossObject == null || !bossObject.TryGetComponent<Boss>(out var boss)) return;
        if (step < 0 || step >= combo.Length) return;
        if (!boss.TryGetPart(partIndex, out var part) || part.IsBroken) return;
        if (Time.time - _lastServerHit < MinHitInterval) return;

        var a = combo[step];
        Vector3 closest = part.Collider.ClosestPoint(transform.position);
        if (Vector3.Distance(closest, transform.position) > a.range + a.radius + RangeTolerance) return;

        _lastServerHit = Time.time;
        boss.ApplyHit(partIndex, a.damage);
    }
}
