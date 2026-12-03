using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Owl (healer, heal-bolt sniper), 캐릭터 기획 H3. Shares the hawk's rifle: a bolt that stops on a teammate
/// heals them (or pushes a revive along), one on an enemy hurts. Route A doubles zoomed heals and hits weak
/// points harder (rifle profile); route B's scatter bolts splash heal and damage where they land.
/// ponytail: night vision (ally HP / weak point overlay while zoomed) waits for real UI; owl eye flashes weak points.
/// SkillDef knobs per slot:
/// Attack: amount = heal per bolt, range = route B splash radius, damage = route B splash damage.
/// Q sleep dart: range, duration = sleep, amount = boss pattern gap multiplier.
/// E feather shield: range, duration, amount = shield.
/// C owl eye: duration, amount = weak point bonus (route B: mark bonus).
/// Ult full moon: duration, range = judgement reach, amount = heal per shot, damage = splash per shot (judgement x8).
/// </summary>
public class OwlKit : CharacterKit
{
    const float AimMoveMult = 0.6f, ReviveStep = 0.1f;
    const float SpreadRadius = 5f, AwakenSpeed = 0.25f, AwakenTime = 6f;
    const float StormRadius = 4f, StormDamage = 25f, WiseCrit = 0.2f;
    const float ForesightExtra = 0.3f, MarkBonus = 0.2f;
    const float MoonRise = 6f, MoonSplash = 4f, MoonHealMult = 1.5f, RainRadius = 12f, JudgeMult = 8f;
    static readonly Color Moon = new(0.85f, 0.9f, 1f, 0.3f);

    RifleWeapon _rifle;
    float _serverMoonUntil;                                           // server
    readonly Dictionary<PlayerHealth, float> _stormShields = new();  // server: route A shields until

    public override bool RifleHitsAllies => true;
    public override float MoveSpeed => _rifle.Aiming ? AimMoveMult : 1f;
    public override bool HoldsFacing => _rifle.Aiming || Time.time - _rifle.LastShotTime < 0.4f;

