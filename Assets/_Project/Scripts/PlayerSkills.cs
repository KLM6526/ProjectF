using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Skill ranks and routes (design doc 8-2). Points = team level − ranks spent. Rank 2 locks a route (A/B).
/// Ranks/routes are server-validated and synced; cooldowns are owner-local (co-op trust model, 4-B).
/// Input: Q/E/C/F cast through the character kit, RankUp+key invests, Choice1/2 picks a route.
/// </summary>
public class PlayerSkills : NetworkBehaviour
{
    public const int MaxRank = 3;
    const int SlotCount = 5;

    [SerializeField] KitDef kit;

    readonly SyncList<byte> _ranks = new();
    readonly SyncList<byte> _routes = new();

    readonly float[] _readyAt = new float[SlotCount];
    InputAction _q, _e, _c, _ult, _attack, _rankUp, _choice1, _choice2, _dash;
    CharacterKit _kit;
    PlayerAugments _augments;
    PlayerHealth _health;

    public KitDef Kit => kit;
    public ArenaFighterVisual Figure { get; private set; }
    /// <summary>The E slot is the dash upgrade tree for this character (bear).</summary>
    bool EIsDash => kit && kit.eSlotIsDash;
    /// <summary>Slot waiting for a route choice (owner UI), or null.</summary>
    public SkillSlot? PendingRoute { get; private set; }
    /// <summary>Server-side outgoing damage multiplier from timed buffs (e.g. a teammate's howl).</summary>
    public float ServerDamageBuff => Time.time < _buffUntil ? _buffMult : 1f;
    float _buffUntil, _buffMult = 1f;

    public int Rank(SkillSlot s) => (int)s < _ranks.Count ? _ranks[(int)s] : 0;
    /// <summary>0 = none yet, 1 = route A, 2 = route B.</summary>
    public int Route(SkillSlot s) => (int)s < _routes.Count ? _routes[(int)s] : 0;

    int Level => RunManager.Instance ? RunManager.Instance.Level : 1;
    public int PointsAvailable
    {
        get
        {
            int spent = 0;
            foreach (var r in _ranks) spent += r;
            return Level - spent;
        }
    }

    public static int RequiredLevel(SkillSlot s, int rank) => s == SkillSlot.Ult ? 5 * rank : 2 * rank - 1;

    public bool CanRankUp(SkillSlot s) =>
        PointsAvailable > 0 && Rank(s) < MaxRank && Level >= RequiredLevel(s, Rank(s) + 1);

    /// <summary>
    /// Common per-rank scaling (8-2): skills +25% damage per rank above 1. The basic attack starts
    /// usable at rank 0, so each of its ranks (incl. 1, "enhanced") adds +20%.
    /// </summary>
    public float DamageScale(SkillSlot s) => s == SkillSlot.Attack
        ? 1f + 0.2f * Rank(s)
        : 1f + 0.25f * Mathf.Max(0, Rank(s) - 1);
    /// <summary>Rank 3 is the route's finished form: route effects ×1.5.</summary>
    public float RouteBoost(SkillSlot s) => Rank(s) >= MaxRank ? 1.5f : 1f;
    public float Cooldown(SkillSlot s) =>
        kit[s].cooldown * (1f - 0.1f * Mathf.Max(0, Rank(s) - 1)) * (_augments ? _augments.CooldownMult(s) : 1f);

    public float CooldownLeft(SkillSlot s) => Mathf.Max(0f, _readyAt[(int)s] - Time.time);

    void Awake()
    {
        _kit = GetComponent<CharacterKit>();
        _augments = GetComponent<PlayerAugments>();
        _health = GetComponent<PlayerHealth>();
    }

    public override void OnStartServer()
    {
        _ranks.Clear();
        _routes.Clear();
        for (int i = 0; i < SlotCount; i++)
        {
            _ranks.Add(0);
            _routes.Add(0);
        }
    }

    public override void OnStartClient()
    {
        if (kit) Figure = ArenaFighterVisual.Attach(this);
        if (!IsOwner) return;
        var a = InputSystem.actions;
        _q = a.FindAction("Player/SkillQ");
        _e = a.FindAction("Player/SkillE");
        _c = a.FindAction("Player/SkillC");
        _ult = a.FindAction("Player/Ultimate");
        _attack = a.FindAction("Player/Attack");
        _rankUp = a.FindAction("Player/RankUp");
        _choice1 = a.FindAction("Player/Choice1");
        _choice2 = a.FindAction("Player/Choice2");
        _dash = a.FindAction("Player/Dash");
        ContextInput.Register("SkillQ", () => Usable(SkillSlot.Q));
        ContextInput.Register("SkillE", () => !EIsDash && Usable(SkillSlot.E));
        ContextInput.Register("SkillC", () => Usable(SkillSlot.C));
        ContextInput.Register("Ultimate", () => Usable(SkillSlot.Ult));
        ContextInput.Register("RankUp", () => PointsAvailable > 0);
    }

    public override void OnStopClient()
    {
        if (!IsOwner) return;
        foreach (var a in new[] { "SkillQ", "SkillE", "SkillC", "Ultimate", "RankUp" }) ContextInput.Unregister(a);
    }

    bool Usable(SkillSlot s) => Rank(s) > 0 && (!_health || _health.IsAlive);

