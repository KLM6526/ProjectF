using System.Collections;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Fox (dealer, nine-tailed caster), 캐릭터 기획 D3. Fox fire drifts toward the lock-on target; every hit
/// stores a fox orb (max 9) that route B charge shots and the heavenly fox ult spend.
/// SkillDef knobs per slot:
/// Attack: damage, range, duration = fire interval.
/// Q fox fire burst: damage, range = aim distance, amount = blast radius.
/// E illusion: range = blink distance, duration = decoy time, damage = decoy blast, amount = blast radius.
/// C charm: range = aim distance, duration = mob disable time, amount = boss vulnerability.
/// Ult: duration, damage = per fireball (auto fire / rain); route B: damage per orb.
/// </summary>
public class FoxKit : CasterKit
{
    public const int MaxOrbs = 9;
    static readonly Color Fire = new(0.35f, 0.75f, 1f), FireZone = new(0.3f, 0.6f, 1f, 0.35f);
    const float FireSpeed = 32f, WeakHoming = 60f, StrongHoming = 400f, ChargeTime = 1.2f;
    const float DecoyLongTime = 4f, CloneTime = 3f, CharmRadius = 4f, CurseTime = 5f;
    const float UltFireInterval = 0.25f, UltReach = 15f, UltSpeed = 1.3f, RainRadius = 8f;

    int _orbs;                                  // owner
    float _chargeStart = -1f, _cloneUntil, _ultUntil, _nextUltFire;
    Vector3 _clonePos;

    public override float MoveSpeed => Time.time < _ultUntil ? UltSpeed : 1f;
    protected override bool CanFire => base.CanFire && Skills.Route(SkillSlot.Attack) != 2; // route B charges instead

    Transform Homing
    {
        get
        {
            var lockOn = GetComponent<LockOn>();
            return lockOn && lockOn.Target ? lockOn.Target.transform : null;
        }
    }

    protected override void FireBasic()
    {
        var d = Def[SkillSlot.Attack];
        bool guided = Skills.Route(SkillSlot.Attack) == 1;
        FireAt(Muzzle, guided ? (byte)1 : (byte)0, guided ? StrongHoming : WeakHoming, d.range);
        // Route B's illusion (clone) copies basic attacks for a while.
        if (Time.time < _cloneUntil) FireAt(_clonePos + Vector3.up * 1.4f, 0, WeakHoming, d.range);
    }

    void FireAt(Vector3 origin, byte variant, float homing, float range)
    {
        Vector3 to = AimRay(range).point - origin;
        var p = Shoot(origin, to.normalized * FireSpeed, SkillSlot.Attack, variant, Fire, 0.3f, life: range / FireSpeed);
        p.Homing = Homing;
        p.HomingRate = homing;
        var onEnemy = p.OnEnemy;
        p.OnEnemy = (box, point) =>
        {
            _orbs = Mathf.Min(MaxOrbs, _orbs + 1);
            return onEnemy(box, point);
        };
    }

    protected override void Update()
    {
        base.Update();
        if (!IsOwner) return;
        // Route B: hold to gather orbs into one piercing blast, release to fire.
        if (Skills.Route(SkillSlot.Attack) == 2)
        {
            if (AttackPressed && base.CanFire) _chargeStart = Time.time;
            if (_chargeStart >= 0f && !AttackHeld)
            {
                float charge = Mathf.Clamp01((Time.time - _chargeStart) / ChargeTime);
                _chargeStart = -1f;
                FaceAim();
                int spent = Mathf.RoundToInt(_orbs * charge);
                _orbs -= spent;
                var d = Def[SkillSlot.Attack];
                Shoot(Muzzle, AimVelocity(FireSpeed, d.range), SkillSlot.Attack, (byte)(10 + spent), Fire,
                    0.3f + 0.1f * spent, life: d.range / FireSpeed, pierce: true);
            }
        }
        // Ult: fox fire flies out on its own at nearby enemies.
        if (Time.time < _ultUntil && Time.time >= _nextUltFire)
        {
            _nextUltFire = Time.time + UltFireInterval;
            var target = NearestHurtbox(UltReach);
            if (target)
            {
                var p = Shoot(transform.position + Vector3.up * 1.6f, (target.transform.position - transform.position).normalized * FireSpeed,
                    SkillSlot.Ult, 0, Fire, 0.35f, life: 1.5f);
                p.Homing = target.transform;
                p.HomingRate = StrongHoming;
            }
        }
    }

