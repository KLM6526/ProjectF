using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Turtle (tank, water barrier), 캐릭터 기획 T3. Right click crouches into the shell: 80% less damage from
/// every side, no moving or swinging, stamina per blocked damage. Route B (surge) fills with water while
/// crouched and bursts when right click is let go.
/// SkillDef knobs per slot:
/// Attack: range = surge radius, damage = full-charge surge, amount = route A shield per hit.
/// Q water wall: range = width, duration, damage = route B tide damage.
/// E bubble: range = reach, duration, amount = shield.
/// C shell ring: range = taunt radius, duration = taunt time, amount = damage taken multiplier, damage = route B spin.
/// Ult deep dome: range = radius (route B wave length), duration, amount = heal per second, damage = route B wave.
/// </summary>
public class TurtleKit : CharacterKit
{
    const float CrouchReduction = 0.8f, CrouchStaminaPerDamage = 0.5f;
    const float SurgeFullCharge = 2f, SurgeStun = 1.5f, SurgeStagger = 200f;
    const float WallHeight = 2.5f, WallSlow = 0.5f, TideDistance = 8f, TideTime = 2f;
    const float ChainShield = 0.5f, ChainRadius = 10f, ReflectRadius = 3f, ReflectDamage = 40f;
    const float ShellShieldRatio = 0.3f, ShellStagger = 100f, SpinDistance = 8f;
    const float DomeTaken = 0.5f, FortressTaken = 0.3f, WaveWidth = 5f, WaveStagger = 400f;
    static readonly Color Water = new(0.3f, 0.6f, 1f, 0.35f);

    float _surge = -1f;               // owner: water built while crouched (route B), -1 = none
    float _shellUntil, _rootedUntil;  // owner
    readonly Dictionary<PlayerHealth, float> _reflectBubbles = new(); // server: route B bubbles until

