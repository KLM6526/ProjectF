using System;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Camera-relative movement, stamina-based dash with i-frames.
/// Client-authoritative: only the owner simulates; NetworkTransform replicates the result.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : NetworkBehaviour
{
    [SerializeField] PlayerTuning tuning;

    public PlayerTuning Tuning => tuning;
    public float Stamina { get; private set; }
    // Boss hits are judged on the victim's client (see design doc 4-B), so this stays local.
    public bool IsInvulnerable => Time.time < _iFrameEnd;
    public bool IsDashing => Time.time < _dashStart + tuning.dashDuration;
    /// <summary>Set by PlayerCombat while an attack owns the character. Dash still works.</summary>
    public bool Locked { get; set; }
    /// <summary>Camera-relative move input, flattened. Zero when idle.</summary>
    public Vector3 WishDir { get; private set; }
    public Transform Cam { get; private set; }
    public event Action Dashed;

    CharacterController _cc;
    InputAction _move, _dash;
    Vector3 _dashDir;
    float _dashStart = float.NegativeInfinity, _iFrameEnd, _regenAt, _verticalVel;

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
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
        FindAnyObjectByType<CinemachineCamera>().Follow = transform;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        if (!IsOwner) return;
        var t = tuning;

        Vector2 input = _move.ReadValue<Vector2>();
        Vector3 fwd = Vector3.ProjectOnPlane(Cam.forward, Vector3.up).normalized;
        Vector3 wishDir = fwd * input.y + Cam.right * input.x;
        WishDir = Vector3.ClampMagnitude(new Vector3(wishDir.x, 0f, wishDir.z), 1f);

        // Dash can be triggered at any time, cancelling whatever the character is doing.
        if (_dash.WasPressedThisFrame() && Stamina >= t.dashCost)
        {
            Stamina -= t.dashCost;
            _regenAt = Time.time + t.regenDelay;
            _dashDir = WishDir.sqrMagnitude > 0.01f ? WishDir.normalized : transform.forward;
            _dashStart = Time.time;
            _iFrameEnd = Time.time + t.iFrameDuration;
            Dashed?.Invoke();
        }

        Vector3 velocity, faceDir;
        if (IsDashing)
        {
            float k = t.dashCurve.Evaluate((Time.time - _dashStart) / t.dashDuration);
            velocity = _dashDir * (t.dashSpeed * k);
            faceDir = _dashDir;
        }
        else
        {
            velocity = Locked ? Vector3.zero : WishDir * t.moveSpeed;
            faceDir = Locked ? Vector3.zero : WishDir;
        }
        if (faceDir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDir), t.turnSpeed * Time.deltaTime);

        _verticalVel = _cc.isGrounded ? -2f : _verticalVel + t.gravity * Time.deltaTime;
        velocity.y = _verticalVel;
        _cc.Move(velocity * Time.deltaTime);

        if (Time.time >= _regenAt)
            Stamina = Mathf.Min(t.maxStamina, Stamina + t.staminaRegen * Time.deltaTime);

        var kb = Keyboard.current; // null on machines/runs without a keyboard (gamepad-only, batch tests)
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
    }

    public void RefundStamina(float amount) => Stamina = Mathf.Min(tuning.maxStamina, Stamina + amount);

    public void Teleport(Vector3 position)
    {
        _cc.enabled = false;
        transform.position = position;
        _cc.enabled = true;
    }

    // ponytail: IMGUI debug readout, replace with real HUD when UI work starts.
    void OnGUI()
    {
        if (!IsOwner) return;
        GUI.Label(new Rect(10, Screen.height - 60, 300, 20), $"Stamina {Stamina:0}/{tuning.maxStamina:0}");
        if (IsInvulnerable) GUI.Label(new Rect(10, Screen.height - 40, 300, 20), "I-FRAME");
    }
}
