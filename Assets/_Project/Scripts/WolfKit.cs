using System.Collections;
using System.Linq;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Wolf (melee flurry/mobility), design doc 8-8. SkillDef knobs per slot:
/// Q rend dash: range = distance, duration = dash time, amount = tear mark bonus.
/// E roar: range = radius, duration = buff time, amount = self attack-speed bonus.
/// C counter stance: range = counter radius, duration = stance window, damage = counter hit.
/// Ult: duration = frenzy time (base/route A); route B moon strike: damage, range = radius.
/// </summary>
public class WolfKit : CharacterKit
{
    const float FrenzyAttackSpeed = 1.5f, FrenzyMoveSpeed = 1.4f;
    const float HowlBonus = 0.2f, ThreatBonus = 0.25f, TeamBuffRange = 10f, BuffTime = 6f;
    const float BulwarkTaken = 0.3f, ShieldTime = 5f;

    float _roarUntil, _stanceUntil, _frenzyUntil, _frenzyCap; // owner
    bool _stanceUsed;
    float _serverFrenzyUntil, _serverFrenzyCap;               // server

    bool Frenzy => Time.time < _frenzyUntil;
    static readonly Quaternion Flat = Quaternion.Euler(90f, 0f, 0f);

    public override float AttackSpeed =>
        (Time.time < _roarUntil ? 1f + Def[SkillSlot.E].amount : 1f) * (Frenzy ? FrenzyAttackSpeed : 1f);
    public override float MoveSpeed => Frenzy ? FrenzyMoveSpeed : 1f;
    public override bool UseAlternateCombo => base.UseAlternateCombo || Frenzy;
    public override bool ServerAllowsTable(byte table) =>
        base.ServerAllowsTable(table) || (table == 1 && Time.time < _serverFrenzyUntil);

