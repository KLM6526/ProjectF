using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Lion (spare tank, war banner), 캐릭터 기획 7장. King's side: each ally within 8m cuts the lion's damage
/// taken by 5%. Buffs the whole team: banner, march, dash to an ally's side.
/// SkillDef knobs per slot:
/// Attack: damage = route A thrust, amount = route B shield per hit.
/// Q roar: range, duration = taunt time.
/// E banner: range = aura radius, duration, amount = damage bonus.
/// C to your side: range = dash reach, duration = oath / pact time, amount = shield.
/// Ult king's march: range = aura radius, duration.
/// </summary>
public class LionKit : CharacterKit
{
    const float SideRadius = 8f, SidePerAlly = 0.05f;
    const float RoarHalfAngle = 60f, RoarStun = 0.8f, MajestyMark = 0.15f;
    const float BannerHaste = 0.15f, GuardTaken = 0.8f, GuardRegen = 3f;
    const float OathTaken = 0.5f, PactBonus = 0.25f;
    const float MarchBonus = 0.25f, MarchTaken = 0.75f, KingBonus = 0.3f, KingTaken = 0.7f, KingTaunt = 2f;
    static readonly Color Gold = new(1f, 0.8f, 0.25f, 0.3f);

    float _nextSideTick, _oathUntil, _kingUntil; // server
    PlayerHealth _oathAlly;                      // server