    protected override void Awake()
    {
        base.Awake();
        _rifle = GetComponent<RifleWeapon>();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        PlayerHealth.ServerShieldBroken += OnShieldBroken;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        PlayerHealth.ServerShieldBroken -= OnShieldBroken;
    }

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                if (Skills.Route(SkillSlot.Q) == 2 && AimAlly(d.range, 8f) is var mate && mate != Health)
                {
                    Tracer.DrawWeapon(_rifle.MuzzlePosition, mate.transform.position + Vector3.up, true);
                    Fx.Play(FxEvent.OwlBolt, _rifle.MuzzlePosition);
                    CmdAwaken(mate.NetworkObject);
                    return true;
                }
                var (box, point, _) = _rifle.ResolveShot(Motor.Cam.forward,d.range);
                Tracer.DrawWeapon(_rifle.MuzzlePosition, point, true);
                Fx.Play(FxEvent.OwlBolt, _rifle.MuzzlePosition);
                CmdDart(box ? box.Owner.NetworkObject : null, point);
                return true;
            case SkillSlot.E:
                Fx.Play(FxEvent.OwlWard, Muzzle);
                CmdFeather(AimAlly(d.range).NetworkObject);
                return true;
            case SkillSlot.C:
                var (marked, _) = AimRay(60f);
                Hud.Banner("올빼미 눈");
                CmdEye(marked ? marked.Owner.NetworkObject : null);
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2) Judgement(d);
                else
                {
                    Motor.Launch(MoonRise, d.duration);
                    Hud.Banner("만월");
                    CmdMoon();
                }
                return true;
        }
        return false;
    }

    // ---------- basic attack: heal bolts (the rifle calls in here) ----------

    public override void ServerOnRifleShot(Vector3 point, PlayerHealth ally, byte profile, bool aimed)
    {
        var a = Def[SkillSlot.Attack];
        float heal = a.amount * Skills.DamageScale(SkillSlot.Attack);
        bool moon = Time.time < _serverMoonUntil;
        if (profile == 2 || moon)
        {
            var u = Def[SkillSlot.Ult];
            float r = moon ? MoonSplash : a.range;
            HealBotsNear(point, r, moon ? u.amount * MoonHealMult : heal * 0.6f);
            foreach (var p in AlliesNear(point, r)) ServerHealAlly(p, moon ? u.amount * MoonHealMult : heal * 0.6f);
            ServerArea(point, r, moon ? u.damage * Skills.DamageScale(SkillSlot.Ult) : a.damage * Skills.DamageScale(SkillSlot.Attack));
            RpcBurst(point, r, moon ? FxEvent.StormHit : FxEvent.HitLight);
            return;
        }
        if (profile == 1 && aimed) heal *= 2f * Skills.RouteBoost(SkillSlot.Attack);
        if (!ally)
        {
            // The bolt stops on allied hurtboxes. This tight surface check also honours intervening cover.
            HealBotsNear(point, 0.12f, heal);
            return;
        }
        if (ally.State == LifeState.Downed) ally.ServerAddReviveProgress(ReviveStep, 0.3f);
        else ServerHealAlly(ally, heal);
    }

    // ---------- Q: sleep dart. A: sleep spreads. B: aimed at a teammate it's a stimulant. ----------

    [ServerRpc]
    void CmdDart(NetworkObject targetObject, Vector3 point)
    {
        if (Skills.Rank(SkillSlot.Q) == 0 || !targetObject) return;
        var d = Def[SkillSlot.Q];
        if (Vector3.Distance(targetObject.transform.position, transform.position) > d.range + 5f) return;
        if (targetObject.TryGetComponent<Boss>(out var boss)) boss.ServerSlow(d.amount, d.duration);
        if (!targetObject.TryGetComponent<Mob>(out var mob)) return;
        mob.Sleep(d.duration);
        if (Skills.Route(SkillSlot.Q) != 1) return;
        foreach (var other in Mob.Alive)
            if (other != mob && Vector3.Distance(other.transform.position, mob.transform.position) <= SpreadRadius * Skills.RouteBoost(SkillSlot.Q))
                other.Sleep(d.duration * 0.7f);
        RpcBurst(mob.transform.position, SpreadRadius, FxEvent.Roar);
    }

    [ServerRpc]
    void CmdAwaken(NetworkObject target)
    {
        if (Skills.Route(SkillSlot.Q) != 2 || !target || !target.TryGetComponent<PlayerHealth>(out var p)) return;
        float boost = 1f + AwakenSpeed * Skills.RouteBoost(SkillSlot.Q);
        ServerBuff(p, BuffKind.MoveSpeed, boost, AwakenTime);
        ServerBuff(p, BuffKind.AttackSpeed, boost, AwakenTime);
        RpcBurst(p.transform.position, 1.5f, FxEvent.LevelUp);
    }

    // ---------- E: feather shield. A: feather storm when it breaks. B: crit chance for the holder. ----------

    [ServerRpc]
    void CmdFeather(NetworkObject target)
    {
        if (Skills.Rank(SkillSlot.E) == 0 || !target || !target.TryGetComponent<PlayerHealth>(out var p)) return;
        var d = Def[SkillSlot.E];
        p.ServerGainShield(d.amount * Skills.DamageScale(SkillSlot.E), d.duration);
        RpcZone(p.transform.position, 1.2f, 0.8f, Moon, false);
        int route = Skills.Route(SkillSlot.E);
        if (route == 1) _stormShields[p] = Time.time + d.duration;
        if (route == 2) ServerBuff(p, BuffKind.CritChance, WiseCrit * Skills.RouteBoost(SkillSlot.E), d.duration);
    }

    [Server]
    void OnShieldBroken(PlayerHealth p)
    {
        if (!_stormShields.TryGetValue(p, out float until)) return;
        _stormShields.Remove(p);
        if (Time.time > until) return;
        Vector3 at = p.transform.position;
        ServerArea(at, StormRadius, StormDamage * Skills.RouteBoost(SkillSlot.E), t =>
        {
            if (t is Mob mob) mob.Push(Vector3.ProjectOnPlane(mob.transform.position - at, Vector3.up).normalized * 3f);
        });
        RpcBurst(at, StormRadius, FxEvent.StormHit);
    }

    // ---------- C: owl eye (team weak point bonus). A: foresight instead. B: also marks the target. ----------

    [ServerRpc]
    void CmdEye(NetworkObject targetObject)
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        int route = Skills.Route(SkillSlot.C);
        if (route == 1)
        {
            if (Guardian) Guardian.ServerExtendWarnings(ForesightExtra * Skills.RouteBoost(SkillSlot.C), d.duration);
            return;
        }
        ServerRevealWeakPoints(1f + d.amount, d.duration);
        if (route != 2) return;
        Damageable target = targetObject ? targetObject.GetComponent<Damageable>() : Guardian;
        if (target) target.MarkVulnerable(1f + MarkBonus * Skills.RouteBoost(SkillSlot.C), d.duration);
    }

    // ---------- Ult: full moon (airborne splash shots). A: moonlight rain. B: one judgement bolt. ----------

    [ServerRpc]
    void CmdMoon()
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        var d = Def[SkillSlot.Ult];
        _serverMoonUntil = Time.time + d.duration;
        if (Skills.Route(SkillSlot.Ult) == 1) StartCoroutine(MoonRain(d));
    }

    IEnumerator MoonRain(SkillDef d)
    {
        RpcZone(transform.position, RainRadius, d.duration, Moon, true);
        for (float t = 0f; t < d.duration; t += 1f)
        {
            HealBotsNear(transform.position, RainRadius, d.amount * 0.4f * Skills.RouteBoost(SkillSlot.Ult));
            foreach (var p in AlliesNear(transform.position, RainRadius))
                ServerHealAlly(p, d.amount * 0.4f * Skills.RouteBoost(SkillSlot.Ult));
            yield return new WaitForSeconds(1f);
        }
    }

    void Judgement(SkillDef d)
    {
        FaceAim();
        Fx.Play(FxEvent.OwlVolley, _rifle.MuzzlePosition);
        var mate = AimAlly(d.range, 6f);
        if (mate != Health)
        {
            Tracer.DrawWeapon(_rifle.MuzzlePosition, mate.transform.position + Vector3.up, true);
            CmdJudgeAlly(mate.NetworkObject);
            return;
        }
        var (box, point, _) = _rifle.ResolveShot(Motor.Cam.forward,d.range);
        Tracer.DrawWeapon(_rifle.MuzzlePosition, point, true);
        if (!box) return;
        box.Flash(0.1f, Motor.Tuning.targetShake);
        Fx.Play(FxEvent.Explosion, point);
        CmdSkillHit(box.Owner.NetworkObject, box.Index, SkillSlot.Ult, 1);
    }

    [ServerRpc]
    void CmdJudgeAlly(NetworkObject target)
    {
        if (Skills.Route(SkillSlot.Ult) != 2 || !target || !target.TryGetComponent<PlayerHealth>(out var p)) return;
        if (p.State == LifeState.Downed) p.ServerRevive(1f);
        else p.ServerHeal(p.MaxHp);
        ServerBuff(p, BuffKind.DamageTaken, 0f, 2f); // two seconds untouchable
        RpcBurst(p.transform.position, 2f, FxEvent.LevelUp);
    }

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) =>
        slot == SkillSlot.Ult && variant == 1 ? Def[slot].damage * JudgeMult * Skills.RouteBoost(slot) : Def[slot].damage;
}
