using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Headless QA player (enabled by CommandLineBoot's -bot). Plays the local character through a virtual
/// gamepad exactly like a person would (stick, RT, B, LB/RB/Y/X, Select+button, d-pad), so it exercises
/// the real input path. Logs "[BOT]" milestones for balance review. Not used in normal play.
/// </summary>
public class QaBot : MonoBehaviour
{
    static readonly SkillSlot[] RankOrder = { SkillSlot.Q, SkillSlot.E, SkillSlot.Attack, SkillSlot.C, SkillSlot.Ult };

    public static bool Active { get; private set; }

    Gamepad _pad;
    float _nextThink, _nextDash, _runStart = -1f;
    Vector2 _stick;
    GamepadButton? _pulse;          // pressed for exactly one frame so WasPressedThisFrame fires once
    GamepadButton? _hold;
    bool _rt, _releaseFrame;
    int _downs;
    RunPhase _lastPhase;
    LifeState _lastState;

    void Start()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        _pad = InputSystem.AddDevice<Gamepad>("QaBotPad");
        Active = true;
    }

    float _nextDebug;
    int _attackPresses;

    void Update()
    {
        var me = PlayerHealth.Local;
        var run = RunManager.Instance;
        if (!me || !run) return;
        Track(me, run);
        if (InputSystem.actions.FindAction("Player/Attack").WasPressedThisFrame()) _attackPresses++;
        if (Time.time >= _nextDebug && run.Phase == RunPhase.Waves)
        {
            _nextDebug = Time.time + 2f;
            var target = Target(me.transform.position, out float dist);
            Debug.Log($"[BOTDBG] pos={me.transform.position} stick={_stick} move={InputSystem.actions.FindAction("Player/Move").ReadValue<Vector2>()} " +
                      $"dist={dist:0.0} presses={_attackPresses} hp={me.Hp:0} targetHp={(target && target.GetComponentInParent<Mob>() is Mob m ? m.Hp : -1):0} " +
                      $"fwdDot={(target ? Vector3.Dot(me.transform.forward, (target.position - me.transform.position).normalized) : 0):0.00} locked={me.GetComponent<PlayerMotor>().Locked} " +
                      $"combat={Field(me.GetComponent<PlayerCombat>(), "_step")}/{Field(me.GetComponent<PlayerCombat>(), "_pendingStart")} owns={ContextInput.Owns(InputSystem.actions.FindAction("Player/Attack"))} dashing={me.GetComponent<PlayerMotor>().IsDashing}");
        }

        if (Time.time >= _nextThink)
        {
            _nextThink = Time.time + 0.12f;
            Think(me);
        }
        Send();
    }

    void Think(PlayerHealth me)
    {
        _stick = Vector2.zero;
        _rt = false;
        _hold = null;
        var skills = me.GetComponent<PlayerSkills>();
        var aug = me.GetComponent<PlayerAugments>();
        var motor = me.GetComponent<PlayerMotor>();

        // Revive: downed solo holds interact; otherwise go to a downed ally.
        var downed = PlayerHealth.All.FirstOrDefault(p => p != me && p.State == LifeState.Downed);
        if (me.State == LifeState.Downed) { _hold = GamepadButton.South; return; }
        if (!me.IsAlive) return;
        if (downed)
        {
            Vector3 to = downed.transform.position - me.transform.position;
            if (to.magnitude > 1.5f) _stick = StickToward(motor, to);
            else _hold = GamepadButton.South;
            return;
        }

        if (Dodge(me, motor)) return;
        if (skills.PendingRoute != null) { _pulse = Random.value < 0.5f ? GamepadButton.DpadLeft : GamepadButton.DpadRight; return; }
        if (aug && aug.CurrentOffer != null) { _pulse = (GamepadButton)((int)GamepadButton.DpadLeft); return; }
        if (skills.PointsAvailable > 0 && RankOrder.FirstOrDefault(skills.CanRankUp) is var slot && skills.CanRankUp(slot))
        {
            _hold = GamepadButton.Select;
            _pulse = Button(slot);
            return;
        }

        var target = Target(me.transform.position, out float dist);
        if (!target) return;
        Vector3 dir = target.position - me.transform.position;
        _stick = StickToward(motor, dir);
        if (dist < 3f) _rt = true;
        if (dist < 5f)
            foreach (var s in new[] { SkillSlot.Q, SkillSlot.E, SkillSlot.C, SkillSlot.Ult })
                if (skills.Rank(s) > 0 && skills.CooldownLeft(s) <= 0f) { _pulse = Button(s); break; }
        if (dist < 3f && Time.time >= _nextDash && Random.value < 0.15f)
        {
            _nextDash = Time.time + 3f;
            _stick = new Vector2(_stick.y, -_stick.x); // sidestep
            _pulse = GamepadButton.East;
        }
    }

    static object Field(object o, string name) =>
        o?.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(o);

    /// <summary>Step or dash out of a ground warning about to land, or sidestep an incoming shot.</summary>
    bool Dodge(PlayerHealth me, PlayerMotor motor)
    {
        Vector3 pos = me.transform.position;
        foreach (var (center, radius, inner, impactAt) in Telegraph.Active)
        {
            Vector3 d = pos - center;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > radius + 0.6f || dist < inner - 0.6f) continue;
            // Sweep ring: step in toward the boss. Circles: step out.
            Vector3 away = inner > 0f ? -d : (dist > 0.1f ? d : Random.onUnitSphere);
            _stick = StickToward(motor, away);
            if (impactAt - Time.time < 0.45f && motor.Stamina >= motor.Tuning.dashCost) _pulse = GamepadButton.East;
            return true;
        }
        foreach (var p in Projectile.Live)
        {
            if (!p) continue;
            Vector3 to = pos - p.transform.position;
            if (to.magnitude > 5f || Vector3.Dot(p.Velocity, to) <= 0f) continue;
            _stick = StickToward(motor, Vector3.Cross(Vector3.up, p.Velocity));
            if (motor.Stamina >= motor.Tuning.dashCost) _pulse = GamepadButton.East;
            return true;
        }
        return false;
    }

    static GamepadButton Button(SkillSlot s) => s switch
    {
        SkillSlot.Q => GamepadButton.LeftShoulder,
        SkillSlot.E => GamepadButton.RightShoulder,
        SkillSlot.C => GamepadButton.North,
        SkillSlot.Ult => GamepadButton.West,
        _ => GamepadButton.RightTrigger,
    };

    static Vector2 StickToward(PlayerMotor motor, Vector3 dir)
    {
        if (!motor.Cam) return Vector2.zero;
        Vector3 fwd = Vector3.ProjectOnPlane(motor.Cam.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(motor.Cam.right, Vector3.up).normalized;
        dir.y = 0f;
        dir.Normalize();
        return new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, fwd));
    }

    Transform Target(Vector3 from, out float dist)
    {
        Transform best = null;
        dist = float.MaxValue;
        foreach (var box in FindObjectsByType<Hurtbox>())
        {
            if (!box.Hittable) continue;
            float d = Vector3.Distance(box.Collider.ClosestPoint(from), from);
            if (d < dist) { dist = d; best = box.transform; }
        }
        return best;
    }

    void Send()
    {
        // Pulses alternate with a release frame so each one is a fresh press.
        _releaseFrame = !_releaseFrame;
        var state = new GamepadState { leftStick = _stick, rightTrigger = _rt && _releaseFrame ? 1f : 0f };
        if (_hold is GamepadButton h) state = state.WithButton(h);
        if (_pulse is GamepadButton p && _releaseFrame)
        {
            if (p == GamepadButton.RightTrigger) state.rightTrigger = 1f;
            else state = state.WithButton(p);
            _pulse = null;
        }
        InputSystem.QueueStateEvent(_pad, state);
    }

    void Track(PlayerHealth me, RunManager run)
    {
        if (run.Phase != _lastPhase)
        {
            if (run.Phase == RunPhase.Waves || _runStart < 0f && run.Phase == RunPhase.Prep) { _runStart = Time.time; _downs = 0; }
            if (_runStart >= 0f)
                Debug.Log($"[BOT] t={Time.time - _runStart:0}s phase={run.Phase} level={run.Level} hp={me.Hp:0}/{me.MaxHp:0} downs={_downs}");
            _lastPhase = run.Phase;
        }
        if (me.State != _lastState)
        {
            if (me.State == LifeState.Downed) _downs++;
            if (_runStart >= 0f) Debug.Log($"[BOT] t={Time.time - _runStart:0}s state={me.State} phase={run.Phase} level={run.Level}");
            _lastState = me.State;
        }
    }
}
