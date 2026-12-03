using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

/// <summary>
/// Panda (healer, ki brawler), 캐릭터 기획 H4. Every landed blow heals allies within 5m a little and builds
/// ki; at full ki the next skill heal is doubled. Route B's third palm fires a wave that heals allies it
/// passes through.
/// SkillDef knobs per slot:
/// Attack: amount = heal per hit (route B wave: x3), range = palm wave reach.
/// Q ki wave: range = radius, damage, amount = heal.
/// E roll: range = distance, damage, amount = shield for both on an ally bump.
/// C bamboo: range = place reach, duration, amount = heal per second.
/// Ult heaven and earth: duration, amount = heal per wave; route B palm: damage, range = reach.
/// </summary>
public class PandaKit : CharacterKit
{
    const float KiMax = 100f, KiPerHit = 10f, PalmHealRadius = 5f, PalmWaveSpeed = 20f, WaveSpeed = 25f;
    const float StaminaGift = 30f, QuakeStun = 1.5f, QuakeStagger = 250f;
    const float RollTime = 0.5f, RollRadius = 1.4f, BoulderRadius = 2.2f, RollShieldTime = 5f;
    const float TurretRadius = 6f, VigorHeal = 1.5f, LifeHaste = 0.2f, LifeTime = 5f;
    const float UltTaken = 0.7f, UltWaveRadius = 6f, RebirthRadius = 8f, RebirthHeal = 1.4f, PalmStagger = 1200f;
    static readonly Color Bamboo = new(0.45f, 0.8f, 0.35f, 0.3f);
    static readonly Color Ki = new(0.6f, 1f, 0.7f);

