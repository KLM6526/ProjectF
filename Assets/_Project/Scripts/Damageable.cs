using FishNet.Object;
using UnityEngine;

/// <summary>
/// Server-owned health target made of <see cref="Hurtbox"/>es. Attackers judge hits locally and send
/// (target, box index); after validation the server calls <see cref="ApplyHit"/>.
/// </summary>
public abstract class Damageable : NetworkBehaviour
{
    protected Hurtbox[] Hurtboxes { get; private set; }

    float _vulnerableUntil, _vulnerableMult = 1f; // server
    float _burnUntil, _burnDps, _nextBurnTick;      // server
    /// <summary>Server: incoming damage multiplier from marks (wolf tear/threat, hawk marks).</summary>
    protected float TakenMultiplier => Time.time < _vulnerableUntil ? _vulnerableMult : 1f;

    protected virtual void Awake()
    {
        Hurtboxes = GetComponentsInChildren<Hurtbox>();
        for (int i = 0; i < Hurtboxes.Length; i++) Hurtboxes[i].Init(this, i);
    }

    /// <summary>False while the target ignores hits (dormant boss); attackers skip it entirely.</summary>
    public virtual bool CanBeHit => true;

    /// <summary>Health left as a fraction (shark blood scent).</summary>
    public abstract float HpFraction { get; }

    public bool TryGetHurtbox(int index, out Hurtbox box)
    {
        box = index >= 0 && index < Hurtboxes.Length ? Hurtboxes[index] : null;
        return box != null;
    }

    /// <summary>Server: take extra damage for a while. Strongest active mark wins.</summary>
    [Server]
    public void MarkVulnerable(float mult, float duration)
    {
        _vulnerableMult = Time.time < _vulnerableUntil ? Mathf.Max(_vulnerableMult, mult) : mult;
        _vulnerableUntil = Mathf.Max(_vulnerableUntil, Time.time + duration);
    }

    /// <summary>Index of the intact hurtbox nearest to a point, or null if all are broken.</summary>
    public int? NearestBox(Vector3 point)
    {
        int? best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < Hurtboxes.Length; i++)
        {
            if (Hurtboxes[i].IsBroken) continue;
            float d = (Hurtboxes[i].Collider.ClosestPoint(point) - point).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /// <summary>Distance from a point to the nearest intact hurtbox surface.</summary>
    public float DistanceTo(Vector3 point)
    {
        float best = float.MaxValue;
        foreach (var box in Hurtboxes)
            if (!box.IsBroken) best = Mathf.Min(best, Vector3.Distance(box.Collider.ClosestPoint(point), point));
        return best;
    }

    /// <summary>Server: damage over time (burn augment). Refreshes; the stronger burn wins.</summary>
    [Server]
    public void ServerBurn(float totalDamage, float duration)
    {
        float dps = totalDamage / duration;
        _burnDps = Time.time < _burnUntil ? Mathf.Max(_burnDps, dps) : dps;
        _burnUntil = Time.time + duration;
    }

    protected virtual void Update()
    {
        if (!IsServerInitialized || Time.time >= _burnUntil || Time.time < _nextBurnTick) return;
        _nextBurnTick = Time.time + 0.5f;
        for (int i = 0; i < Hurtboxes.Length; i++)
            if (!Hurtboxes[i].IsBroken)
            {
                ApplyHit(i, _burnDps * 0.5f / Hurtboxes[i].damageMultiplier);
                return;
            }
    }

    /// <summary>
    /// Server only. Damage is already range/rate validated by the caller. attacker is the player's
    /// NetworkObject when known (boss aggro), null for environmental/over-time damage.
    /// </summary>
    public abstract void ApplyHit(int index, float damage, NetworkObject attacker = null);
}