    public override void OnStartServer()
    {
        base.OnStartServer();
        PlayerHealth.ServerDamaged += OnAllyDamaged;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        PlayerHealth.ServerDamaged -= OnAllyDamaged;
    }

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                Fx.Play(FxEvent.Roar, transform.position + Vector3.down * 0.9f, Flat, d.range * 2f);
                Hud.Banner("사자후");
                CmdRoar(AimDirection());
                return true;
            case SkillSlot.E:
                Hud.Banner("전장의 깃발");
                CmdBanner();
                return true;
            case SkillSlot.C:
                StartCoroutine(ToSide(d));
                return true;
            case SkillSlot.Ult:
                Hud.Banner(Skills.Route(SkillSlot.Ult) == 2 ? "사자왕" : "왕의 행진");
                Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                CmdMarch();
                return true;
        }
        return false;
    }

    // ---------- passive: king's side ----------

    void Update()
    {
        if (!IsServerInitialized || Time.time < _nextSideTick || !Health.IsAlive) return;
        _nextSideTick = Time.time + 0.5f;
        int allies = AlliesNear(transform.position, SideRadius).Count - 1;
        if (allies > 0) ServerBuff(Health, BuffKind.DamageTaken, 1f - SidePerAlly * allies, 0.6f);
    }

    // ---------- basic attack: A charging thrust on the third swing, B shields allies on hit ----------

    public override void OwnerOnSwing(byte table, int step, bool last)
    {
        if (table != 1 || !last) return;
        Motor.Lunge(transform.forward, 2.5f, 0.15f, invulnerable: false);
        var once = new HashSet<Damageable>();
        HitSphere(transform.position + transform.forward * 2f, 1.2f, SkillSlot.Attack, 1, 0.5f, once);
        HitSphere(transform.position + transform.forward * 3.5f, 1.2f, SkillSlot.Attack, 1, 0.5f, once);
    }

    public override void ServerOnBasicHit(Damageable target)
    {
        if (Time.time < _kingUntil) KingTauntOn(target);
        if (Skills.Route(SkillSlot.Attack) != 2) return;
        float shield = Def[SkillSlot.Attack].amount * Skills.RouteBoost(SkillSlot.Attack);
        foreach (var p in AlliesNear(transform.position, 6f)) p.ServerGainShield(shield, 4f);
    }

    // ---------- Q: roar (frontal taunt + flinch). A: full circle. B: majesty (taunted take more). ----------

    [ServerRpc]
    void CmdRoar(Vector3 dir)
    {
        if (Skills.Rank(SkillSlot.Q) == 0) return;
        var d = Def[SkillSlot.Q];
        int route = Skills.Route(SkillSlot.Q);
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        float range = d.range * (route == 1 ? Skills.RouteBoost(SkillSlot.Q) : 1f);
        bool InFront(Vector3 p)
        {
            Vector3 to = Vector3.ProjectOnPlane(p - transform.position, Vector3.up);
            return route == 1 || to.sqrMagnitude < 1f || Vector3.Angle(dir, to) <= RoarHalfAngle;
        }
        foreach (var mob in Mob.Alive)
        {
            if (Vector3.Distance(mob.transform.position, transform.position) > range || !InFront(mob.transform.position)) continue;
            mob.Taunt(transform, d.duration);
            mob.Stun(RoarStun);
            if (route == 2) mob.MarkVulnerable(1f + MajestyMark * Skills.RouteBoost(SkillSlot.Q), d.duration);
        }
        var boss = Guardian;
        if (boss && boss.IsAwake && boss.DistanceTo(transform.position) <= range && InFront(boss.transform.position))
        {
            boss.ServerTaunt(NetworkObject, d.duration);
            if (route == 2) boss.MarkVulnerable(1f + MajestyMark * Skills.RouteBoost(SkillSlot.Q), d.duration);
        }
        RpcBurst(transform.position, range, FxEvent.Roar);
    }

    // ---------- E: war banner. A: march banner (speeds too). B: guard banner (less damage + regen). ----------

    [ServerRpc]
    void CmdBanner()
    {
        if (Skills.Rank(SkillSlot.E) == 0) return;
        StartCoroutine(Banner(transform.position));
    }

    IEnumerator Banner(Vector3 point)
    {
        var d = Def[SkillSlot.E];
        int route = Skills.Route(SkillSlot.E);
        float boost = Skills.RouteBoost(SkillSlot.E);
        RpcBlock(PrimitiveType.Cylinder, point + Vector3.up * 1.5f, Quaternion.identity, new Vector3(0.15f, 1.5f, 0.15f),
            new Color(Gold.r, Gold.g, Gold.b), d.duration, false);
        RpcZone(point, d.range, d.duration, Gold, false);
        for (float t = 0f; t < d.duration; t += 0.5f)
        {
            foreach (var p in AlliesNear(point, d.range))
            {
                if (route == 2)
                {
                    ServerBuff(p, BuffKind.DamageTaken, Mathf.Max(0.5f, 1f - (1f - GuardTaken) * boost), 0.6f);
                    ServerHealAlly(p, GuardRegen * 0.5f * boost);
                    continue;
                }
                if (p.TryGetComponent<PlayerSkills>(out var skills)) skills.ServerBuffDamage(1f + d.amount, 0.6f);
                if (route != 1) continue;
                ServerBuff(p, BuffKind.AttackSpeed, 1f + BannerHaste * boost, 0.6f);
                ServerBuff(p, BuffKind.MoveSpeed, 1f + BannerHaste * boost, 0.6f);
            }
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------- C: to your side (dash to the nearest ally, shield both). A: oath (share their hits). B: pact. ----------

    IEnumerator ToSide(SkillDef d)
    {
        CancelAttack();
        var ally = PlayerHealth.All
            .Where(p => p != Health && p.IsAlive && Vector3.Distance(p.transform.position, transform.position) <= d.range)
            .OrderBy(p => (p.transform.position - transform.position).sqrMagnitude)
            .FirstOrDefault();
        if (ally)
        {
            Vector3 to = Vector3.ProjectOnPlane(ally.transform.position - transform.position, Vector3.up);
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            Motor.Lunge(to, Mathf.Max(0f, to.magnitude - 1.5f), 0.3f, invulnerable: true);
            yield return new WaitForSeconds(0.3f);
        }
        Fx.Play(FxEvent.Counter, transform.position + Vector3.up);
        CmdBeside(ally ? ally.NetworkObject : null);
    }

    [ServerRpc]
    void CmdBeside(NetworkObject target)
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        float shield = d.amount * Skills.DamageScale(SkillSlot.C);
        Health.ServerGainShield(shield, d.duration);
        if (!target || !target.TryGetComponent<PlayerHealth>(out var p) || p == Health) return;
        p.ServerGainShield(shield, d.duration);
        RpcLink(NetworkObject, target, Gold, d.duration);
        switch (Skills.Route(SkillSlot.C))
        {
            case 1:
                _oathAlly = p;
                _oathUntil = Time.time + d.duration;
                ServerBuff(p, BuffKind.DamageTaken, OathTaken, d.duration);
                break;
            case 2:
                float bonus = 1f + PactBonus * Skills.RouteBoost(SkillSlot.C);
                Skills.ServerBuffDamage(bonus, d.duration);
                if (p.TryGetComponent<PlayerSkills>(out var skills)) skills.ServerBuffDamage(bonus, d.duration);
                break;
        }
    }

    /// <summary>Server, oath: the lion takes the half its sworn ally was spared.</summary>
    void OnAllyDamaged(PlayerHealth p, float damage)
    {
        if (p != _oathAlly || Time.time >= _oathUntil || !Health.IsAlive) return;
        Health.ServerTakeDamage(damage);
    }

    // ---------- Ult: king's march (team aura). A: no one goes down. B: lion king (huge, every hit taunts). ----------

    [ServerRpc]
    void CmdMarch()
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        var d = Def[SkillSlot.Ult];
        if (Skills.Route(SkillSlot.Ult) == 2)
        {
            _kingUntil = Time.time + d.duration;
            Skills.ServerBuffDamage(1f + KingBonus * Skills.RouteBoost(SkillSlot.Ult), d.duration);
            ServerBuff(Health, BuffKind.DamageTaken, KingTaken, d.duration);
            RpcZone(transform.position, 1.5f, d.duration, Gold, true); // ponytail: aura stands in for growing (CharacterController scale)
            return;
        }
        StartCoroutine(March(d));
    }

    IEnumerator March(SkillDef d)
    {
        bool guard = Skills.Route(SkillSlot.Ult) == 1;
        RpcZone(transform.position, d.range, d.duration, Gold, true);
        for (float t = 0f; t < d.duration; t += 0.5f)
        {
            foreach (var p in AlliesNear(transform.position, d.range))
            {
                if (p.TryGetComponent<PlayerSkills>(out var skills)) skills.ServerBuffDamage(1f + MarchBonus, 0.6f);
                ServerBuff(p, BuffKind.DamageTaken, MarchTaken, 0.6f);
                if (guard) ServerBuff(p, BuffKind.Unkillable, 1f, 0.6f);
            }
            yield return new WaitForSeconds(0.5f);
        }
    }

    [Server]
    void KingTauntOn(Damageable target)
    {
        if (target is Mob mob) mob.Taunt(transform, KingTaunt);
        else if (target is Boss boss) boss.ServerTaunt(NetworkObject, KingTaunt);
    }

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (Time.time < _kingUntil) KingTauntOn(target);
    }

    protected override float ServerSkillStagger(SkillSlot slot, byte variant) => slot == SkillSlot.Attack ? 80f : 0f;
}
