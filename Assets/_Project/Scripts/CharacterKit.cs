using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Base for a character's skills. Owner casts and judges hits locally (instant feel); the server
/// recomputes damage from kit data, ranks and buffs, then applies it. One subclass per character.
/// </summary>
[RequireComponent(typeof(PlayerSkills))]
public abstract class CharacterKit : NetworkBehaviour
{
    // Server-side validation slack, as for basic attacks.
    const float RangeTolerance = 3f;
    const float MinHitInterval = 0.05f;

    protected PlayerSkills Skills { get; private set; }
    protected PlayerMotor Motor { get; private set; }
    protected PlayerCombat Combat { get; private set; }
    protected PlayerHealth Health { get; private set; }
    protected KitDef Def => Skills.Kit;

    float _lastServerHit;
    CinemachineImpulseSource _impulse;

    protected virtual void Awake()
    {
        Skills = GetComponent<PlayerSkills>();
        Motor = GetComponent<PlayerMotor>();
        Combat = GetComponent<PlayerCombat>();
        Health = GetComponent<PlayerHealth>();
        _impulse = GetComponent<CinemachineImpulseSource>();
    }

    protected void Shake(float force)
    {
        if (_impulse) _impulse.GenerateImpulse(force);
    }

    /// <summary>Owner: stop any basic attack in progress before a skill takes over.</summary>
    protected void CancelAttack()
    {
        if (Combat) Combat.Cancel();
    }

    /// <summary>Owner: start the skill. Return false to refuse (no cooldown spent).</summary>
    public abstract bool Cast(SkillSlot slot);

    /// <summary>Owner, before a hit lands on this player. Returns the damage that still goes through.</summary>
    public virtual float InterceptHit(float damage) => damage;

    /// <summary>Owner-local multipliers from active skills (combo timing, movement).</summary>
    public virtual float AttackSpeed => 1f;
    public virtual float MoveSpeed => 1f;
    /// <summary>True while the kit controls facing (e.g. aiming); the motor stops turning to move input.</summary>
    public virtual bool HoldsFacing => false;

    /// <summary>Which basic-attack table is active: 0 base, 1 alternate (e.g. flurry), 2 charged.</summary>
    public virtual bool UseAlternateCombo => Skills.Route(SkillSlot.Attack) == 1;

    /// <summary>Server: may this player currently use the given basic-attack table?</summary>
    public virtual bool ServerAllowsTable(byte table) => table switch
    {
        0 => true,
        1 => Skills.Route(SkillSlot.Attack) == 1,
        2 => Skills.Route(SkillSlot.Attack) == 2,
        _ => false,
    };

    /// <summary>Owner hook when a basic attack connects locally.</summary>
    public virtual void OwnerOnBasicHit() { }

    /// <summary>Server hook after a basic-attack hit lands (lifesteal etc.).</summary>
    public virtual void ServerOnBasicHit(Damageable target) { }

    /// <summary>
    /// Owner: overlap a sphere and hit each damageable once (closest hurtbox), with local feedback.
    /// Returns how many targets were hit.
    /// </summary>
    protected int HitSphere(Vector3 center, float radius, SkillSlot slot, byte variant, float shake = 0.4f)
    {
        var best = new Dictionary<Damageable, (Hurtbox box, float d)>();
        foreach (var col in Physics.OverlapSphere(center, radius))
        {
            if (!col.TryGetComponent<Hurtbox>(out var box) || !box.Hittable) continue;
            float d = (col.ClosestPoint(center) - center).sqrMagnitude;
            if (!best.TryGetValue(box.Owner, out var cur) || d < cur.d) best[box.Owner] = (box, d);
        }
        foreach (var (target, (box, _)) in best)
        {
            box.Flash(0.06f, Motor.Tuning.targetShake);
            Fx.Play(FxEvent.HitHeavy, box.Collider.ClosestPoint(center));
            CmdSkillHit(target.NetworkObject, box.Index, slot, variant);
        }
        if (best.Count > 0) Shake(shake);
        return best.Count;
    }

    [ServerRpc]
    void CmdSkillHit(NetworkObject targetObject, int boxIndex, SkillSlot slot, byte variant)
    {
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target)) return;
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken) return;
        if (Skills.Rank(slot) == 0 && slot != SkillSlot.Attack) return;
        if (Time.time - _lastServerHit < MinHitInterval) return;
        float reach = Def[slot].range + RangeTolerance;
        if (Vector3.Distance(box.Collider.ClosestPoint(transform.position), transform.position) > reach) return;

        _lastServerHit = Time.time;
        DamageRules.PlayerHit(gameObject, target, boxIndex, ServerSkillDamage(slot, variant, box) * Skills.DamageScale(slot));
        ServerOnSkillHit(target, slot, variant);
    }

    /// <summary>Server: base damage of one hit of this skill/variant, before rank and buff scaling.</summary>
    protected virtual float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => Def[slot].damage;

    /// <summary>
    /// Server: hit every damageable with an intact hurtbox within radius of a point (area skills),
    /// through the normal player damage pipeline.
    /// </summary>
    [Server]
    protected void ServerAreaDamage(Vector3 center, float radius, float damage)
    {
        foreach (var mob in Mob.Alive.ToArray())
            if ((mob.transform.position - center).sqrMagnitude <= radius * radius)
                DamageRules.PlayerHit(gameObject, mob, 0, damage);
        var boss = FindAnyObjectByType<Boss>();
        if (boss && boss.DistanceTo(center) <= radius && boss.NearestBox(center) is int box)
            DamageRules.PlayerHit(gameObject, boss, box, damage);
    }

    /// <summary>Server: route side effects on the struck target (marks etc.).</summary>
    protected virtual void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant) { }

    /// <summary>Owner: aim direction on the ground — lock-on target, else move input, else camera.</summary>
    protected Vector3 AimDirection()
    {
        var lockOn = GetComponent<LockOn>();
        Vector3 dir = lockOn && lockOn.Target
            ? lockOn.Target.transform.position - transform.position
            : Motor.WishDir.sqrMagnitude > 0.01f ? Motor.WishDir : Motor.Cam.forward;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward;
    }
}
