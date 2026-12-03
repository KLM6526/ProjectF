using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Rabbit (healer, moon rabbit apothecary), 캐릭터 기획 H2. Lobs potions that heal allies and hurt enemies
/// where they land; fast feet (cheap dashes) and the fastest revive in the roster.
/// SkillDef knobs per slot:
/// Attack: damage and amount (= heal) per splash, range, duration = throw interval.
/// Q aid leap: range = reach, duration = leap time, amount = heal.
/// E herbs: duration = herb life, amount = heal per herb.
/// C smoke: range = aim distance, duration, amount = radius, damage = route B tick.
/// Ult elixir: range = aim distance, amount = heal, damage = route B pound; radius 6.
/// </summary>
public class RabbitKit : CasterKit
{
    static readonly Color Potion = new(0.95f, 0.45f, 0.75f), Smoke = new(0.75f, 0.75f, 0.8f, 0.55f);
    const float ThrowSpeed = 17f, Gravity = -18f, SplashRadius = 2.5f;
    const float RemedyHeal = 1.4f, RemedyDamage = 0.5f, BombDamage = 1.6f, BombRate = 1.6f;
    const int HerbCount = 3;
    const float HerbPickup = 1.2f, HerbStamina = 40f, AdrenalineMove = 1.25f, AdrenalineAttack = 1.2f, AdrenalineTime = 5f;
    const float ElixirRadius = 6f, ImmortalTaken = 0.7f;

    bool _spareUsed;                       // owner: Q route A second charge
    float _spareBackAt;
    readonly List<(int id, Vector3 pos, float until)> _herbs = new(); // server
    int _nextHerb;
    readonly Dictionary<int, GameObject> _herbMarkers = new();         // client

    public override float AttackSpeed => Skills.Route(SkillSlot.Attack) == 2 ? BombRate : 1f;

    protected override void FireBasic() => Lob(SkillSlot.Attack, (byte)Skills.Route(SkillSlot.Attack), Def[SkillSlot.Attack].range, 0.35f);

    /// <summary>Owner: throw a potion at the crosshair; it bursts on the first enemy or the ground.</summary>
    void Lob(SkillSlot slot, byte variant, float range, float size)
    {
        Vector3 target = AimRay(range).point;
        Vector3 origin = Muzzle + Vector3.up * 0.3f;
        Vector3 v = Ballistic(origin, target);
        var p = PlayerProjectile.Launch(origin, v, Gravity, 3f, size, Potion, size, Health);
        p.OnEnemy = (_, _) => true;
        p.OnEnd = at => CmdSplash(at, slot, variant);
        CmdProjectileVisual(origin, v, Gravity, 3f, Potion, size);
    }

    static Vector3 Ballistic(Vector3 from, Vector3 to)
    {
        Vector3 flat = new(to.x - from.x, 0f, to.z - from.z);
        float t = Mathf.Clamp(flat.magnitude / ThrowSpeed, 0.25f, 1.6f);
        Vector3 v = flat / t;
        v.y = (to.y - from.y - 0.5f * Gravity * t * t) / t;
        return v;
    }

    public override bool Cast(SkillSlot slot)
    {
        var d = Def[slot];
        switch (slot)
        {
            case SkillSlot.Q:
                StartCoroutine(AidLeap(d));
                if (Skills.Route(SkillSlot.Q) == 1 && !_spareUsed)
                {
                    // Route A: a second leap right away, then wait out one cooldown for it.
                    _spareUsed = true;
                    _spareBackAt = Time.time + Skills.Cooldown(SkillSlot.Q);
                    StartCoroutine(RefundNextFrame());
                }
                return true;
            case SkillSlot.E:
                CmdHerbs();
                return true;
            case SkillSlot.C:
                CmdSmoke(AimPoint(d.range));
                return true;
            case SkillSlot.Ult:
                Hud.Banner("MOON ELIXIR");
                Lob(SkillSlot.Ult, 0, d.range, 0.8f);
                return true;
        }
        return false;
    }

    IEnumerator RefundNextFrame()
    {
        yield return null; // after PlayerSkills starts the cooldown
        Skills.ReduceCooldown(SkillSlot.Q, 1f);
    }

    protected override void Update()
    {
        base.Update();
        if (IsOwner && _spareUsed && Time.time >= _spareBackAt) _spareUsed = false;
    }