    void Update()
    {
        if (!IsOwner || _q == null) return;

        if (PendingRoute is SkillSlot pending)
        {
            if (KeyBindingsMenu.IsOpen) { PendingRoute = null; return; }
            if (_rankUp.IsPressed() && PressedSlot(pending)) { PendingRoute = null; return; } // same Ctrl+key: cancel
            if (ContextInput.Pressed(_choice1)) Invest(pending, 1);
            else if (ContextInput.Pressed(_choice2)) Invest(pending, 2);
            return; // number keys belong to the route popup while it is open
        }

        bool rankUp = ContextInput.Held(_rankUp);
        TryPress(_q, SkillSlot.Q, rankUp);
        if (!EIsDash) TryPress(_e, SkillSlot.E, rankUp);
        else if (rankUp && ContextInput.Pressed(_dash)) RequestRankUp(SkillSlot.E); // Ctrl + Space
        TryPress(_c, SkillSlot.C, rankUp);
        TryPress(_ult, SkillSlot.Ult, rankUp);
        if (rankUp && _attack.WasPressedThisFrame()) RequestRankUp(SkillSlot.Attack);
    }

    bool PressedSlot(SkillSlot s) => s switch
    {
        SkillSlot.Q => _q.WasPressedThisFrame(),
        SkillSlot.E => EIsDash ? _dash.WasPressedThisFrame() : _e.WasPressedThisFrame(),
        SkillSlot.C => _c.WasPressedThisFrame(),
        SkillSlot.Ult => _ult.WasPressedThisFrame(),
        _ => _attack.WasPressedThisFrame(),
    };

    void TryPress(InputAction action, SkillSlot slot, bool rankUp)
    {
        if (!ContextInput.Pressed(action)) return;
        if (rankUp) RequestRankUp(slot);
        else TryCast(slot);
    }

    /// <summary>Owner: rank up, asking for a route first when the next rank is 2.</summary>
    public void RequestRankUp(SkillSlot slot)
    {
        if (!CanRankUp(slot)) return;
        if (Rank(slot) == 1) PendingRoute = slot;
        else Invest(slot, 0);
    }

    void Invest(SkillSlot slot, byte route)
    {
        PendingRoute = null;
        CmdRankUp(slot, route);
        Fx.Play(FxEvent.LevelUp, transform.position + Vector3.up);
    }

    public void CancelRouteChoice() => PendingRoute = null;

    /// <summary>Owner: cast if ranked and off cooldown. Returns true if the kit accepted it.</summary>
    public bool TryCast(SkillSlot slot)
    {
        if (slot == SkillSlot.Attack || Rank(slot) == 0 || CooldownLeft(slot) > 0f || !_kit) return false;
        if (_health && !_health.IsAlive) return false;
        if (!_kit.Cast(slot)) return false;
        if (Figure) Figure.Cast(slot);
        _readyAt[(int)slot] = Time.time + Cooldown(slot);
        return true;
    }

    /// <summary>Owner: start a slot's cooldown for a skill the kit fired on its own (bear shield charge).</summary>
    public void StartCooldown(SkillSlot slot) => _readyAt[(int)slot] = Time.time + Cooldown(slot);

    /// <summary>Owner: ranked and off cooldown.</summary>
    public bool Ready(SkillSlot slot) => Rank(slot) > 0 && CooldownLeft(slot) <= 0f;

    /// <summary>Owner: shave a fraction off the remaining cooldown (e.g. wolf Q hunt route).</summary>
    public void ReduceCooldown(SkillSlot slot, float fraction) =>
        _readyAt[(int)slot] = Time.time + CooldownLeft(slot) * (1f - fraction);

    [ServerRpc]
    void CmdRankUp(SkillSlot slot, byte route)
    {
        if (!CanRankUp(slot)) return;
        int next = Rank(slot) + 1;
        if (next == 2)
        {
            if (route != 1 && route != 2) return;
            _routes[(int)slot] = route;
        }
        _ranks[(int)slot] = (byte)next;
    }

    /// <summary>Server, QA only: every slot at max rank on the given route (1 = A, 2 = B).</summary>
    [Server]
    public void ServerDebugMaxOut(byte route)
    {
        for (int i = 0; i < SlotCount && i < _ranks.Count; i++)
        {
            _ranks[i] = MaxRank;
            _routes[i] = route;
        }
        TargetResetCooldowns(Owner);
    }

    /// <summary>Server: back to rank 0 everywhere (new run).</summary>
    [Server]
    public void ServerResetRun()
    {
        for (int i = 0; i < SlotCount && i < _ranks.Count; i++)
        {
            _ranks[i] = 0;
            _routes[i] = 0;
        }
        _buffUntil = 0f;
        TargetResetCooldowns(Owner);
    }

    [TargetRpc]
    void TargetResetCooldowns(FishNet.Connection.NetworkConnection conn)
    {
        for (int i = 0; i < _readyAt.Length; i++) _readyAt[i] = 0f;
        PendingRoute = null;
    }

    [Server]
    public void ServerBuffDamage(float mult, float duration)
    {
        _buffMult = Mathf.Max(mult, Time.time < _buffUntil ? _buffMult : 1f);
        _buffUntil = Mathf.Max(_buffUntil, Time.time + duration);
    }
}
