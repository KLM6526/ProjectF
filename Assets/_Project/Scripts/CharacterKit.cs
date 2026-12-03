using System;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Base for a character's skills. Owner casts and judges hits locally (instant feel); the server
/// recomputes damage from kit data, ranks and buffs, then applies it. One subclass per character.
/// Shared parts (캐릭터 기획 3장): aiming (ground point, camera ray, ally under the crosshair), owner input
/// for kits with their own basic attack or a right-click stance, server area/ally/taunt helpers and
/// cosmetic RPCs (zones, placed objects, projectiles, links).
/// </summary>
[RequireComponent(typeof(PlayerSkills))]
public abstract class CharacterKit : NetworkBehaviour
{
    // Server-side validation slack, as for basic attacks.
    const float RangeTolerance = 3f;
    const float MinHitInterval = 0.05f; // per target
    protected static readonly Quaternion Flat = Quaternion.Euler(90f, 0f, 0f);

    protected PlayerSkills Skills { get; private set; }
    protected PlayerMotor Motor { get; private set; }
    protected PlayerCombat Combat { get; private set; }
    protected PlayerHealth Health { get; private set; }
    protected PlayerBuffs Buffs { get; private set; }
    protected KitDef Def => Skills.Kit;

    readonly Dictionary<NetworkObject, float> _lastServerHit = new();
    CinemachineImpulseSource _impulse;
    InputAction _attack, _aim, _rankUp;
    InputAction[] _skillActions;
    static Boss _boss;

    protected static Boss Guardian => _boss ? _boss : _boss = FindAnyObjectByType<Boss>();