    // ---------- splash (basic attack and ultimate) ----------

    [ServerRpc]
    void CmdSplash(Vector3 at, SkillSlot slot, byte variant)
    {
        if ((at - transform.position).sqrMagnitude > 35f * 35f) return;
        at = GroundSurface(at);
        if (slot == SkillSlot.Ult)
        {
            if (Skills.Rank(SkillSlot.Ult) > 0) StartCoroutine(Elixir(at));
            return;
        }
        var d = Def[SkillSlot.Attack];
        float boost = Skills.RouteBoost(SkillSlot.Attack);
        float damage = d.damage * Skills.DamageScale(SkillSlot.Attack) * variant switch { 1 => RemedyDamage, 2 => BombDamage * boost, _ => 1f };
        float heal = variant switch { 1 => d.amount * RemedyHeal * boost, 2 => 0f, _ => d.amount };
        ServerArea(at, SplashRadius, damage);
        HealBotsNear(at, SplashRadius, heal);
        if (heal > 0f)
            foreach (var p in AlliesNear(at, SplashRadius)) ServerHealAlly(p, heal);
        RpcBurst(at, SplashRadius, heal > 0f ? FxEvent.LevelUp : FxEvent.Explosion);
    }

    // ---------- Q: aid leap to an ally (A: two charges, B: stun on landing) ----------

    IEnumerator AidLeap(SkillDef d)
    {
        CancelAttack();
        var ally = AimAlly(d.range);
        Vector3 delta = ally.transform.position - transform.position;
        Vector3 dir = ally != Health ? Vector3.ProjectOnPlane(delta, Vector3.up).normalized : AimDirection();
        float distance = ally != Health ? Mathf.Clamp(delta.magnitude - 1f, 0.5f, d.range) : 6f;
        transform.rotation = Quaternion.LookRotation(dir);
        Motor.Lunge(dir, distance, d.duration, invulnerable: true);
        Motor.Launch(7f, 0f);
        yield return new WaitForSeconds(d.duration);
        CmdLand(ally.NetworkObject);
    }

    [ServerRpc]
    void CmdLand(NetworkObject ally)
    {
        if (Skills.Rank(SkillSlot.Q) == 0) return;
        var d = Def[SkillSlot.Q];
        if (ally && ally.TryGetComponent<PlayerHealth>(out var p)) ServerHealAlly(p, d.amount);
        if (ally != NetworkObject) ServerHealAlly(Health, d.amount * 0.5f);
        RpcBurst(transform.position, 2f, FxEvent.LevelUp);
        if (Skills.Route(SkillSlot.Q) == 2)
        {
            ServerArea(transform.position, 3f, 0f, t => { if (t is Mob mob) mob.Stun(Skills.RouteBoost(SkillSlot.Q)); });
            RpcBurst(transform.position, 3f, FxEvent.Stomp);
        }
    }

    // ---------- E: herbs on the ground (A: stamina too, B: adrenaline) ----------

    [ServerRpc]
    void CmdHerbs()
    {
        if (Skills.Rank(SkillSlot.E) == 0) return;
        var d = Def[SkillSlot.E];
        for (int i = 0; i < HerbCount; i++)
        {
            float a = (i / (float)HerbCount + Random.value * 0.2f) * Mathf.PI * 2f;
            Vector3 pos = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(2f, 3.5f);
            pos = GroundSurface(pos);
            int id = _nextHerb++;
            _herbs.Add((id, pos, Time.time + d.duration));
            RpcHerb(id, pos, true);
        }
    }

    void FixedUpdate()
    {
        if (!IsServerInitialized || _herbs.Count == 0) return;
        var d = Def[SkillSlot.E];
        int route = Skills.Route(SkillSlot.E);
        float boost = Skills.RouteBoost(SkillSlot.E);
        for (int i = _herbs.Count - 1; i >= 0; i--)
        {
            var (id, pos, until) = _herbs[i];
            PlayerHealth taker = null;
            foreach (var p in AlliesNear(pos, HerbPickup))
            {
                taker = p;
                break;
            }
            if (!taker && Time.time < until) continue;
            _herbs.RemoveAt(i);
            RpcHerb(id, pos, false);
            if (!taker) continue;
            ServerHealAlly(taker, d.amount);
            if (route == 1 && taker.TryGetComponent<PlayerMotor>(out var motor)) motor.TargetRefundStamina(taker.Owner, HerbStamina * boost);
            if (route == 2)
            {
                ServerBuff(taker, BuffKind.MoveSpeed, AdrenalineMove * boost, AdrenalineTime);
                ServerBuff(taker, BuffKind.AttackSpeed, AdrenalineAttack * boost, AdrenalineTime);
            }
        }
    }

