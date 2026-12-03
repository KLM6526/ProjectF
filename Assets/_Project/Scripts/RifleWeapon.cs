using System;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Hawk's TPS rifle (design doc 8-8). Hitscan from the camera centre through the crosshair; the shooter
/// judges hits and the server re-checks profile, rate and range, then applies its own numbers.
/// The basic-attack route swaps the fire profile: base auto+zoom, A marksman (semi, high zoom),
/// B burst (3-round, no reload, no zoom).
/// </summary>
public class RifleWeapon : NetworkBehaviour
{
    public enum Contact { None, Enemy, WeakPoint, Ally }
    [Serializable]
    public struct FireProfile
    {
        public string name;
        public float damage;
        [Tooltip("Seconds between shots (between bursts for burst fire).")]
        public float interval;
        public bool automatic;
        [Tooltip("Rounds per trigger pull; > 1 = burst.")]
        public int burst;
        public float burstGap;
        [Tooltip("0 = no magazine (never reloads).")]
        public int magazine;
        public float reloadTime;
        [Tooltip("Zoomed FOV; 0 = cannot zoom.")]
        public float zoomFov;
        public float hipSpread, aimSpread;
        [Tooltip("Extra multiplier on weak points (on top of the hurtbox's own).")]
        public float weakPointBonus;
    }

    // Public so the roster setup can give other rifle users (owl) their own profiles.
    public FireProfile auto = new()
    {
        name = "연사", damage = 11f, interval = 0.1f, automatic = true, burst = 1,
        magazine = 30, reloadTime = 1.8f, zoomFov = 40f, hipSpread = 2.2f, aimSpread = 0.5f, weakPointBonus = 1f,
    };
    public FireProfile marksman = new()
    {
        name = "지정사수", damage = 42f, interval = 0.28f, automatic = false, burst = 1,
        magazine = 10, reloadTime = 2f, zoomFov = 22f, hipSpread = 3f, aimSpread = 0.05f, weakPointBonus = 1.5f,
    };
    public FireProfile burstFire = new()
    {
        name = "3점사", damage = 13f, interval = 0.34f, automatic = true, burst = 3, burstGap = 0.06f,
        magazine = 0, reloadTime = 0f, zoomFov = 0f, hipSpread = 1.2f, aimSpread = 1.2f, weakPointBonus = 1f,
    };
    [SerializeField] float maxRange = 90f;
    [SerializeField] float baseFov = 60f;

    const float ServerRateSlack = 0.8f; // tolerate jitter in shot timing

    PlayerSkills _skills;
    PlayerMotor _motor;
    PlayerAugments _augments;
    PlayerHealth _health;
    CharacterKit _kit;
    InputAction _fire, _aim, _reload, _rankUp;
    CinemachineCamera _cam;
    float _nextShot, _reloadStart, _reloadDone, _lastServerShot = float.NegativeInfinity;
    float _tailAt, _reloadInAt, _reloadChargeAt; // pending sounds, 0 = none
    bool _wasAiming;
    byte _lastProfile;
    int _ammo, _burstLeft;
    float _burstNext;

    /// <summary>0 base, 1 marksman, 2 burst — follows the basic-attack route.</summary>
    public byte ProfileIndex => (byte)(_skills ? _skills.Route(SkillSlot.Attack) : 0);
    public FireProfile Profile => Get(ProfileIndex);
    FireProfile Get(byte i) => i switch { 1 => marksman, 2 => burstFire, _ => auto };

    public bool UsesMagazine => Profile.magazine > 0;
    public int Ammo => _ammo;
    public int MagazineSize => Mathf.RoundToInt(Profile.magazine * (_augments ? _augments.MagazineMult : 1f));
    public bool Reloading => _reloadDone > 0;
    public float ReloadProgress => Reloading ? Mathf.InverseLerp(_reloadStart, _reloadDone, Time.time) : 0f;
    public float LastHitTime { get; private set; } = float.NegativeInfinity;
    public Contact LastHit { get; private set; }
    public bool IsCrossbow => _kit is OwlKit;
    public Vector3 MuzzlePosition => _skills && _skills.Figure && _skills.Figure.TryGetWeaponMuzzle(out var position)
        ? position : transform.TransformPoint(new Vector3(.22f,.34f,.62f));
    public bool Aiming => _aim != null && (!_health || _health.IsAlive) && ContextInput.Held(_aim) && Profile.zoomFov > 0f && !Reloading;
    /// <summary>Last shot time, so the kit keeps facing the aim briefly after firing.</summary>
    public float LastShotTime { get; private set; } = -10f;
    /// <summary>Hover shots hit harder with the glide route (set by HawkKit on the server).</summary>
    public float ServerAirBonus { get; set; } = 1f;

