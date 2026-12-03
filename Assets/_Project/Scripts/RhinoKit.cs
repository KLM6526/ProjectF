using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Rhino (tank, charge initiator), 캐릭터 기획 T2. Running straight for two seconds builds momentum:
/// the next swing becomes a charging slam. Charges taunt what they hit and fill the boss stagger gauge.
/// SkillDef knobs per slot:
/// Attack: damage = route B shockwave, range = shockwave reach.
/// Q charge: range = distance, duration = charge time, damage, amount = taunt seconds.
/// E stomp: range = radius, damage, duration = stun time.
/// C iron hide: duration, amount = damage taken multiplier.
/// Ult chariot: duration, damage per hit; route B horn strike: damage x4 over range x2.
/// </summary>
public class RhinoKit : CharacterKit
{
    const float MomentumTime = 2f, MomentumTurn = 30f, MomentumSpeed = 1.25f, MomentumSlam = 150f;
    const float ChargeStagger = 100f, CrashStagger = 300f, StompStagger = 120f;
    const float EngineMaxTime = 3f, EngineStamina = 25f;
    const float ChariotSpeed = 1.6f, ChariotStagger = 80f;
    const float ThornsRadius = 3f, BreakthroughSpeed = 1.3f;

    float _runTime;          // owner: momentum
    Vector3 _runDir;
    bool _momentum;
    float _armorUntil, _chariotUntil, _chariotCap;
    readonly HashSet<Damageable> _chariotHit = new();
    float _chariotReset;

