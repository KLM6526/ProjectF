using System.Collections;
using System.Linq;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Deer (healer, forest zones), 캐릭터 기획 H1. Basic attack: thorn seeds that heal the nearest ally on hit.
/// SkillDef knobs per slot:
/// Attack: damage, range, duration = fire interval, amount = heal on hit.
/// Q forest: range = radius, duration, amount = heal per tick (0.5 s).
/// E roots: range = radius, duration = root time, damage = route B poison, amount = boss vulnerability.
/// C leap: range = distance, duration = leap time, damage = route B hoof shock, amount = route A shield (max HP).
/// Ult world tree: range = radius, duration, amount = heal per tick, damage = route B branch hit per tick.
/// </summary>
public class DeerKit : CasterKit
{
    static readonly Color Seed = new(0.5f, 0.95f, 0.4f), Heal = new(0.4f, 1f, 0.5f, 0.35f), Root = new(0.55f, 0.4f, 0.2f, 0.45f);
    const float SeedSpeed = 30f, FanRange = 12f, SeedBloomRadius = 5f, SeedBloomDelay = 3f;
    const float GrowthHeal = 1.3f, GrowthMove = 1.2f, WalkingRadius = 3f;
    const float LandRadius = 2.5f, LandHeal = 2f, LandTime = 3f;