    void Awake()
    {
        _skills = GetComponent<PlayerSkills>();
        _motor = GetComponent<PlayerMotor>();
        _augments = GetComponent<PlayerAugments>();
        _health = GetComponent<PlayerHealth>();
        _kit = GetComponent<CharacterKit>();
    }

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        var a = InputSystem.actions;
        _fire = a.FindAction("Player/Attack");
        _aim = a.FindAction("Player/Aim");
        _reload = a.FindAction("Player/Reload");
        _rankUp = a.FindAction("Player/RankUp");
        ContextInput.Register("Attack", () => true);
        ContextInput.Register("Aim", () => Profile.zoomFov > 0f && (!_health || _health.IsAlive));
        ContextInput.Register("Reload", () => UsesMagazine && _ammo < MagazineSize && !Reloading);
        _cam = FindAnyObjectByType<CinemachineCamera>();
        // Over-the-shoulder framing: player sits left of centre so the crosshair is clear.
        var composer = _cam.GetComponent<CinemachineRotationComposer>();
        if (composer) composer.Composition.ScreenPosition = new Vector2(-0.18f, 0.08f);
        _ammo = MagazineSize;
        _lastProfile = ProfileIndex;
    }

    public override void OnStopClient()
    {
        if (IsOwner)
        {
            ContextInput.Unregister("Aim");
            ContextInput.Unregister("Reload");
        }
        if (!IsOwner || !_cam) return;
        var composer = _cam.GetComponent<CinemachineRotationComposer>();
        if (composer) composer.Composition.ScreenPosition = Vector2.zero;
        _cam.Lens.FieldOfView = baseFov;
    }

    void Update()
    {
        if (!IsOwner || _fire == null) return;
        var p = Profile;
        if (_lastProfile != ProfileIndex)
        {
            _lastProfile = ProfileIndex;
            CancelCycle();
            _ammo = MagazineSize;
            if (!IsCrossbow) Fx.Play(FxEvent.Equip, transform.position);
        }

        // Zoom eases in/out.
        float fov = Aiming ? p.zoomFov : baseFov;
        _cam.Lens.FieldOfView = Mathf.Lerp(_cam.Lens.FieldOfView, fov, 1f - Mathf.Exp(-15f * Time.deltaTime));

        if (_health && !_health.IsAlive)
        {
            CancelCycle();
            return;
        }
        Sounds();
        if (Reloading)
        {
            if (Time.time < _reloadDone) return;
            _ammo = MagazineSize;
            _reloadDone = 0f;
        }
        if (ContextInput.Suspended || _motor.IsDashing)
        {
            _burstLeft = 0;
            return;
        }
        if (p.magazine > 0 && _ammo > MagazineSize) _ammo = MagazineSize; // route changed to smaller mag
        bool trigger = !_rankUp.IsPressed() && (p.automatic ? ContextInput.Held(_fire) : ContextInput.Pressed(_fire));
        if (p.magazine > 0 && (ContextInput.Pressed(_reload) && _ammo < MagazineSize || _ammo <= 0 && trigger))
        {
            StartReload();
            return;
        }

        if (_burstLeft > 0 && Time.time >= _burstNext)
        {
            FireOne(p);
            _burstLeft--;
            _burstNext = Time.time + p.burstGap;
            return;
        }

        if (!trigger || Time.time < _nextShot) return;
        if (p.magazine > 0 && _ammo <= 0) return;

        _nextShot = Time.time + p.interval;
        if (p.burst > 1)
        {
            _burstLeft = p.burst - 1;
            _burstNext = Time.time + p.burstGap;
        }
        FireOne(p);
    }

    void StartReload()
    {
        float t = Mathf.Max(.01f, Profile.reloadTime);
        _reloadStart = Time.time;
        _reloadDone = Time.time + t;
        if (_kit is OwlKit)
        {
            Fx.Play(FxEvent.OwlNock, transform.position);
            return;
        }
        Fx.Play(FxEvent.ReloadOut, transform.position);
        _reloadInAt = Time.time + t * 0.45f;
        _reloadChargeAt = Time.time + t - 0.45f;
    }

    void CancelCycle()
    {
        _reloadDone = _reloadChargeAt = _reloadInAt = _tailAt = 0f;
        _burstLeft = 0;
    }

    /// <summary>Owner-side weapon foley: shot tail when firing stops, reload steps, zoom and weapon swap.</summary>
    void Sounds()
    {
        if (_kit is OwlKit) return;
        if (_tailAt > 0f && Time.time >= _tailAt) { _tailAt = 0f; Fx.Play(FxEvent.ShotTail, transform.position); }
        if (_reloadInAt > 0f && Time.time >= _reloadInAt) { _reloadInAt = 0f; Fx.Play(FxEvent.ReloadIn, transform.position); }
        if (_reloadChargeAt > 0f && Time.time >= _reloadChargeAt) { _reloadChargeAt = 0f; Fx.Play(FxEvent.ReloadCharge, transform.position); }
        if (Aiming && !_wasAiming) Fx.Play(FxEvent.Aim, transform.position);
        _wasAiming = Aiming;
    }

    /// <summary>Marksman rounds crack louder than the auto/burst rifle.</summary>
    FxEvent ShotSound(byte profile) => _kit is OwlKit ? FxEvent.OwlBolt :
        profile == 1 ? FxEvent.ShotHeavy : FxEvent.Shot;

    void FireOne(FireProfile p)
    {
        if (p.magazine > 0) _ammo--;
        LastShotTime = Time.time;
        if (_skills && _skills.Figure) _skills.Figure.Strike(true);
        // Face where we shoot.
        Vector3 flat = Vector3.ProjectOnPlane(_motor.Cam.forward, Vector3.up);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);

        Vector3 dir = Spread(_motor.Cam.forward, Aiming ? p.aimSpread : p.hipSpread);
        var contact = ResolveShot(dir,maxRange);
        var box = contact.box;
        Vector3 point = contact.point;
        Vector3 muzzle = MuzzlePosition;
        Tracer.DrawWeapon(muzzle, point, IsCrossbow);
        Fx.Play(ShotSound(ProfileIndex), muzzle, Quaternion.LookRotation(dir));
        // Tail rings out once the trigger stops (semi-auto: right away).
        if (!(_kit is OwlKit)) _tailAt = Time.time + (p.automatic ? p.interval + 0.05f : 0f);
        bool friendlyBot = IsCrossbow && box && box.Owner is GuardianActor {team: 0};
        if (box && !friendlyBot)
        {
            box.Flash(0.04f, 0.03f);
            Fx.Play(FxEvent.HitLight, point);
        }
        var ally = IsCrossbow ? contact.ally : null;
        if (ally || friendlyBot) Fx.Play(FxEvent.LevelUp, point);
        // Every shot goes to the server so other players see the tracer; hits carry the target.
        CmdShot(muzzle, point, box ? box.Owner.NetworkObject : null, box ? box.Index : -1, ProfileIndex,
            ally ? ally.NetworkObject : null, Aiming);
    }

    static Vector3 Spread(Vector3 dir, float degrees) =>
        Quaternion.AngleAxis(UnityEngine.Random.Range(-degrees, degrees), Vector3.up) *
        Quaternion.AngleAxis(UnityEngine.Random.Range(-degrees, degrees), Vector3.Cross(dir, Vector3.up).normalized) * dir;

    public (Hurtbox box, Vector3 point) Raycast(Vector3 origin, Vector3 dir, float range)
    {
        var hit=Trace(origin,dir,range);
        return (hit.box, hit.point);
    }

    // A shoulder camera can see over a parapet while the fighter and gun are still behind it.
    // Use its crosshair to choose a destination, then test the actual path out of the model.
    public (Hurtbox box, Vector3 point, PlayerHealth ally) ResolveShot(Vector3 cameraDir, float range)
    {
        Vector3 muzzle=MuzzlePosition;
        Vector3 shoulder=transform.TransformPoint(new Vector3(.12f,.32f,0f));
        Vector3 barrel=muzzle-shoulder;
        if (barrel.sqrMagnitude>.0001f)
        {
            var near=Trace(shoulder,barrel.normalized,barrel.magnitude);
            if ((near.point-muzzle).sqrMagnitude>.0001f) return near;
        }
        var camera=_motor.Cam;
        var target=Trace(camera.position,cameraDir,range+Vector3.Distance(camera.position,muzzle));
        Vector3 path=target.point-muzzle;
        if (path.sqrMagnitude<.0001f) return target;
        return Trace(muzzle,path.normalized,Mathf.Min(range,path.magnitude+.025f));
    }

    (Hurtbox box, Vector3 point, PlayerHealth ally) Trace(Vector3 origin, Vector3 dir, float range)
    {
        var hits = Physics.RaycastAll(origin, dir, range);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.TryGetComponent<Hurtbox>(out var box))
            {
                if (box.Hittable) return (box, h.point, null);
                if (IsCrossbow && box.Owner is GuardianActor ally && ally.team==0 && ally.IsHero && ally.Alive)
                    return (box, h.point, null); // OwlKit heals AI allies on their actual impact surface.
            }
            if (!h.collider.isTrigger)
            {
                return (null, h.point, h.collider.GetComponentInParent<PlayerHealth>());
            }
        }
        return (null, origin + dir * range, null);
    }

    [ServerRpc]
    void CmdShot(Vector3 from, Vector3 to, NetworkObject targetObject, int boxIndex, byte profile,
        NetworkObject allyObject, bool aimed)
    {
        if (profile != ProfileIndex) return; // route not unlocked
        var p = Get(profile);
        // Burst rounds come faster than the burst interval; allow the burst gap.
        float minGap = (p.burst > 1 ? p.burstGap : p.interval) * ServerRateSlack;
        if (Time.time - _lastServerShot < minGap) return;
        _lastServerShot = Time.time;
        RpcTracer(from, to, profile);
        if (_kit && Vector3.Distance(to, transform.position) <= maxRange + 5f)
        {
            var ally=allyObject ? allyObject.GetComponent<PlayerHealth>() : null;
            var bot=targetObject ? targetObject.GetComponent<GuardianActor>() : null;
            bool friendly=bot && bot.team==0 && IsCrossbow;
            float previousHealth=friendly ? bot.Hp : ally ? ally.Hp : 0f;
            float previousRevive=ally ? ally.ReviveProgress : 0f;
            _kit.ServerOnRifleShot(to, ally, profile, aimed);
            if ((friendly && bot.Hp>previousHealth) || (ally && (ally.Hp>previousHealth || ally.ReviveProgress>previousRevive)))
                TargetHit(Owner, Contact.Ally);
        }
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target)) return;
        if (!target.TryGetHurtbox(boxIndex, out var box) || !box.Hittable) return;
        if (Vector3.Distance(box.Collider.ClosestPoint(transform.position), transform.position) > maxRange + 5f) return;

        float damage = p.damage * (_skills ? _skills.DamageScale(SkillSlot.Attack) : 1f) * ServerAirBonus *
                       (_kit ? _kit.ServerRifleDamage(profile, aimed) : 1f);
        if (box.damageMultiplier > 1f) damage *= p.weakPointBonus;
        DamageRules.PlayerHit(gameObject, target, boxIndex, damage);
        TargetHit(Owner, box.damageMultiplier > 1f || box is TempestCoil ? Contact.WeakPoint : Contact.Enemy);
    }

    [TargetRpc]
    void TargetHit(FishNet.Connection.NetworkConnection owner, Contact hit)
    {
        LastHit = hit;
        LastHitTime = Time.time;
    }

    [ObserversRpc(ExcludeOwner = true)]
    void RpcTracer(Vector3 from, Vector3 to, byte profile)
    {
        Tracer.DrawWeapon(from, to, IsCrossbow);
        Fx.Play(ShotSound(profile), from, volume: 0.4f); // teammates' fire, quieter than your own
    }
}
