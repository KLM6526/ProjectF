using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Bear (tank, shield guardian), 캐릭터 기획 T1. Right click raises the shield (frontal guard, costs
/// stamina per blocked damage). The E slot is the dash tree: dashing while guarding becomes a shield charge.
/// SkillDef knobs per slot:
/// E shield charge: range = distance, duration = charge time, damage, amount = route A shove distance.
/// Q taunt roar: range = radius, duration = taunt time, amount = route A shield (fraction of max HP).
/// C grab: range = reach, duration = hold time, damage = throw splash, amount = splash radius.
/// Ult: duration, amount = damage taken multiplier, range = route A aura radius, damage = route B shockwave.
/// </summary>
public class BearKit : CharacterKit
{
    const float GuardReduction = 0.7f, GuardHalfAngle = 75f, GuardMoveMult = 0.5f;
    const float SentinelBonus = 0.3f, SentinelTime = 2f;       // basic attack route A: after a block
    const float RageCap = 0.6f, RageTime = 3f;                  // Q route B
    const float ChargeStagger = 150f, ClawStagger = 250f;
    const float HugTaken = 0.5f, HugHeal = 0.08f;               // C route B
    const float AuraTaken = 0.3f, ShockRadius = 2.5f;           // ult

    float _rageUntil, _rageTaken, _ultUntil; // owner
    float _serverRampageUntil;               // server

    protected override bool UsesAim => true;
    bool Guarding => AimHeld && !Motor.IsDashing;
    public override float MoveSpeed => Guarding ? GuardMoveMult : 1f;
    public override bool HoldsFacing => Guarding;
    // Route A (sentinel) keeps swinging behind the shield.
    public override bool BlocksBasicAttack => Guarding && Skills.Route(SkillSlot.Attack) != 1;

    void LateUpdate()
    {
        if (IsOwner && Guarding && Motor.Cam) FaceAim();
    }

    public override bool Cast(SkillSlot slot)
    {
        switch (slot)
        {
            case SkillSlot.Q:
                var q = Def[SkillSlot.Q];
                Fx.Play(FxEvent.Roar, transform.position + Vector3.down * 0.9f, Flat, q.range * 2f);
                Hud.Banner("TAUNT");
                if (Skills.Route(SkillSlot.Q) == 2)
                {
                    _rageUntil = Time.time + q.duration;
                    _rageTaken = 0f;
                }
                CmdRoar();
                return true;
            case SkillSlot.C:
                StartCoroutine(Grab());
                return true;
            case SkillSlot.Ult:
                _ultUntil = Time.time + Def[SkillSlot.Ult].duration;
                Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                Hud.Banner("GUARDIAN BEAR");
                CmdUlt();
                return true;
        }
        return false; // E is the dash tree (OverrideDash)
    }

    // ---------- guard ----------

    public override float InterceptHit(float damage, Vector3? from)
    {
        if (Guarding && Frontal(from))
        {
            float blocked = damage * GuardReduction;
            // Route B (iron wall): the same stamina blocks 1.5x as much.
            float cost = blocked / (Skills.Route(SkillSlot.E) == 2 ? 1.5f * Skills.RouteBoost(SkillSlot.E) : 1f);
            if (Motor.SpendStamina(cost))
            {
                damage -= blocked;
                Fx.Play(FxEvent.Counter, transform.position + transform.forward + Vector3.up * 0.5f);
                if (Skills.Route(SkillSlot.Attack) == 1) CmdSentinel();
            }
            else Hud.Banner("GUARD BREAK");
        }
        if (Time.time < _rageUntil && damage > 0f)
        {
            _rageTaken += damage;
            CmdRage(_rageTaken);
        }
        return damage;
    }

    bool Frontal(Vector3? from)
    {
        if (from is not Vector3 f) return true; // unknown source: the shield covers it
        Vector3 to = Vector3.ProjectOnPlane(f - transform.position, Vector3.up);
        return to.sqrMagnitude < 0.25f || Vector3.Angle(transform.forward, to) <= GuardHalfAngle;
    }

    [ServerRpc]
    void CmdSentinel() => Skills.ServerBuffDamage(1f + SentinelBonus * Skills.RouteBoost(SkillSlot.Attack), SentinelTime);

    [ServerRpc]
    void CmdRage(float taken)
    {
        if (Skills.Route(SkillSlot.Q) != 2) return;
        float bonus = Mathf.Min(RageCap, taken / Health.MaxHp) * Skills.RouteBoost(SkillSlot.Q);
        Skills.ServerBuffDamage(1f + bonus, RageTime);
    }

    // ---------- E: dash tree. Dashing while guarding = shield charge (route B keeps the plain dash). ----------

    public override bool OverrideDash(Vector3 dir)
    {
        if (!Guarding || !Skills.Ready(SkillSlot.E) || Skills.Route(SkillSlot.E) == 2) return false;
        Skills.StartCooldown(SkillSlot.E);
        StartCoroutine(ShieldCharge(dir));
        return true;
    }

    IEnumerator ShieldCharge(Vector3 dir)
    {
        CancelAttack();
        var d = Def[SkillSlot.E];
        transform.rotation = Quaternion.LookRotation(dir);
        Motor.Lunge(dir, d.range, d.duration, invulnerable: false);
        Motor.GrantIFrames(Motor.Tuning.iFrameDuration);
        Fx.Play(FxEvent.Dash, transform.position + Vector3.down * 0.9f, Quaternion.LookRotation(Vector3.down, dir));
        var once = new HashSet<Damageable>();
        for (int i = 0; i < 3; i++)
        {
            yield return new WaitForSeconds(d.duration / 3f);
            HitSphere(transform.position + dir * 0.9f, 1.4f, SkillSlot.E, 0, 0.6f, once);
        }
        if (Skills.Route(SkillSlot.E) == 1) CmdShove(transform.position);
    }

    [ServerRpc]
    void CmdShove(Vector3 at)
    {
        var d = Def[SkillSlot.E];
        ServerArea(at, 3f, 0f, t =>
        {
            if (t is not Mob mob) return;
            mob.Push(Vector3.ProjectOnPlane(mob.transform.position - at, Vector3.up).normalized * d.amount);
            mob.Stun(Skills.RouteBoost(SkillSlot.E));
        });
        RpcBurst(at, 3f, FxEvent.Stomp);
    }

    // ---------- Q: taunt roar. A: shields allies. B: rage (damage taken → damage dealt). ----------

    [ServerRpc]
    void CmdRoar()
    {
        var d = Def[SkillSlot.Q];
        ServerTaunt(transform.position, d.range, d.duration);
        foreach (var mob in Mob.Alive.ToArray())
            if ((mob.transform.position - transform.position).sqrMagnitude <= d.range * d.range) mob.Stun(0.5f);
        if (Skills.Route(SkillSlot.Q) == 1)
            foreach (var p in AlliesNear(transform.position, d.range))
                p.ServerGainShield(p.MaxHp * d.amount * Skills.RouteBoost(SkillSlot.Q), 5f);
    }

    // ---------- C: grab. Mobs are held and thrown; the boss gets a heavy claw instead. ----------

    IEnumerator Grab()
    {
        CancelAttack();
        var d = Def[SkillSlot.C];
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Mob mob = FindNearestMob(transform.position + dir * 1.2f, d.range);
        if (!mob)
        {
            HitSphere(transform.position + dir * 1.2f, 1.8f, SkillSlot.C, 1, 0.9f);
            yield break;
        }
        Motor.Locked = true;
        CmdGrab(mob.NetworkObject);
        yield return new WaitForSeconds(d.duration);
        Motor.Locked = false;
        Shake(0.7f);
    }

    static Mob FindNearestMob(Vector3 at, float range)
    {
        Mob best = null;
        float bestSq = range * range;
        foreach (var col in Physics.OverlapSphere(at, range))
        {
            if (!col.TryGetComponent<Hurtbox>(out var box) || !box.Hittable || box.Owner is not Mob m) continue;
            float sq = (m.transform.position - at).sqrMagnitude;
            if (sq <= bestSq)
            {
                bestSq = sq;
                best = m;
            }
        }
        return best;
    }

    [ServerRpc]
    void CmdGrab(NetworkObject target)
    {
        var d = Def[SkillSlot.C];
        if (Skills.Rank(SkillSlot.C) == 0 || !target || !target.TryGetComponent<Mob>(out var mob)) return;
        if ((mob.transform.position - transform.position).sqrMagnitude > (d.range + 3f) * (d.range + 3f)) return;
        mob.Stun(d.duration + 0.5f);
        if (Skills.Route(SkillSlot.C) == 2)
        {
            ServerBuff(Health, BuffKind.DamageTaken, HugTaken, d.duration);
            Health.ServerHeal(Health.MaxHp * HugHeal * Skills.RouteBoost(SkillSlot.C));
        }
        StartCoroutine(Throw(mob));
    }

    IEnumerator Throw(Mob mob)
    {
        var d = Def[SkillSlot.C];
        yield return new WaitForSeconds(d.duration);
        if (!mob || !mob.IsSpawned) yield break;
        mob.Push(transform.forward * 4f);
        Vector3 at = mob.transform.position;
        bool slam = Skills.Route(SkillSlot.C) == 1;
        ServerArea(at, d.amount, d.damage * Skills.DamageScale(SkillSlot.C),
            t => { if (slam && t is Mob m) m.Stun(1.5f * Skills.RouteBoost(SkillSlot.C)); });
        RpcBurst(at, d.amount, FxEvent.Slam);
    }

    // ---------- Ult: guardian form. A: aura for allies. B: rampage shockwaves instead of armor. ----------

    [ServerRpc]
    void CmdUlt()
    {
        var d = Def[SkillSlot.Ult];
        int route = Skills.Route(SkillSlot.Ult);
        if (route != 2) ServerBuff(Health, BuffKind.DamageTaken, d.amount, d.duration);
        if (route == 2) _serverRampageUntil = Time.time + d.duration + 0.5f;
        if (route == 1)
        {
            StartCoroutine(Aura(d));
            RpcZone(transform.position, d.range, d.duration, new Color(0.9f, 0.7f, 0.3f, 0.35f), true);
        }
    }

    IEnumerator Aura(SkillDef d)
    {
        float taken = 1f - AuraTaken * Skills.RouteBoost(SkillSlot.Ult);
        for (float end = Time.time + d.duration; Time.time < end;)
        {
            foreach (var p in AlliesNear(transform.position, d.range))
                if (p != Health) ServerBuff(p, BuffKind.DamageTaken, taken, 0.6f);
            yield return new WaitForSeconds(0.5f);
        }
    }

    public override void ServerOnBasicHit(Damageable target)
    {
        if (Time.time >= _serverRampageUntil || !target) return;
        Vector3 at = target.transform.position;
        ServerArea(at, ShockRadius, Def[SkillSlot.Ult].damage * Skills.DamageScale(SkillSlot.Ult));
        RpcBurst(at, ShockRadius, FxEvent.Stomp);
    }

    // ---------- damage ----------

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => (slot, variant) switch
    {
        (SkillSlot.C, 1) => Def[slot].damage * 2f, // claw on the boss
        _ => Def[slot].damage,
    };

    protected override float ServerSkillStagger(SkillSlot slot, byte variant) => slot switch
    {
        SkillSlot.E => ChargeStagger,
        SkillSlot.C => ClawStagger,
        _ => 0f,
    };

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (slot == SkillSlot.E && target is Mob mob) mob.Stun(1f);
    }

    public override string GaugeText => Time.time < _ultUntil ? $"대지의 수호자  {_ultUntil - Time.time:0.0}s" : null;
}