    protected override bool UsesAim => true;
    bool Crouching => AimHeld && !Motor.IsDashing;
    public override float MoveSpeed => Crouching || Time.time < _rootedUntil ? 0f : 1f;
    public override bool BlocksBasicAttack => Crouching;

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
                CmdWall(AimDirection());
                return true;
            case SkillSlot.E:
                CmdBubble(AimAlly(d.range).NetworkObject);
                return true;
            case SkillSlot.C:
                _shellUntil = Time.time + d.duration;
                Fx.Play(FxEvent.Roar, transform.position + Vector3.down * 0.9f, Flat, d.range * 2f);
                Hud.Banner("TAUNT");
                CmdShell();
                if (Skills.Route(SkillSlot.C) == 2) StartCoroutine(ShellSpin(d));
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2) StartCoroutine(TidalWave(d));
                else
                {
                    if (Skills.Route(SkillSlot.Ult) == 1) _rootedUntil = Time.time + d.duration;
                    Hud.Banner("DEEP DOME");
                    CmdDome();
                }
                return true;
        }
        return false;
    }

    // ---------- basic attack: A shields on hit, B surge from the shell ----------

    void Update()
    {
        if (!IsOwner || Skills.Route(SkillSlot.Attack) != 2) return;
        if (Crouching) _surge = Mathf.Max(0f, _surge) + Time.deltaTime;
        else if (_surge >= 0f)
        {
            float charge = Mathf.Clamp01(_surge / SurgeFullCharge);
            _surge = -1f;
            if (charge < 0.1f) return;
            float r = Def[SkillSlot.Attack].range;
            Fx.Play(FxEvent.Stomp, transform.position + Vector3.down * 0.9f, Flat, r * 2f);
            HitSphere(transform.position, r, SkillSlot.Attack, (byte)Mathf.Max(1, Mathf.RoundToInt(charge * 10f)), 0.3f + 0.6f * charge);
        }
    }

    public override void OwnerOnBasicHit()
    {
        if (Skills.Route(SkillSlot.Attack) == 1) CmdGuardShield();
    }

    [ServerRpc]
    void CmdGuardShield()
    {
        if (Skills.Route(SkillSlot.Attack) != 1) return;
        Health.ServerGainShield(Def[SkillSlot.Attack].amount * Skills.RouteBoost(SkillSlot.Attack), 4f);
    }

    public override float InterceptHit(float damage, Vector3? from)
    {
        if (Crouching)
        {
            float blocked = damage * CrouchReduction;
            if (Motor.SpendStamina(blocked * CrouchStaminaPerDamage))
            {
                damage -= blocked;
                Fx.Play(FxEvent.Counter, transform.position + Vector3.up * 0.5f);
            }
            else Hud.Banner("GUARD BREAK");
        }
        if (Time.time < _shellUntil && Skills.Route(SkillSlot.C) == 1 && damage > 0f) CmdShellShield(damage);
        return damage;
    }

    // ---------- Q: water wall. A: fortress arc around the turtle. B: tide rolling forward. ----------

    [ServerRpc]
    void CmdWall(Vector3 dir)
    {
        if (Skills.Rank(SkillSlot.Q) == 0) return;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        var d = Def[SkillSlot.Q];
        switch (Skills.Route(SkillSlot.Q))
        {
            case 1:
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 seg = Quaternion.Euler(0f, 50f * i, 0f) * dir;
                    PlaceWall(transform.position + seg * 3.5f, seg, d.range * 0.6f * Skills.RouteBoost(SkillSlot.Q), d.duration);
                }
                break;
            case 2:
                StartCoroutine(Tide(dir, d));
                break;
            default:
                PlaceWall(transform.position + dir * 2.5f, dir, d.range, d.duration);
                break;
        }
    }

    [Server]
    void PlaceWall(Vector3 center, Vector3 dir, float width, float duration)
    {
        var rot = Quaternion.LookRotation(dir);
        RpcBlock(PrimitiveType.Cube, center + Vector3.up * (WallHeight * 0.5f), rot, new Vector3(width, WallHeight, 0.6f), Water, duration, true);
        StartCoroutine(SlowAcross(center, rot, width, duration));
    }

    /// <summary>Server: mobs wading through the wall are slowed.</summary>
    IEnumerator SlowAcross(Vector3 center, Quaternion rot, float width, float duration)
    {
        var inv = Quaternion.Inverse(rot);
        for (float t = 0f; t < duration; t += 0.25f)
        {
            foreach (var mob in Mob.Alive)
            {
                Vector3 local = inv * (mob.transform.position - center);
                if (Mathf.Abs(local.x) <= width * 0.5f && Mathf.Abs(local.z) <= 1.2f) mob.Slow(WallSlow, 1f);
            }
            yield return new WaitForSeconds(0.25f);
        }
    }

    IEnumerator Tide(Vector3 dir, SkillDef d)
    {
        var rot = Quaternion.LookRotation(dir);
        var inv = Quaternion.Inverse(rot);
        Vector3 start = transform.position + dir * 2f;
        float damage = d.damage * Skills.DamageScale(SkillSlot.Q) * Skills.RouteBoost(SkillSlot.Q);
        var once = new HashSet<Mob>();
        for (float t = 0f; t < TideTime; t += 0.2f)
        {
            Vector3 at = start + dir * (TideDistance * t / TideTime);
            RpcBlock(PrimitiveType.Cube, at + Vector3.up * (WallHeight * 0.5f), rot, new Vector3(d.range, WallHeight, 0.6f), Water, 0.22f, true);
            foreach (var mob in Mob.Alive.ToArray())
            {
                Vector3 local = inv * (mob.transform.position - at);
                if (Mathf.Abs(local.x) > d.range * 0.5f || Mathf.Abs(local.z) > 1.5f) continue;
                mob.Push(dir * 1.2f);
                if (once.Add(mob)) DamageRules.PlayerHit(gameObject, mob, 0, damage);
            }
            yield return new WaitForSeconds(0.2f);
        }
        PlaceWall(start + dir * TideDistance, dir, d.range, Mathf.Max(1f, d.duration - TideTime));
    }

    // ---------- E: bubble. A: weaker bubbles on everyone nearby. B: bursts when broken. ----------

    [ServerRpc]
    void CmdBubble(NetworkObject target)
    {
        if (Skills.Rank(SkillSlot.E) == 0 || !target || !target.TryGetComponent<PlayerHealth>(out var p)) return;
        var d = Def[SkillSlot.E];
        float shield = d.amount * Skills.DamageScale(SkillSlot.E);
        Bubble(p, shield, d.duration);
        int route = Skills.Route(SkillSlot.E);
        if (route == 1)
            foreach (var other in AlliesNear(p.transform.position, ChainRadius))
                if (other != p) Bubble(other, shield * ChainShield * Skills.RouteBoost(SkillSlot.E), d.duration);
        if (route == 2) _reflectBubbles[p] = Time.time + d.duration;
    }

    [Server]
    void Bubble(PlayerHealth p, float shield, float duration)
    {
        p.ServerGainShield(shield, duration);
        RpcBubble(p.NetworkObject, duration);
    }

    [ObserversRpc]
    void RpcBubble(NetworkObject target, float duration)
    {
        if (!target) return;
        SkillVisual.Zone(target.transform.position, 1.2f, Water, duration, target.transform);
        Fx.Play(FxEvent.Counter, target.transform.position + Vector3.up);
    }

    [Server]
    void OnShieldBroken(PlayerHealth p)
    {
        if (!_reflectBubbles.TryGetValue(p, out float until)) return;
        _reflectBubbles.Remove(p);
        if (Time.time > until) return;
        Vector3 at = p.transform.position;
        ServerArea(at, ReflectRadius, ReflectDamage * Skills.RouteBoost(SkillSlot.E), t =>
        {
            if (t is Mob mob) mob.Push(Vector3.ProjectOnPlane(mob.transform.position - at, Vector3.up).normalized * 2.5f);
        });
        RpcBurst(at, ReflectRadius, FxEvent.Counter);
    }

    // ---------- C: shell ring (taunt + armor). A: hits taken become shield. B: spin charge at the end. ----------

    [ServerRpc]
    void CmdShell()
    {
        if (Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        ServerTaunt(transform.position, d.range, d.duration);
        ServerBuff(Health, BuffKind.DamageTaken, d.amount, d.duration);
        RpcBurst(transform.position, d.range, FxEvent.Roar);
    }

    [ServerRpc]
    void CmdShellShield(float damage)
    {
        if (Skills.Route(SkillSlot.C) != 1) return;
        Health.ServerGainShield(Mathf.Clamp(damage, 0f, 100f) * ShellShieldRatio * Skills.RouteBoost(SkillSlot.C), 5f);
    }

    IEnumerator ShellSpin(SkillDef d)
    {
        yield return new WaitForSeconds(d.duration);
        if (!Health.IsAlive) yield break;
        CancelAttack();
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Hud.Banner("SHELL SPIN");
        Motor.Lunge(dir, SpinDistance, 0.6f, invulnerable: true);
        var once = new HashSet<Damageable>();
        for (float t = 0f; t < 0.6f; t += 0.1f)
        {
            Fx.Play(FxEvent.SwingHeavy, transform.position + Vector3.up, transform.rotation);
            HitSphere(transform.position, 1.8f, SkillSlot.C, 0, 0.5f, once);
            yield return new WaitForSeconds(0.1f);
        }
    }

    // ---------- Ult: deep dome. A: stronger but the turtle is rooted. B: tidal wave instead. ----------

    [ServerRpc]
    void CmdDome()
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        StartCoroutine(Dome(transform.position));
    }

    IEnumerator Dome(Vector3 center)
    {
        var d = Def[SkillSlot.Ult];
        float taken = Skills.Route(SkillSlot.Ult) == 1
            ? Mathf.Max(0.1f, 1f - (1f - FortressTaken) * Skills.RouteBoost(SkillSlot.Ult))
            : DomeTaken;
        RpcZone(center, d.range, d.duration, Water, false);
        for (float t = 0f; t < d.duration; t += 0.5f)
        {
            foreach (var p in AlliesNear(center, d.range))
            {
                ServerBuff(p, BuffKind.DamageTaken, taken, 0.6f);
                ServerHealAlly(p, d.amount * 0.5f);
            }
            yield return new WaitForSeconds(0.5f);
        }
    }

    IEnumerator TidalWave(SkillDef d)
    {
        CancelAttack();
        Vector3 dir = AimDirection();
        transform.rotation = Quaternion.LookRotation(dir);
        Hud.Banner("TIDAL WAVE");
        Motor.Locked = true;
        yield return new WaitForSeconds(0.3f);
        Motor.Locked = false;
        var once = new HashSet<Damageable>();
        Vector3 from = transform.position;
        for (float x = 2f; x <= d.range; x += 1.5f)
        {
            Vector3 at = from + dir * x;
            Fx.Play(FxEvent.Stomp, GroundSurface(at) + Vector3.up * 0.1f, Flat, WaveWidth);
            HitSphere(at, WaveWidth * 0.5f, SkillSlot.Ult, 1, 0.4f, once);
            yield return new WaitForSeconds(0.06f);
        }
    }

    // ---------- server damage ----------

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => (slot, variant) switch
    {
        (SkillSlot.Attack, _) => Def[slot].damage * variant / 10f * Skills.RouteBoost(slot),
        (SkillSlot.Ult, 1) => Def[slot].damage * Skills.RouteBoost(slot),
        (SkillSlot.C, _) => Def[slot].damage * Skills.RouteBoost(slot),
        _ => Def[slot].damage,
    };

    protected override float ServerSkillStagger(SkillSlot slot, byte variant) => (slot, variant) switch
    {
        (SkillSlot.Attack, _) => SurgeStagger * variant / 10f,
        (SkillSlot.C, _) => ShellStagger,
        (SkillSlot.Ult, 1) => WaveStagger * Skills.RouteBoost(slot),
        _ => 0f,
    };

    protected override void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant)
    {
        if (target is not Mob mob) return;
        Vector3 away = Vector3.ProjectOnPlane(mob.transform.position - transform.position, Vector3.up).normalized;
        switch (slot)
        {
            case SkillSlot.Attack: mob.Stun(SurgeStun * variant / 10f); break;
            case SkillSlot.C: mob.Push(away * 2f); break;
            case SkillSlot.Ult: mob.Push(away * 3f); break;
        }
    }

    public override string GaugeText =>
        _surge >= 0f ? $"물살 {Mathf.Clamp01(_surge / SurgeFullCharge) * 100f:0}%" :
        Crouching ? "웅크리기" : null;
}
