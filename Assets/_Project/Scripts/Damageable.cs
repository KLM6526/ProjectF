using FishNet.Object;

/// <summary>
/// Server-owned health target made of <see cref="Hurtbox"/>es. Attackers judge hits locally and send
/// (target, box index); after validation the server calls <see cref="ApplyHit"/>.
/// </summary>
public abstract class Damageable : NetworkBehaviour
{
    protected Hurtbox[] Hurtboxes { get; private set; }

    protected virtual void Awake()
    {
        Hurtboxes = GetComponentsInChildren<Hurtbox>();
        for (int i = 0; i < Hurtboxes.Length; i++) Hurtboxes[i].Init(this, i);
    }

    public bool TryGetHurtbox(int index, out Hurtbox box)
    {
        box = index >= 0 && index < Hurtboxes.Length ? Hurtboxes[index] : null;
        return box != null;
    }

    /// <summary>Server only. Damage is already range/rate validated by the caller.</summary>
    public abstract void ApplyHit(int index, float damage);
}
