using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Shark (dealer, harpoon hunter), 캐릭터 기획 D5. Blood scent: +20% damage to anything at half HP or less.
/// Route B throws the harpoon (pierce) and a second press reels it back through everything on the way.
/// ponytail: the scent outline on wounded enemies waits for an outline shader.
/// SkillDef knobs per slot:
/// Attack: damage = thrown harpoon (recall 80%), range = throw reach.
/// Q hook: range, damage.
/// E burrow: duration (route B: x5/3), range = breach radius, damage, amount = route B regen per second.
/// C bite: duration = bleed time, damage = bleed per second.
/// Ult deep sea: duration, range = megalodon reach, damage = megalodon (boss x10).
/// </summary>
public class SharkKit : CharacterKit
{
    const float ScentLine = 0.5f, ScentBonus = 1.2f;
    const float ThrowSpeed = 30f, RecallSpeed = 35f, HookSpeed = 35f, HookPullGap = 1.5f;
    const float BurrowSpeed = 1.6f, RegenStamina = 10f, AmbushRadius = 1.5f;
    const float BiteReach = 1.8f, BiteRadius = 1.6f, DeepWoundPart = 1.5f;
    const float SeaRadius = 10f, WhirlPull = 0.6f, MobSwallow = 9999f, BossSwallow = 10f;
    static readonly Color Steel = new(0.7f, 0.75f, 0.8f);
    static readonly Color Sea = new(0.1f, 0.35f, 0.7f, 0.35f);

    bool _flying;                     // owner: harpoon in the air
    Vector3? _harpoon;                // owner: where the thrown harpoon stuck
    float _burrowUntil, _seaUntil;    // owner
    Vector3 _seaCenter;
    readonly HashSet<Damageable> _bleeding = new(); // server

