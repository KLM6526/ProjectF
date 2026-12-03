using System.Collections;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

/// <summary>A raid support caster. Needles mark a concrete hurtbox, including a coil on a moving boss.</summary>
public sealed class MothKit : CasterKit
{
    const float MarkLife = 8f;
    const int MaxMarks = 3;
    readonly SyncVar<byte> marks = new();
    Damageable markedTarget;
    Hurtbox markedBox;
    Vector3 localHit;
    float expires, nextNeedle;
    int chainHits;
    bool Active => Health && Health.IsAlive && RunManager.Instance && RunManager.Instance.InRun;
    public int MarkCount => marks.Value;
    public override string GaugeText => $"인분  {MarkCount} / {MaxMarks}";

    protected override void Update()
    {
        base.Update();
        if (IsServerInitialized && marks.Value != 0 && (!Active || !HasMark()))
            ClearMark();
    }

    protected override void FireBasic()
    {
        if (!Active) return;
        var (box, point) = AimRay(Def[SkillSlot.Attack].range);
        MothMoonlight.Needle(Muzzle, point);
        if (box) CmdNeedle(box.Owner.NetworkObject, box.Index, point);
    }

    [ServerRpc]
    void CmdNeedle(NetworkObject victim, int hitIndex, Vector3 aim)
    {
        var data = Def[SkillSlot.Attack];
        if (!Active || Time.time < nextNeedle || !victim || !Finite(aim) ||
            !victim.TryGetComponent<Damageable>(out var target) || !target.CanBeHit ||
            !target.TryGetHurtbox(hitIndex, out var box) || !box.Hittable) return;
        var point = box.Collider.ClosestPoint(aim);
        if ((point - Muzzle).sqrMagnitude > (data.range + 3) * (data.range + 3)) return;
        // Fire rate also respects haste from other players and augments.
        float speed = (Buffs ? Buffs.AttackSpeedMult : 1f) *
            (TryGetComponent<PlayerAugments>(out var augments) ? augments.AttackSpeedMult : 1f);
        nextNeedle = Time.time + .80f * data.duration / Mathf.Max(.1f, speed);
        DamageRules.PlayerHit(gameObject, target, hitIndex, data.damage * Skills.DamageScale(SkillSlot.Attack));
        RpcHitLight(point, MothMoonlight.Cue.Mark, .49f, .30f);
        if (!target || !target.CanBeHit || !box.Hittable) return;
        if (!HasMark() || markedTarget != target || markedBox != box)
        {
            ClearMark();
            markedTarget = target;
            markedBox = box;
        }
        int route = Skills.Route(SkillSlot.Attack);
        chainHits++;
        int gained = route == 1 && chainHits % 2 == 0 ? 2 : 1;
        marks.Value = (byte)Mathf.Min(MaxMarks, marks.Value + gained);
        localHit = box.transform.InverseTransformPoint(point);
        expires = Time.time + MarkLife;
        if (route == 2) HealCircle(point, 6f, data.amount);
    }

    bool HasMark() => marks.Value > 0 && markedTarget && markedTarget.CanBeHit && markedBox &&
        markedBox.Hittable && Time.time < expires;
    void ClearMark()
    {
        marks.Value = 0;
        markedTarget = null;
        markedBox = null;
        chainHits = 0;
    }

    public override bool Cast(SkillSlot slot)
    {
        if (!Active) return false;
        switch (slot)
        {
            case SkillSlot.Q:
            case SkillSlot.Ult:
                var (box, point) = AimRay(Def[slot].range);
                CmdCastAt(slot, box ? point : AimPoint(Def[slot].range));
                return true;
            case SkillSlot.E:
                if (Motor.IsDashing) return false;
                var step = Def[slot];
                bool far = Skills.Route(slot) == 1;
                Vector3 start = transform.position;
                Motor.Lunge(AimDirection(), step.range + (far ? 3f : 0f), step.duration, false);
                Motor.GrantIFrames(far ? step.duration : .14f);
                MothMoonlight.Show(MothMoonlight.Cue.Fold, start, 1.05f, step.duration);
                CmdWake(start);
                return true;
            case SkillSlot.C:
                CmdScales();
                return true;
            default:
                return false;
        }
    }

    static bool Finite(Vector3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);

