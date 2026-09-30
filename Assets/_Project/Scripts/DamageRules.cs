using FishNet.Object;
using UnityEngine;

/// <summary>Server-side pipeline every player hit goes through, whatever weapon or skill produced it.</summary>
public static class DamageRules
{
    // Role passives (character design doc, section 2).
    public const float DealerWeakBonus = 1.15f, TankStaggerMult = 1.5f;

    /// <summary>
    /// Server: apply buffs, role passives and augments, deal the hit (with attribution for boss aggro),
    /// fill the boss stagger gauge, run on-hit effects. stagger = the skill's extra stagger for this hit.
    /// </summary>
    public static void PlayerHit(GameObject attacker, Damageable target, int boxIndex, float damage, float stagger = 0f)
    {
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken) return;
        attacker.TryGetComponent<PlayerSkills>(out var skills);
        if (skills) damage *= skills.ServerDamageBuff;
        var role = skills && skills.Kit ? skills.Kit.role : Role.Dealer;
        if (role == Role.Dealer && (box.damageMultiplier > 1f || box is BossPart { breakHp: > 0f })) damage *= DealerWeakBonus;
        attacker.TryGetComponent<PlayerAugments>(out var augments);
        if (augments) damage = augments.ServerModifyDamage(damage, box);
        target.ApplyHit(boxIndex, damage, attacker.GetComponent<NetworkObject>());
        if (target is Boss boss)
            boss.ServerAddStagger((damage * boss.Tuning.staggerPerDamage + stagger) * (role == Role.Tank ? TankStaggerMult : 1f));
        if (augments) augments.ServerOnHit(target, damage);
    }
}