    bool Burrowed => Time.time < _burrowUntil;
    bool InSea => Time.time < _seaUntil && Vector3.ProjectOnPlane(transform.position - _seaCenter, Vector3.up).magnitude <= SeaRadius;
    public override float MoveSpeed => Burrowed ? BurrowSpeed : 1f;
    public override bool BlocksBasicAttack => Burrowed || Skills.Route(SkillSlot.Attack) == 2;

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                Hook(d);
                return true;
            case SkillSlot.E:
                if (Burrowed) return false;
                StartCoroutine(Burrow(d));
                return true;
            case SkillSlot.C:
                CancelAttack();
                Fx.Play(FxEvent.SwingHeavy, transform.position + Vector3.up, transform.rotation);
                HitSphere(transform.position + AimDirection() * BiteReach, BiteRadius, SkillSlot.C, 0, 0.5f);
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2) StartCoroutine(Megalodon(d));
                else
                {
                    _seaCenter = transform.position;
                    _seaUntil = Time.time + d.duration;
                    Hud.Banner("심해의 포식자");
                    CmdSea(_seaCenter);
                }
                return true;
        }
        return false;
    }

    // ---------- basic attack route B: throw, then reel back ----------

    void Update()
    {
        if (!IsOwner || Skills.Route(SkillSlot.Attack) != 2 || Burrowed || !AttackPressed || _flying) return;
        var d = Def[SkillSlot.Attack];
        if (_harpoon is Vector3 at)
        {
            _harpoon = null;
            Vector3 back = transform.position + Vector3.up * 0.4f - at;
            Shoot(at, back.normalized * RecallSpeed, SkillSlot.Attack, 2, Steel, 0.25f, 0f, back.magnitude / RecallSpeed, pierce: true);
            return;
        }
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Fx.Play(FxEvent.SwingLight, Muzzle, transform.rotation);
        _flying = true;
        var p = Shoot(Muzzle, dir * ThrowSpeed, SkillSlot.Attack, 1, Steel, 0.25f, 0f, d.range / ThrowSpeed, pierce: true);
        p.OnEnd = end =>
        {
            _flying = false;
            _harpoon = end;
        };
    }

    // ---------- Q: hook. Mobs are pulled in, the boss pulls the shark. A: hits refund half. B: net (pierce). ----------

    void Hook(SkillDef d)
    {
        CancelAttack();
        int route = Skills.Route(SkillSlot.Q);
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        bool pulled = false, refunded = false;
        var p = Shoot(Muzzle, dir * HookSpeed, SkillSlot.Q, 0, Steel, 0.3f, 0f, d.range / HookSpeed, pierce: route == 2);
        var hit = p.OnEnemy;
        p.OnEnemy = (box, point) =>
        {
            bool stop = hit(box, point);
            if (box.Owner is Boss && !pulled)
            {
                pulled = true;
                Vector3 to = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
                Motor.Lunge(to, Mathf.Max(0f, to.magnitude - 2f), 0.3f, invulnerable: true);
            }
            if (route == 1 && !refunded)
            {
                refunded = true;
                Skills.ReduceCooldown(SkillSlot.Q, 0.5f * Skills.RouteBoost(SkillSlot.Q));
            }
            return stop;
        };
    }

    // ---------- E: burrow (untouchable, fast), breach on surfacing. A: bigger breach. B: longer, regenerates. ----------

    IEnumerator Burrow(SkillDef d)
    {
        CancelAttack();
        int route = Skills.Route(SkillSlot.E);
        float duration = route == 2 ? d.duration * 5f / 3f : d.duration;
        _burrowUntil = Time.time + duration;
        Motor.GrantIFrames(duration);
        CmdHidden(true);
        if (route == 2) CmdRegen(duration);
        while (Burrowed)
        {
            if (route == 2) Motor.RefundStamina(RegenStamina * Time.deltaTime);
            yield return null;
        }
        CmdHidden(false);
        float r = d.range * (route == 1 ? AmbushRadius * Skills.RouteBoost(SkillSlot.E) : 1f);
        Fx.Play(FxEvent.Slam, transform.position + Vector3.down * 0.9f, Flat, r * 2f);
        Shake(0.6f);
        HitSphere(transform.position, r, SkillSlot.E, route == 1 ? (byte)1 : (byte)0, 0.6f);
        if (InSea) Skills.ReduceCooldown(SkillSlot.E, 1f); // the sea: burrow freely
    }

    [ServerRpc]
    void CmdRegen(float duration)
    {
        if (Skills.Route(SkillSlot.E) == 2) StartCoroutine(Regen(Mathf.Min(duration, 10f)));
    }

    IEnumerator Regen(float duration)
    {
        for (float t = 0f; t < duration; t += 0.5f)
        {
            Health.ServerHeal(Def[SkillSlot.E].amount * 0.5f * Skills.RouteBoost(SkillSlot.E));
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------- C: bite (bleed). A: a bleeding kill resets the bite. B: deep wounds on boss parts. ----------

    IEnumerator Bleed(Damageable target)
    {
        var d = Def[SkillSlot.C];
        int route = Skills.Route(SkillSlot.C);
        _bleeding.Add(target);
        float tick = d.damage * 0.5f * Skills.DamageScale(SkillSlot.C);
        if (target.HpFraction <= ScentLine) tick *= 2f;
        if (route == 2 && target is Boss) tick *= DeepWoundPart * Skills.RouteBoost(SkillSlot.C);
        for (float t = 0f; t < d.duration; t += 0.5f)
        {
            yield return new WaitForSeconds(0.5f);
            if (!target || !target.isActiveAndEnabled || target.HpFraction <= 0f)
            {
                if (route == 1 && target is not Boss) TargetResetBite(Owner);
                break;
            }
            if (target.NearestBox(transform.position) is int box) DamageRules.PlayerHit(gameObject, target, box, tick);
        }
        _bleeding.Remove(target);
    }

    [TargetRpc]
    void TargetResetBite(NetworkConnection conn)
    {
        Skills.ReduceCooldown(SkillSlot.C, 1f);
        Hud.Banner("피의 광란");
    }

    // ---------- Ult: deep sea (free burrow). A: whirlpool pulls mobs in. B: megalodon swallows one spot. ----------

    [ServerRpc]
    void CmdSea(Vector3 center)
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        var d = Def[SkillSlot.Ult];
        RpcZone(center, SeaRadius, d.duration, Sea, false);
        if (Skills.Route(SkillSlot.Ult) == 1) StartCoroutine(Whirlpool(center, d.duration));
    }

    IEnumerator Whirlpool(Vector3 center, float duration)
    {
        float pull = WhirlPull * Skills.RouteBoost(SkillSlot.Ult);
        for (float t = 0f; t < duration; t += 0.25f)
        {
            foreach (var mob in Mob.Alive)
            {
                Vector3 to = Vector3.ProjectOnPlane(center - mob.transform.position, Vector3.up);
                if (to.magnitude <= SeaRadius && to.magnitude > 0.5f) mob.Push(to.normalized * Mathf.Min(pull, to.magnitude));
            }
            yield return new WaitForSeconds(0.25f);
        }
    }

    IEnumerator Megalodon(SkillDef d)
    {
        CancelAttack();
        var lockOn = GetComponent<LockOn>();
        Vector3 at = lockOn && lockOn.Target ? lockOn.Target.transform.position : AimPoint(d.range);
        if (Vector3.Distance(at, transform.position) > d.range) at = AimPoint(d.range);
        Hud.Banner("메갈로돈");
        Fx.Play(FxEvent.Telegraph, GroundSurface(at) + Vector3.up * 0.1f, Flat, 8f);
        yield return new WaitForSeconds(0.6f);
        Fx.Play(FxEvent.Slam, GroundSurface(at) + Vector3.up * 0.1f, Flat, 8f);
        Shake(1.2f);
        HitSphere(at, 4f, SkillSlot.Ult, 1, 1.2f);
    }

    // ---------- server damage ----------

    public override float ServerTargetMult(Damageable target, Hurtbox box) => target.HpFraction <= ScentLine ? ScentBonus : 1f;

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => (slot, variant) switch
    {
        (SkillSlot.Attack, 2) => Def[slot].damage * 0.8f,
        (SkillSlot.E, 1) => Def[slot].damage * 1.5f * Skills.RouteBoost(slot),
        (SkillSlot.C, _) => Def[slot].damage * 0.5f,
        (SkillSlot.Ult, 1) => box.Owner is Boss ? Def[slot].damage * BossSwallow * Skills.RouteBoost(slot) : MobSwallow,
        _ => Def[slot].damage,
    };

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (slot == SkillSlot.C && !_bleeding.Contains(target)) StartCoroutine(Bleed(target));
        if (target is not Mob mob) return;
        if (slot == SkillSlot.Q)
        {
            // Pull to just in front of the shark.
            Vector3 from = Vector3.ProjectOnPlane(mob.transform.position - transform.position, Vector3.up);
            if (from.magnitude > HookPullGap) mob.Push(-from.normalized * (from.magnitude - HookPullGap));
            mob.Stun(0.5f);
        }
        if (slot == SkillSlot.E && variant == 1) mob.Stun(1f);
    }

    public override string GaugeText =>
        Burrowed ? $"잠행 {_burrowUntil - Time.time:0.0}s" :
        InSea ? $"바다 {_seaUntil - Time.time:0.0}s" :
        _harpoon != null ? "작살 회수: 좌클릭" : null;
}
