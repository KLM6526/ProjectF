using UnityEngine;

public sealed class TempestCoil : Hurtbox
{
    public bool Broken { get; private set; }
    public override bool IsBroken => Broken;

    public void SetBroken(bool value)
    {
        Broken = value;
        Collider.enabled = !value;
        foreach (var surface in GetComponentsInChildren<Renderer>()) surface.enabled = !value;
    }
}
