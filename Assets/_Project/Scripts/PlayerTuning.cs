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

    [Header("Feedback")]
    [Tooltip("How far the struck boss part jitters during hitstop.")]
    public float targetShake = 0.08f;
    public float hurtShake = 0.8f;
    public float perfectDodgeRefund = 25f;
}
