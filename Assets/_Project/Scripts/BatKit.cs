using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Bat (healer, blood linker), 캐릭터 기획 H5. Sonic bolts drain: part of the damage heals the bat and any
/// ally it is linked to. Route A bolts bounce between enemies; route B holds a short sonic beam.
/// SkillDef knobs per slot:
/// Attack: damage, range, duration = seconds between bolts.
/// Q blood link: range, duration, damage per second (healed to the linked allies).
/// E swarm: duration, damage = route A drain per touch.
/// C echo: range = scream radius, duration, amount = weak point bonus.
/// Ult blood moon: range = radius, duration, damage per second (healed back to the team).
/// </summary>
public class BatKit : CasterKit
{
    const float BoltSpeed = 26f, BounceRange = 8f, BeamRate = 2.5f, BeamReach = 0.7f, BeamMove = 0.6f;
    const float Drain = 0.2f, BeamDrain = 0.35f, VampireDrain = 1f;
    const float SwarmSpeed = 1.8f, SwarmRadius = 1.5f, RescueRadius = 3f, RescueStep = 0.5f;
    const float WallTime = 3f, ScreamStun = 2f, ContractShieldTime = 5f;
    static readonly Color Sonic = new(0.7f, 0.5f, 1f);
    static readonly Color Blood = new(0.8f, 0.1f, 0.15f, 0.35f);

    float _swarmUntil, _vampUntil;                    // owner
    readonly List<PlayerHealth> _links = new();       // server: allies fed by the link
    float _linkUntil, _serverVampUntil;               // server