    public override float MoveSpeed => (Time.time < _chariotUntil ? ChariotSpeed : 1f) * (_momentum ? MomentumSpeed : 1f);

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                StartCoroutine(Charge(d));
                return true;
            case SkillSlot.E:
                Fx.Play(FxEvent.Stomp, transform.position + Vector3.down * 0.9f, Flat, d.range * 2f);
                Shake(0.8f);
                CmdStomp();
                return true;
            case SkillSlot.C:
                _armorUntil = Time.time + d.duration;
                Fx.Play(FxEvent.Counter, transform.position + Vector3.up);
                Hud.Banner("IRON HIDE");
                if (Skills.Route(SkillSlot.C) == 2) Skills.ReduceCooldown(SkillSlot.Q, 1f); // breakthrough
                CmdArmor();
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2) StartCoroutine(HornStrike(d));
                else
                {
                    _chariotUntil = Time.time + d.duration;
                    _chariotCap = _chariotUntil + 4f;
                    _chariotHit.Clear();
                    Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                    Hud.Banner("CHARIOT");
                }
                return true;
        }
        return false;
    }

    void Update()
    {
        if (!IsOwner || Motor.Cam == null) return;
        // Momentum: keep running the same way.
        Vector3 wish = Motor.WishDir;
        if (wish.sqrMagnitude > 0.5f && (_runTime == 0f || Vector3.Angle(wish, _runDir) < MomentumTurn))
        {
            _runDir = wish;
            _runTime += Time.deltaTime;
            if (!_momentum && _runTime >= MomentumTime)
            {
                _momentum = true;
                Fx.Play(FxEvent.Dash, transform.position + Vector3.down * 0.9f, Quaternion.LookRotation(Vector3.down, wish));
            }
        }
        else
        {
            _runTime = 0f;
            _momentum = false;
        }

        // Chariot: trample whatever is in front, each target about once a second.
        if (Time.time < _chariotUntil)
        {
            if (Time.time >= _chariotReset)
            {
                _chariotReset = Time.time + 1f;
                _chariotHit.Clear();
            }
            HitSphere(transform.position + transform.forward * 1.2f, 1.8f, SkillSlot.Ult, 0, 0.3f, _chariotHit);
        }
    }

    public override void OwnerOnSwing(byte table, int step, bool last)
    {
        if (_momentum)
        {
            _momentum = false;
            _runTime = 0f;
            Motor.Lunge(transform.forward, 2.5f, 0.15f, invulnerable: false);
            HitSphere(transform.position + transform.forward * 1.6f, 1.8f, SkillSlot.Attack, 6, 0.9f);
            Hud.Banner("RAM");
        }
        // Route B (quake): the third swing sends a shockwave along the ground.
        if (table == 2 && last) StartCoroutine(Shockwave());
    }

    IEnumerator Shockwave()
    {
        var once = new HashSet<Damageable>();
        Vector3 dir = transform.forward, from = transform.position;
        float reach = Def[SkillSlot.Attack].range;
        for (float x = 2f; x <= reach; x += 1.5f)
        {
            Vector3 at = from + dir * x;
            Fx.Play(FxEvent.Stomp, GroundSurface(at) + Vector3.up * 0.1f, Flat, 2f);
            HitSphere(at, 1.3f, SkillSlot.Attack, 5, 0.2f, once);
            yield return new WaitForSeconds(0.05f);
        }
    }

    // ---------- Q: charge. A: hold to keep running (steerable). B: short crash, huge stagger. ----------

    IEnumerator Charge(SkillDef d)
    {
        CancelAttack();
        int route = Skills.Route(SkillSlot.Q);
        Vector3 dir = AimDirection();
        float distance = route == 2 ? 5f : d.range;
        byte variant = route == 2 ? (byte)1 : (byte)0;
        transform.rotation = Quaternion.LookRotation(dir);
        Motor.Lunge(dir, distance, d.duration, invulnerable: false);
        var once = new HashSet<Damageable>();
        for (float t = 0f; t < d.duration; t += 0.1f)
        {
            HitSphere(transform.position + dir * 1.1f, 1.5f, SkillSlot.Q, variant, 0.5f, once);
            yield return new WaitForSeconds(0.1f);
        }
        if (route != 1) yield break;

        // Runaway engine: keep charging while Q is held and stamina lasts.
        float speed = d.range / d.duration;
        for (float t = 0f; t < EngineMaxTime * Skills.RouteBoost(SkillSlot.Q) && SkillHeld(SkillSlot.Q); t += 0.1f)
        {
            if (!Motor.SpendStamina(EngineStamina * 0.1f)) break;
            if (Motor.WishDir.sqrMagnitude > 0.1f) dir = Vector3.RotateTowards(dir, Motor.WishDir.normalized, 2f * 0.1f, 0f);
            transform.rotation = Quaternion.LookRotation(dir);
            Motor.Lunge(dir, speed * 0.1f, 0.1f, invulnerable: false);
            HitSphere(transform.position + dir * 1.1f, 1.5f, SkillSlot.Q, 0, 0.3f, once);
            yield return new WaitForSeconds(0.1f);
        }
    }

    // ---------- E: stomp. A: two aftershocks. B: taunting quake that shelters allies. ----------

    [ServerRpc]
    void CmdStomp()
    {
        if (Skills.Rank(SkillSlot.E) == 0) return;
        StartCoroutine(Stomp());
    }

    IEnumerator Stomp()
    {
        var d = Def[SkillSlot.E];
        int route = Skills.Route(SkillSlot.E);
        float damage = d.damage * Skills.DamageScale(SkillSlot.E);
        Pulse(damage);
        if (route == 2)
        {
            ServerTaunt(transform.position, d.range, 4f);
            foreach (var p in AlliesNear(transform.position, d.range))
                ServerBuff(p, BuffKind.DamageTaken, 1f - 0.2f * Skills.RouteBoost(SkillSlot.E), 4f);
        }
        if (route != 1) yield break;
        for (int i = 0; i < 2; i++)
        {
            yield return new WaitForSeconds(1f);
            Pulse(damage * 0.6f * Skills.RouteBoost(SkillSlot.E));
        }
    }

    void Pulse(float damage)
    {
        var d = Def[SkillSlot.E];
        ServerArea(transform.position, d.range, damage, t => { if (t is Mob mob) mob.Stun(d.duration); }, StompStagger);
        RpcBurst(transform.position, d.range, FxEvent.Stomp);
    }

    // ---------- C: iron hide. A: thorns. B: breakthrough (speed + fresh charge). ----------

    [ServerRpc]
    void CmdArmor()
    {
        var d = Def[SkillSlot.C];
        ServerBuff(Health, BuffKind.DamageTaken, d.amount, d.duration);
        if (Skills.Route(SkillSlot.C) == 2) ServerBuff(Health, BuffKind.MoveSpeed, BreakthroughSpeed * Skills.RouteBoost(SkillSlot.C), d.duration);
    }

    public override float InterceptHit(float damage, Vector3? from)
    {
        if (Time.time < _armorUntil && Skills.Route(SkillSlot.C) == 1) CmdThorns(damage);
        return damage;
    }

    [ServerRpc]
    void CmdThorns(float damage)
    {
        if (Skills.Route(SkillSlot.C) != 1) return;
        ServerArea(transform.position, ThornsRadius, Mathf.Clamp(damage, 0f, 100f) * Skills.RouteBoost(SkillSlot.C));
        RpcBurst(transform.position, ThornsRadius, FxEvent.Counter);
    }

    // ---------- Ult: chariot (A: kills extend it). B: one long horn strike. ----------

    IEnumerator HornStrike(SkillDef d)
    {
        CancelAttack();
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Hud.Banner("HORN STRIKE");
        Motor.Locked = true;
        yield return new WaitForSeconds(0.4f);
        Motor.Locked = false;
        Motor.Lunge(dir, 14f, 0.6f, invulnerable: true);
        var once = new HashSet<Damageable>();
        for (float t = 0f; t < 0.6f; t += 0.1f)
        {
            HitSphere(transform.position + dir * 1.2f, 1.8f, SkillSlot.Ult, 1, 1.2f, once);
            yield return new WaitForSeconds(0.1f);
        }
    }

    [TargetRpc]
    void TargetExtendChariot(NetworkConnection conn, float seconds) =>
        _chariotUntil = Mathf.Min(_chariotCap, _chariotUntil + seconds);

    // ---------- server damage ----------

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => (slot, variant) switch
    {
        (SkillSlot.Attack, 6) => MomentumSlam,
        (SkillSlot.Ult, 1) => Def[slot].damage * 4f * Skills.RouteBoost(slot),
        _ => Def[slot].damage,
    };

    protected override float ServerSkillStagger(SkillSlot slot, byte variant) => (slot, variant) switch
    {
        (SkillSlot.Attack, 6) => MomentumSlam,
        (SkillSlot.Q, 1) => CrashStagger * Skills.RouteBoost(slot),
        (SkillSlot.Q, _) => ChargeStagger,
        // Horn strike fills half the gauge on its own (before the tank multiplier).
        (SkillSlot.Ult, 1) => Guardian ? Guardian.Tuning.staggerMax * 0.5f / DamageRules.TankStaggerMult : 0f,
        (SkillSlot.Ult, _) => ChariotStagger,
        _ => 0f,
    };

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (slot == SkillSlot.Q)
        {
            float taunt = Def[SkillSlot.Q].amount;
            if (target is Mob mob)
            {
                mob.Taunt(transform, taunt);
                mob.Push(Vector3.ProjectOnPlane(mob.transform.position - transform.position, Vector3.up).normalized * 2f);
                if (variant == 1) mob.Stun(1.5f * Skills.RouteBoost(slot));
            }
            else if (target is Boss boss) boss.ServerTaunt(NetworkObject, taunt);
        }
        if (slot == SkillSlot.Ult && target is Mob m)
        {
            if (m.Hp <= 0f && Skills.Route(SkillSlot.Ult) == 1) TargetExtendChariot(Owner, 0.5f * Skills.RouteBoost(SkillSlot.Ult));
            else m.Push(transform.forward * 3f);
        }
    }

    public override string GaugeText =>
        Time.time < _chariotUntil ? $"전차 돌격  {_chariotUntil - Time.time:0.0}s" :
        _momentum ? "가속!  다음 공격: 돌진 강타" :
        _runTime > 0.3f ? $"가속 {Mathf.Min(1f, _runTime / MomentumTime) * 100f:0}%" : null;
}
