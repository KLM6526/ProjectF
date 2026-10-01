using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Tiger (dealer, great blade), 캐릭터 기획 D4. Spirit (기합) builds with every hit — faster charge and
/// swings — and drains when hurt. Route A draws from the sheath: the first swing after a pause lunges and
/// crits. Route B is the charged strike (PlayerCombat) with a bigger part bonus.
/// ponytail: the doc's 3-stage charge is one stage; E's stagger immunity waits for a player stagger system.
/// SkillDef knobs per slot:
/// Attack: damage = draw strike (route A).
/// Q pounce: range = leap / cleave distance, damage.
/// E spirit: duration, amount = route B lifesteal per hit.
/// C spin: range = radius, damage.
/// Ult white tiger: duration, damage = route A blade wave (route B flash: x6), range = reach of both.
/// </summary>
public class TigerKit : CharacterKit
{
    const int SpiritMax = 10, SpiritLoss = 3;
    const float SpiritCharge = 0.1f, SpiritSwing = 0.02f;
    const float SheatheTime = 1.2f, DrawLunge = 3f, DrawCrit = 2f;
    const float GritStep = 0.05f, GritCap = 0.3f, GritTime = 5f;
    const float PounceWindow = 3f, FanStagger = 250f;
    const float UltReach = 1.4f, UltAttackSpeed = 1.3f, WaveSpeed = 28f;
    const float FlashCharge = 3f, FlashLength = 15f, FlashMult = 6f, FlashPartBonus = 2f, FlashStagger = 600f;
    static readonly Color Blade = new(0.9f, 0.95f, 1f);

    int _spirit;                                         // owner
    float _lastSwing = -10f, _spiritUntil, _ultUntil, _grit; // owner
    bool _bonusPounce;                                   // owner: route A second leap ready
    float _serverBloodUntil;                             // server

