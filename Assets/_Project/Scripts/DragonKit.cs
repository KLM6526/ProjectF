using System.Collections;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Dragon (tank, scale counter), 캐릭터 기획 T4. Damage taken or blocked builds heat (0-100); breath spends
/// 50 heat for double damage, the firestorm burns all of it.
/// ponytail: C route A weakens enemies by shielding allies (allies take 20% less) until mobs get an attack multiplier.
/// SkillDef knobs per slot:
/// Attack: amount = route A lifesteal per hit.
/// Q breath: duration, damage per flame, range = reach (base breath 60%).
/// E wing wrap: duration, damage = route B blast base.
/// C intimidate: range = taunt radius / dive distance, duration = taunt time, damage = dive slam.
/// Ult dragon form: duration, damage = per breath flame (firestorm x4 per pulse), range = breath reach.
/// </summary>
public class DragonKit : CharacterKit
{
    const float HeatMax = 100f, HeatSpend = 50f, HeatPerDamage = 0.8f, HeatPerBlocked = 1f;
    const float ClawSpeed = 0.2f, BreathMove = 0.4f, FocusedPartBonus = 1.5f;
    const float HellfireRadius = 3f, HellfireTime = 4f;
    const float WrapReduction = 0.6f, WrapMove = 0.3f, WingRadius = 5f, WingTaken = 0.6f, BlastRadius = 4f;
    const float AweTaken = 0.8f, DiveStagger = 120f;
    const float FormHeal = 0.3f, FormTaken = 0.5f, FormFireGap = 0.15f;
    const float StormRadius = 8f, StormMult = 4f;
    static readonly Color Fire = new(1f, 0.45f, 0.1f);

    float _heat;                                   // owner
    float _breathUntil, _wrapUntil, _blocked, _formUntil, _nextFormFire; // owner

