using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Owner-only lock-on to boss parts. While locked, the orbit yaw is driven so the camera sits behind
/// the player facing the target, and aim goes to a target group so both stay framed.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public class LockOn : NetworkBehaviour
{
    [SerializeField] float maxDistance = 40f;
    [Tooltip("Degrees per second the camera swings to stay behind the player.")]
    [SerializeField] float cameraTurnSpeed = 360f;

    public BossPart Target { get; private set; }

    InputAction _toggle, _switch;
    CinemachineCamera _cam;
    CinemachineOrbitalFollow _orbit;
    CinemachineInputAxisController _look;
    CinemachineTargetGroup _group;
    bool _switchArmed = true;

    public override void OnStartClient()
    {
        if (!IsOwner) return;
        _toggle = InputSystem.actions.FindAction("Player/LockOn");
        _switch = InputSystem.actions.FindAction("Player/LockSwitch");
        _cam = FindAnyObjectByType<CinemachineCamera>();
        _orbit = _cam.GetComponent<CinemachineOrbitalFollow>();
        _look = _cam.GetComponent<CinemachineInputAxisController>();
        _group = new GameObject("LockOnGroup").AddComponent<CinemachineTargetGroup>();
    }

    public override void OnStopClient()
    {
        if (!IsOwner) return;
        SetTarget(null);
        if (_group) Destroy(_group.gameObject);
        _group = null;
    }

    void Update()
    {
        if (!IsOwner) return;

        if (_toggle.WasPressedThisFrame())
            SetTarget(Target ? null : PickCenter());
        if (Target == null) return;

        // Part broke, boss despawned or ran out of range: hop to the next part, or release.
        if (!IsValid(Target))
        {
            SetTarget(PickCenter());
            if (Target == null) return;
        }

        // Flick-to-switch: one switch per scroll notch / stick flick.
        float s = _switch.ReadValue<float>();
        if (Mathf.Abs(s) < 0.3f) _switchArmed = true;
        else if (_switchArmed)
        {
            _switchArmed = false;
            SetTarget(PickNext(s > 0f ? 1 : -1));
        }

        Vector3 d = Target.transform.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f)
        {
            // Orbit yaw 0 puts the camera on -Z of the player, so yaw = heading to target keeps it behind.
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            _orbit.HorizontalAxis.Value = Mathf.MoveTowardsAngle(_orbit.HorizontalAxis.Value, yaw, cameraTurnSpeed * Time.deltaTime);
        }
    }

    void SetTarget(BossPart part)
    {
        // Null checks: on scene teardown the camera, group or target may already be destroyed.
        if (Target && _group) _group.RemoveMember(Target.transform);
        Target = part;
        if (part && _group && _cam)
        {
            if (_group.FindMember(transform) < 0) _group.AddMember(transform, 1f, 1f);
            _group.AddMember(part.transform, 1f, 1f);
            _cam.LookAt = _group.transform;
            _look.enabled = false;
        }
        else
        {
            Target = null;
            if (_cam) _cam.Target.CustomLookAtTarget = false; // back to aiming at the Follow target
            if (_look) _look.enabled = true;
        }
    }

    bool IsValid(BossPart p) =>
        p && p.isActiveAndEnabled && !p.IsBroken &&
        (p.transform.position - transform.position).sqrMagnitude <= maxDistance * maxDistance;

    List<BossPart> Candidates() =>
        FindObjectsByType<BossPart>().Where(IsValid).ToList();

    /// <summary>Part closest to the screen centre.</summary>
    BossPart PickCenter()
    {
        var cam = Camera.main.transform;
        return Candidates()
            .OrderBy(p => Vector3.Angle(cam.forward, p.transform.position - cam.position))
            .FirstOrDefault();
    }

    /// <summary>Next part left (-1) or right (+1) of the current one on screen, wrapping.</summary>
    BossPart PickNext(int dir)
    {
        var cam = Camera.main;
        var list = Candidates().OrderBy(p => cam.WorldToViewportPoint(p.transform.position).x).ToList();
        if (list.Count == 0) return null;
        int i = Target ? list.IndexOf(Target) : -1;
        return list[((i + dir) % list.Count + list.Count) % list.Count];
    }

    // ponytail: IMGUI marker, replace with UI_LockOn sprite when UI art lands.
    void OnGUI()
    {
        if (!IsOwner || Target == null) return;
        Vector3 p = Camera.main.WorldToScreenPoint(Target.transform.position);
        if (p.z > 0f) GUI.Box(new Rect(p.x - 10f, Screen.height - p.y - 10f, 20f, 20f), GUIContent.none);
    }
}