    readonly SyncVar<float> _ki = new();   // server-owned, the owner's HUD reads it
    float _serverUltUntil, _ultHealMult = 1f; // server
    Coroutine _turret;                     // server
    bool _spareUsed;                       // owner: route A second roll
    float _spareBackAt;

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                Fx.Play(FxEvent.Stomp, transform.position + Vector3.down * 0.9f, Flat, d.range * 2f);
                CmdWave();
                return true;
            case SkillSlot.E:
                StartCoroutine(Roll(d));
                if (Skills.Route(SkillSlot.E) == 1 && !_spareUsed)
                {
                    _spareUsed = true;
                    _spareBackAt = Time.time + Skills.Cooldown(SkillSlot.E);
                    StartCoroutine(RefundNextFrame());
                }
                return true;
            case SkillSlot.C:
                CmdBamboo(AimPoint(d.range));
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2)
                {
                    CancelAttack();
                    Vector3 dir = AimDirection();
                    transform.rotation = Quaternion.LookRotation(dir);
                    Hud.Banner("백보신권");
                    var p = Shoot(Muzzle, dir * WaveSpeed, SkillSlot.Ult, 1, Ki, 1.2f, 0f, d.range / WaveSpeed, pierce: true);
                    p.OnAlly = ally => CmdFullHeal(ally.NetworkObject);
                }
                else
                {
                    Hud.Banner("천지 기공");
                    CmdUlt();
                }
                return true;
        }
        return false;
    }

    void Update()
    {
        if (IsOwner && _spareUsed && Time.time >= _spareBackAt) _spareUsed = false;
    }

    IEnumerator RefundNextFrame()
    {
        yield return null; // after PlayerSkills starts the cooldown
        Skills.ReduceCooldown(SkillSlot.E, 1f);
    }

    /// <summary>Server: full ki doubles this heal and empties the gauge.</summary>
    [Server]
    float SpendKi()
    {
        if (_ki.Value < KiMax) return 1f;
        _ki.Value = 0f;
        return 2f;
    }

    // ---------- basic attack: heal on hit, ki. B: the third palm sends a healing wave. ----------

    public override void ServerOnBasicHit(Damageable target)
    {
        _ki.Value = Mathf.Min(KiMax, _ki.Value + KiPerHit);
        HealBotsNear(transform.position, PalmHealRadius, Def[SkillSlot.Attack].amount);
        foreach (var p in AlliesNear(transform.position, PalmHealRadius)) ServerHealAlly(p, Def[SkillSlot.Attack].amount);
        if (Time.time >= _serverUltUntil) return;
        // Heaven and earth: every blow is a healing wave.
        HealBotsNear(transform.position, UltWaveRadius, Def[SkillSlot.Ult].amount * _ultHealMult);
        foreach (var p in AlliesNear(transform.position, UltWaveRadius)) ServerHealAlly(p, Def[SkillSlot.Ult].amount * _ultHealMult);
        RpcBurst(transform.position, UltWaveRadius, FxEvent.Roar);
    }

    public override void OwnerOnSwing(byte table, int step, bool last)
    {
        if (table != 2 || !last) return;
        var p = Shoot(Muzzle, transform.forward * PalmWaveSpeed, SkillSlot.Attack, 1, Ki, 0.7f, 0f,
            Def[SkillSlot.Attack].range / PalmWaveSpeed, pierce: true);
        p.OnAlly = ally => CmdPalmHeal(ally.NetworkObject);
    }

    [ServerRpc]
    void CmdPalmHeal(NetworkObject target)
    {
        if (Skills.Route(SkillSlot.Attack) != 2 || !target || !target.TryGetComponent<PlayerHealth>(out var p)) return;
        ServerHealAlly(p, Def[SkillSlot.Attack].amount * 3f * Skills.RouteBoost(SkillSlot.Attack));
    }

    // ---------- Q: ki wave. A: stronger heal + stamina. B: stun and boss stagger. ----------

    [ServerRpc]
    void CmdWave()
    {
        if (Skills.Rank(SkillSlot.Q) == 0) return;
        var d = Def[SkillSlot.Q];
        int route = Skills.Route(SkillSlot.Q);
        float heal = d.amount * SpendKi() * (route == 1 ? 1.4f * Skills.RouteBoost(SkillSlot.Q) : 1f);
        Vector3 at = transform.position;
        ServerArea(at, d.range, d.damage * Skills.DamageScale(SkillSlot.Q), t =>
        {
            if (t is not Mob mob) return;
            mob.Push(Vector3.ProjectOnPlane(mob.transform.position - at, Vector3.up).normalized * 2.5f);
            if (route == 2) mob.Stun(QuakeStun * Skills.RouteBoost(SkillSlot.Q));
        }, route == 2 ? QuakeStagger * Skills.RouteBoost(SkillSlot.Q) : 0f);
        HealBotsNear(at, d.range, heal);
        foreach (var p in AlliesNear(at, d.range))
        {
            ServerHealAlly(p, heal);
            if (route == 1 && p.TryGetComponent<PlayerMotor>(out var motor)) motor.TargetRefundStamina(p.Owner, StaminaGift);
        }
        RpcBurst(at, d.range, FxEvent.Roar);
    }

    // ---------- E: roll (bump an ally: both shielded). A: two charges. B: boulder (bigger, harder push). ----------

    IEnumerator Roll(SkillDef d)
    {
        CancelAttack();
        int route = Skills.Route(SkillSlot.E);
        float r = route == 2 ? BoulderRadius * Skills.RouteBoost(SkillSlot.E) : RollRadius;
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Motor.Lunge(dir, d.range, RollTime, invulnerable: false);
        var once = new HashSet<Damageable>();
        var bumped = new HashSet<PlayerHealth>();
        for (float t = 0f; t < RollTime; t += 0.05f)
        {
            HitSphere(transform.position + dir * 0.8f, r, SkillSlot.E, 0, 0.4f, once);
            foreach (var p in PlayerHealth.All)
                if (p != Health && p.IsAlive && Vector3.Distance(p.transform.position, transform.position) <= r + 0.6f && bumped.Add(p))
                    CmdRollShield(p.NetworkObject);
            yield return new WaitForSeconds(0.05f);
        }
    }

    [ServerRpc]
    void CmdRollShield(NetworkObject target)
    {
        if (Skills.Rank(SkillSlot.E) == 0 || !target || !target.TryGetComponent<PlayerHealth>(out var p)) return;
        if (Vector3.Distance(p.transform.position, transform.position) > 5f) return;
        float shield = Def[SkillSlot.E].amount * Skills.DamageScale(SkillSlot.E);
        p.ServerGainShield(shield, RollShieldTime);
        Health.ServerGainShield(shield, RollShieldTime);
    }

    // ---------- C: bamboo turret (one at a time). A: vigor (more healing). B: life (attack speed on heal). ----------

    [ServerRpc]
    void CmdBamboo(Vector3 point)
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        if (Vector3.Distance(point, transform.position) > d.range + 3f) point = transform.position;
        if (_turret != null) StopCoroutine(_turret);
        _turret = StartCoroutine(Turret(point, d, SpendKi()));
    }

    IEnumerator Turret(Vector3 point, SkillDef d, float kiMult)
    {
        int route = Skills.Route(SkillSlot.C);
        float heal = d.amount * kiMult * (route == 1 ? VigorHeal * Skills.RouteBoost(SkillSlot.C) : 1f);
        RpcBlock(PrimitiveType.Cylinder, point + Vector3.up, Quaternion.identity, new Vector3(0.4f, 1f, 0.4f),
            new Color(0.35f, 0.7f, 0.25f), d.duration, false);
        RpcZone(point, TurretRadius, d.duration, Bamboo, false);
        for (float t = 0f; t < d.duration; t += 1f)
        {
            HealBotsNear(point, TurretRadius, heal);
            foreach (var p in AlliesNear(point, TurretRadius))
            {
                ServerHealAlly(p, heal);
                if (route == 2) ServerBuff(p, BuffKind.AttackSpeed, 1f + LifeHaste * Skills.RouteBoost(SkillSlot.C), LifeTime);
            }
            yield return new WaitForSeconds(1f);
        }
        _turret = null;
    }

    // ---------- Ult: heaven and earth (every blow a heal wave). A: revives the downed. B: one giant palm. ----------

    [ServerRpc]
    void CmdUlt()
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        var d = Def[SkillSlot.Ult];
        int route = Skills.Route(SkillSlot.Ult);
        _serverUltUntil = Time.time + d.duration;
        _ultHealMult = SpendKi() * (route == 1 ? RebirthHeal * Skills.RouteBoost(SkillSlot.Ult) : 1f);
        ServerBuff(Health, BuffKind.DamageTaken, UltTaken, d.duration);
        RpcZone(transform.position, UltWaveRadius, d.duration, Bamboo, true);
        if (route != 1) return;
        foreach (var p in DownedNear(transform.position, RebirthRadius)) p.ServerRevive(0.5f);
    }

    [ServerRpc]
    void CmdFullHeal(NetworkObject target)
    {
        if (Skills.Route(SkillSlot.Ult) != 2 || !target || !target.TryGetComponent<PlayerHealth>(out var p)) return;
        p.ServerHeal(p.MaxHp);
        RpcBurst(p.transform.position, 1.5f, FxEvent.LevelUp);
    }

    // ---------- server damage ----------

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => (slot, variant) switch
    {
        (SkillSlot.Ult, 1) => Def[slot].damage * Skills.RouteBoost(slot),
        (SkillSlot.Attack, _) => Def[slot].damage,
        _ => Def[slot].damage,
    };

    protected override float ServerSkillStagger(SkillSlot slot, byte variant) =>
        slot == SkillSlot.Ult && variant == 1 ? PalmStagger * Skills.RouteBoost(slot) : 0f;

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (target is Mob mob && slot == SkillSlot.E)
            mob.Push(transform.forward * (Skills.Route(SkillSlot.E) == 2 ? 3f : 1.5f));
    }

    public override string GaugeText => _ki.Value >= KiMax ? "기 가득! 다음 치유 2배" : $"기 {_ki.Value:0}/{KiMax:0}";
}
