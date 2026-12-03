using UnityEngine;
using UnityEngine.InputSystem;

public enum GuardianRally : byte { None, Regroup, Raid }

public partial class GuardianMatch
{
    public const float RallyDuration = 36f, RallyCooldown = 12f, RaidCallRange = 80f;
    readonly GuardianActor[] _squad = new GuardianActor[2];
    InputAction _rallyButton;
    float _rallyEnd, _rallyReady;

    public GuardianRally Rally { get; private set; }
    public float RallySecondsLeft => Rally == GuardianRally.None ? 0f : Mathf.Max(0, _rallyEnd - Time.time);
    public float RallyCooldownLeft => Mathf.Max(0, _rallyReady - Time.time);
    public int RallySquadCount => (_squad[0] ? 1 : 0) + (_squad[1] ? 1 : 0);
    public Vector3 RallyPosition => Rally == GuardianRally.Raid && TempestWarden.Instance
        ? TempestWarden.Instance.transform.position : PlayerHealth.Local ? PlayerHealth.Local.transform.position : transform.position;
    public GuardianRally NextRally
    {
        get
        {
            var player = PlayerHealth.Local;
            if (!Active || Rules.AttackingTeam >= 0 || !player || !player.IsAlive) return GuardianRally.None;
            var boss = TempestWarden.Instance;
            if (boss && boss.CanBeHit)
            {
                Vector3 offset = player.transform.position - boss.transform.position;
                if (offset.x * offset.x + offset.z * offset.z <= RaidCallRange * RaidCallRange)
                    return GuardianRally.Raid;
            }
            return GuardianRally.Regroup;
        }
    }
    public bool CanIssueRally => IsServerInitialized && !SelectionOpen && !KeyBindingsMenu.IsOpen &&
        !ContextInput.Suspended && Time.time >= _rallyReady && NextRally != GuardianRally.None;

    void BeginRallyInput()
    {
        _rallyButton = InputSystem.actions.FindAction("Player/Rally");
        ContextInput.Register("Rally", () => CanIssueRally);
    }

    public bool IssueRally()
    {
        if (!CanIssueRally) return false;
        GuardianRally order = NextRally;
        Vector3 destination = order == GuardianRally.Raid ? TempestWarden.Instance.transform.position : PlayerHealth.Local.transform.position;
        GuardianActor first = null, second = null;
        float nearest = float.PositiveInfinity, next = float.PositiveInfinity;
        foreach (var candidate in Actors)
        {
            if (!candidate || candidate.team != 0 || !candidate.IsHero || !candidate.Alive || !candidate.isActiveAndEnabled) continue;
            float distance = (candidate.transform.position - destination).sqrMagnitude;
            if (distance < nearest)
            {
                second = first; next = nearest;
                first = candidate; nearest = distance;
            }
            else if (distance < next) { second = candidate; next = distance; }
        }
        if (!first) return false;
        _squad[0] = first; _squad[1] = second;
        first.AcknowledgeRally();
        if (second) second.AcknowledgeRally();
        Rally = order;
        _rallyEnd = Time.time + RallyDuration;
        _rallyReady = Time.time + RallyCooldown;
        string mission = order == GuardianRally.Raid ? "코일과 핵 집중 공격" : "내 위치로 집결";
        GuardianSoundscape.RallyCalled(order == GuardianRally.Raid);
        Hud.Banner($"{mission} · {first.HeroName}{(second ? " / " + second.HeroName : "")}");
        Debug.Log($"[RALLY] issued {order}, allies={RallySquadCount}");
        return true;
    }

    public bool IsRallied(GuardianActor actor) => Rally != GuardianRally.None && actor && actor.Alive &&
        (actor == _squad[0] || actor == _squad[1]);

    public Vector3 FormationPosition(GuardianActor actor, Transform player)
    {
        float side = actor == _squad[0] ? -1 : 1;
        return player.position + player.right * (side * 2.5f) - player.forward * 2.2f;
    }

    public void ReleaseRallyMember(GuardianActor actor)
    {
        for (int i = 0; i < _squad.Length; i++) if (_squad[i] == actor) _squad[i] = null;
        if (RallySquadCount == 0) EndRally();
    }

    void EndRally()
    {
        Rally = GuardianRally.None;
        _squad[0] = _squad[1] = null;
        _rallyEnd = 0;
    }

    void TickRally(PlayerHealth player)
    {
        if (Rally != GuardianRally.None && (!player || !player.IsAlive || Time.time >= _rallyEnd ||
            Rules.AttackingTeam >= 0 || (Rally == GuardianRally.Raid && (!TempestWarden.Instance || !TempestWarden.Instance.CanBeHit))))
            EndRally();
        if (ContextInput.Pressed(_rallyButton)) IssueRally();
    }
}
