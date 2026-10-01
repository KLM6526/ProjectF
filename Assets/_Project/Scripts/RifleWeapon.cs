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
    PlayerHealth _rayAlly; // teammate that stopped the last Raycast, if any
    InputAction _fire, _aim, _reload, _rankUp;
    CinemachineCamera _cam;
    float _nextShot, _reloadDone, _lastServerShot;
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
    public bool Reloading => Time.time < _reloadDone;
    public bool Aiming => _aim != null && ContextInput.Held(_aim) && Profile.zoomFov > 0f && !Reloading;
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

        // Zoom eases in/out.
        float fov = Aiming ? p.zoomFov : baseFov;
        _cam.Lens.FieldOfView = Mathf.Lerp(_cam.Lens.FieldOfView, fov, 1f - Mathf.Exp(-15f * Time.deltaTime));

        Sounds();
        if (_health && !_health.IsAlive) return;
        if (Reloading) return;
        if (p.magazine > 0 && _ammo > MagazineSize) _ammo = MagazineSize; // route changed to smaller mag
        if (p.magazine > 0 && (ContextInput.Pressed(_reload) && _ammo < MagazineSize || _ammo <= 0 && ContextInput.Pressed(_fire)))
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

        bool trigger = !_rankUp.IsPressed() && (p.automatic ? ContextInput.Held(_fire) : ContextInput.Pressed(_fire));
        if (!trigger || Time.time < _nextShot || _motor.IsDashing) return;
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
        float t = Profile.reloadTime;
        _reloadDone = Time.time + t;
        _ammo = MagazineSize;
        Hud.Banner("RELOAD");
        Fx.Play(FxEvent.ReloadOut, transform.position);
        _reloadInAt = Time.time + t * 0.45f;
        _reloadChargeAt = Time.time + t - 0.45f;
    }

    /// <summary>Owner-side weapon foley: shot tail when firing stops, reload steps, zoom and weapon swap.</summary>
    void Sounds()
    {
        if (_tailAt > 0f && Time.time >= _tailAt) { _tailAt = 0f; Fx.Play(FxEvent.ShotTail, transform.position); }
        if (_reloadInAt > 0f && Time.time >= _reloadInAt) { _reloadInAt = 0f; Fx.Play(FxEvent.ReloadIn, transform.position); }
        if (_reloadChargeAt > 0f && Time.time >= _reloadChargeAt) { _reloadChargeAt = 0f; Fx.Play(FxEvent.ReloadCharge, transform.position); }
        if (Aiming && !_wasAiming) Fx.Play(FxEvent.Aim, transform.position);
        _wasAiming = Aiming;
        if (ProfileIndex != _lastProfile)
        {
            _lastProfile = ProfileIndex;
            Fx.Play(FxEvent.Equip, transform.position);
        }
    }

    /// <summary>Marksman rounds crack louder than the auto/burst rifle.</summary>
    static FxEvent ShotSound(byte profile) => profile == 1 ? FxEvent.ShotHeavy : FxEvent.Shot;

    void FireOne(FireProfile p)
    {
        if (p.magazine > 0) _ammo--;
        LastShotTime = Time.time;
        // Face where we shoot.
        Vector3 flat = Vector3.ProjectOnPlane(_motor.Cam.forward, Vector3.up);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);

        Vector3 dir = Spread(_motor.Cam.forward, Aiming ? p.aimSpread : p.hipSpread);
        var (box, point) = Raycast(_motor.Cam.position, dir, maxRange);
        Vector3 muzzle = transform.position + Vector3.up * 1.4f + transform.forward * 0.6f;
        Tracer.Draw(muzzle, point);
        Fx.Play(ShotSound(ProfileIndex), muzzle);
        // Tail rings out once the trigger stops (semi-auto: right away).
        _tailAt = Time.time + (p.automatic ? p.interval + 0.05f : 0f);
        if (box)
        {
            box.Flash(0.04f, 0.03f);
            Fx.Play(FxEvent.HitLight, point);
        }
        var ally = _kit && _kit.RifleHitsAllies ? _rayAlly : null;
        if (ally) Fx.Play(FxEvent.LevelUp, point);
        // Every shot goes to the server so other players see the tracer; hits carry the target.
        CmdShot(muzzle, point, box ? box.Owner.NetworkObject : null, box ? box.Index : -1, ProfileIndex,
            ally ? ally.NetworkObject : null, Aiming);
    }

    static Vector3 Spread(Vector3 dir, float degrees) =>
        Quaternion.AngleAxis(UnityEngine.Random.Range(-degrees, degrees), Vector3.up) *
        Quaternion.AngleAxis(UnityEngine.Random.Range(-degrees, degrees), Vector3.Cross(dir, Vector3.up).normalized) * dir;

    /// <summary>Nearest hurtbox along the ray (skipping our own collider), and the end point for the tracer.</summary>
    public (Hurtbox box, Vector3 point) Raycast(Vector3 origin, Vector3 dir, float range)
    {
        _rayAlly = null;
        var hits = Physics.RaycastAll(origin, dir, range);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.TryGetComponent<Hurtbox>(out var box) && box.Hittable) return (box, h.point);
            if (!h.collider.isTrigger)
            {
                _rayAlly = h.collider.GetComponent<PlayerHealth>(); // a teammate's body, or null for walls
                return (null, h.point); // wall, floor, pillar, teammate
            }
        }
        return (null, origin + dir * range);
    }

    [ServerRpc]
    void CmdShot(Vector3 from, Vector3 to, NetworkObject targetObject, int boxIndex, byte profile,
        NetworkObject allyObject, bool aimed)
    {
        RpcTracer(from, to, profile);
        if (profile != ProfileIndex) return; // route not unlocked
        var p = Get(profile);
        // Burst rounds come faster than the burst interval; allow the burst gap.
        float minGap = (p.burst > 1 ? p.burstGap : p.interval) * ServerRateSlack;
        if (Time.time - _lastServerShot < minGap) return;
        _lastServerShot = Time.time;
        if (_kit && Vector3.Distance(to, transform.position) <= maxRange + 5f)
            _kit.ServerOnRifleShot(to, allyObject ? allyObject.GetComponent<PlayerHealth>() : null, profile, aimed);
        if (targetObject == null || !targetObject.TryGetComponent<Damageable>(out var target)) return;
        if (!target.TryGetHurtbox(boxIndex, out var box) || box.IsBroken) return;
        if (Vector3.Distance(box.Collider.ClosestPoint(transform.position), transform.position) > maxRange + 5f) return;

        float damage = p.damage * (_skills ? _skills.DamageScale(SkillSlot.Attack) : 1f) * ServerAirBonus *
                       (_kit ? _kit.ServerRifleDamage(profile, aimed) : 1f);
        if (box.damageMultiplier > 1f) damage *= p.weakPointBonus;
        DamageRules.PlayerHit(gameObject, target, boxIndex, damage);
    }

    [ObserversRpc(ExcludeOwner = true)]
    void RpcTracer(Vector3 from, Vector3 to, byte profile)
    {
        Tracer.Draw(from, to);
        Fx.Play(ShotSound(profile), from, volume: 0.4f); // teammates' fire, quieter than your own
    }
}
