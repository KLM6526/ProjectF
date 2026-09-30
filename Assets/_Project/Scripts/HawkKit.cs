using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

/// <summary>
/// Hawk (TPS rifleman, high ground), design doc 8-8. Aims through the camera like the rifle.
/// SkillDef knobs per slot:
/// Q piercing round: damage, range = max distance.
/// E rise: duration = hover time, amount = upward speed; route B dive: damage, range = landing radius.
/// C mark round: duration = mark time, amount = mark bonus; route B trap: damage, range = blast radius.
/// Ult storm fire: duration = barrage time, range = radius, damage = per tick; route B: single shot damage.
/// </summary>
[RequireComponent(typeof(RifleWeapon))]
public class HawkKit : CharacterKit
{
    const float AimMoveMult = 0.6f;
    const float GlideAirBonus = 1.3f;
    const float TrapTriggerRadius = 2f, TrapLife = 20f;
    const float MarkRange = 90f;

    RifleWeapon _rifle;
    readonly List<(Vector3 pos, float expires)> _traps = new(); // server
    readonly Dictionary<Vector3, GameObject> _trapMarkers = new(); // client

    public override float MoveSpeed => _rifle.Aiming ? AimMoveMult : 1f;
    // Keep facing the aim while zoomed or right after shooting.
    public override bool HoldsFacing => _rifle.Aiming || Time.time - _rifle.LastShotTime < 0.4f;

    protected override void Awake()
    {
        base.Awake();
        _rifle = GetComponent<RifleWeapon>();
    }

