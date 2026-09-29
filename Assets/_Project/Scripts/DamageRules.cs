using FishNet.Object;
using UnityEngine;

/// <summary>Server-side pipeline every player hit goes through, whatever weapon or skill produced it.</summary>
public static class DamageRules
{
    /// <summary>Server: apply buffs and augments, deal the hit (with attribution for boss aggro), run on-hit effects.</summary>
    public static void PlayerHit(GameObject attacker, Damageable target, int boxIndex, float damage)
    {
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken) return;
        if (attacker.TryGetComponent<PlayerSkills>(out var skills)) damage *= skills.ServerDamageBuff;
        attacker.TryGetComponent<PlayerAugments>(out var augments);
        if (augments) damage = augments.ServerModifyDamage(damage, box);
        target.ApplyHit(boxIndex, damage, attacker.GetComponent<NetworkObject>());
        if (augments) augments.ServerOnHit(target, damage);
    }
}