    [ServerRpc]
    void CmdCastAt(SkillSlot slot, Vector3 aim)
    {
        if ((slot != SkillSlot.Q && slot != SkillSlot.Ult) || Skills.Rank(slot) == 0 || !Active || !Finite(aim)) return;
        var data = Def[slot];
        float reach = data.range + 2f;
        bool locked = HasMark();
        Vector3 center = locked ? markedBox.transform.TransformPoint(localHit) : aim;
        if ((center - transform.position).sqrMagnitude > reach * reach)
        {
            locked = false;
            center = transform.position + Vector3.ClampMagnitude(aim - transform.position, data.range);
        }
        if (slot == SkillSlot.Ult)
        {
            StartCoroutine(Orbit(center));
            return;
        }
        int spent = locked ? marks.Value : 0;
        float damage = (data.damage + spent * data.amount) * Skills.DamageScale(slot);
        if (locked)
        {
            var target = markedTarget;
            int index = markedBox.Index;
            ClearMark();
            DamageRules.PlayerHit(gameObject, target, index, damage);
        }
        else ServerAreaDamage(center, 3.6f, damage);
        RpcHitLight(center, MothMoonlight.Cue.Echo, 2.7f, .42f);
        if (spent == 0) return;
        if (Skills.Route(slot) == 1) StartCoroutine(Echo(center, damage * .38f, data.duration));
        if (Skills.Route(slot) == 2) HealCircle(center, 7, 11 + spent * 5);
    }

    IEnumerator Echo(Vector3 center, float damage, float wait)
    {
        yield return new WaitForSeconds(wait);
        if (!Active) yield break;
        ServerAreaDamage(center, 4f, damage);
        RpcHitLight(center, MothMoonlight.Cue.Echo, 3.8f, .36f);
    }

    [ServerRpc]
    void CmdWake(Vector3 start)
    {
        if (!Active || Skills.Rank(SkillSlot.E) == 0 || !Finite(start)) return;
        if (Skills.Route(SkillSlot.E) == 2 && Vector3.Distance(start, transform.position) <= 10f)
        {
            HealCircle(start, 4.5f, Def[SkillSlot.E].amount);
            RpcHitLight(start, MothMoonlight.Cue.Bloom, 4.5f, .52f);
        }
    }

    [ServerRpc]
    void CmdScales()
    {
        if (Active && Skills.Rank(SkillSlot.C) > 0) StartCoroutine(Scales());
    }

    IEnumerator Scales()
    {
        var d = Def[SkillSlot.C];
        int route = Skills.Route(SkillSlot.C);
        float radius = d.range + (route == 1 ? 2 : 0);
        float amount = d.amount * Skills.DamageScale(SkillSlot.C) * (route == 1 ? 1.20f : 1f);
        for (int i = 0; i < 3 && Active; i++)
        {
            Vector3 at = transform.position;
            HealCircle(at, radius, amount);
            if (route == 2) ServerAreaDamage(at, radius, d.damage * Skills.DamageScale(SkillSlot.C));
            RpcHitLight(at, MothMoonlight.Cue.Bloom, radius, .46f);
            if (i < 2) yield return new WaitForSeconds(d.duration);
        }
    }

    void HealCircle(Vector3 at, float radius, float amount)
    {
        foreach (var p in PlayerHealth.All)
            if (p.IsAlive && (p.transform.position - at).sqrMagnitude <= radius * radius)
                ServerHealAlly(p, amount);
        HealBotsNear(at, radius, amount);
    }

    IEnumerator Orbit(Vector3 center)
    {
        var d = Def[SkillSlot.Ult];
        int route = Skills.Route(SkillSlot.Ult);
        int pulses = route == 1 ? 3 : 2;
        float scale = Skills.DamageScale(SkillSlot.Ult);
        RpcHitLight(center, MothMoonlight.Cue.Orbit, 4.6f, d.duration * (pulses + 1));
        for (int i = 0; i < pulses; i++)
        {
            yield return new WaitForSeconds(d.duration);
            if (!Active) yield break;
            ServerAreaDamage(center, 4.6f, d.damage * .22f * scale);
            if (route == 2) HealCircle(center, 6.5f, d.amount * scale);
        }
        yield return new WaitForSeconds(d.duration);
        if (!Active) yield break;
        RpcHitLight(center, MothMoonlight.Cue.Beam, 4.6f, .53f);
        ServerAreaDamage(center, 4.6f, d.damage * scale);
    }

    [ObserversRpc]
    void RpcHitLight(Vector3 point, MothMoonlight.Cue cue, float radius, float duration) =>
        MothMoonlight.Show(cue, point, radius, duration);
}