    void LateUpdate()
    {
        if (!IsOwner || !HoldsFacing || Motor.Cam == null) return;
        Vector3 flat = Vector3.ProjectOnPlane(Motor.Cam.forward, Vector3.up);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);
    }

    public override bool Cast(SkillSlot slot)
    {
        switch (slot)
        {
            case SkillSlot.Q: PiercingRound(); return true;
            case SkillSlot.E: StartCoroutine(Rise()); return true;
            case SkillSlot.C:
                if (Skills.Route(SkillSlot.C) == 2) return PlaceTrap();
                MarkRound();
                return true;
            case SkillSlot.Ult:
                if (Skills.Route(SkillSlot.Ult) == 2) StartCoroutine(PiercingHeaven());
                else return StormFire();
                return true;
        }
        return false;
    }

    // ---------- Q: piercing round. A (sniper) hits weak points ×3; B (buckshot) fans 5 rounds. ----------

    void PiercingRound()
    {
        var d = Def[SkillSlot.Q];
        Vector3 origin = Motor.Cam.position, forward = Motor.Cam.forward;
        Fx.Play(Skills.Route(SkillSlot.Q) == 2 ? FxEvent.ShotBuck : FxEvent.ShotHeavy, transform.position + Vector3.up * 1.4f);
        Fx.Play(FxEvent.ShotTail, transform.position);
        if (Skills.Route(SkillSlot.Q) == 2)
        {
            for (int i = -2; i <= 2; i++)
                Pierce(origin, Quaternion.AngleAxis(i * 6f, Vector3.up) * forward, d.range * 0.5f, 1);
        }
        else Pierce(origin, forward, d.range, 0);
        Shake(0.5f);
    }

    /// <summary>Owner: hit every damageable along the ray once (closest hurtbox of each).</summary>
    void Pierce(Vector3 origin, Vector3 dir, float range, byte variant)
    {
        var seen = new HashSet<Damageable>();
        Vector3 end = origin + dir * range;
        var hits = Physics.RaycastAll(origin, dir, range);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (!h.collider.TryGetComponent<Hurtbox>(out var box) || !box.Hittable)
            {
                if (!h.collider.isTrigger) { end = h.point; break; } // walls stop it
                continue;
            }
            if (!seen.Add(box.Owner)) continue;
            box.Flash(0.06f, Motor.Tuning.targetShake);
            Fx.Play(FxEvent.HitHeavy, h.point);
            CmdPierceHit(box.Owner.NetworkObject, box.Index, variant);
        }
        Tracer.Draw(transform.position + Vector3.up * 1.4f, end);
    }

    [ServerRpc]
    void CmdPierceHit(NetworkObject targetObject, int boxIndex, byte variant)
    {
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target)) return;
        // Variant 2 is the ultimate's heaven shot, which reuses the pierce ray.
        var slot = variant == 2 ? SkillSlot.Ult : SkillSlot.Q;
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken || Skills.Rank(slot) == 0) return;
        float damage = ServerSkillDamage(SkillSlot.Q, variant, box) * Skills.DamageScale(slot);
        DamageRules.PlayerHit(gameObject, target, boxIndex, damage);
    }

    // ---------- E: rise and hover. A (glide) hovers longer and hits harder in the air; B (dive) slams down. ----------

    IEnumerator Rise()
    {
        CancelAttack();
        var d = Def[SkillSlot.E];
        int route = Skills.Route(SkillSlot.E);
        float hover = d.duration * (route == 1 ? 1.5f * Skills.RouteBoost(SkillSlot.E) : 1f);
        Motor.Launch(d.amount, hover);
        Fx.Play(FxEvent.Dash, transform.position, Quaternion.LookRotation(Vector3.down, transform.forward));
        if (route == 1) CmdAirBonus(true);
        yield return new WaitForSeconds(hover);
        if (route == 1) CmdAirBonus(false);
        if (route != 2) yield break;

        // Dive to where the crosshair meets the ground.
        Motor.EndHover();
        Vector3 target = GroundPoint(25f);
        Vector3 delta = target - transform.position;
        Motor.Lunge(new Vector3(delta.x, 0f, delta.z), new Vector2(delta.x, delta.z).magnitude, 0.25f, invulnerable: true);
        yield return new WaitForSeconds(0.3f);
        HitSphere(transform.position, d.range, SkillSlot.E, 1, 1f);
        Fx.Play(FxEvent.Roar, transform.position + Vector3.down * 0.9f, Quaternion.Euler(90f, 0f, 0f), d.range * 2f);
    }

    [ServerRpc]
    void CmdAirBonus(bool on) => _rifle.ServerAirBonus = on ? GlideAirBonus * Skills.RouteBoost(SkillSlot.E) : 1f;

    // ---------- C: mark round (A: marks for the whole team, stronger). B: explosive trap. ----------

    void MarkRound()
    {
        var (box, point) = _rifle.Raycast(Motor.Cam.position, Motor.Cam.forward, MarkRange);
        Tracer.Draw(transform.position + Vector3.up * 1.4f, point);
        Fx.Play(FxEvent.ShotMark, transform.position + Vector3.up * 1.4f);
        if (!box) return;
        Fx.Play(FxEvent.Counter, point);
        CmdMark(box.Owner.NetworkObject);
    }

    [ServerRpc]
    void CmdMark(NetworkObject targetObject)
    {
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target) || Skills.Rank(SkillSlot.C) == 0) return;
        var d = Def[SkillSlot.C];
        float bonus = d.amount * (Skills.Route(SkillSlot.C) == 1 ? 2f * Skills.RouteBoost(SkillSlot.C) : 1f);
        target.MarkVulnerable(1f + bonus, d.duration);
    }

    bool PlaceTrap()
    {
        Vector3 at = GroundPoint(20f);
        CmdPlaceTrap(at);
        return true;
    }

    [ServerRpc]
    void CmdPlaceTrap(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.C) < 2 || (at - transform.position).sqrMagnitude > 30f * 30f) return;
        _traps.Add((at, Time.time + TrapLife));
        RpcTrap(at, true);
    }

    // ---------- Ult: storm fire barrage (A: wider). B: one piercing shot from the heavens. ----------

    bool StormFire()
    {
        CmdStorm(GroundPoint(40f));
        return true;
    }

    [ServerRpc]
    void CmdStorm(Vector3 at)
    {
        if (Skills.Rank(SkillSlot.Ult) == 0) return;
        StartCoroutine(Storm(at));
    }

    IEnumerator Storm(Vector3 at)
    {
        var d = Def[SkillSlot.Ult];
        float radius = d.range * (Skills.Route(SkillSlot.Ult) == 1 ? 1.5f * Skills.RouteBoost(SkillSlot.Ult) : 1f);
        RpcStorm(at, radius, d.duration);
        for (float end = Time.time + d.duration; Time.time < end;)
        {
            ServerAreaDamage(at, radius, d.damage * Skills.DamageScale(SkillSlot.Ult));
            yield return new WaitForSeconds(0.5f);
        }
    }

    IEnumerator PiercingHeaven()
    {
        Hud.Banner("AIM");
        yield return new WaitForSeconds(1f);
        Fx.Play(FxEvent.ShotHuge, transform.position + Vector3.up * 1.4f);
        Fx.Play(FxEvent.ShotTail, transform.position);
        Pierce(Motor.Cam.position, Motor.Cam.forward, 200f, 2);
        Shake(1.5f);
    }

    protected override float ServerSkillDamage(SkillSlot slot, byte variant, Hurtbox box)
    {
        var d = Def[slot];
        bool weak = box && box.damageMultiplier > 1f;
        return (slot, variant) switch
        {
            (SkillSlot.Q, 0) when Skills.Route(SkillSlot.Q) == 1 && weak => d.damage * 3f * Skills.RouteBoost(slot),
            (SkillSlot.Q, 1) => d.damage * 0.6f,
            (SkillSlot.Q, 2) => Def[SkillSlot.Ult].damage * 12f * Skills.RouteBoost(SkillSlot.Ult) * (weak ? 2f : 1f),
            (SkillSlot.E, _) => d.damage * Skills.RouteBoost(slot),
            _ => d.damage,
        };
    }

    // ---------- server tick: traps ----------

    void Update()
    {
        if (!IsServerInitialized || _traps.Count == 0) return;
        for (int i = _traps.Count - 1; i >= 0; i--)
        {
            var (pos, expires) = _traps[i];
            bool triggered = false;
            foreach (var mob in Mob.Alive)
                if ((mob.transform.position - pos).sqrMagnitude < TrapTriggerRadius * TrapTriggerRadius) { triggered = true; break; }
            if (!triggered && Time.time < expires) continue;
            _traps.RemoveAt(i);
            RpcTrap(pos, false);
            if (!triggered) continue;
            var d = Def[SkillSlot.C];
            ServerAreaDamage(pos, d.range, d.damage * Skills.DamageScale(SkillSlot.C) * Skills.RouteBoost(SkillSlot.C));
            RpcBlast(pos, d.range);
        }
    }

    // ---------- helpers & visuals ----------

    /// <summary>Where the crosshair ray meets the ground (y = 0), clamped to maxDistance.</summary>
    Vector3 GroundPoint(float maxDistance)
    {
        Vector3 o = Motor.Cam.position, dir = Motor.Cam.forward;
        Vector3 p = dir.y < -0.01f ? o + dir * (-o.y / dir.y) : o + dir * maxDistance;
        Vector3 flat = Vector3.ProjectOnPlane(p - transform.position, Vector3.up);
        p = transform.position + Vector3.ClampMagnitude(flat, maxDistance);
        p.y = 0f;
        return p;
    }

    [ObserversRpc]
    void RpcTrap(Vector3 at, bool placed)
    {
        if (placed) _trapMarkers[at] = Telegraph.Marker(at, TrapTriggerRadius, new Color(1f, 0.6f, 0.1f, 0.7f));
        else if (_trapMarkers.Remove(at, out var marker) && marker) Destroy(marker);
    }

    [ObserversRpc]
    void RpcBlast(Vector3 at, float radius) =>
        Fx.Play(FxEvent.Explosion, at, Quaternion.Euler(90f, 0f, 0f), radius * 2f);

    [ObserversRpc]
    void RpcStorm(Vector3 at, float radius, float duration) => StartCoroutine(StormVisual(at, radius, duration));

    IEnumerator StormVisual(Vector3 at, float radius, float duration)
    {
        var marker = Telegraph.Marker(at, radius, new Color(1f, 0.85f, 0.3f, 0.6f));
        for (float end = Time.time + duration; Time.time < end;)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Fx.Play(FxEvent.StormHit, at + new Vector3(r.x, 0.5f, r.y));
            yield return new WaitForSeconds(0.1f);
        }
        if (marker) Destroy(marker);
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        foreach (var m in _trapMarkers.Values)
            if (m) Destroy(m);
        _trapMarkers.Clear();
    }
}
