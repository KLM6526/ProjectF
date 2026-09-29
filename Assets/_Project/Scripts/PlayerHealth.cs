using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// HP lives on the server. Whether a boss attack connects is decided by the victim's client
/// (dodged on your screen = dodged), which then reports the damage.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public class PlayerHealth : NetworkBehaviour
{
    public static PlayerHealth Local { get; private set; }
    /// <summary>Every spawned player on this peer (server and clients).</summary>
    public static readonly List<PlayerHealth> All = new();

    [SerializeField] float maxHp = 100f;

    readonly SyncVar<float> _hp = new();

    PlayerMotor _motor;
    CinemachineImpulseSource _impulse;
    Vector3 _respawnPoint;

    public float Hp => _hp.Value;
    public float MaxHp => maxHp;
    public bool IsAlive => _hp.Value > 0f;

    void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _impulse = GetComponent<CinemachineImpulseSource>();
    }

    public override void OnStartNetwork() => All.Add(this);
    public override void OnStopNetwork() => All.Remove(this);

    public override void OnStartServer() => _hp.Value = maxHp;

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        Local = this;
        _respawnPoint = transform.position;
    }

    public override void OnStopClient()
    {
        if (Local == this) Local = null;
    }

    /// <summary>Called on the owner's client when a boss or mob attack resolves over this player.</summary>
    public void ReceiveHit(float damage)
    {
        if (_motor.IsInvulnerable)
        {
            // Dashed through the hit: design doc lists just-dodge reward as open, stamina refund is a placeholder.
            _motor.RefundStamina(_motor.Tuning.perfectDodgeRefund);
            Fx.Play(FxEvent.PerfectDodge, transform.position + Vector3.up);
            Hud.Banner("PERFECT DODGE");
            return;
        }
        if (_impulse) _impulse.GenerateImpulse(_motor.Tuning.hurtShake);
        Fx.Play(FxEvent.Hurt, transform.position);
        CmdTakeDamage(damage);
    }

    [ServerRpc]
    void CmdTakeDamage(float damage)
    {
        // Co-op: trust the client, only clamp obvious garbage.
        _hp.Value -= Mathf.Clamp(damage, 0f, maxHp);
        if (_hp.Value > 0f) return;

        // ponytail: instant respawn, replace with downed/revive once that rule is decided (design doc 8).
        _hp.Value = maxHp;
        TargetRespawn(Owner);
    }

    [TargetRpc]
    void TargetRespawn(FishNet.Connection.NetworkConnection conn) => _motor.Teleport(_respawnPoint);
}
