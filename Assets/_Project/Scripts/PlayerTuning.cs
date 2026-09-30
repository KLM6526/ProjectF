using System;
using UnityEngine;

[Serializable]
public struct AttackStep
{
    public float damage;
    public float windup, active, recovery;
    [Tooltip("Seconds after the active window when a buffered input may chain into the next step.")]
    public float chainDelay;
    public float range, radius;
    public float lungeSpeed;
    public float hitstop;
    public float shake;
    [Tooltip("Extra boss stagger on hit (on top of damage-based stagger).")]
    public float stagger;
}

/// <summary>
/// Player feel values. An asset, not prefab fields, so edits made during Play Mode apply live and persist.
/// </summary>
[CreateAssetMenu(menuName = "ProjectF/Player Tuning")]
public class PlayerTuning : ScriptableObject
{
    [Header("Move")]
    public float moveSpeed = 6f;
    public float turnSpeed = 15f;
    public float gravity = -25f;

    [Header("Dash")]
    public float dashSpeed = 18f;
    public float dashDuration = 0.2f;
    public float iFrameDuration = 0.15f;
    public float dashCost = 25f;
    [Tooltip("Speed multiplier over normalized dash time. Front-loaded feels snappier.")]
    public AnimationCurve dashCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.3f);

    [Header("Stamina")]
    public float maxStamina = 100f;
    public float staminaRegen = 30f;
    public float regenDelay = 0.5f;

    [Header("Combo")]
    public AttackStep[] combo =
    {
        new() { damage = 40, windup = 0.10f, active = 0.08f, recovery = 0.20f, chainDelay = 0.08f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.05f, shake = 0.3f },
        new() { damage = 50, windup = 0.10f, active = 0.08f, recovery = 0.22f, chainDelay = 0.08f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.06f, shake = 0.4f },
        new() { damage = 90, windup = 0.18f, active = 0.10f, recovery = 0.35f, chainDelay = 0.00f, range = 2.8f, radius = 1.3f, lungeSpeed = 7f, hitstop = 0.12f, shake = 1.0f },
    };

    [Header("Basic attack routes (wolf)")]
    [Tooltip("Route A (flurry) and ultimate frenzy: longer, faster chain.")]
    public AttackStep[] comboFlurry =
    {
        new() { damage = 28, windup = 0.07f, active = 0.06f, recovery = 0.14f, chainDelay = 0.05f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.04f, shake = 0.25f },
        new() { damage = 28, windup = 0.07f, active = 0.06f, recovery = 0.14f, chainDelay = 0.05f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.04f, shake = 0.25f },
        new() { damage = 32, windup = 0.08f, active = 0.06f, recovery = 0.15f, chainDelay = 0.05f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.05f, shake = 0.3f },
        new() { damage = 32, windup = 0.08f, active = 0.06f, recovery = 0.15f, chainDelay = 0.05f, range = 2.2f, radius = 1.0f, lungeSpeed = 4f, hitstop = 0.05f, shake = 0.3f },
        new() { damage = 70, windup = 0.14f, active = 0.08f, recovery = 0.30f, chainDelay = 0.00f, range = 2.6f, radius = 1.3f, lungeSpeed = 6f, hitstop = 0.10f, shake = 0.9f },
    };
    [Tooltip("Route B: hold attack this long for the charged strike.")]
    public float chargeTime = 0.6f;
    public AttackStep chargedStrike = new() { damage = 160, windup = 0.12f, active = 0.1f, recovery = 0.45f, range = 3f, radius = 1.6f, lungeSpeed = 8f, hitstop = 0.16f, shake = 1.3f };
    [Tooltip("Route B part-break bonus: charged strike damage multiplier on breakable parts.")]
    public float chargedPartBonus = 1.5f;
    [Tooltip("Route B is hold-to-charge (chargedStrike). Off: route B swings the comboB table instead.")]
    public bool routeBCharge = true;
    public AttackStep[] comboB = new AttackStep[0];

    [Header("Feedback")]
    [Tooltip("How far the struck boss part jitters during hitstop.")]
    public float targetShake = 0.08f;
    public float hurtShake = 0.8f;
    public float perfectDodgeRefund = 25f;
}
