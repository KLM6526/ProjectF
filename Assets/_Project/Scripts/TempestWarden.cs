using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;

// A neutral, local-host encounter. Broken outer coils interrupt the current attack and expose the chassis.
public sealed class TempestWarden : Damageable
{
    public const float CoreHealth = 1120f, CoilHealth = 120f, ExposureTime = 7f;
    public const float RaisedHeight = 6.25f, GroundingTime = 0.9f, ArrivalTime = 3.1f, CollapseTime = 3.6f;
    public const int PowerReward = 30;
    public static TempestWarden Instance { get; private set; }
    public Transform model, carriage, rotor, iris, exposedCorona;
    public TempestLegRig[] struts;
    public Material warningMaterial, impactMaterial;
    public TempestState State { get; private set; }
    public int LastClaimTeam { get; private set; } = -1;
    public float SecondsLeft => Mathf.Max(0f, _transitionAt - Time.time);
    public float ImpactAt => _impactAt;
    public bool Enraged => CanBeHit && HpFraction <= .5f;
    public int CoilsLeft => (_coilHp[0] > 0 ? 1 : 0) + (_coilHp[1] > 0 ? 1 : 0);
    public float ArrivalProgress => Mathf.Clamp01((Time.time - _awokeAt) / ArrivalTime);
    public float CollapseProgress => State == TempestState.Defeated ? Mathf.Clamp01((Time.time-_fellAt)/CollapseTime) : 0f;
    public override float HpFraction => _hp / CoreHealth;
    public float CoilFraction => (_coilHp[0] + _coilHp[1]) / (2f * CoilHealth);
    public override bool CanBeHit => GuardianMatch.Instance && GuardianMatch.Instance.Active &&
        (State == TempestState.Guarded || State == TempestState.Exposed) && ArrivalProgress >= 1;
    public string WarningName => !_charging ? "" : _attack.Pattern switch
    {
        TempestPattern.LightningRod => "낙뢰 · 표식 밖으로",
        TempestPattern.InductionRing => "유도파 · 안쪽이 안전",
        TempestPattern.ArcLance => "섬광창 · 옆으로 회피",
        _ => "십자 방전 · 대각선으로"
    };

    readonly float[] _coilHp = new float[2];
    TempestCoil[] _coils;
    TempestAttack _attack;
    TempestWarning _warning;
    float _hp, _transitionAt, _readyAt, _impactAt, _awokeAt, _fellAt, _phaseAt, _phaseHeight, _lastImpact;
    int _patternIndex;
    bool _charging, _round, _landed;
    Vector3 _irisRest;
    Transform _provoker;
    float _provokedUntil;
    public bool IsProvokedBy(Transform challenger) =>
        challenger && challenger == _provoker && Time.time < _provokedUntil;

    protected override void Awake()
    {
        base.Awake();
        _coils = GetComponentsInChildren<TempestCoil>();
        _irisRest = iris ? iris.localPosition : Vector3.zero;
    }

    public override void OnStartNetwork()
    {
        Instance = this;
        StandDown();
    }

    public override void OnStopNetwork()
    {
        StandDown();
        if (Instance == this) Instance = null;
    }

    public void BeginRound()
    {
        StandDown();
        _round = true;
        _transitionAt = Time.time + 18f;
    }

    public void StandDown()
    {
        _round = false;
        CancelWarning();
        foreach (var effect in GetComponentsInChildren<TempestWarning>()) Destroy(effect.gameObject);
        foreach (var pulse in GetComponentsInChildren<TempestShockfront>()) Destroy(pulse.gameObject);
        _hp = 0f;
        _coilHp[0] = _coilHp[1] = 0f;
        LastClaimTeam = -1;
        State = TempestState.Dormant;
        _transitionAt = 0;
        _provoker = null;
        _provokedUntil = 0;
        if (model) model.gameObject.SetActive(false);
    }

    void Arm(bool spawn)
    {
        State = TempestState.Guarded;
        _phaseAt = Time.time;
        _phaseHeight = spawn ? 0.05f : carriage.localPosition.y;
        if (spawn)
        {
            _hp = CoreHealth;
            _patternIndex = 0;
            _awokeAt = Time.time;
            _lastImpact = -20f;
            model.localScale = Vector3.one;
            model.localRotation = Quaternion.Euler(0,-105,0);
            carriage.localRotation = Quaternion.identity;
            model.gameObject.SetActive(true);
            TempestShockfront.Burst(transform,transform.position,19f,1.15f,warningMaterial);
            Hud.Banner("뇌전의 아라크 출현 · 앞다리의 접지 코일을 파괴하세요");
        }
        for (int i = 0; i < _coils.Length; i++)
        {
            _coilHp[i] = CoilHealth;
            _coils[i].SetBroken(false);
        }
        _transitionAt = 0;
        _readyAt = Time.time + (spawn ? ArrivalTime + 0.5f : 1.45f);
        if (exposedCorona) exposedCorona.gameObject.SetActive(false);
        Debug.Log(spawn ? "[TEMPEST] warden awakened" : "[TEMPEST] coils rearmed");
    }