    public override bool Cast(SkillSlot slot)
    {
        switch (slot)
        {
            case SkillSlot.Q:
                StartCoroutine(Rend());
                return true;
            case SkillSlot.E:
                var e = Def[SkillSlot.E];
                _roarUntil = Time.time + e.duration;
                Fx.Play(FxEvent.Roar, transform.position + Vector3.down * 0.9f, Flat, e.range * 2f);
                CmdRoar();
                return true;
            case SkillSlot.C:
                CancelAttack();
                _stanceUntil = Time.time + Def[SkillSlot.C].duration;
                _stanceUsed = false;
                Fx.Play(FxEvent.Counter, transform.position + Vector3.up);
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2)
                    StartCoroutine(MoonStrike());
                else
                {
                    _frenzyUntil = Time.time + Def[SkillSlot.Ult].duration;
                    _frenzyCap = _frenzyUntil + 8f;
                    Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                    Hud.Banner("FRENZY");
                    CmdFrenzy();
                }
                return true;
        }
        return false;
    }

    // Q: dash through enemies hitting three times. Route A (hunt): a hit refunds cooldown.
    // Route B (tear): shorter, marks targets to take more damage (server side).
    IEnumerator Rend()
    {
        CancelAttack();
        var d = Def[SkillSlot.Q];
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        float distance = Skills.Route(SkillSlot.Q) == 2 ? d.range * 0.6f : d.range;
        Motor.Lunge(dir, distance, d.duration, invulnerable: true);
        Fx.Play(FxEvent.Dash, transform.position + Vector3.down * 0.9f, Quaternion.LookRotation(Vector3.down, dir), sound: FxEvent.WolfDash);

        int hits = 0;
        for (int i = 0; i < 3; i++)
        {
            yield return new WaitForSeconds(d.duration / 3f);
            hits += HitSphere(transform.position + Vector3.up + dir * 0.8f, 1.5f, SkillSlot.Q, 0);
        }
        if (hits > 0 && Skills.Route(SkillSlot.Q) == 1)
            Skills.ReduceCooldown(SkillSlot.Q, Mathf.Min(0.9f, 0.5f * Skills.RouteBoost(SkillSlot.Q)));
    }

    // Ult route B: plant, wind up, one huge strike in front.
    IEnumerator MoonStrike()
    {
        CancelAttack();
        var d = Def[SkillSlot.Ult];
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Motor.Locked = true;
        Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
        yield return new WaitForSeconds(0.8f);
        Vector3 center = transform.position + dir * 2f;
        HitSphere(center + Vector3.up, d.range, SkillSlot.Ult, 1, 1.6f);
        Fx.Play(FxEvent.Roar, center + Vector3.down * 0.9f, Flat, d.range * 2f);
        Motor.Locked = false;
    }

    // C: first hit inside the stance is negated and answered with a counter.
    // Route A (riposte): counter grants i-frames and hits twice as hard.
    // Route B (bulwark): every hit in the stance is reduced and the rest becomes a shield.
    public override float InterceptHit(float damage, Vector3? from)
    {
        if (Time.time >= _stanceUntil) return damage;
        int route = Skills.Route(SkillSlot.C);
        if (route == 2)
        {
            float taken = damage * BulwarkTaken;
            Health.CmdGainShield((damage - taken) * Skills.RouteBoost(SkillSlot.C), ShieldTime);
            return taken;
        }
        if (_stanceUsed) return damage;
        _stanceUsed = true;
        _stanceUntil = 0f;
        bool riposte = route == 1;
        if (riposte) Motor.GrantIFrames(Skills.RouteBoost(SkillSlot.C));
        Fx.Play(FxEvent.Counter, transform.position + Vector3.up);
        Hud.Banner("COUNTER");
        HitSphere(transform.position + Vector3.up, Def[SkillSlot.C].range, SkillSlot.C, riposte ? (byte)1 : (byte)0, 0.8f);
        return 0f;
    }

    public override void OwnerOnBasicHit()
    {
        // Ult route A (berserker): each hit extends the frenzy up to a cap.
        if (Frenzy && Skills.Route(SkillSlot.Ult) == 1) _frenzyUntil = Mathf.Min(_frenzyCap, _frenzyUntil + 0.3f);
    }

    [ServerRpc]
    void CmdRoar()
    {
        var d = Def[SkillSlot.E];
        int route = Skills.Route(SkillSlot.E);
        float boost = Skills.RouteBoost(SkillSlot.E);
        foreach (var mob in Mob.Alive.ToArray())
        {
            if ((mob.transform.position - transform.position).sqrMagnitude > d.range * d.range) continue;
            mob.Stun(1f);
            if (route == 2) mob.MarkVulnerable(1f + ThreatBonus * boost, BuffTime);
        }
        if (route == 2)
        {
            var boss = FindAnyObjectByType<Boss>();
            // The boss body is big: measure to its nearest surface, not its pivot.
            if (boss && boss.DistanceTo(transform.position) <= d.range) boss.MarkVulnerable(1f + ThreatBonus * boost, BuffTime);
        }
        if (route == 1)
            foreach (var p in PlayerHealth.All)
                if ((p.transform.position - transform.position).sqrMagnitude <= TeamBuffRange * TeamBuffRange)
                    p.GetComponent<PlayerSkills>().ServerBuffDamage(1f + HowlBonus * boost, BuffTime);
    }

    [ServerRpc]
    void CmdFrenzy()
    {
        // Small grace for latency between the owner starting it and the server hearing about it.
        _serverFrenzyUntil = Time.time + Def[SkillSlot.Ult].duration + 0.5f;
        _serverFrenzyCap = _serverFrenzyUntil + 8f;
    }

    public override void ServerOnBasicHit(Damageable target)
    {
        if (Time.time >= _serverFrenzyUntil || Skills.Route(SkillSlot.Ult) != 1) return;
        Health.ServerHeal(Health.MaxHp * 0.03f * Skills.RouteBoost(SkillSlot.Ult));
        _serverFrenzyUntil = Mathf.Min(_serverFrenzyCap, _serverFrenzyUntil + 0.3f);
    }

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => slot switch
    {
        SkillSlot.C when variant == 1 => Def[slot].damage * 2f * Skills.RouteBoost(slot),
        SkillSlot.Ult => Def[slot].damage * Skills.RouteBoost(slot),
        _ => Def[slot].damage,
    };

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (slot == SkillSlot.Q && Skills.Route(slot) == 2)
            target.MarkVulnerable(1f + Def[slot].amount * Skills.RouteBoost(slot), 5f);
    }
}