    Hurtbox NearestHurtbox(float reach)
    {
        Hurtbox best = null;
        float bestSq = reach * reach;
        foreach (var col in Physics.OverlapSphere(transform.position, reach))
        {
            if (!col.TryGetComponent<Hurtbox>(out var box) || !box.Hittable) continue;
            float sq = (col.ClosestPoint(transform.position) - transform.position).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                best = box;
            }
        }
        return best;
    }

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                FaceAim();
                CmdBurst(AimPoint(d.range));
                return true;
            case SkillSlot.E:
                Illusion(d);
                return true;
            case SkillSlot.C:
                FaceAim();
                var (box, point) = AimRay(d.range);
                CmdCharm(box ? box.Owner.NetworkObject : null, point);
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2)
                {
                    FaceAim();
                    int orbs = _orbs;
                    _orbs = 0;
                    Hud.Banner("HEAVENLY FOX");
                    Shoot(Muzzle, AimVelocity(FireSpeed, 60f), SkillSlot.Ult, (byte)(10 + orbs), Fire, 1.2f, life: 2f, pierce: true);
                    return true;
                }
                _ultUntil = Time.time + d.duration;
                Fx.Play(FxEvent.Frenzy, transform.position + Vector3.up);
                Hud.Banner("NINE TAILS");
                if (Skills.Route(SkillSlot.Ult) == 1) CmdRain();
                return true;
        }
        return false;
    }

    // ---------- Q: fox fire burst. A: chain sparks. B: will-o'-wisp burn zone. ----------

    [ServerRpc]
    void CmdBurst(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.Q) == 0) return;
        var d = Def[SkillSlot.Q];
        if ((at - transform.position).sqrMagnitude > (d.range + 3f) * (d.range + 3f)) return;
        float damage = d.damage * Skills.DamageScale(SkillSlot.Q);
        ServerArea(at, d.amount, damage);
        RpcBurst(at, d.amount, FxEvent.Explosion);
        int route = Skills.Route(SkillSlot.Q);
        if (route == 1) StartCoroutine(Sparks(at, damage * 0.3f * Skills.RouteBoost(SkillSlot.Q)));
        if (route == 2) StartCoroutine(Wisp(at, damage * 0.15f * Skills.RouteBoost(SkillSlot.Q)));
    }

    IEnumerator Sparks(Vector3 at, float damage)
    {
        yield return new WaitForSeconds(0.3f);
        for (int i = 0; i < 3; i++)
        {
            Vector2 r = Random.insideUnitCircle * 3f;
            Vector3 p = at + new Vector3(r.x, 0f, r.y);
            ServerArea(p, 1.5f, damage);
            RpcBurst(p, 1.5f, FxEvent.Explosion);
        }
    }

    IEnumerator Wisp(Vector3 at, float tick)
    {
        var d = Def[SkillSlot.Q];
        RpcZone(at, d.amount, 4f, FireZone, false);
        for (float end = Time.time + 4f; Time.time < end;)
        {
            yield return new WaitForSeconds(0.5f);
            ServerArea(at, d.amount, tick);
        }
    }

    // ---------- E: illusion. Blink away leaving a decoy that draws mobs and explodes. ----------

    void Illusion(SkillDef d)
    {
        Vector3 from = transform.position;
        Vector3 dir = Motor.WishDir.sqrMagnitude > 0.01f ? Motor.WishDir.normalized : -transform.forward;
        Vector3 to = from + dir * d.range;
        to.x = Mathf.Clamp(to.x, -28f, 28f); // stay inside the arena walls
        to.z = Mathf.Clamp(to.z, -28f, 28f);
        Motor.Teleport(to);
        Motor.GrantIFrames(0.3f);
        Fx.Play(FxEvent.PerfectDodge, from);
        if (Skills.Route(SkillSlot.E) == 2)
        {
            _clonePos = from;
            _cloneUntil = Time.time + CloneTime * Skills.RouteBoost(SkillSlot.E);
        }
        CmdDecoy(from);
    }

    [ServerRpc]
    void CmdDecoy(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.E) == 0) return;
        StartCoroutine(Decoy(at));
    }

    IEnumerator Decoy(Vector3 at)
    {
        var d = Def[SkillSlot.E];
        int route = Skills.Route(SkillSlot.E);
        float life = route == 1 ? DecoyLongTime * Skills.RouteBoost(SkillSlot.E) : route == 2 ? CloneTime * Skills.RouteBoost(SkillSlot.E) : d.duration;
        var decoy = new GameObject("FoxDecoy").transform; // server-side lure for mob AI
        decoy.position = at;
        RpcBlock(PrimitiveType.Capsule, at, Quaternion.identity, Vector3.one, new Color(0.35f, 0.75f, 1f, 0.6f), life, false);
        ServerArea(at, 10f, 0f, t => { if (t is Mob mob) mob.Taunt(decoy, life); });
        var boss = Guardian;
        if (boss && route == 1) boss.ServerIgnore(NetworkObject, life);
        yield return new WaitForSeconds(life);
        ServerArea(at, d.amount, d.damage * Skills.DamageScale(SkillSlot.E));
        RpcBurst(at, d.amount, FxEvent.Explosion);
        Destroy(decoy.gameObject);
    }

    // ---------- C: charm. A: an area of mobs. B: curse the boss (bigger mark, pops at the end). ----------

    [ServerRpc]
    void CmdCharm(NetworkObject target, Vector3 point)
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        int route = Skills.Route(SkillSlot.C);
        float boost = Skills.RouteBoost(SkillSlot.C);
        if (route == 1)
        {
            ServerArea(point, CharmRadius * boost, 0f, t => { if (t is Mob mob) mob.Stun(d.duration); });
            RpcZone(point, CharmRadius * boost, d.duration, new Color(1f, 0.5f, 0.8f, 0.35f), false);
        }
        if (!target || !target.TryGetComponent<Damageable>(out var dmg)) return;
        if (dmg is Mob m) m.Stun(d.duration);
        if (dmg is Boss boss)
        {
            float bonus = route == 2 ? 0.25f * boost : d.amount;
            boss.MarkVulnerable(1f + bonus, CurseTime);
            if (route == 2) StartCoroutine(Curse(boss));
        }
    }

    IEnumerator Curse(Boss boss)
    {
        float start = boss.Hp;
        yield return new WaitForSeconds(CurseTime);
        if (!boss || !boss.IsAwake) yield break;
        float dealt = Mathf.Max(0f, start - boss.Hp);
        if (boss.NearestBox(boss.transform.position) is int box)
            DamageRules.PlayerHit(gameObject, boss, box, dealt * 0.1f);
        RpcBurst(boss.transform.position, 5f, FxEvent.Explosion);
    }

    // ---------- Ult: nine tails (auto fox fire). A: fox rain around you. B: one heavenly fireball (orbs). ----------

    [ServerRpc]
    void CmdRain()
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        StartCoroutine(Rain());
    }

    IEnumerator Rain()
    {
        var d = Def[SkillSlot.Ult];
        float radius = RainRadius * Skills.RouteBoost(SkillSlot.Ult);
        RpcZone(transform.position, radius, d.duration, FireZone, true);
        for (float end = Time.time + d.duration; Time.time < end;)
        {
            ServerArea(transform.position, radius, d.damage * 0.5f * Skills.DamageScale(SkillSlot.Ult));
            yield return new WaitForSeconds(0.5f);
        }
    }

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box)
    {
        var d = Def[slot];
        if (slot == SkillSlot.Attack)
            return variant switch
            {
                1 => d.damage * 0.85f,                                           // guided
                >= 10 => d.damage * (1.5f + (variant - 10)) * Skills.RouteBoost(slot), // orb charge shot
                _ => d.damage,
            };
        if (slot == SkillSlot.Ult && variant >= 10)
            return d.damage * 4f * (1 + (variant - 10)) * Skills.RouteBoost(slot); // heavenly fox
        return d.damage;
    }

    public override string GaugeText =>
        "구슬 " + new string('●', _orbs) + new string('○', MaxOrbs - _orbs) +
        (_chargeStart >= 0f ? $"   모으는 중 {Mathf.Clamp01((Time.time - _chargeStart) / ChargeTime) * 100f:0}%" : "");
}
