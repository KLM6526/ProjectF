using System.Collections.Generic;
using System.Linq;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Augment cards (design doc 8-3). The server rolls 3 cards per offer from the conditional pool and
/// sends them to the owner; offers queue up and are picked with Choice1/2/3 without pausing.
/// Totals per kind are synced so both the owner (movement, attack speed, cooldowns) and the server
/// (damage, HP, revive) apply their side.
/// </summary>
public class PlayerAugments : NetworkBehaviour
{
    public struct Card
    {
        public AugmentKind kind;
        public byte rarity;
    }

    const float CritMultiplier = 1.5f;
    const float TeamAuraRange = 8f;

    [SerializeField] AugmentLibrary library;

    readonly SyncList<float> _totals = new(); // per AugmentKind, sum of rolled values
    readonly SyncList<byte> _counts = new();

    readonly Queue<Card[]> _offers = new();   // owner
    Card[] _serverOffer;                       // server: the offer being answered
    readonly Queue<Card[]> _serverQueue = new();
    InputAction _c1, _c2, _c3;
    PlayerSkills _skills;
    PlayerMotor _motor;
    PlayerHealth _health;
    RifleWeapon _rifle;

    public AugmentLibrary Library => library;
    /// <summary>Owner: the offer currently shown, or null.</summary>
    public Card[] CurrentOffer => _offers.Count > 0 ? _offers.Peek() : null;
    public int PendingOffers => _offers.Count;

    public float Total(AugmentKind k) => (int)k < _totals.Count ? _totals[(int)k] : 0f;
    public int Count(AugmentKind k) => (int)k < _counts.Count ? _counts[(int)k] : 0;

    void Awake()
    {
        _skills = GetComponent<PlayerSkills>();
        _motor = GetComponent<PlayerMotor>();
        _health = GetComponent<PlayerHealth>();
        _rifle = GetComponent<RifleWeapon>();
        _totals.OnChange += (op, index, oldV, newV, asServer) => ApplyLocal();
    }

