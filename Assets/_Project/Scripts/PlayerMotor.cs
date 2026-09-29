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
    [Header("Move")]
    [SerializeField] float moveSpeed = 6f;
    [SerializeField] float turnSpeed = 15f;
    [SerializeField] float gravity = -25f;

    [Header("Dash")]
    [SerializeField] float dashSpeed = 18f;
    [SerializeField] float dashDuration = 0.2f;
    [SerializeField] float iFrameDuration = 0.15f;
    [SerializeField] float dashCost = 25f;

    [Header("Stamina")]
    [SerializeField] float maxStamina = 100f;
    [SerializeField] float staminaRegen = 30f;
    [SerializeField] float regenDelay = 0.5f;

    public float Stamina { get; private set; }
    public float MaxStamina => maxStamina;
    // Boss hits are judged on the victim's client (see design doc 4-B), so this stays local.
    public bool IsInvulnerable => Time.time < _iFrameEnd;
    public bool IsDashing => Time.time < _dashEnd;

    CharacterController _cc;
    Transform _cam;
    InputAction _move, _dash;
    Vector3 _dashDir;
    float _dashEnd, _iFrameEnd, _regenAt, _verticalVel;

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        Stamina = maxStamina;
    }

    public override void OnStartClient()
    {
        // Remote copies are driven by NetworkTransform; an enabled CharacterController would fight it.
        _cc.enabled = IsOwner;
        if (!IsOwner) return;

        _cam = Camera.main.transform;
        _move = InputSystem.actions.FindAction("Player/Move");
        _dash = InputSystem.actions.FindAction("Player/Sprint");
        FindAnyObjectByType<CinemachineCamera>().Follow = transform;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        if (!IsOwner) return;

        Vector2 input = _move.ReadValue<Vector2>();
        Vector3 fwd = Vector3.ProjectOnPlane(_cam.forward, Vector3.up).normalized;
        Vector3 wishDir = fwd * input.y + _cam.right * input.x;
        wishDir = Vector3.ClampMagnitude(new Vector3(wishDir.x, 0f, wishDir.z), 1f);

        // Dash can be triggered at any time, cancelling whatever the character is doing.
        if (_dash.WasPressedThisFrame() && Stamina >= dashCost)
        {
            Stamina -= dashCost;
            _regenAt = Time.time + regenDelay;
            _dashDir = wishDir.sqrMagnitude > 0.01f ? wishDir.normalized : transform.forward;
            _dashEnd = Time.time + dashDuration;
            _iFrameEnd = Time.time + iFrameDuration;
        }

        Vector3 velocity = IsDashing ? _dashDir * dashSpeed : wishDir * moveSpeed;
        Vector3 faceDir = IsDashing ? _dashDir : wishDir;
        if (faceDir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDir), turnSpeed * Time.deltaTime);

        _verticalVel = _cc.isGrounded ? -2f : _verticalVel + gravity * Time.deltaTime;
        velocity.y = _verticalVel;
        _cc.Move(velocity * Time.deltaTime);

        if (Time.time >= _regenAt)
            Stamina = Mathf.Min(maxStamina, Stamina + staminaRegen * Time.deltaTime);

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
            Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
    }

    // ponytail: IMGUI debug readout, replace with real HUD when UI work starts.
    void OnGUI()
    {
        if (!IsOwner) return;
        GUI.Label(new Rect(10, Screen.height - 60, 300, 20), $"Stamina {Stamina:0}/{maxStamina:0}");
        if (IsInvulnerable) GUI.Label(new Rect(10, Screen.height - 40, 300, 20), "I-FRAME");
    }
}