    public override void ApplyHit(int index, float damage, NetworkObject attacker = null)
    {
        if (!IsServerInitialized || !CanBeHit || !float.IsFinite(damage) || damage <= 0 ||
            !TryGetHurtbox(index, out var box) || box.IsBroken) return;
        int team = attacker && attacker.TryGetComponent<GuardianActor>(out var hero) ? hero.team : 0;
        if (attacker)
        {
            _provoker = attacker.transform;
            _provokedUntil = Time.time + 4.5f;
        }
        damage *= TakenMultiplier;
        if (box is TempestCoil coil)
        {
            int n = coil == _coils[0] ? 0 : 1;
            _coilHp[n] = Mathf.Max(0, _coilHp[n] - damage * box.damageMultiplier);
            if (_coilHp[n] <= 0)
            {
                coil.SetBroken(true);
                Fx.Play(FxEvent.PartBreak, coil.transform.position);
                if (_coilHp[1 - n] <= 0)
                {
                    CancelWarning();
                    State = TempestState.Exposed;
                    Fx.Play(FxEvent.WardenExpose, coil.transform.position);
                    _phaseAt = Time.time;
                    _phaseHeight = carriage.localPosition.y;
                    _landed = false;
                    _transitionAt = Time.time + GroundingTime + ExposureTime;
                    if (exposedCorona) exposedCorona.gameObject.SetActive(true);
                    Hud.Banner("코일 파괴! 아라크의 핵이 7초간 노출됩니다");
                    Debug.Log("[TEMPEST] both coils broken, core exposed");
                }
            }
            return;
        }
        _hp = Mathf.Max(0, _hp - damage * (State == TempestState.Exposed ? 1.7f : 0.22f));
        if (_hp > 0) return;
        CancelWarning();
        State = TempestState.Defeated;
        LastClaimTeam = team;
        _transitionAt = Time.time + 65f;
        Fx.Play(FxEvent.Explosion, transform.position + Vector3.up * 2f);
        _fellAt = Time.time;
        _phaseHeight = carriage.localPosition.y;
        _landed = false;
        GuardianMatch.Instance.ClaimWarden(team);
        Debug.Log($"[TEMPEST] warden claimed team={team} reward={PowerReward}");
    }

    public Hurtbox PriorityPart(Vector3 position)
    {
        if (!CanBeHit) return null;
        if (State == TempestState.Guarded)
        {
            TempestCoil best = null;
            foreach (var coil in _coils)
                if (!coil.IsBroken && (!best || (coil.transform.position - position).sqrMagnitude <
                    (best.transform.position - position).sqrMagnitude)) best = coil;
            if (best) return best;
        }
        foreach (var box in Hurtboxes) if (box is not TempestCoil) return box;
        return null;
    }

    public bool TryEvade(Vector3 position, out Vector3 safe)
    {
        bool inside = _charging && _attack.Contains(position);
        safe = inside ? _attack.Escape(position) : position;
        return inside;
    }

    void CancelWarning()
    {
        _charging = false;
        if (_warning) Destroy(_warning.gameObject);
        _warning = null;
    }

