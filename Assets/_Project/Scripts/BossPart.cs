using UnityEngine;

/// <summary>
/// Breakable boss hurtbox. Part HP is owned by <see cref="Boss"/>; this holds tuning, icons and the broken visual.
/// </summary>
public class BossPart : Hurtbox
{
    [Tooltip("Part HP until it breaks. 0 = unbreakable (main body).")]
    public float breakHp;
    [Tooltip("HUD icons. Parts without an icon are not listed.")]
    public Sprite icon, iconBroken;

    bool _broken;
    public override bool IsBroken => _broken;

    public void SetBroken(bool broken)
    {
        _broken = broken;
        Collider.enabled = !broken;
        if (TryGetComponent<Renderer>(out var r)) r.enabled = !broken;
    }
}