    bool Unleashed => Time.time < _ultUntil;
    public override float ChargeSpeed => Unleashed ? 100f : (1f + SpiritCharge * _spirit) * (Time.time < _spiritUntil ? 2f : 1f);
    public override float AttackSpeed => (1f + SpiritSwing * _spirit) * (Unleashed ? UltAttackSpeed : 1f);
    public override float ReachMult => Unleashed ? UltReach : 1f;

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                StartCoroutine(Pounce(d));
                return true;
            case SkillSlot.E:
                _spiritUntil = Time.time + d.duration;
                _grit = 0f;
                Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                Hud.Banner("기백");
                CmdSpirit();
                return true;
            case SkillSlot.C:
                StartCoroutine(Spin(d));
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2) StartCoroutine(Flash(d));
                else
                {
                    _ultUntil = Time.time + d.duration;
                    Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                    Hud.Banner("백호 강림");
                }
                return true;
        }
        return false;
    }

    // ---------- basic attack: spirit, draw strike, blade waves ----------

    public override void OwnerOnSwing(byte table, int step, bool last)
    {
        bool sheathed = Time.time - _lastSwing > SheatheTime;
        _lastSwing = Time.time;
        if (sheathed && step == 0 && Skills.Route(SkillSlot.Attack) == 1)
        {
            Motor.Lunge(transform.forward, DrawLunge, 0.12f, invulnerable: false);
            HitSphere(transform.position + transform.forward * 2f, 1.8f, SkillSlot.Attack, 1, 0.7f);
            Hud.Banner("발도");
        }
        if (Unleashed && Skills.Route(SkillSlot.Ult) == 1)
            Shoot(Muzzle, transform.forward * WaveSpeed, SkillSlot.Ult, 1, Blade, 0.5f, 0f, Def[SkillSlot.Ult].range / WaveSpeed, pierce: true);
    }

    public override void OwnerOnBasicHit() => _spirit = Mathf.Min(SpiritMax, _spirit + 1);

    public override float InterceptHit(float damage, Vector3? from)
    {
        _spirit = Mathf.Max(0, _spirit - SpiritLoss);
        if (Time.time < _spiritUntil && Skills.Route(SkillSlot.E) == 1)
        {
            _grit = Mathf.Min(GritCap, _grit + GritStep);
            CmdGrit(_grit);
        }
        return damage;
    }

    // ---------- Q: pounce. A: one more leap after landing. B: straight cleave through the line. ----------

    IEnumerator Pounce(SkillDef d)
    {
        CancelAttack();
        int route = Skills.Route(SkillSlot.Q);
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        if (route == 2)
        {
            Motor.Lunge(dir, d.range, 0.3f, invulnerable: true);
            var once = new HashSet<Damageable>();
            for (float t = 0f; t < 0.3f; t += 0.05f)
            {
                HitSphere(transform.position + dir, 1.6f, SkillSlot.Q, 1, 0.5f, once);
                yield return new WaitForSeconds(0.05f);
            }
            yield break;
        }

        var lockOn = GetComponent<LockOn>();
        Vector3 to = lockOn && lockOn.Target ? lockOn.Target.transform.position : transform.position + dir * d.range;
        float distance = Mathf.Clamp(Vector3.ProjectOnPlane(to - transform.position, Vector3.up).magnitude - 1.5f, 0f, d.range);
        Motor.Launch(5f, 0f);
        Motor.Lunge(dir, distance, 0.35f, invulnerable: true);
        yield return new WaitForSeconds(0.4f);
        Fx.Play(FxEvent.Slam, transform.position + Vector3.down * 0.9f, Flat, 5f);
        HitSphere(transform.position + dir, 2.5f, SkillSlot.Q, 0, 0.8f);

        if (route != 1) yield break;
        if (_bonusPounce)
        {
            _bonusPounce = false; // second leap spent, normal cooldown runs
            yield break;
        }
        _bonusPounce = true;
        Skills.ReduceCooldown(SkillSlot.Q, 1f);
        yield return new WaitForSeconds(PounceWindow);
        if (!_bonusPounce) yield break;
        _bonusPounce = false;
        Skills.StartCooldown(SkillSlot.Q);
    }

    // ---------- E: spirit (charge x2). A: grit, B: lifesteal. ----------

    [ServerRpc]
    void CmdSpirit()
    {
        if (Skills.Rank(SkillSlot.E) == 0) return;
        if (Skills.Route(SkillSlot.E) == 2) _serverBloodUntil = Time.time + Def[SkillSlot.E].duration;
    }

    [ServerRpc]
    void CmdGrit(float bonus)
    {
        if (Skills.Route(SkillSlot.E) != 1) return;
        Skills.ServerBuffDamage(1f + Mathf.Clamp(bonus, 0f, GritCap) * Skills.RouteBoost(SkillSlot.E), GritTime);
    }

    public override void ServerOnBasicHit(Damageable target)
    {
        if (Time.time < _serverBloodUntil) Health.ServerHeal(Def[SkillSlot.E].amount * Skills.RouteBoost(SkillSlot.E));
    }

    // ---------- C: spin. A: three spins on the move. B: wide frontal fan, big stagger. ----------

    IEnumerator Spin(SkillDef d)
    {
        CancelAttack();
        int route = Skills.Route(SkillSlot.C);
        if (route == 2)
        {
            Vector3 dir = AimDirection();
            transform.rotation = Quaternion.LookRotation(dir);
            Fx.Play(FxEvent.SwingHeavy, transform.position + Vector3.up, transform.rotation);
            HitSphere(transform.position + dir * d.range * 0.6f, d.range * 0.8f, SkillSlot.C, 1, 1f);
            yield break;
        }
        int spins = route == 1 ? 3 : 1;
        for (int i = 0; i < spins; i++)
        {
            Fx.Play(FxEvent.SwingHeavy, transform.position + Vector3.up, transform.rotation);
            HitSphere(transform.position, d.range, SkillSlot.C, 0, 0.5f);
            yield return new WaitForSeconds(0.35f);
        }
    }

    // ---------- Ult: white tiger (full charge speed, reach). A: blade waves. B: one charged flash. ----------

    IEnumerator Flash(SkillDef d)
    {
        CancelAttack();
        Hud.Banner("일섬");
        CmdFlashGuard();
        Motor.Locked = true;
        yield return new WaitForSeconds(FlashCharge);
        Motor.Locked = false;
        if (!Health.IsAlive) yield break;
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Vector3 from = transform.position;
        Motor.Lunge(dir, FlashLength, 0.2f, invulnerable: true);
        var once = new HashSet<Damageable>();
        for (float x = 0f; x <= FlashLength; x += 1.5f)
            HitSphere(from + dir * x, 1.8f, SkillSlot.Ult, 2, 1.2f, once);
        Fx.Play(FxEvent.SwingHeavy, transform.position + Vector3.up, transform.rotation);
    }

    [ServerRpc]
    void CmdFlashGuard()
    {
        if (Skills.Route(SkillSlot.Ult) == 2) ServerBuff(Health, BuffKind.DamageTaken, 0.5f, FlashCharge);
    }

    // ---------- server damage ----------

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => (slot, variant) switch
    {
        (SkillSlot.Attack, _) => Def[slot].damage * DrawCrit * Skills.RouteBoost(slot),
        (SkillSlot.Q, 1) => Def[slot].damage * 1.2f * Skills.RouteBoost(slot),
        (SkillSlot.C, 0) => Def[slot].damage * (Skills.Route(slot) == 1 ? 0.6f * Skills.RouteBoost(slot) : 1f),
        (SkillSlot.C, 1) => Def[slot].damage * 1.3f * Skills.RouteBoost(slot),
        (SkillSlot.Ult, 1) => Def[slot].damage * Skills.RouteBoost(slot),
        (SkillSlot.Ult, 2) => Def[slot].damage * FlashMult * Skills.RouteBoost(slot) *
                              (box is BossPart { breakHp: > 0f } ? FlashPartBonus : 1f),
        _ => Def[slot].damage,
    };

    protected override float ServerSkillStagger(SkillSlot slot, byte variant) => (slot, variant) switch
    {
        (SkillSlot.C, 1) => FanStagger * Skills.RouteBoost(slot),
        (SkillSlot.Ult, 2) => FlashStagger,
        (SkillSlot.Q, _) => 80f,
        _ => 0f,
    };

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant) => ServerOnBasicHit(target);

    public override string GaugeText =>
        Unleashed ? $"백호 {_ultUntil - Time.time:0.0}s  기합 {_spirit}" :
        _spirit > 0 ? $"기합 {_spirit}/{SpiritMax}" : null;
}