    bool Swarming => Time.time < _swarmUntil;
    bool Beam => Skills.Route(SkillSlot.Attack) == 2;
    public override float AttackSpeed => Beam ? BeamRate : 1f;
    public override float MoveSpeed => Swarming ? SwarmSpeed : Beam && AttackHeld ? BeamMove : 1f;
    protected override bool CanFire => base.CanFire && !Swarming;

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                var enemy = LinkTarget(d.range);
                if (!enemy) return false;
                CmdLink(enemy.NetworkObject);
                return true;
            case SkillSlot.E:
                StartCoroutine(Swarm(d));
                return true;
            case SkillSlot.C:
                Fx.Play(FxEvent.Roar, transform.position + Vector3.down * 0.9f, Flat, d.range * 2f);
                Hud.Banner("반향 탐지");
                CmdEcho(AimDirection());
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2)
                {
                    _vampUntil = Time.time + d.duration;
                    Motor.Launch(4f, d.duration);
                    Hud.Banner("흡혈귀");
                }
                else Hud.Banner("핏빛 달");
                CmdUlt();
                return true;
        }
        return false;
    }

    // ---------- basic attack: sonic bolts (A: bounce), B: sonic beam ----------

    protected override void FireBasic()
    {
        var a = Def[SkillSlot.Attack];
        if (Beam)
        {
            var (box, point) = AimRay(a.range * BeamReach);
            Tracer.Draw(Muzzle, point);
            if (!box) return;
            box.Flash(0.03f, 0f);
            CmdSkillHit(box.Owner.NetworkObject, box.Index, SkillSlot.Attack, 1);
            return;
        }
        var p = Shoot(Muzzle, AimVelocity(BoltSpeed, a.range), SkillSlot.Attack, 0, Sonic, 0.3f, 0f, a.range / BoltSpeed);
        if (Skills.Route(SkillSlot.Attack) == 1) Resonate(p, 3);
    }

    /// <summary>Owner: on a hit, the bolt jumps on to the nearest other enemy (route A).</summary>
    void Resonate(PlayerProjectile p, int bounces)
    {
        var hit = p.OnEnemy;
        p.OnEnemy = (box, point) =>
        {
            bool stop = hit(box, point);
            if (bounces <= 0) return stop;
            Hurtbox next = null;
            float best = BounceRange * BounceRange;
            foreach (var col in Physics.OverlapSphere(point, BounceRange))
            {
                if (!col.TryGetComponent<Hurtbox>(out var other) || !other.Hittable || other.Owner == box.Owner) continue;
                float d = (col.ClosestPoint(point) - point).sqrMagnitude;
                if (d < best) { best = d; next = other; }
            }
            if (!next) return stop;
            Vector3 to = next.Collider.bounds.center - point;
            var b = Shoot(point + to.normalized * 0.5f, to.normalized * BoltSpeed, SkillSlot.Attack, 0, Sonic, 0.25f, 0f, to.magnitude / BoltSpeed + 0.2f);
            Resonate(b, bounces - 1);
            return stop;
        };
    }

    // ---------- Q: blood link (enemy → nearest ally). A: two allies share it. B: double drain, bat only. ----------

    /// <summary>Owner: the enemy under the crosshair, else the lock-on target, else the nearest one in range.</summary>
    Damageable LinkTarget(float range)
    {
        var (box, _) = AimRay(range);
        if (box) return box.Owner;
        var lockOn = GetComponent<LockOn>();
        if (lockOn && lockOn.Target) return lockOn.Target.Owner;
        return Physics.OverlapSphere(transform.position, range)
            .Select(c => c.GetComponent<Hurtbox>())
            .Where(b => b && b.Hittable)
            .OrderBy(b => (b.Collider.ClosestPoint(transform.position) - transform.position).sqrMagnitude)
            .Select(b => b.Owner)
            .FirstOrDefault();
    }

    [ServerRpc]
    void CmdLink(NetworkObject enemyObject)
    {
        if (Skills.Rank(SkillSlot.Q) == 0 || !enemyObject || !enemyObject.TryGetComponent<Damageable>(out var enemy)) return;
        var d = Def[SkillSlot.Q];
        if (enemy.DistanceTo(transform.position) > d.range + 5f) return;
        int route = Skills.Route(SkillSlot.Q);
        _links.Clear();
        if (route != 2)
            _links.AddRange(PlayerHealth.All
                .Where(p => p != Health && p.IsAlive)
                .OrderBy(p => (p.transform.position - transform.position).sqrMagnitude)
                .Take(route == 1 ? 2 : 1));
        if (_links.Count == 0) _links.Add(Health);
        _linkUntil = Time.time + d.duration;
        foreach (var p in _links) RpcLink(enemyObject, p.NetworkObject, Blood, d.duration);
        StartCoroutine(Link(enemy, d, route));
    }

    IEnumerator Link(Damageable enemy, SkillDef d, int route)
    {
        float damage = d.damage * Skills.DamageScale(SkillSlot.Q) * (route == 2 ? 2f * Skills.RouteBoost(SkillSlot.Q) : 1f);
        for (float t = 0f; t < d.duration; t += 1f)
        {
            yield return new WaitForSeconds(1f);
            if (!enemy || !enemy.isActiveAndEnabled || enemy.HpFraction <= 0f || enemy.NearestBox(transform.position) is not int box) break;
            DamageRules.PlayerHit(gameObject, enemy, box, damage);
            foreach (var p in _links) ServerHealAlly(p, damage / _links.Count);
        }
    }

    // ---------- E: swarm (untouchable, fast). A: drains what it passes. B: lifts a downed ally on arrival. ----------

    IEnumerator Swarm(SkillDef d)
    {
        _swarmUntil = Time.time + d.duration;
        Motor.GrantIFrames(d.duration);
        CmdHidden(true);
        var once = new HashSet<Damageable>();
        while (Swarming)
        {
            if (Skills.Route(SkillSlot.E) == 1) HitSphere(transform.position, SwarmRadius, SkillSlot.E, 0, 0.1f, once);
            yield return new WaitForSeconds(0.2f);
        }
        CmdHidden(false);
        if (Skills.Route(SkillSlot.E) == 2) CmdRescue();
    }

    [ServerRpc]
    void CmdRescue()
    {
        if (Skills.Route(SkillSlot.E) != 2) return;
        foreach (var p in DownedNear(transform.position, RescueRadius))
            p.ServerAddReviveProgress(RescueStep * Skills.RouteBoost(SkillSlot.E), 0.5f);
    }

    // ---------- C: echo (weak points). A: sound wall blocks shots. B: scream stuns mobs. ----------

    [ServerRpc]
    void CmdEcho(Vector3 dir)
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        ServerRevealWeakPoints(1f + d.amount, d.duration);
        int route = Skills.Route(SkillSlot.C);
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        if (route == 1)
            RpcBlock(PrimitiveType.Cube, transform.position + dir * 3f + Vector3.up * 0.3f, Quaternion.LookRotation(dir),
                new Vector3(6f * Skills.RouteBoost(SkillSlot.C), 2.5f, 0.4f), new Color(Sonic.r, Sonic.g, Sonic.b, 0.3f), WallTime, true);
        if (route == 2)
            ServerArea(transform.position, d.range, 0f, t => { if (t is Mob mob) mob.Stun(ScreamStun * Skills.RouteBoost(SkillSlot.C)); });
        RpcBurst(transform.position, d.range, FxEvent.Roar);
    }

    // ---------- Ult: blood moon (team heal from area drain). A: overheal becomes shield. B: vampire (self). ----------

    [ServerRpc]
    void CmdUlt()
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        var d = Def[SkillSlot.Ult];
        if (Skills.Route(SkillSlot.Ult) == 2) _serverVampUntil = Time.time + d.duration;
        else StartCoroutine(BloodMoon(transform.position, d));
    }

    IEnumerator BloodMoon(Vector3 center, SkillDef d)
    {
        bool contract = Skills.Route(SkillSlot.Ult) == 1;
        float damage = d.damage * Skills.DamageScale(SkillSlot.Ult);
        RpcZone(center, d.range, d.duration, Blood, false);
        for (float t = 0f; t < d.duration; t += 1f)
        {
            int struck = 0;
            ServerArea(center, d.range, damage, _ => struck++);
            var team = PlayerHealth.All.Where(p => p.IsAlive).ToList();
            var match = GuardianMatch.Instance;
            int heroes = match && match.Active ? match.Actors.Count(a => a.team == 0 && a.IsHero && a.Alive) : 0;
            float share = team.Count + heroes > 0 ? damage * struck / (team.Count + heroes) : 0f;
            if (heroes > 0)
                foreach (var a in match.Actors)
                    if (a.team == 0 && a.IsHero && a.Alive) a.Heal(share);
            foreach (var p in team)
            {
                float overflow = share - (p.MaxHp - p.Hp);
                ServerHealAlly(p, share);
                if (contract && overflow > 0f) p.ServerGainShield(overflow * Skills.RouteBoost(SkillSlot.Ult), ContractShieldTime);
            }
            yield return new WaitForSeconds(1f);
        }
    }

    // ---------- server ----------

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) =>
        slot == SkillSlot.Attack && variant == 1 ? Def[slot].damage / BeamRate * 1.2f : Def[slot].damage;

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (slot != SkillSlot.Attack && slot != SkillSlot.E) return;
        float dealt = ServerSkillDamage(slot, variant, null) * Skills.DamageScale(slot);
        if (Time.time < _serverVampUntil)
        {
            ServerHealAlly(Health, dealt * VampireDrain);
            return;
        }
        float heal = dealt * (variant == 1 ? BeamDrain : Drain);
        ServerHealAlly(Health, heal);
        if (Time.time < _linkUntil)
            foreach (var p in _links)
                if (p != Health && p.IsAlive) ServerHealAlly(p, heal);
    }

    public override string GaugeText =>
        Time.time < _vampUntil ? $"흡혈귀 {_vampUntil - Time.time:0.0}s" : Swarming ? "박쥐 떼" : null;
}