    public override void OnStartServer()
    {
        _totals.Clear();
        _counts.Clear();
        int n = System.Enum.GetValues(typeof(AugmentKind)).Length;
        for (int i = 0; i < n; i++)
        {
            _totals.Add(0f);
            _counts.Add(0);
        }
        _serverOffer = null;
        _serverQueue.Clear();
    }

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        _c1 = InputSystem.actions.FindAction("Player/Choice1");
        _c2 = InputSystem.actions.FindAction("Player/Choice2");
        _c3 = InputSystem.actions.FindAction("Player/Choice3");
        // Number keys matter while a route popup or an augment offer is up.
        System.Func<bool> popup = () => _offers.Count > 0 || (_skills && _skills.PendingRoute != null);
        ContextInput.Register("Choice1", popup);
        ContextInput.Register("Choice2", popup);
        ContextInput.Register("Choice3", popup);
    }

    public override void OnStopClient()
    {
        if (!IsOwner) return;
        foreach (var a in new[] { "Choice1", "Choice2", "Choice3" }) ContextInput.Unregister(a);
    }

    // Owner-side effects of the synced totals.
    void ApplyLocal()
    {
        if (!_motor) return;
        _motor.MoveSpeedMult = 1f + Total(AugmentKind.MoveSpeed);
        _motor.MaxStaminaBonus = Total(AugmentKind.MaxStamina);
        _motor.StaminaRegenMult = 1f + Total(AugmentKind.StaminaRegen);
        if (_health) _health.MaxHpMult = 1f + Total(AugmentKind.MaxHp);
    }

    public float AttackSpeedMult => 1f + Total(AugmentKind.AttackSpeed);
    public float CooldownMult(SkillSlot s) =>
        Mathf.Max(0.4f, 1f - Total(s == SkillSlot.Ult ? AugmentKind.UltCooldown : AugmentKind.SkillCooldown));
    public float ReviveSpeedMult => 1f + Total(AugmentKind.ReviveSpeed);
    public float MagazineMult => 1f + Total(AugmentKind.Magazine);

    void Update()
    {
        if (!IsOwner || _c1 == null || _offers.Count == 0) return;
        // The route popup owns the number keys while it is open.
        if (_skills && _skills.PendingRoute != null) return;
        int pick = ContextInput.Pressed(_c1) ? 0 : ContextInput.Pressed(_c2) ? 1 : ContextInput.Pressed(_c3) ? 2 : -1;
        if (pick < 0) return;
        _offers.Dequeue();
        CmdPick((byte)pick);
        Fx.Play(FxEvent.LevelUp, transform.position + Vector3.up);
    }

    // ---------- server ----------

    /// <summary>Server: drop every card and pending offer (new run).</summary>
    [Server]
    public void ServerResetRun()
    {
        for (int i = 0; i < _totals.Count; i++)
        {
            _totals[i] = 0f;
            _counts[i] = 0;
        }
        _serverOffer = null;
        _serverQueue.Clear();
        _health.MaxHpMult = 1f;
        TargetClearOffers(Owner);
    }

    [TargetRpc]
    void TargetClearOffers(NetworkConnection conn) => _offers.Clear();

    /// <summary>Server: roll an offer of 3 distinct eligible cards and send it to the owner.</summary>
    [Server]
    public void ServerOffer()
    {
        var eligible = library.augments.Where(a => Count(a.kind) < a.maxStacks && Eligible(a)).ToList();
        var cards = new List<Card>();
        while (cards.Count < 3 && eligible.Count > 0)
        {
            var def = eligible[Random.Range(0, eligible.Count)];
            eligible.Remove(def);
            cards.Add(new Card { kind = def.kind, rarity = RollRarity() });
        }
        if (cards.Count == 0) return;
        var offer = cards.ToArray();
        if (_serverOffer == null) _serverOffer = offer;
        else _serverQueue.Enqueue(offer);
        TargetOffer(Owner, offer);
    }

    bool Eligible(AugmentDef a) => a.requires switch
    {
        AugmentRequirement.UsesMagazine => _rifle && _rifle.UsesMagazine,
        _ => true,
    };

    byte RollRarity()
    {
        float total = library.rarityWeights.Sum(), r = Random.value * total;
        for (byte i = 0; i < library.rarityWeights.Length; i++)
        {
            r -= library.rarityWeights[i];
            if (r <= 0f) return i;
        }
        return 0;
    }

    [TargetRpc]
    void TargetOffer(NetworkConnection conn, Card[] offer) => _offers.Enqueue(offer);

    [ServerRpc]
    void CmdPick(byte index)
    {
        if (_serverOffer == null || index >= _serverOffer.Length) return;
        var card = _serverOffer[index];
        _serverOffer = _serverQueue.Count > 0 ? _serverQueue.Dequeue() : null;

        var def = library.Get(card.kind);
        _totals[(int)card.kind] += def.value * library.rarityValueMult[card.rarity];
        _counts[(int)card.kind]++;
        if (card.kind == AugmentKind.MaxHp) _health.MaxHpMult = 1f + Total(AugmentKind.MaxHp);
    }

    /// <summary>Server: augment-adjusted outgoing damage for a hit on this hurtbox.</summary>
    [Server]
    public float ServerModifyDamage(float damage, Hurtbox box)
    {
        damage *= 1f + Total(AugmentKind.AttackDamage) + TeamAura();
        if (box.damageMultiplier > 1f) damage *= 1f + Total(AugmentKind.WeakPointDamage);
        float crit = Total(AugmentKind.CritChance) + (TryGetComponent<PlayerBuffs>(out var buffs) ? buffs.CritBonus : 0f);
        if (Random.value < crit) damage *= CritMultiplier;
        return damage;
    }

    // Allies' team-aura cards buff everyone near them (including themselves).
    float TeamAura()
    {
        float bonus = 0f;
        foreach (var p in PlayerHealth.All)
            if (p.TryGetComponent<PlayerAugments>(out var aug) &&
                (p.transform.position - transform.position).sqrMagnitude <= TeamAuraRange * TeamAuraRange)
                bonus += aug.Total(AugmentKind.TeamDamageAura);
        return bonus;
    }

    /// <summary>Server: on-hit elemental effects (burn damage over time, shock chain).</summary>
    [Server]
    public void ServerOnHit(Damageable target, float damage)
    {
        float burn = Total(AugmentKind.Burn);
        if (burn > 0f) target.ServerBurn(damage * burn, 3f);
        float shock = Total(AugmentKind.Shock);
        if (shock > 0f && Random.value < 0.25f)
        {
            // Chain to the two nearest other mobs.
            foreach (var mob in Mob.Alive.Where(m => m != target)
                         .OrderBy(m => (m.transform.position - target.transform.position).sqrMagnitude)
                         .Take(2).ToArray())
                if ((mob.transform.position - target.transform.position).sqrMagnitude < 25f)
                    mob.ApplyHit(0, damage * shock);
        }
    }
}
