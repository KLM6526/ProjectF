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

    [SerializeField] float maxHp = 100f;
    [SerializeField] float perfectDodgeRefund = 25f;
    [SerializeField] float hitShake = 0.8f;

    readonly SyncVar<float> _hp = new();

    PlayerMotor _motor;
    CinemachineImpulseSource _impulse;
    Vector3 _respawnPoint;
    float _perfectUntil;

    public float Hp => _hp.Value;

    void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _impulse = GetComponent<CinemachineImpulseSource>();
    }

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

    /// <summary>Called on the owner's client when a boss attack resolves over this player.</summary>
    public void ReceiveBossHit(float damage)
    {
        if (_motor.IsInvulnerable)
        {
            // Dashed through the hit: design doc lists just-dodge reward as open, stamina refund is a placeholder.
            _perfectUntil = Time.time + 0.5f;
            _motor.RefundStamina(perfectDodgeRefund);
            return;
        }
        if (_impulse) _impulse.GenerateImpulse(hitShake);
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

    void OnGUI()
    {
        if (!IsOwner) return;
        GUI.Label(new Rect(10, Screen.height - 80, 300, 20), $"HP {_hp.Value:0}/{maxHp:0}");
        if (Time.time < _perfectUntil)
            GUI.Label(new Rect(Screen.width / 2 - 60, Screen.height / 2 + 40, 200, 30), "PERFECT DODGE");
    }
}