    protected virtual void Awake()
    {
        Skills = GetComponent<PlayerSkills>();
        Motor = GetComponent<PlayerMotor>();
        Combat = GetComponent<PlayerCombat>();
        Health = GetComponent<PlayerHealth>();
        Buffs = GetComponent<PlayerBuffs>();
        _impulse = GetComponent<CinemachineImpulseSource>();
    }

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        var a = InputSystem.actions;
        _attack = a.FindAction("Player/Attack");
        _aim = a.FindAction("Player/Aim");
        _rankUp = a.FindAction("Player/RankUp");
        _skillActions = new[] { _attack, a.FindAction("Player/SkillQ"), a.FindAction("Player/SkillE"), a.FindAction("Player/SkillC"), a.FindAction("Player/Ultimate") };
        if (UsesAim) ContextInput.Register("Aim", () => Health.IsAlive);
    }

    public override void OnStopClient()
    {
        if (IsOwner && UsesAim) ContextInput.Unregister("Aim");
    }

    // Server skill loops (zones, banners, bleeds) end with the session instead of ticking on a dead server.
    public override void OnStopServer()
    {
        base.OnStopServer();
        StopAllCoroutines();
    }

    protected void Shake(float force)
    {
        if (_impulse) _impulse.GenerateImpulse(force);
    }

    /// <summary>Owner: stop any basic attack in progress before a skill takes over.</summary>
    protected void CancelAttack()
    {
        if (Combat) Combat.Cancel();
    }

    // ---------- hooks ----------

    /// <summary>Owner: start the skill. Return false to refuse (no cooldown spent).</summary>
    public abstract bool Cast(SkillSlot slot);

    /// <summary>Owner, before a hit lands on this player (from = where the attack came from, if known).
    /// Returns the damage that still goes through.</summary>
    public virtual float InterceptHit(float damage, Vector3? from) => damage;

    /// <summary>Owner-local multipliers from active skills (combo timing, movement).</summary>
    public virtual float AttackSpeed => 1f;
    public virtual float MoveSpeed => 1f;
    /// <summary>True while the kit controls facing (e.g. aiming); the motor stops turning to move input.</summary>
    public virtual bool HoldsFacing => false;
    /// <summary>True while the kit forbids starting melee swings (guard stance, thrown weapon).</summary>
    public virtual bool BlocksBasicAttack => false;
    /// <summary>Owner: replace a dash that is about to happen (stamina already spent). True = handled.</summary>
    public virtual bool OverrideDash(Vector3 dir) => false;
    /// <summary>Casters that aim through the camera show the rifle crosshair.</summary>
    public virtual bool ShowsCrosshair => false;
    /// <summary>Owner: how fast a route B charged strike fills (tiger spirit).</summary>
    public virtual float ChargeSpeed => 1f;
    /// <summary>Melee reach multiplier on swing range and radius (owner and server).</summary>
    public virtual float ReachMult => 1f;
    /// <summary>Rifle kits: a shot that stops on a teammate counts as an ally hit (owl heal bolts).</summary>
    public virtual bool RifleHitsAllies => false;
    /// <summary>Server: after a rifle shot is accepted; ally = teammate struck, aimed = zoomed in.</summary>
    public virtual void ServerOnRifleShot(Vector3 point, PlayerHealth ally, byte profile, bool aimed) { }
    /// <summary>Server: extra multiplier on a rifle hit's damage.</summary>
    public virtual float ServerRifleDamage(byte profile, bool aimed) => 1f;
    /// <summary>Owner: a character resource for the HUD (heat, orbs, ki), or null.</summary>
    public virtual string GaugeText => null;

    /// <summary>Which basic-attack table is active: 0 base, 1 alternate (e.g. flurry), 2 route B.</summary>
    public virtual bool UseAlternateCombo => Skills.Route(SkillSlot.Attack) == 1;

    /// <summary>Server: may this player currently use the given basic-attack table?</summary>
    public virtual bool ServerAllowsTable(byte table) => table switch
    {
        0 => true,
        1 => Skills.Route(SkillSlot.Attack) == 1,
        2 => Skills.Route(SkillSlot.Attack) == 2,
        _ => false,
    };

    /// <summary>Owner hook when a melee swing reaches its active frame (hit or miss).</summary>
    public virtual void OwnerOnSwing(byte table, int step, bool last) { }

    /// <summary>Owner hook when a basic attack connects locally.</summary>
    public virtual void OwnerOnBasicHit() { }

    /// <summary>Server hook after a basic-attack hit lands (lifesteal etc.).</summary>
    public virtual void ServerOnBasicHit(Damageable target) { }

    /// <summary>Server: multiplier on every hit this player lands on the target (all weapons and skills).</summary>
    public virtual float ServerTargetMult(Damageable target, Hurtbox box) => 1f;

    /// <summary>Server: base damage of one hit of this skill/variant, before rank and buff scaling.</summary>
    protected virtual float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box) => Def[slot].damage;

    /// <summary>Server: extra boss stagger for one hit of this skill/variant.</summary>
    protected virtual float ServerSkillStagger(SkillSlot slot, byte variant) => 0f;

    /// <summary>Server: route side effects on the struck target (marks etc.).</summary>
    protected virtual void ServerOnSkillHit(Damageable target, SkillSlot slot, byte variant) { }

    // ---------- owner input and aim ----------

    /// <summary>Kits whose right click is a stance (guard, crouch) instead of lock-on.</summary>
    protected virtual bool UsesAim => false;
    protected bool AimHeld => _aim != null && Health.IsAlive && ContextInput.Held(_aim);
    /// <summary>Basic attack input for kits that run their own (casters, thrown weapons).</summary>
    protected bool AttackHeld => _attack != null && Health.IsAlive && !_rankUp.IsPressed() && ContextInput.Held(_attack);
    protected bool AttackPressed => _attack != null && Health.IsAlive && !_rankUp.IsPressed() && ContextInput.Pressed(_attack);
    protected bool AttackReleased => _attack != null && _attack.WasReleasedThisFrame();
    /// <summary>Owner: the skill's key is still held (hold-to-extend skills).</summary>
    protected bool SkillHeld(SkillSlot slot) => _skillActions != null && _skillActions[(int)slot].IsPressed();

    protected Vector3 Muzzle => transform.position + Vector3.up * 0.4f + transform.forward * 0.6f;

    /// <summary>Owner: aim direction on the ground — lock-on target, else move input, else camera.</summary>
    protected Vector3 AimDirection()
    {
        var lockOn = GetComponent<LockOn>();
        Vector3 dir = lockOn && lockOn.Target
            ? lockOn.Target.transform.position - transform.position
            : Motor.WishDir.sqrMagnitude > 0.01f ? Motor.WishDir : Motor.Cam.forward;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward;
    }

    /// <summary>Owner: turn to where the camera looks (casters face their shots).</summary>
    protected void FaceAim()
    {
        Vector3 flat = Vector3.ProjectOnPlane(Motor.Cam.forward, Vector3.up);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);
    }

    /// <summary>Owner: walkable ground under the crosshair, clamped to skill range.</summary>
    protected Vector3 AimPoint(float maxDistance)
    {
        Vector3 o = Motor.Cam.position, dir = Motor.Cam.forward;
        Vector3 p = dir.y < -0.01f ? o + dir * ((transform.position.y - o.y) / dir.y) : o + dir * maxDistance;
        var hits = Physics.RaycastAll(o, dir, maxDistance + Vector3.Distance(o, transform.position));
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
            if (hit.normal.y > 0.5f && !hit.collider.GetComponentInParent<Damageable>() &&
                !hit.collider.GetComponentInParent<PlayerHealth>()) { p = hit.point; break; }
        Vector3 flat = Vector3.ProjectOnPlane(p - transform.position, Vector3.up);
        float surfaceY = p.y;
        p = transform.position + Vector3.ClampMagnitude(flat, maxDistance);
        p.y = surfaceY;
        return GroundSurface(p);
    }

    protected static Vector3 GroundSurface(Vector3 p)
    {
        var hits = Physics.RaycastAll(p + Vector3.up, Vector3.down, 60, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
            if (hit.normal.y > 0.5f && !hit.collider.GetComponentInParent<Damageable>() &&
                !hit.collider.GetComponentInParent<PlayerHealth>()) { p.y = hit.point.y; break; }
        return p;
    }

    /// <summary>Owner: first hittable hurtbox along the crosshair ray (walls stop it), and the end point.</summary>
    protected (Hurtbox box, Vector3 point) AimRay(float range)
    {
        Vector3 o = Motor.Cam.position, dir = Motor.Cam.forward;
        var hits = Physics.RaycastAll(o, dir, range);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        // Anything between the camera and the player (a wall behind you) doesn't block your aim.
        float skip = Vector3.Dot(transform.position - o, dir) - 0.5f;
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.TryGetComponent<Hurtbox>(out var box) && box.Hittable) return (box, h.point);
            if (!h.collider.isTrigger && h.distance > skip) return (null, h.point);
        }
        return (null, o + dir * range);
    }

    /// <summary>Owner: velocity from the muzzle toward what the crosshair points at.</summary>
    protected Vector3 AimVelocity(float speed, float range)
    {
        Vector3 to = AimRay(range).point - Muzzle;
        return (to.sqrMagnitude > 0.01f ? to.normalized : transform.forward) * speed;
    }

    /// <summary>Owner: the ally closest to the crosshair within range, else yourself (캐릭터 기획 3장).</summary>
    protected PlayerHealth AimAlly(float range, float maxAngle = 25f)
    {
        PlayerHealth best = Health;
        float bestAngle = maxAngle;
        foreach (var p in PlayerHealth.All)
        {
            if (p == Health || p.State == LifeState.Dead) continue;
            if ((p.transform.position - transform.position).sqrMagnitude > range * range) continue;
            float angle = Vector3.Angle(Motor.Cam.forward, p.transform.position - Motor.Cam.position);
            if (angle < bestAngle)
            {
                bestAngle = angle;
                best = p;
            }
        }
        return best;
    }

    // ---------- owner hits ----------

    /// <summary>
    /// Owner: overlap a sphere and hit each damageable once (closest hurtbox), with local feedback.
    /// Returns how many targets were hit.
    /// </summary>
    /// <param name="once">Targets already hit by this action (multi-check dashes); updated with new hits.</param>
    protected int HitSphere(Vector3 center, float radius, SkillSlot slot, byte variant, float shake = 0.4f,
        HashSet<Damageable> once = null)
    {
        var best = new Dictionary<Damageable, (Hurtbox box, float d)>();
        foreach (var col in Physics.OverlapSphere(center, radius))
        {
            if (!col.TryGetComponent<Hurtbox>(out var box) || !box.Hittable) continue;
            if (once != null && once.Contains(box.Owner)) continue;
            float d = (col.ClosestPoint(center) - center).sqrMagnitude;
            if (!best.TryGetValue(box.Owner, out var cur) || d < cur.d) best[box.Owner] = (box, d);
        }
        foreach (var (target, (box, _)) in best)
        {
            once?.Add(target);
            box.Flash(0.06f, Motor.Tuning.targetShake);
            Fx.Play(FxEvent.HitHeavy, box.Collider.ClosestPoint(center));
            CmdSkillHit(target.NetworkObject, box.Index, slot, variant);
        }
        if (best.Count > 0) Shake(shake);
        return best.Count;
    }

    /// <summary>Owner: fire a skill projectile whose hits count as slot/variant; others see a cosmetic copy.</summary>
    protected PlayerProjectile Shoot(Vector3 origin, Vector3 velocity, SkillSlot slot, byte variant, Color color,
        float size = 0.3f, float gravity = 0f, float life = 2f, bool pierce = false)
    {
        var p = PlayerProjectile.Launch(origin, velocity, gravity, life, size, color, size, Health);
        p.OnEnemy = (box, point) =>
        {
            box.Flash(0.05f, Motor.Tuning.targetShake);
            Fx.Play(FxEvent.HitLight, point);
            CmdSkillHit(box.Owner.NetworkObject, box.Index, slot, variant);
            return !pierce;
        };
        CmdProjectileVisual(origin, velocity, gravity, life, color, size);
        return p;
    }

    [ServerRpc]
    protected void CmdProjectileVisual(Vector3 origin, Vector3 velocity, float gravity, float life, Color color, float size) =>
        RpcProjectileVisual(origin, velocity, gravity, life, color, size);

    [ObserversRpc(ExcludeOwner = true)]
    void RpcProjectileVisual(Vector3 origin, Vector3 velocity, float gravity, float life, Color color, float size) =>
        PlayerProjectile.Launch(origin, velocity, gravity, life, size, color, size);

    [ServerRpc]
    protected void CmdSkillHit(NetworkObject targetObject, int boxIndex, SkillSlot slot, byte variant)
    {
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target)) return;
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken) return;
        if (Skills.Rank(slot) == 0 && slot != SkillSlot.Attack) return;
        // Per target, so a skill that hits several enemies in one frame lands on all of them.
        if (_lastServerHit.TryGetValue(targetObject, out float last) && Time.time - last < MinHitInterval) return;
        float reach = Def[slot].range + RangeTolerance;
        if (Vector3.Distance(box.Collider.ClosestPoint(transform.position), transform.position) > reach) return;

        _lastServerHit[targetObject] = Time.time;
        DamageRules.PlayerHit(gameObject, target, boxIndex, ServerSkillDamage(slot, variant, box) * Skills.DamageScale(slot),
            ServerSkillStagger(slot, variant));
        ServerOnSkillHit(target, slot, variant);
    }

    // ---------- server helpers ----------

    static float FlatSq(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x, z = a.z - b.z;
        return x * x + z * z;
    }

    /// <summary>
    /// Server: every mob within radius (flat distance) and the boss if its surface is in range. Runs the
    /// optional effect first, then damage through the normal player pipeline.
    /// </summary>
    [Server]
    protected void ServerArea(Vector3 center, float radius, float damage, Action<Damageable> each = null, float stagger = 0f)
    {
        var match = GuardianMatch.Instance;
        if (match && match.Active)
        {
            // A destroyed summoned creature leaves Actors immediately. Walk backwards so later targets stay valid.
            for (int i = match.Actors.Count - 1; i >= 0; i--)
                HitArenaTarget(match.Actors[i]);
            HitArenaTarget(TempestWarden.Instance);
            return;
        }
        foreach (var mob in Mob.Alive.ToArray())
        {
            if (FlatSq(mob.transform.position, center) > radius * radius) continue;
            each?.Invoke(mob);
            if (damage > 0f) DamageRules.PlayerHit(gameObject, mob, 0, damage, stagger);
        }
        var boss = Guardian;
        if (boss && boss.CanBeHit && boss.DistanceTo(center) <= radius && boss.NearestBox(center) is int box)
        {
            each?.Invoke(boss);
            if (damage > 0f) DamageRules.PlayerHit(gameObject, boss, box, damage, stagger);
        }

        void HitArenaTarget(Damageable target)
        {
            if (!target || !target.CanBeHit || target.DistanceTo(center) > radius || target.NearestBox(center) is not int index) return;
            each?.Invoke(target);
            if (damage > 0) DamageRules.PlayerHit(gameObject, target, index, damage, stagger);
        }
    }

    [Server]
    protected void ServerAreaDamage(Vector3 center, float radius, float damage) => ServerArea(center, radius, damage);

    /// <summary>Server: living players within radius (including this one).</summary>
    [Server]
    protected List<PlayerHealth> AlliesNear(Vector3 center, float radius) =>
        PlayerHealth.All.Where(p => p.IsAlive && FlatSq(p.transform.position, center) <= radius * radius).ToList();

    /// <summary>Server: downed players within radius.</summary>
    [Server]
    protected List<PlayerHealth> DownedNear(Vector3 center, float radius) =>
        PlayerHealth.All.Where(p => p.State == LifeState.Downed && FlatSq(p.transform.position, center) <= radius * radius).ToList();

    /// <summary>Server: heal, with the healer self-heal rule (half rate in a group, full solo; 캐릭터 기획 2장).</summary>
    [Server]
    protected void ServerHealAlly(PlayerHealth p, float amount)
    {
        if (p == Health && Def.role == Role.Healer && (PlayerHealth.All.Count > 1 || GuardianMatch.Instance && GuardianMatch.Instance.Active))
            amount *= 0.5f;
        p.ServerHeal(amount);
    }

    protected void HealBotsNear(Vector3 center, float radius, float amount)
    {
        var match = GuardianMatch.Instance;
        if (!match || !match.Active) return;
        foreach (var ally in match.Actors)
            if (ally.team == 0 && ally.IsHero && ally.Alive && ally.DistanceTo(center) <= radius)
                ally.Heal(amount);
    }

    [Server]
    protected static void ServerBuff(PlayerHealth p, BuffKind kind, float value, float duration)
    {
        if (p && p.TryGetComponent<PlayerBuffs>(out var buffs)) buffs.Apply(kind, value, duration);
    }

    /// <summary>Server: mobs in radius chase this player; the boss targets them if its body is in range.</summary>
    [Server]
    protected void ServerTaunt(Vector3 center, float radius, float seconds)
    {
        foreach (var mob in Mob.Alive)
            if (FlatSq(mob.transform.position, center) <= radius * radius) mob.Taunt(transform, seconds);
        var boss = Guardian;
        if (boss && boss.IsAwake && boss.DistanceTo(center) <= radius) boss.ServerTaunt(NetworkObject, seconds);
    }

    /// <summary>Server: team weak point bonus for a while; weak points flash for everyone (owl eye, bat echo).</summary>
    [Server]
    protected void ServerRevealWeakPoints(float bonus, float duration)
    {
        DamageRules.WeakRevealBonus = bonus;
        DamageRules.WeakRevealUntil = Time.time + duration;
        RpcRevealWeakPoints(duration);
    }

    // ---------- cosmetics (server → everyone) ----------

    [ObserversRpc]
    void RpcRevealWeakPoints(float duration)
    {
        var boss = Guardian;
        if (!boss) return;
        for (int i = 0; boss.TryGetHurtbox(i, out var box); i++)
            if (box.damageMultiplier > 1f && !box.IsBroken) box.Flash(duration, 0f);
    }

    [ObserversRpc]
    protected void RpcZone(Vector3 center, float radius, float duration, Color color, bool followCaster) =>
        SkillVisual.Zone(center, radius, color, duration, followCaster ? transform : null);

    [ObserversRpc]
    protected void RpcBurst(Vector3 center, float radius, FxEvent fx) =>
        Fx.Play(fx, GroundSurface(center) + Vector3.up * 0.1f, Flat, radius * 2f);

    [ObserversRpc]
    protected void RpcBlock(PrimitiveType shape, Vector3 position, Quaternion rotation, Vector3 scale, Color color,
        float duration, bool blocksProjectiles) =>
        SkillVisual.Block(shape, position, rotation, scale, color, duration, blocksProjectiles);

    [ObserversRpc]
    protected void RpcLink(NetworkObject a, NetworkObject b, Color color, float duration) =>
        SkillVisual.Link(a ? a.transform : null, b ? b.transform : null, color, duration);

    /// <summary>Hide or show this character's meshes (burrowing, bat swarm).</summary>
    [ObserversRpc]
    protected void RpcHidden(bool hidden)
    {
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = !hidden;
    }

    [ServerRpc]
    protected void CmdHidden(bool hidden) => RpcHidden(hidden);
}