    [ObserversRpc]
    void RpcHerb(int id, Vector3 pos, bool on)
    {
        if (on) _herbMarkers[id] = SkillVisual.Block(PrimitiveType.Cube, pos + Vector3.up * 0.3f, Quaternion.Euler(0f, 45f, 0f),
            new Vector3(0.4f, 0.4f, 0.4f), new Color(0.4f, 0.9f, 0.4f), 60f);
        else if (_herbMarkers.Remove(id, out var marker) && marker)
        {
            Fx.Play(FxEvent.LevelUp, pos + Vector3.up * 0.5f);
            Destroy(marker);
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        foreach (var m in _herbMarkers.Values)
            if (m) Destroy(m);
        _herbMarkers.Clear();
    }

    // ---------- C: smoke that swallows mob shots (A: blinds mobs inside, B: tear gas) ----------

    [ServerRpc]
    void CmdSmoke(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        if ((at - transform.position).sqrMagnitude > (d.range + 3f) * (d.range + 3f)) at = transform.position;
        RpcBlock(PrimitiveType.Sphere, at, Quaternion.identity, Vector3.one * d.amount * 2f, Smoke, d.duration, true);
        StartCoroutine(SmokeTicks(at));
    }

    IEnumerator SmokeTicks(Vector3 at)
    {
        var d = Def[SkillSlot.C];
        int route = Skills.Route(SkillSlot.C);
        float boost = Skills.RouteBoost(SkillSlot.C);
        for (float end = Time.time + d.duration; Time.time < end;)
        {
            if (route == 1) ServerArea(at, d.amount, 0f, t => { if (t is Mob mob) mob.Stun(0.6f); });
            if (route == 2)
                ServerArea(at, d.amount, d.damage * boost * Skills.DamageScale(SkillSlot.C),
                    t => { if (t is Mob mob) mob.Slow(0.5f, 0.6f); });
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---------- Ult: moon elixir (revives). A: overheal shields + toughness. B: rice-cake mortar pounds. ----------

    IEnumerator Elixir(Vector3 at)
    {
        var d = Def[SkillSlot.Ult];
        int route = Skills.Route(SkillSlot.Ult);
        float boost = Skills.RouteBoost(SkillSlot.Ult);
        RpcZone(at, ElixirRadius, 1.5f, new Color(1f, 0.9f, 0.5f, 0.4f), false);
        foreach (var p in DownedNear(at, ElixirRadius)) p.ServerAddReviveProgress(1f, 0.5f);
        HealBotsNear(at, ElixirRadius, d.amount);
        foreach (var p in AlliesNear(at, ElixirRadius))
        {
            float missing = p.MaxHp - p.Hp;
            ServerHealAlly(p, d.amount);
            if (route == 1)
            {
                p.ServerGainShield(Mathf.Max(0f, d.amount - missing) * boost, 8f);
                ServerBuff(p, BuffKind.DamageTaken, ImmortalTaken, 5f);
            }
        }
        RpcBurst(at, ElixirRadius, FxEvent.LevelUp);
        if (route != 2) yield break;

        RpcBlock(PrimitiveType.Cylinder, at + Vector3.up * 0.6f, Quaternion.identity, new Vector3(2f, 0.6f, 2f), new Color(0.8f, 0.8f, 0.85f), 2.2f, false);
        for (int i = 0; i < 3; i++)
        {
            yield return new WaitForSeconds(0.6f);
            ServerArea(at, ElixirRadius, d.damage * boost * Skills.DamageScale(SkillSlot.Ult));
            HealBotsNear(at, ElixirRadius, d.amount * 0.3f);
            foreach (var p in AlliesNear(at, ElixirRadius)) ServerHealAlly(p, d.amount * 0.3f);
            RpcBurst(at, ElixirRadius, FxEvent.Slam);
        }
    }
}