    protected override void Update()
    {
        base.Update();
        if (!_round || !IsServerInitialized || !GuardianMatch.Instance || !GuardianMatch.Instance.Active) return;
        if (State != TempestState.Guarded && Time.time >= _transitionAt)
            Arm(State != TempestState.Exposed);
        if (model.gameObject.activeSelf) AnimateRig();
        if (!CanBeHit) return;
        if (State != TempestState.Guarded) return;
        if (_charging)
        {
            if (Time.time < _impactAt) return;
            _charging = false;
            if (_warning) _warning.Impact();
            _warning = null;
            var player = PlayerHealth.Local;
            if (player && player.IsAlive && _attack.Contains(player.transform.position))
                player.ReceiveHit(_attack.Damage, transform.position, neutralSource: true);
            foreach (var actor in GuardianMatch.Instance.Actors)
                if (actor.IsHero && actor.Alive && _attack.Contains(actor.transform.position)) actor.TakeDamage(-1, _attack.Damage);
            Fx.Play(FxEvent.Stomp, _attack.Origin, sound: FxEvent.WardenImpact);
            if (_attack.Pattern == TempestPattern.InductionRing || _attack.Pattern == TempestPattern.CrossDischarge)
            {
                _lastImpact = Time.time;
                GuardianSoundscape.WardenImpact(transform.position);
                TempestShockfront.Burst(transform, transform.position, _attack.Outer, 0.55f, impactMaterial);
            }
            _readyAt = Time.time + 2.2f;
        }
        else if (Time.time >= _readyAt)
        {
            _readyAt = Time.time + 0.35f;
            var target = NearestChallenger();
            if (!target) return;
            var pattern = (TempestPattern)(_patternIndex++ % (Enraged ? 4 : 3));
            Vector3 at = target.position;
            if (NavMesh.SamplePosition(at,out var footing,3.4f,NavMesh.AllAreas)) at=footing.position;
            // Ground waves cannot climb a balcony. Its marksman instead gets an individually locked lightning mark.
            if (at.y - transform.position.y > 3.4f || Vector3.Distance(at,transform.position) > 22f)
                pattern = TempestPattern.LightningRod;
            _attack = new TempestAttack(pattern, transform.position, at);
            _impactAt = Time.time + _attack.Duration;
            _warning = TempestWarning.Show(_attack, warningMaterial, impactMaterial, transform);
            _charging = true;
            Fx.Play(FxEvent.Telegraph, _attack.Origin, volume: 0.68f, sound: FxEvent.WardenWarn);
        }
    }

    void AnimateRig()
    {
        float phaseAge=Time.time-_phaseAt;
        float shock=Mathf.Clamp01(1f-(Time.time-_lastImpact)/0.65f);
        float brace=shock+(_charging ? .55f : 0);
        float height;
        if (State == TempestState.Defeated)
        {
            float t=CollapseProgress;
            float fall=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.54f,t));
            height=Mathf.Lerp(_phaseHeight,0.08f,fall);
            carriage.localRotation=Quaternion.Euler(fall*5,0,fall*15+Mathf.Sin(t*38)*(1-fall)*4);
            rotor.Rotate(Vector3.up,Mathf.Lerp(220,0,t)*Time.deltaTime,Space.Self);
            brace=1-fall;
            if (t>=.52f && !_landed) Land(true);
            if (t>=1) { model.gameObject.SetActive(false); return; }
        }
        else if (State == TempestState.Exposed)
        {
            float drop = Mathf.Clamp01(phaseAge / GroundingTime);
            height = Mathf.Lerp(_phaseHeight, 0.08f, drop*drop);
            carriage.localRotation=Quaternion.Euler(0,0,2f*Mathf.Sin(drop*Mathf.PI));
            rotor.Rotate(Vector3.up,10*Time.deltaTime,Space.Self);
            if (drop>=1 && !_landed) Land(false);
        }
        else
        {
            float extension = Mathf.SmoothStep(0,1,phaseAge / (ArrivalProgress < 1 ? ArrivalTime : 1.15f));
            height = Mathf.Lerp(_phaseHeight,RaisedHeight,extension) + Mathf.Sin(Time.time*1.75f)*.09f*extension - shock*.48f;
            carriage.localRotation = Quaternion.Euler(_charging ? -2f : shock*4f,0,Mathf.Sin(Time.time)*.75f);
            rotor.Rotate(Vector3.up,(_charging ? 140 : Enraged ? 78 : 36)*Time.deltaTime,Space.Self);
        }
        carriage.localPosition=Vector3.up*height;
        iris.localPosition=_irisRest+Vector3.up*(Mathf.Sin(Time.time*2.5f)*.11f);
        for(int i=0;i<struts.Length;i++) struts[i].Pose(height,brace,i);

        void Land(bool collapse)
        {
            _landed=true;
            TempestShockfront.Burst(transform,transform.position,collapse?21:12,collapse?.85f:.55f,impactMaterial);
            Fx.Play(collapse ? FxEvent.Explosion : FxEvent.Slam,transform.position+Vector3.up);
        }
    }

    Transform NearestChallenger()
    {
        Transform nearest = null;
        float best = 23f * 23f;
        var p = PlayerHealth.Local;
        if (_provoker && Time.time < _provokedUntil && (_provoker.position-transform.position).sqrMagnitude <= 56f*56f)
        {
            if (p && p.IsAlive && _provoker == p.transform) return _provoker;
            if (_provoker.TryGetComponent<GuardianActor>(out var hero) && hero.Alive && hero.IsHero) return _provoker;
        }
        if (p && p.IsAlive) Consider(p.transform);
        foreach (var a in GuardianMatch.Instance.Actors) if (a.IsHero && a.Alive) Consider(a.transform);
        return nearest;

        void Consider(Transform candidate)
        {
            float distance = (candidate.position - transform.position).sqrMagnitude;
            if (distance >= best) return;
            nearest = candidate;
            best = distance;
        }
    }
}
