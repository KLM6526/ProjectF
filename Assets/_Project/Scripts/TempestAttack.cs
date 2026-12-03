using UnityEngine;

public enum TempestPattern : byte { LightningRod, InductionRing, ArcLance, CrossDischarge }
public enum TempestState : byte { Dormant, Guarded, Exposed, Defeated }

// The warning mesh, AI escape direction and damage check use this same locked footprint.
public readonly struct TempestAttack
{
    public readonly TempestPattern Pattern;
    public readonly Vector3 Origin, Direction;
    public readonly float Duration, Damage, Outer, Inner, HalfWidth;

    public TempestAttack(TempestPattern pattern, Vector3 altar, Vector3 target)
    {
        Pattern = pattern;
        Vector3 aim = Vector3.ProjectOnPlane(target - altar, Vector3.up);
        Direction = aim.sqrMagnitude > 0.001f ? aim.normalized : Vector3.forward;
        Origin = pattern == TempestPattern.LightningRod ? target : altar;
        (Duration, Damage, Outer, Inner, HalfWidth) = pattern switch
        {
            TempestPattern.LightningRod => (1.55f, 50f, 4.7f, 0f, 0f),
            TempestPattern.InductionRing => (2.05f, 64f, 17.5f, 5.2f, 0f),
            TempestPattern.ArcLance => (1.4f, 56f, 24f, 0f, 1.8f),
            _ => (1.8f, 68f, 20f, 0f, 1.85f),
        };
    }

    public bool Contains(Vector3 position)
    {
        Vector3 offset = position - Origin;
        // Heroes have different pivots (feet and body centre). A launched hero can clear a ground attack.
        if (offset.y < -1.6f || offset.y > 3.4f) return false;
        offset.y = 0;
        if (Pattern is TempestPattern.LightningRod or TempestPattern.InductionRing)
            return offset.sqrMagnitude <= Outer * Outer && offset.sqrMagnitude >= Inner * Inner;
        float along = Vector3.Dot(offset, Direction);
        float across = Mathf.Abs(Vector3.Dot(offset, Vector3.Cross(Vector3.up, Direction)));
        if (Pattern == TempestPattern.CrossDischarge)
            return (Mathf.Abs(along) <= Outer && across <= HalfWidth) || (across <= Outer && Mathf.Abs(along) <= HalfWidth);
        return along >= 0 && along <= Outer && across <= HalfWidth;
    }

    public Vector3 Escape(Vector3 position)
    {
        Vector3 offset = Vector3.ProjectOnPlane(position - Origin, Vector3.up);
        Vector3 dir = offset.sqrMagnitude < 0.01f ? Vector3.right : offset.normalized;
        if (Pattern == TempestPattern.CrossDischarge)
        {
            Vector3 side=Vector3.Cross(Vector3.up,Direction);
            float z=Vector3.Dot(offset,Direction), x=Vector3.Dot(offset,side);
            return Origin + Direction * (Mathf.Sign(z)*Mathf.Max(Mathf.Abs(z),HalfWidth+1.15f)) +
                side * (Mathf.Sign(x)*Mathf.Max(Mathf.Abs(x),HalfWidth+1.15f));
        }
        if (Pattern == TempestPattern.ArcLance)
        {
            Vector3 side = Vector3.Cross(Vector3.up, Direction);
            return Origin + Direction * Vector3.Dot(offset, Direction) + side * (Vector3.Dot(offset, side) < 0 ? -1 : 1) * (HalfWidth + 1.15f);
        }
        float safe = Inner > 0 && offset.magnitude - Inner < Outer - offset.magnitude ? Inner - 1.2f : Outer + 1.2f;
        return Origin + dir * safe;
    }
}