    bool InForm => Time.time < _formUntil;
    public override float MoveSpeed => Time.time < _wrapUntil ? WrapMove : Time.time < _breathUntil ? BreathMove : 1f;
    public override float AttackSpeed => Skills.Route(SkillSlot.Attack) == 1 ? 1f + ClawSpeed * Skills.RouteBoost(SkillSlot.Attack) : 1f;
    public override bool BlocksBasicAttack => InForm || Time.time < _breathUntil || Time.time < _wrapUntil;

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                StartCoroutine(Breath(d));
                return true;
            case SkillSlot.E:
                StartCoroutine(Wrap(d));
                return true;
            case SkillSlot.C:
                if (Skills.Route(SkillSlot.C) == 2) StartCoroutine(Dive(d));
                else
                {
                    Fx.Play(FxEvent.Roar, transform.position + Vector3.down * 0.9f, Flat, d.range * 2f);
                    Hud.Banner("TAUNT");
                    CmdAwe();
                }
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2)
                {
                    Motor.Launch(8f, 1.5f);
                    Hud.Banner("대화염");
                    CmdFirestorm(AimPoint(20f), _heat);
                    _heat = 0f;
                }
                else
                {
                    _formUntil = Time.time + d.duration;
                    CancelAttack();
                    Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                    Hud.Banner("용화");
                    CmdForm();
                }
                return true;
        }
        return false;
    }

    void Update()
    {
        if (!IsOwner || !InForm || !AttackHeld || Time.time < _nextFormFire) return;
        // Dragon form: the basic attack is a breath stream.
        _nextFormFire = Time.time + FormFireGap;
        var u = Def[SkillSlot.Ult];
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Shoot(Muzzle, Quaternion.Euler(0f, Random.Range(-12f, 12f), 0f) * dir * 18f, SkillSlot.Ult, 0, Fire, 0.5f, 0f, u.range / 18f, pierce: true);
    }

    public override float InterceptHit(float damage, Vector3? from)
    {
        if (Time.time < _wrapUntil)
        {
            float blocked = damage * WrapReduction;
            damage -= blocked;
            _blocked += blocked;
            _heat = Mathf.Min(HeatMax, _heat + blocked * HeatPerBlocked);
            Fx.Play(FxEvent.Counter, transform.position + Vector3.up * 0.5f);
        }
        _heat = Mathf.Min(HeatMax, _heat + damage * HeatPerDamage);
        return damage;
    }

    public override void ServerOnBasicHit(Damageable target)
    {
        if (Skills.Route(SkillSlot.Attack) == 1) Health.ServerHeal(Def[SkillSlot.Attack].amount * Skills.RouteBoost(SkillSlot.Attack));
    }

    // ---------- Q: breath. A: leaves hellfire. B: focused long line, part damage. ----------

    IEnumerator Breath(SkillDef d)
    {
        CancelAttack();
        int route = Skills.Route(SkillSlot.Q);
        byte variant = 0;
        if (_heat >= HeatSpend)
        {
            _heat -= HeatSpend;
            variant = 1;
            Hud.Banner("열기 폭발");
        }
        _breathUntil = Time.time + d.duration;
        float speed = route == 2 ? 30f : 16f, reach = route == 2 ? d.range : d.range * 0.6f;
        while (Time.time < _breathUntil && Health.IsAlive)
        {
            Vector3 dir = AimDirection();
            transform.rotation = Quaternion.LookRotation(dir);
            if (route != 2) dir = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * dir;
            Shoot(Muzzle, dir * speed, SkillSlot.Q, variant, Fire, route == 2 ? 0.35f : 0.5f, 0f, reach / speed, pierce: true);
            yield return new WaitForSeconds(0.1f);
        }
        if (route == 1) CmdHellfire(transform.position + transform.forward * reach * 0.7f);
    }

    [ServerRpc]
    void CmdHellfire(Vector3 point)
    {
        if (Skills.Route(SkillSlot.Q) != 1 || Vector3.Distance(point, transform.position) > Def[SkillSlot.Q].range + 3f) return;
        StartCoroutine(Hellfire(point));
    }

    IEnumerator Hellfire(Vector3 point)
    {
        float damage = Def[SkillSlot.Q].damage * Skills.DamageScale(SkillSlot.Q) * Skills.RouteBoost(SkillSlot.Q);
        RpcZone(point, HellfireRadius, HellfireTime, new Color(Fire.r, Fire.g, Fire.b, 0.35f), false);
        for (float t = 0f; t < HellfireTime; t += 0.5f)
        {
            ServerAreaDamage(point, HellfireRadius, damage);
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------- E: wing wrap (blocks build heat). A: shelters allies too. B: blast of the blocked damage. ----------

    IEnumerator Wrap(SkillDef d)
    {
        CancelAttack();
        _wrapUntil = Time.time + d.duration;
        _blocked = 0f;
        Fx.Play(FxEvent.Counter, transform.position + Vector3.up);
        if (Skills.Route(SkillSlot.E) == 1) CmdWings();
        yield return new WaitForSeconds(d.duration);
        if (Skills.Route(SkillSlot.E) == 2 && Health.IsAlive)
        {
            Fx.Play(FxEvent.Explosion, transform.position);
            CmdBlast(_blocked);
        }
    }

    [ServerRpc]
    void CmdWings()
    {
        if (Skills.Route(SkillSlot.E) != 1) return;
        float duration = Def[SkillSlot.E].duration;
        foreach (var p in AlliesNear(transform.position, WingRadius * Skills.RouteBoost(SkillSlot.E)))
            if (p != Health) ServerBuff(p, BuffKind.DamageTaken, WingTaken, duration);
        RpcZone(transform.position, WingRadius, duration, new Color(Fire.r, Fire.g, Fire.b, 0.2f), true);
    }

    [ServerRpc]
    void CmdBlast(float blocked)
    {
        if (Skills.Route(SkillSlot.E) != 2) return;
        float damage = (Def[SkillSlot.E].damage + Mathf.Clamp(blocked, 0f, 300f)) * Skills.DamageScale(SkillSlot.E) * Skills.RouteBoost(SkillSlot.E);
        ServerAreaDamage(transform.position, BlastRadius, damage);
        RpcBurst(transform.position, BlastRadius, FxEvent.Explosion);
    }

    // ---------- C: intimidate (taunt). A: allies take less. B: dive onto a spot, then taunt. ----------

    [ServerRpc]
    void CmdAwe()
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        ServerTaunt(transform.position, d.range, d.duration);
        RpcBurst(transform.position, d.range, FxEvent.Roar);
        if (Skills.Route(SkillSlot.C) != 1) return;
        float taken = Mathf.Max(0.5f, 1f - (1f - AweTaken) * Skills.RouteBoost(SkillSlot.C));
        foreach (var p in AlliesNear(transform.position, d.range)) ServerBuff(p, BuffKind.DamageTaken, taken, d.duration);
    }

    IEnumerator Dive(SkillDef d)
    {
        CancelAttack();
        Vector3 target = AimPoint(d.range);
        Vector3 delta = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (delta.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(delta);
        Hud.Banner("급강하");
        Motor.Launch(6f, 0f);
        Motor.Lunge(delta, delta.magnitude, 0.4f, invulnerable: true);
        yield return new WaitForSeconds(0.45f);
        Fx.Play(FxEvent.Slam, transform.position + Vector3.down * 0.9f, Flat, 8f);
        Shake(0.8f);
        HitSphere(transform.position, 4f, SkillSlot.C, 0, 0.6f);
        CmdAwe();
    }

    // ---------- Ult: dragon form (A: unkillable). B: firestorm from the sky, scaled by heat. ----------

    [ServerRpc]
    void CmdForm()
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        var d = Def[SkillSlot.Ult];
        Health.ServerHeal(Health.MaxHp * FormHeal);
        ServerBuff(Health, BuffKind.DamageTaken, FormTaken, d.duration);
        if (Skills.Route(SkillSlot.Ult) == 1) ServerBuff(Health, BuffKind.Unkillable, 1f, d.duration);
        RpcZone(transform.position, 2f, d.duration, new Color(Fire.r, Fire.g, Fire.b, 0.3f), true);
    }

    [ServerRpc]
    void CmdFirestorm(Vector3 point, float heat)
    {
        if (Skills.Route(SkillSlot.Ult) != 2 || Vector3.Distance(point, transform.position) > 25f) return;
        StartCoroutine(Firestorm(point, Mathf.Clamp(heat, 0f, HeatMax)));
    }

    IEnumerator Firestorm(Vector3 point, float heat)
    {
        var d = Def[SkillSlot.Ult];
        float damage = d.damage * StormMult * (1f + heat / HeatMax) * Skills.DamageScale(SkillSlot.Ult) * Skills.RouteBoost(SkillSlot.Ult);
        RpcZone(point, StormRadius, 1.8f, new Color(Fire.r, Fire.g, Fire.b, 0.35f), false);
        for (int i = 0; i < 3; i++)
        {
            yield return new WaitForSeconds(0.6f);
            ServerAreaDamage(point, StormRadius, damage);
            RpcBurst(point, StormRadius, FxEvent.Explosion);
        }
    }

    // ---------- server damage ----------

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => (slot, variant) switch
    {
        (SkillSlot.Q, _) => Def[slot].damage * (variant == 1 ? 2f : 1f) *
                            (Skills.Route(slot) == 2 && box is BossPart { breakHp: > 0f } ? FocusedPartBonus * Skills.RouteBoost(slot) : 1f),
        _ => Def[slot].damage,
    };

    protected override float ServerSkillStagger(SkillSlot slot, byte variant) => slot == SkillSlot.C ? DiveStagger : 0f;

    public override string GaugeText =>
        InForm ? $"용화 {_formUntil - Time.time:0.0}s  열기 {_heat:0}" : $"열기 {_heat:0}/{HeatMax:0}";
}
