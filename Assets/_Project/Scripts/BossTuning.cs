using UnityEngine;

/// <summary>Boss values as an asset so Play Mode edits persist. See <see cref="PlayerTuning"/>.</summary>
[CreateAssetMenu(menuName = "ProjectF/Boss Tuning")]
public class BossTuning : ScriptableObject
{
    public float maxHp = 120000f;
    public float turnSpeed = 90f;
    public float idleTime = 1.5f;
    public float staggerTime = 3f;
    public float respawnDelay = 5f;

    [Header("Slam: circle around the boss")]
    public float slamRadius = 7f;
    public float slamWarn = 1.2f;
    public float slamDamage = 30f;

    [Header("Stomp: circles chasing players")]
    public int stompCount = 3;
    public float stompRadius = 3f;
    public float stompWarn = 0.9f;
    public float stompInterval = 0.6f;
    public float stompDamage = 20f;

    [Header("Phase 2 (below phase2Threshold of max HP)")]
    public float phase2Threshold = 0.5f;
    [Tooltip("Idle time between patterns is multiplied by this in phase 2.")]
    public float phase2IdleMult = 0.7f;
    [Tooltip("Sweep: ring around the boss; standing inside safeRadius dodges it.")]
    public float sweepRadius = 9f;
    public float sweepSafeRadius = 3.5f;
    public float sweepWarn = 1.3f;
    public float sweepDamage = 30f;
    public float summonInterval = 12f;
    public int summonCount = 3;

    [Header("Rewards (team XP)")]
    public int partBreakXp = 80;
    public int phase2Xp = 150;

    [Header("Aggro: pick targets by damage dealt in this window")]
    public float aggroWindow = 5f;

    [Header("Stagger gauge: full = groggy")]
    [Tooltip("Gauge size. Every player hit adds damage x staggerPerDamage plus the skill's own stagger.")]
    public float staggerMax = 4000f;
    public float staggerPerDamage = 0.05f;
    public float groggyTime = 5f;
    [Tooltip("Extra damage taken while groggy.")]
    public float groggyBonus = 0.3f;
}