    protected override void FireBasic()
    {
        var d = Def[SkillSlot.Attack];
        int route = Skills.Route(SkillSlot.Attack);
        if (route == 2)
        {
            // Route B (thorn thicket): short fan of three.
            Vector3 v = AimVelocity(SeedSpeed, FanRange);
            for (int i = -1; i <= 1; i++)
                Shoot(Muzzle, Quaternion.AngleAxis(i * 10f, Vector3.up) * v, SkillSlot.Attack, 2, Seed, 0.22f, life: FanRange / SeedSpeed);
        }
        else Shoot(Muzzle, AimVelocity(SeedSpeed, d.range), SkillSlot.Attack, (byte)route, Seed, 0.25f, life: d.range / SeedSpeed);
    }

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                CmdForest(AimPoint(20f));
                return true;
            case SkillSlot.E:
                CmdRoots(AimPoint(20f));
                return true;
            case SkillSlot.C:
                StartCoroutine(Leap(d));
                return true;
            case SkillSlot.Ult:
                Hud.Banner("WORLD TREE");
                CmdTree(transform.position);
                return true;
        }
        return false;
    }

    // ---------- basic attack: heal on hit ----------

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (slot != SkillSlot.Attack) return;
        var d = Def[SkillSlot.Attack];
        // The nearest other ally (yourself when alone).
        var ally = PlayerHealth.All.Where(p => p != Health && p.IsAlive)
            .OrderBy(p => (p.transform.position - transform.position).sqrMagnitude).FirstOrDefault() ?? Health;
        float amount = variant == 2 ? d.amount * 0.5f : d.amount;
        GuardianActor nearest = null;
        float best = d.range * d.range;
        var match = GuardianMatch.Instance;
        if (match && match.Active)
            foreach (var bot in match.Actors)
            {
                float distance = (bot.transform.position - transform.position).sqrMagnitude;
                if (bot.team != 0 || !bot.IsHero || !bot.Alive || bot.Hp >= bot.maxHp || distance >= best) continue;
                nearest = bot;
                best = distance;
            }
        if (nearest) nearest.Heal(amount); else ServerHealAlly(ally, amount);
        if (variant == 1 && target) StartCoroutine(Bloom(target.transform.position)); // route A: life seed
    }

    IEnumerator Bloom(Vector3 at)
    {
        yield return new WaitForSeconds(SeedBloomDelay);
        float heal = Def[SkillSlot.Attack].amount * 2f * Skills.RouteBoost(SkillSlot.Attack);
        HealBotsNear(at, SeedBloomRadius, heal);
        foreach (var p in AlliesNear(at, SeedBloomRadius)) ServerHealAlly(p, heal);
        RpcBurst(at, SeedBloomRadius, FxEvent.LevelUp);
    }

    // ---------- Q: healing forest. A: grows (more heal + speed). B: walks with the deer. ----------

    [ServerRpc]
    void CmdForest(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.Q) == 0) return;
        var d = Def[SkillSlot.Q];
        int route = Skills.Route(SkillSlot.Q);
        bool walking = route == 2;
        float radius = walking ? WalkingRadius : d.range;
        if ((at - transform.position).sqrMagnitude > 25f * 25f) at = transform.position;
        RpcZone(walking ? transform.position : at, radius, d.duration, Heal, walking);
        StartCoroutine(Forest(at, radius, walking, route == 1));
    }

    IEnumerator Forest(Vector3 at, float radius, bool walking, bool growth)
    {
        var d = Def[SkillSlot.Q];
        float boost = Skills.RouteBoost(SkillSlot.Q);
        for (float end = Time.time + d.duration; Time.time < end;)
        {
            Vector3 c = walking ? transform.position : at;
            HealBotsNear(c, radius, d.amount * (growth ? GrowthHeal * boost : 1f));
            foreach (var p in AlliesNear(c, radius))
            {
                ServerHealAlly(p, d.amount * (growth ? GrowthHeal * boost : 1f));
                if (growth) ServerBuff(p, BuffKind.MoveSpeed, GrowthMove, 0.6f);
            }
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------- E: roots. A: wider. B: poison thorns. ----------

    [ServerRpc]
    void CmdRoots(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.E) == 0) return;
        var d = Def[SkillSlot.E];
        int route = Skills.Route(SkillSlot.E);
        float boost = Skills.RouteBoost(SkillSlot.E);
        float radius = d.range * (route == 1 ? 1.5f * boost : 1f);
        float poison = d.damage * boost * Skills.DamageScale(SkillSlot.E);
        ServerArea(at, radius, 0f, t =>
        {
            if (t is Mob mob) mob.Stun(d.duration);
            if (t is Boss boss)
            {
                boss.ServerSlow(1.25f, d.duration * 2f);
                boss.MarkVulnerable(1f + d.amount, d.duration * 2f);
            }
            if (route == 2) t.ServerBurn(poison, 3f);
        });
        RpcZone(at, radius, d.duration, Root, false);
    }

    // ---------- C: leap. A: toward an ally and shield them. B: hoof shock on landing. ----------

    IEnumerator Leap(SkillDef d)
    {
        CancelAttack();
        var ally = Skills.Route(SkillSlot.C) == 1 ? AimAlly(15f) : Health;
        Vector3 dir, delta = ally.transform.position - transform.position;
        float distance = d.range;
        if (ally != Health)
        {
            dir = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
            distance = Mathf.Clamp(delta.magnitude - 1.2f, 0.5f, 15f);
        }
        else dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Motor.Lunge(dir, distance, d.duration, invulnerable: true);
        Motor.Launch(6f, 0f);
        yield return new WaitForSeconds(d.duration);
        CmdLand(transform.position, ally != Health ? ally.NetworkObject : null);
    }

    [ServerRpc]
    void CmdLand(Vector3 at, NetworkObject ally)
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        float boost = Skills.RouteBoost(SkillSlot.C);
        at = GroundSurface(at);
        RpcZone(at, LandRadius, LandTime, Heal, false);
        StartCoroutine(Patch(at));
        if (Skills.Route(SkillSlot.C) == 1 && ally && ally.TryGetComponent<PlayerHealth>(out var p))
            p.ServerGainShield(p.MaxHp * d.amount * boost, 5f);
        if (Skills.Route(SkillSlot.C) == 2)
        {
            ServerArea(at, 3f, d.damage * Skills.DamageScale(SkillSlot.C) * boost, t =>
            {
                if (t is Mob mob) mob.Push(Vector3.ProjectOnPlane(mob.transform.position - at, Vector3.up).normalized * 3f);
            });
            RpcBurst(at, 3f, FxEvent.Stomp);
        }
    }

    IEnumerator Patch(Vector3 at)
    {
        for (float end = Time.time + LandTime; Time.time < end;)
        {
            HealBotsNear(at, LandRadius, LandHeal);
            foreach (var p in AlliesNear(at, LandRadius)) ServerHealAlly(p, LandHeal);
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------- Ult: world tree. A: instantly revives the downed inside. B: half heal, branches strike. ----------

    [ServerRpc]
    void CmdTree(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        var d = Def[SkillSlot.Ult];
        at = GroundSurface(at);
        RpcBlock(PrimitiveType.Cylinder, at + Vector3.up * 2f, Quaternion.identity, new Vector3(1.2f, 2f, 1.2f), new Color(0.45f, 0.3f, 0.15f), d.duration, false);
        RpcBlock(PrimitiveType.Sphere, at + Vector3.up * 4.5f, Quaternion.identity, Vector3.one * 4f, new Color(0.3f, 0.75f, 0.3f), d.duration, false);
        RpcZone(at, d.range, d.duration, Heal, false);
        StartCoroutine(Tree(at));
    }

    IEnumerator Tree(Vector3 at)
    {
        var d = Def[SkillSlot.Ult];
        int route = Skills.Route(SkillSlot.Ult);
        float boost = Skills.RouteBoost(SkillSlot.Ult);
        for (float end = Time.time + d.duration; Time.time < end;)
        {
            HealBotsNear(at, d.range, d.amount * (route == 2 ? 0.5f : 1f));
            foreach (var p in AlliesNear(at, d.range)) ServerHealAlly(p, d.amount * (route == 2 ? 0.5f : 1f));
            foreach (var p in DownedNear(at, d.range))
                p.ServerAddReviveProgress(route == 1 ? 1f : 0.1f * boost, 0.5f);
            if (route == 2) ServerArea(at, d.range, d.damage * boost * Skills.DamageScale(SkillSlot.Ult));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
