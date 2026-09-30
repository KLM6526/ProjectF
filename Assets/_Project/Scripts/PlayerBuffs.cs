using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public enum BuffKind : byte { MoveSpeed, AttackSpeed, DamageTaken, Unkillable, CritChance }

/// <summary>
/// Timed buffs a player gets from skills (their own or an ally's). The server applies them; move and
/// attack speed are synced because movement and swing timing run on the owner. Damage taken,
/// unkillable and crit are read by the server only.
/// </summary>
public class PlayerBuffs : NetworkBehaviour
{
    const int Kinds = 5;

    readonly SyncVar<float> _move = new(1f);
    readonly SyncVar<float> _attack = new(1f);
    readonly float[] _value = new float[Kinds], _until = new float[Kinds]; // server

    /// <summary>Owner: movement speed multiplier.</summary>
    public float MoveMult => _move.Value;
    /// <summary>Owner: basic attack speed multiplier.</summary>
    public float AttackSpeedMult => _attack.Value;
    /// <summary>Server: incoming damage multiplier (below 1 reduces).</summary>
    public float TakenMult => Active(BuffKind.DamageTaken) ? _value[(int)BuffKind.DamageTaken] : 1f;
    /// <summary>Server: HP cannot drop below 1.</summary>
    public bool Unkillable => Active(BuffKind.Unkillable);
    public float CritBonus => Active(BuffKind.CritChance) ? _value[(int)BuffKind.CritChance] : 0f;

    bool Active(BuffKind k) => Time.time < _until[(int)k];

    /// <summary>Server: the strongest active value wins; the duration runs to the latest end.</summary>
    [Server]
    public void Apply(BuffKind kind, float value, float duration)
    {
        int i = (int)kind;
        if (Active(kind))
            value = kind == BuffKind.DamageTaken ? Mathf.Min(_value[i], value) : Mathf.Max(_value[i], value);
        _value[i] = value;
        _until[i] = Mathf.Max(_until[i], Time.time + duration);
        Sync();
    }

    [Server]
    public void ServerClear()
    {
        for (int i = 0; i < Kinds; i++) _until[i] = 0f;
        Sync();
    }

    void Update()
    {
        if (IsServerInitialized) Sync();
    }

    void Sync()
    {
        float move = Active(BuffKind.MoveSpeed) ? _value[(int)BuffKind.MoveSpeed] : 1f;
        float attack = Active(BuffKind.AttackSpeed) ? _value[(int)BuffKind.AttackSpeed] : 1f;
        if (!Mathf.Approximately(_move.Value, move)) _move.Value = move;
        if (!Mathf.Approximately(_attack.Value, attack)) _attack.Value = attack;
    }
}
