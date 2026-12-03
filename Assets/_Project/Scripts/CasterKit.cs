using UnityEngine;

/// <summary>
/// Kits whose basic attack is a held-fire spell through the crosshair (deer, fox, rabbit, bat).
/// Attack's SkillDef: duration = seconds between shots, range = max distance.
/// </summary>
public abstract class CasterKit : CharacterKit
{
    float _nextShot, _lastShot = -10f; // owner
    PlayerAugments _augments;

    protected override void Awake()
    {
        base.Awake();
        _augments = GetComponent<PlayerAugments>();
    }

    public override bool ShowsCrosshair => true;
    // Keep facing the aim right after casting, like the rifle.
    public override bool HoldsFacing => Time.time - _lastShot < 0.4f;

    /// <summary>Owner: fire one basic attack (already facing the aim).</summary>
    protected abstract void FireBasic();

    /// <summary>Owner: false while something else owns the hands (channels, burrowing).</summary>
    protected virtual bool CanFire => !Motor.IsDashing && !Motor.Locked;

    protected virtual void Update()
    {
        if (!IsOwner || !AttackHeld || !CanFire || Time.time < _nextShot) return;
        float speed = AttackSpeed * (Buffs ? Buffs.AttackSpeedMult : 1f) * (_augments ? _augments.AttackSpeedMult : 1f);
        _nextShot = Time.time + Def[SkillSlot.Attack].duration / speed;
        _lastShot = Time.time;
        FaceAim();
        if (Skills.Figure) Skills.Figure.Strike(true);
        FireBasic();
    }

    protected virtual void LateUpdate()
    {
        if (IsOwner && HoldsFacing && Motor.Cam) FaceAim();
    }
}
