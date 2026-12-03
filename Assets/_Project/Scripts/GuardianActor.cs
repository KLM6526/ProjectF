using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;

// The solo host runs navigation, attacks and objective decisions for both squads.
public enum GuardianCreatureKind : byte { Collector, Sentry }

public class GuardianActor : Damageable
{
    public int team;
    public bool guardian;
    public bool ranged { get; private set; }
    public bool creature;
    public GuardianCreatureKind creatureKind;
    public int creatureTier = 1;
    public bool IsHero => !guardian && !creature;
    public int PowerPerSecond => creatureTier * (creatureKind == GuardianCreatureKind.Collector ? 2 : 1);
    public string CreatureName => creatureKind == GuardianCreatureKind.Collector ? "수집형" : "방어형";
    public int lane;
    public float maxHp = 160f;
    public float Hp { get; private set; }
    public bool Alive => Hp > 0f;
    public Vector3 SpawnPoint { get; private set; }
    public override float HpFraction => Hp / maxHp;
    public override bool CanBeHit => team == 1 && Alive && GuardianMatch.Instance && GuardianMatch.Instance.Active &&
        (!guardian || GuardianMatch.Instance.Rules.Vulnerable(team));
    NavMeshAgent _agent;
    static readonly string[] BlueHeroes = { "hawk", "bear", "deer", "wolf" };
    static readonly string[] RedHeroes = { "fox", "rhino", "owl", "tiger", "hawk" };
    static readonly string[] BlueNames = { "매", "곰", "사슴", "늑대" };
    static readonly string[] RedNames = { "여우", "코뿔소", "올빼미", "호랑이", "매" };
    public string HeroName => (team == 0 ? BlueNames : RedNames)[lane];
    public string HeroKey => (team == 0 ? BlueHeroes : RedHeroes)[lane];
    public Role BotRole => lane == 1 ? Role.Tank : lane == 2 ? Role.Healer : Role.Dealer;
    ArenaFighterVisual _visual;
    float _readyAt, _respawnAt, _skillAt, _guardUntil, _specialAt, _pathAt;
    float _evadeUntil;
    float _marchSpeed;
    Vector3 _specialAim, _safeSpot;
    Transform _specialTarget;

    protected override void Awake()
    {
        base.Awake();
        _agent = GetComponent<NavMeshAgent>();
    }

    public override void OnStartServer()
    {
        if (IsHero)
        {
            maxHp *= GuardianMatch.Instance.heroHealthMultiplier;
            ranged = HeroKey is "hawk" or "owl" or "fox" or "deer";
        }
        else ranged = creature && creatureKind == GuardianCreatureKind.Sentry;
        Hp = maxHp;
        SpawnPoint = transform.position;
        if (_agent) { _agent.enabled = true; _marchSpeed = _agent.speed; }
        _readyAt = Time.time + 1f;
        _skillAt = Time.time + 4 + lane;
        _visual = ArenaFighterVisual.Attach(this, IsHero ? HeroKey : null);
    }

    void OnDisable() { if (_agent) _agent.enabled = false; }

    public void ResetHealth() => Hp = maxHp;

    public void AcknowledgeRally()
    {
        _specialTarget = null;
        _pathAt = 0;
    }

    public void Heal(float amount)
    {
        if (IsServerInitialized && Alive && IsHero && amount > 0 && float.IsFinite(amount))
            Hp = Mathf.Min(maxHp, Hp + amount);
    }

    [Server]
    public override void ApplyHit(int index, float damage, NetworkObject attacker = null)
    {
        // Player attacks belong to blue in this single-human mode. Bot hits supply their own team.
        bool botAttack = attacker && attacker.TryGetComponent<GuardianActor>(out _);
        int sourceTeam = botAttack ? attacker.GetComponent<GuardianActor>().team : 0;
        if (IsHero && !botAttack) damage *= GuardianMatch.Instance.playerVsHeroDamageMultiplier;
        TakeDamage(sourceTeam, damage * TakenMultiplier);
    }

    public void TakeDamage(int sourceTeam, float damage)
    {
        var match = GuardianMatch.Instance;
        if (!IsServerInitialized || !match || !match.Active || !Alive || sourceTeam == team || damage <= 0 ||
            float.IsNaN(damage) || float.IsInfinity(damage)) return;
        if (guardian && !match.Rules.Vulnerable(team)) return;
        if (Time.time < _guardUntil) damage *= 0.55f;
        Hp = Mathf.Max(0, Hp - damage);
        if (_visual) _visual.Hurt();
        Fx.Play(FxEvent.HitLight, transform.position + Vector3.up);
        if (Alive) return;
        if (guardian) match.WoundGuardian(team);
        else if (creature) match.CreatureDestroyed(this, sourceTeam);
        else
        {
            match.ReleaseRallyMember(this);
            match.GainPower(sourceTeam, 10);
            _respawnAt = Time.time + match.respawnSeconds;
            _specialTarget = null;
            if (_visual) _visual.Show(false);
            foreach (var box in Hurtboxes) box.Collider.enabled = false;
            if (_agent) _agent.enabled = false;
        }
    }

