using UnityEngine;

/// <summary>Per-mob-type values (grunt, shooter, elite). Asset so Play Mode edits persist.</summary>
[CreateAssetMenu(menuName = "ProjectF/Mob Tuning")]
public class MobTuning : ScriptableObject
{
    public float maxHp = 60f;
    public float moveSpeed = 3.5f;
    public int xp = 2;

    [Header("Attack")]
    [Tooltip("Starts an attack when the target is this close.")]
    public float attackRange = 1.8f;
    public float windup = 0.4f;
    public float cooldown = 1.6f;
    public float damage = 8f;
    [Tooltip("Melee: telegraph circle radius in front of the mob.")]
    public float attackRadius = 1.2f;

    [Header("Ranged (projectile instead of melee circle)")]
    public bool ranged;
    public float projectileSpeed = 10f;
}
