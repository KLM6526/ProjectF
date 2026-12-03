using System;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Camera-relative movement, stamina-based dash with i-frames, and skill-driven movement
/// (lunges, launches, hover). Client-authoritative: only the owner simulates; NetworkTransform replicates.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : NetworkBehaviour
{
    [SerializeField] PlayerTuning tuning;
    [Tooltip("Dash goes backward when there is no move input (hawk's back leap).")]
    [SerializeField] bool dashBackwardWhenIdle;

    public PlayerTuning Tuning => tuning;
    public float Stamina { get; private set; }
    public float MaxStamina => tuning.maxStamina + MaxStaminaBonus;
    // Hits are judged on the victim's client (see design doc 4-B), so this stays local.
    public bool IsInvulnerable => Time.time < _iFrameEnd;
    /// <summary>True during a dash or a skill lunge: movement is owned by it.</summary>
    public bool IsDashing => Time.time < _moveStart + _moveDuration;
    public bool IsHovering => Time.time < _hoverUntil;
    /// <summary>Set by PlayerCombat/kits while an action owns the character. Dash still works.</summary>
    public bool Locked { get; set; }
    /// <summary>Downed players crawl and cannot dash (set by PlayerHealth).</summary>
    public bool Crawling { get; set; }
    /// <summary>Camera-relative move input, flattened. Zero when idle.</summary>
    public Vector3 WishDir { get; private set; }
    public Transform Cam { get; private set; }
    public event Action Dashed;

    // Augment modifiers (owner-local; movement is client-authoritative).
    public float MoveSpeedMult { get; set; } = 1f;
    public float MaxStaminaBonus { get; set; }
    public float StaminaRegenMult { get; set; } = 1f;

    CharacterController _cc;
    CharacterKit _kit;
    PlayerBuffs _buffs;
    InputAction _move, _dash, _rankUp;
    Vector3 _moveDir;
    float _moveStart = float.NegativeInfinity, _moveDuration, _moveSpeed;
    bool _moveCurved;
    float _iFrameEnd, _regenAt, _verticalVel, _hoverUntil;
    Vector3 _rideOrigin, _rideLanding;
    float _rideElapsed, _rideDuration, _rideRise;
    public bool RidingWind { get; private set; }

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _kit = GetComponent<CharacterKit>();
        _buffs = GetComponent<PlayerBuffs>();
        Stamina = tuning.maxStamina;
    }

    public override void OnStartClient()
    {
        // Remote copies are driven by NetworkTransform; an enabled CharacterController would fight it.
        _cc.enabled = IsOwner;
        if (!IsOwner) return;

        Cam = Camera.main.transform;
        _move = InputSystem.actions.FindAction("Player/Move");
        _dash = InputSystem.actions.FindAction("Player/Dash");
        _rankUp = InputSystem.actions.FindAction("Player/RankUp");
        ContextInput.Register("Dash", () => !Crawling);
        FindAnyObjectByType<CinemachineCamera>().Follow = transform;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        if (!IsOwner) return;
        var t = tuning;

        bool teamMenu = GuardianMatch.Instance && (GuardianMatch.Instance.SelectionOpen || ContextInput.Suspended);
        Vector2 input = teamMenu ? Vector2.zero : _move.ReadValue<Vector2>();
        Vector3 fwd = Vector3.ProjectOnPlane(Cam.forward, Vector3.up).normalized;
        Vector3 wishDir = fwd * input.y + Cam.right * input.x;
        WishDir = Vector3.ClampMagnitude(new Vector3(wishDir.x, 0f, wishDir.z), 1f);

        if (RidingWind)
        {
            if (GuardianMatch.Instance && GuardianMatch.Instance.Active && PlayerHealth.Local && PlayerHealth.Local.IsAlive)
            {
                _rideElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(_rideElapsed / _rideDuration);
                Vector3 next = Vector3.Lerp(_rideOrigin, _rideLanding, progress);
                next.y += 4f * _rideRise * progress * (1f - progress);
                _cc.Move(next - transform.position);
                if (progress >= 1f) { RidingWind = false; _verticalVel = -2; }
                return;
            }
            RidingWind = false;
        }

        // Dash can be triggered at any time, cancelling whatever the character is doing.
        // Ctrl + Space ranks a dash upgrade tree instead (PlayerSkills).
        if (!Crawling && !_rankUp.IsPressed() && ContextInput.Pressed(_dash) && Stamina >= t.dashCost)
        {
            Stamina -= t.dashCost;
            _regenAt = Time.time + t.regenDelay;
            Vector3 dir = WishDir.sqrMagnitude > 0.01f ? WishDir.normalized
                : dashBackwardWhenIdle ? -transform.forward : transform.forward;
            if (!(_kit && _kit.OverrideDash(dir)))
            {
                StartMove(dir, t.dashSpeed, t.dashDuration, curved: true);
                GrantIFrames(t.iFrameDuration);
                Dashed?.Invoke();
                // Streak lies flat behind the player, long axis along the dash.
                Fx.Play(FxEvent.Dash, transform.position - dir * 1.5f + Vector3.down * 0.9f, Quaternion.LookRotation(Vector3.down, dir),
                    sound: _kit is WolfKit ? FxEvent.WolfDash : _kit is FoxKit ? FxEvent.FoxDash : FxEvent.Dash);
            }
        }

        float speedMult = MoveSpeedMult * (_kit ? _kit.MoveSpeed : 1f) * (_buffs ? _buffs.MoveMult : 1f) * (Crawling ? 0.25f : 1f);
        Vector3 velocity, faceDir;
        if (IsDashing)
        {
            float k = _moveCurved ? t.dashCurve.Evaluate((Time.time - _moveStart) / _moveDuration) : 1f;
            velocity = _moveDir * (_moveSpeed * k);
            // A backward dash keeps facing forward (you keep your aim on the target).
            faceDir = Vector3.Dot(_moveDir, transform.forward) < -0.5f ? Vector3.zero : _moveDir;
        }
        else
        {
            velocity = Locked ? Vector3.zero : WishDir * (t.moveSpeed * speedMult);
            faceDir = Locked ? Vector3.zero : WishDir;
        }
        if (faceDir.sqrMagnitude > 0.01f && !(_kit && _kit.HoldsFacing))
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDir), t.turnSpeed * Time.deltaTime);

        if (IsHovering) _verticalVel = Mathf.Max(0f, _verticalVel - 20f * Time.deltaTime);
        else if (_cc.isGrounded && _verticalVel <= 0f) _verticalVel = -2f;
        else _verticalVel += t.gravity * Time.deltaTime;
        velocity.y = _verticalVel;
        _cc.Move(velocity * Time.deltaTime);

        // Both arenas have their lowest walkable deck at y=0.
        if (transform.position.y < -6f && GuardianMatch.Instance && GuardianMatch.Instance.Active)
        {
            _moveDuration = 0f;
            Teleport(GuardianArenaMap.Base(0) + new Vector3(0f, 1f, 6f));
        }
        if (Time.time >= _regenAt)
            Stamina = Mathf.Min(MaxStamina, Stamina + t.staminaRegen * StaminaRegenMult * Time.deltaTime);

    }

    void StartMove(Vector3 dir, float speed, float duration, bool curved)
    {
        _moveDir = dir;
        _moveSpeed = speed;
        _moveStart = Time.time;
        _moveDuration = duration;
        _moveCurved = curved;
    }

    /// <summary>Skill movement: travel <paramref name="distance"/> along dir over duration, optionally invulnerable.</summary>
    public void Lunge(Vector3 dir, float distance, float duration, bool invulnerable)
    {
        StartMove(dir.normalized, distance / duration, duration, curved: false);
        if (invulnerable) GrantIFrames(duration);
    }

    /// <summary>Upward launch, then hold altitude for hoverTime (hawk's rise).</summary>
    public void Launch(float upSpeed, float hoverTime)
    {
        _verticalVel = upSpeed;
        _hoverUntil = Time.time + hoverTime;
    }

    public void EndHover() => _hoverUntil = 0f;

    public bool BeginWindRide(Vector3 landing)
    {
        if (!IsOwner || RidingWind || Crawling || !_cc.enabled) return false;
        _rideOrigin = transform.position;
        _rideLanding = landing + Vector3.up * (_cc.height * .5f - _cc.center.y + _cc.skinWidth);
        float distance = Vector3.Distance(_rideOrigin,_rideLanding);
        _rideDuration = Mathf.Clamp(distance / 23f, 1.25f, 3.1f);
        _rideRise = Mathf.Max(6.5f,distance*.19f);
        _rideElapsed = 0;
        _moveDuration = 0;
        _hoverUntil = 0;
        RidingWind = true;
        return true;
    }

    public void GrantIFrames(float seconds) => _iFrameEnd = Mathf.Max(_iFrameEnd, Time.time + seconds);

    public void RefundStamina(float amount) => Stamina = Mathf.Min(MaxStamina, Stamina + amount);

    /// <summary>Server: give this player stamina (ally skills); stamina lives on the owner.</summary>
    [FishNet.Object.TargetRpc]
    public void TargetRefundStamina(FishNet.Connection.NetworkConnection conn, float amount) => RefundStamina(amount);

    /// <summary>Owner: pay stamina for a skill action (guard blocks). False if there isn't enough.</summary>
    public bool SpendStamina(float amount)
    {
        if (Stamina < amount) return false;
        Stamina -= amount;
        _regenAt = Time.time + tuning.regenDelay;
        return true;
    }

    // Resolve the entire blink in the casting frame. Small controller sweeps follow
    // ramps, stop against walls and keep the last supported spot at a platform edge.
    public void BlinkOnFooting(Vector3 direction,float distance)
    {
        direction=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
        if (!_cc.enabled || RidingWind || distance<=0 || direction.sqrMagnitude<.5f) return;
        Vector3 start=transform.position;
        int steps=Mathf.CeilToInt(distance/Mathf.Max(.15f,_cc.radius*.7f));
        float stride=distance/steps;
        float reach=_cc.stepOffset+_cc.skinWidth+.1f;
        var hits=new RaycastHit[16];
        for (int i=0;i<steps;i++)
        {
            var foot=_cc.bounds.center-Vector3.up*_cc.bounds.extents.y;
            var next=foot+direction*stride;
            int count=Physics.RaycastNonAlloc(next+Vector3.up*reach,Vector3.down,hits,2f*reach,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float ground=float.NegativeInfinity;
            for (int j=0;j<count;j++)
            {
                var hit=hits[j];
                if (hit.normal.y<Mathf.Cos(_cc.slopeLimit*Mathf.Deg2Rad) ||
                    hit.collider.GetComponentInParent<Damageable>()) continue;
                ground=Mathf.Max(ground,hit.point.y);
            }
            if (float.IsNegativeInfinity(ground)) break;
            Vector3 before=transform.position;
            _cc.Move(direction*stride+Vector3.up*(ground+_cc.skinWidth-foot.y));
            if (Vector3.Dot(transform.position-before,direction)<stride*.9f) break;
        }
        _verticalVel=0;
        _hoverUntil=0;
        if (IsOwner) CinemachineCore.OnTargetObjectWarped(transform,transform.position-start);
    }

    public void Teleport(Vector3 position)
    {
        Vector3 displacement = position - transform.position;
        RidingWind = false;
        _verticalVel = 0;
        _hoverUntil = 0;
        _cc.enabled = false;
        transform.position = position;
        _cc.enabled = true;
        if (IsOwner) CinemachineCore.OnTargetObjectWarped(transform, displacement);
    }
}