    protected override void Update()
    {
        base.Update();
        var match = GuardianMatch.Instance;
        if (!IsServerInitialized || !match || !match.Active || guardian)
        {
            if (_agent && _agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            return;
        }
        if (creature && (!Alive || creatureKind == GuardianCreatureKind.Collector)) return;
        if (!Alive)
        {
            if (Time.time < _respawnAt) return;
            transform.position = SpawnPoint;
            if (_agent) { _agent.enabled = true; _agent.Warp(SpawnPoint); }
            Hp = maxHp;
            if (_visual) _visual.Show(true);
            foreach (var box in Hurtboxes) box.Collider.enabled = true;
        }

        var warden = TempestWarden.Instance;
        if (IsHero && warden && warden.TryEvade(transform.position, out var safe))
        {
            _safeSpot = safe;
            _evadeUntil = warden.ImpactAt + 0.12f;
            _specialTarget = null;
        }
        if (_evadeUntil > Time.time)
        {
            Navigate(_safeSpot, false, 0.25f);
            return;
        }
        if (_specialTarget)
        {
            Navigate(transform.position, true, 0);
            if (Time.time >= _specialAt) ResolveSpecial();
            return;
        }
        var player = PlayerHealth.Local;
        if (IsHero && BotRole == Role.Healer && Time.time >= _skillAt) TendAlly(match, player);
        GuardianActor target = null;
        float best = 9f * 9f;
        foreach (var other in match.Actors)
        {
            if (other == this || other.team == team || !other.Alive || other.guardian) continue;
            float d = (other.transform.position - transform.position).sqrMagnitude;
            if (d < best) { target = other; best = d; }
        }
        bool targetPlayer = team == 1 && player && player.IsAlive &&
            (player.transform.position - transform.position).sqrMagnitude < best;
        if (!creature && match.Rules.AttackingTeam == team)
        {
            target = match.Guardians[1 - team];
            targetPlayer = false;
        }
        Hurtbox bossPart = null;
        bool ordered = match.IsRallied(this);
        bool regroup = ordered && match.Rally == GuardianRally.Regroup && player;
        bool raid = ordered && match.Rally == GuardianRally.Raid;
        bool investigateBoss = IsHero && lane == 2 && (team != 0 || match.Rally == GuardianRally.None) &&
            (!targetPlayer || (player.transform.position - transform.position).sqrMagnitude > 16f);
        if ((raid || investigateBoss) && warden && warden.CanBeHit && match.Rules.AttackingTeam < 0)
        {
            bossPart = warden.PriorityPart(transform.position);
            targetPlayer = false;
            target = null;
        }
        if (regroup && target && (target.transform.position - player.transform.position).sqrMagnitude > 10f * 10f)
            target = null;
        bool defend = IsHero && match.Rules.AttackingTeam == 1 - team && (lane == 1 || lane == 3);
        Vector3 destination = bossPart ? bossPart.Collider.ClosestPoint(transform.position + Vector3.up * .35f) :
            targetPlayer ? player.transform.position : target ? target.transform.position :
            regroup ? match.FormationPosition(this, player.transform) : defend ? GuardianMatch.Base(team) + Vector3.forward * (team == 0 ? 6 : -6) :
            match.Points[lane % match.Points.Length];

        Vector3 to = Vector3.ProjectOnPlane(destination - transform.position, Vector3.up);
        float range = target && target.guardian ? 4.5f : ranged ? 7f : 2.1f;
        bool fighting = targetPlayer || target || bossPart;
        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 500 * Time.deltaTime);
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        Vector3 end = destination + Vector3.up * (target && target.guardian ? 2f : bossPart ? 0f : 0.2f);
        Transform victim = bossPart ? warden.transform : targetPlayer ? player.transform : target ? target.transform : null;
        bool clearShot = !fighting || !Physics.Linecast(origin, end, out var hit, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(victim);
        bool inRange = Vector3.Distance(destination, transform.position) <= (fighting ? range : 1.2f);
        if (_agent)
        {
            float sprintAfter = ordered ? 9f : 18f;
            bool travelling = (ordered || GuardianArenaMap.IsTempest) &&
                (destination - transform.position).sqrMagnitude > sprintAfter * sprintAfter;
            _agent.speed = travelling ? _marchSpeed * (ordered ? 1.90f : 1.65f) : _marchSpeed;
        }
        Navigate(destination, inRange && clearShot, fighting && clearShot ? range * 0.78f : 0.6f);
        if (inRange && fighting && clearShot && Time.time >= _readyAt)
        {
            if (IsHero && Time.time >= _skillAt && !bossPart && (!target || !target.guardian))
            {
                if (BotRole == Role.Tank)
                {
                    _guardUntil = Time.time + 2.8f;
                    _skillAt = Time.time + 8f;
                    _visual.Cast(SkillSlot.C);
                    Fx.Play(FxEvent.Counter, origin, volume: 0.45f);
                }
                else if (BotRole == Role.Dealer)
                {
                    _specialTarget = victim;
                    _specialAim = destination;
                    _specialAt = Time.time + (ranged ? 0.75f : 0.48f);
                    _skillAt = Time.time + 6.8f;
                    _visual.Cast(SkillSlot.Q);
                    SkillVisual.Link(transform, victim, team == 0 ? Color.cyan : new Color(1,0.44f,0.16f), _specialAt-Time.time);
                    return;
                }
            }
            _readyAt = Time.time + (ranged ? 1.1f : 0.8f);
            if (_visual) _visual.Strike(ranged);
            if (ranged) DrawRangedAttack(origin, end);
            else Fx.Play(FxEvent.SwingLight, transform.position, sound: IsHero && HeroKey == "wolf" ? FxEvent.WolfClaw : FxEvent.SwingLight);
            float damage = (ranged ? 12f : 15f) * (creature ? creatureTier : 1);
            if (bossPart) warden.ApplyHit(bossPart.Index, damage, NetworkObject);
            else if (targetPlayer) player.ReceiveHit(damage, transform.position);
            else target.TakeDamage(team, damage);
        }
    }

    void DrawRangedAttack(Vector3 origin, Vector3 destination)
    {
        if (!IsHero)
        {
            Tracer.Draw(origin, destination);
            return;
        }
        if (HeroKey is "hawk" or "owl")
        {
            var muzzle = _visual && _visual.TryGetWeaponMuzzle(out var socket) ? socket : origin;
            bool crossbow = HeroKey == "owl";
            Tracer.DrawWeapon(muzzle, destination, crossbow);
            Fx.Play(crossbow ? FxEvent.OwlBolt : FxEvent.Shot, muzzle);
            return;
        }
        bool fox = HeroKey == "fox";
        var color = fox ? new Color(.35f,.75f,1f) : new Color(.5f,.95f,.4f);
        var path = destination - origin;
        float speed = fox ? 32f : 30f;
        PlayerProjectile.Launch(origin, path.normalized * speed, 0f, path.magnitude / speed, 0f, color, fox ? .3f : .25f);
        if (fox) Fx.Play(FxEvent.FoxBlade, origin);
    }

    void Navigate(Vector3 destination, bool stop, float stoppingDistance)
    {
        if (!_agent || !_agent.enabled || !_agent.isOnNavMesh) return;
        _agent.isStopped = stop;
        _agent.stoppingDistance = stoppingDistance;
        if (stop || Time.time < _pathAt) return;
        _pathAt = Time.time + 0.17f;
        if (NavMesh.SamplePosition(destination, out var nav, 4f, NavMesh.AllAreas))
            _agent.SetDestination(nav.position);
    }

    void ResolveSpecial()
    {
        Transform target = _specialTarget;
        _specialTarget = null;
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        _readyAt = Time.time + 0.64f;
        _visual.Strike(ranged);
        var end = _specialAim + Vector3.up * 0.35f;
        if (ranged) DrawRangedAttack(origin, end);
        // The aim point locks during the telegraph. Stepping aside or reaching cover avoids the hit.
        if ((target.position - _specialAim).sqrMagnitude > (ranged ? 1.7f : 2.3f)) return;
        if (Physics.Linecast(origin, target.position + Vector3.up * 0.4f, out var hit, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(target)) return;
        if (target.TryGetComponent<GuardianActor>(out var bot)) bot.TakeDamage(team, ranged ? 23f : 26f);
        else if (target.TryGetComponent<PlayerHealth>(out var player)) player.ReceiveHit(ranged ? 23f : 26f, transform.position);
    }

    void TendAlly(GuardianMatch match, PlayerHealth player)
    {
        // One deliberate pulse goes to the most injured teammate in range, including the human.
        GuardianActor patient = null;
        float fraction = 0.88f;
        foreach (var ally in match.Actors)
        {
            if (ally == this || ally.team != team || !ally.IsHero || !ally.Alive || ally.HpFraction >= fraction ||
                (ally.transform.position - transform.position).sqrMagnitude > 100f) continue;
            fraction = ally.HpFraction;
            patient = ally;
        }
        bool healPlayer = team == 0 && player && player.IsAlive && player.Hp / player.MaxHp < fraction &&
            (player.transform.position - transform.position).sqrMagnitude <= 100f;
        if (!healPlayer && !patient) { _skillAt = Time.time + 0.5f; return; }
        if (healPlayer) player.ServerHeal(38f); else patient.Heal(38f);
        _skillAt = Time.time + 6f;
        _visual.Cast(SkillSlot.E);
        SkillVisual.Link(transform, healPlayer ? player.transform : patient.transform, new Color(0.39f,1f,0.66f), 0.55f);
    }
}
