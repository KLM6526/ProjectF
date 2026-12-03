using System.Linq;
using UnityEngine;
using UnityEngine.AI;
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
    public bool RaidFocus { get; set; }

    Gamepad _pad;
    InputSettings.BackgroundBehavior _previousBackgroundBehavior;
    float _nextThink, _nextDash, _runStart = -1f;
    Vector2 _stick, _lookStick;
    GamepadButton? _pulse;          // pressed for exactly one frame so WasPressedThisFrame fires once
    GamepadButton? _hold;
    bool _rt, _zoom, _releaseFrame;
    bool _enteredAltar, _loggedShot, _loggedHit;
    int _downs;
    RunPhase _lastPhase;
    LifeState _lastState;

    void Start()
    {
        _previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        _pad = InputSystem.AddDevice<Gamepad>("QaBotPad");
        Active = true;
    }

    void OnDestroy()
    {
        if (_pad == null) return;
        if (_pad.added) InputSystem.RemoveDevice(_pad);
        InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;
        Active = false;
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
        _lookStick = Vector2.zero;
        _zoom = false;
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

        if (motor.RidingWind) return;
        bool raid = RaidFocus && GuardianMatch.Instance && GuardianMatch.Instance.Active && TempestWarden.Instance;
        if (raid) ObserveRaid(me);
        if (Dodge(me, motor)) return;
        if (skills.PendingRoute != null) { _pulse = Random.value < 0.5f ? GamepadButton.DpadLeft : GamepadButton.DpadRight; return; }
        if (aug && aug.CurrentOffer != null) { _pulse = (GamepadButton)((int)GamepadButton.DpadLeft); return; }
        if (skills.PointsAvailable > 0 && RankOrder.FirstOrDefault(skills.CanRankUp) is var slot && skills.CanRankUp(slot))
        {
            _hold = GamepadButton.Select;
            _pulse = Button(slot);
            return;
        }

        bool arena = GuardianMatch.Instance && GuardianMatch.Instance.Active;
        if (raid && TempestWarden.Instance.State != TempestState.Defeated)
        {
            ApproachWarden(me, motor, skills, TempestWarden.Instance);
            return;
        }
        var target = Target(me.transform.position, out float dist);
        if (!arena && !target) return;
        Vector3 destination;
        if (arena)
        {
            var match=GuardianMatch.Instance;
            if(RaidFocus && match.NextRally==GuardianRally.Raid && match.Rally!=GuardianRally.Raid && match.CanIssueRally)
                _pulse=GamepadButton.LeftStick;
            if (match.Rules.AttackingTeam==0 && match.Guardians[1]) destination=match.Guardians[1].transform.position;
            else if (TempestWarden.Instance && TempestWarden.Instance.CanBeHit &&
                     Vector3.Distance(me.transform.position,GuardianArenaMap.WardenAltar)<28)
                destination=TempestWarden.Instance.PriorityPart(me.transform.position).transform.position;
            else if (target && dist<13) destination=target.position;
            else destination=match.Points[2];
            Vector3 waypoint=destination;
            if (NavMesh.SamplePosition(me.transform.position,out var from,3f,NavMesh.AllAreas) &&
                NavMesh.SamplePosition(destination,out var to,5f,NavMesh.AllAreas) &&
                NavMesh.CalculatePath(from.position,to.position,NavMesh.AllAreas,_route) &&
                _route.status==NavMeshPathStatus.PathComplete)
            {
                var corners=_route.corners;
                for(int i=1;i<corners.Length;i++)
                    if ((corners[i]-from.position).sqrMagnitude>.25f) {waypoint=corners[i];break;}
            }
            _stick=StickToward(motor,waypoint-me.transform.position);
        }
        else { destination=target.position; _stick=StickToward(motor,destination-me.transform.position); }
        if (dist < 3f) _rt = true;
        if (dist < 5f)
            foreach (var s in new[] { SkillSlot.Q, SkillSlot.E, SkillSlot.C, SkillSlot.Ult })
                if (skills.Rank(s) > 0 && skills.CooldownLeft(s) <= 0f) { _pulse = Button(s); break; }
        if (!RaidFocus && dist < 3f && Time.time >= _nextDash && Random.value < 0.15f)
        {
            _nextDash = Time.time + 3f;
            _stick = new Vector2(_stick.y, -_stick.x); // sidestep
            _pulse = GamepadButton.East;
        }
    }

    readonly NavMeshPath _route = new();
    float _evadeUntil;
    Vector3 _evadePoint;

    void ObserveRaid(PlayerHealth me)
    {
        var boss = TempestWarden.Instance;
        float distance = Vector3.Distance(me.transform.position, GuardianArenaMap.WardenAltar);
        if (!_enteredAltar && distance < 25f)
        {
            _enteredAltar = true;
            Debug.Log($"[RAID BOT] reached altar distance={distance:F1} position={me.transform.position}");
        }
        if (_enteredAltar && !_loggedHit && boss.IsProvokedBy(me.transform))
        {
            _loggedHit = true;
            Debug.Log($"[RAID BOT] warden registered local hit state={boss.State} distance={distance:F1}");
        }
    }

    void ApproachWarden(PlayerHealth me, PlayerMotor motor, PlayerSkills skills, TempestWarden boss)
    {
        var match = GuardianMatch.Instance;
        if (match.NextRally == GuardianRally.Raid && match.Rally != GuardianRally.Raid && match.CanIssueRally)
            _pulse = GamepadButton.LeftStick;

        Vector3 pos = me.transform.position, altar = GuardianArenaMap.WardenAltar;
        var part = boss.PriorityPart(pos);
        bool ranged = me.TryGetComponent<RifleWeapon>(out var weapon);
        // Pass the toe of the east objective ramp on the flat service lane.
        // The first lift lands at (37, -44), level with the ramp's solid side wall.
        Vector3 goal = pos.x < 65 && Mathf.Abs(pos.z) > 27 ?
            new Vector3(68, 0, Mathf.Sign(pos.z) * 51) : altar + new Vector3(-9, 0, -17);
        if (part && Vector2.Distance(new Vector2(pos.x,pos.z),new Vector2(altar.x,altar.z)) < 27)
        {
            Vector3 center = part.Collider.bounds.center;
            float range = Vector3.Distance(pos,part.Collider.ClosestPoint(pos));
            if (ranged)
            {
                var local = motor.Cam.InverseTransformDirection((center - motor.Cam.position).normalized);
                float yaw = Mathf.Atan2(local.x,local.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude) * Mathf.Rad2Deg;
                _lookStick = new Vector2(AimStick(yaw),AimStick(pitch));
                _zoom = weapon.Profile.zoomFov > 0 && Mathf.Abs(yaw) < 27;
                var sight = weapon.Raycast(motor.Cam.position,motor.Cam.forward,70f).box;
                bool onBoss = sight && sight.Owner == boss;
                _rt = onBoss || Mathf.Abs(yaw) < 4 && Mathf.Abs(pitch) < 4;
                if (!_loggedShot && onBoss && weapon.LastShotTime > Time.time-.65f)
                {
                    _loggedShot = true;
                    Debug.Log($"[RAID BOT] fired at {sight.name} range={range:F1} position={pos}");
                }
                if (_enteredAltar && range < 25 && (sight == part || Mathf.Abs(yaw) > 4)) return;
                // After the near coil breaks, walk around to the exposed side of the far one.
                Vector3 flank = Vector3.ProjectOnPlane(center-altar,Vector3.up);
                if (part is TempestCoil && flank.sqrMagnitude > 1)
                    goal = altar + flank.normalized * 18f;
            }
            else
            {
                goal = new Vector3(center.x,altar.y,center.z);
                _rt = range < 4f;
                if (range < 5f && _pulse == null)
                    foreach (var slot in RankOrder)
                        if (slot != SkillSlot.Attack && skills.Ready(slot)) { _pulse = Button(slot); break; }
            }
        }
        if ((new Vector2(goal.x-pos.x,goal.z-pos.z)).sqrMagnitude < 1) return;
        if (!NavMesh.SamplePosition(pos,out var start,4,NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(goal,out var end,4,NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(start.position,end.position,NavMesh.AllAreas,_route)) return;
        var corners = _route.corners;
        for (int i=corners.Length-1;i>0;i--)
        {
            if (i>1 && NavMesh.Raycast(start.position,corners[i],out _,NavMesh.AllAreas)) continue;
            _stick = StickToward(motor,corners[i]-pos);
            break;
        }
    }

    static float AimStick(float error) => Mathf.Abs(error)<.25f ? 0 :
        Mathf.Sign(error)*Mathf.Lerp(.16f,1f,Mathf.Clamp01(Mathf.Abs(error)/36f));

    static object Field(object o, string name) =>
        o?.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(o);

    /// <summary>Step or dash out of a ground warning about to land, or sidestep an incoming shot.</summary>
    bool Dodge(PlayerHealth me, PlayerMotor motor)
    {
        Vector3 pos = me.transform.position;
        var warden=TempestWarden.Instance;
        if(warden && warden.TryEvade(pos,out var safe))
        {
            _evadePoint=safe;
            _evadeUntil=warden.ImpactAt+.06f;
        }
        if(Time.time<_evadeUntil)
        {
            Vector3 away=Vector3.ProjectOnPlane(_evadePoint-pos,Vector3.up);
            if(away.sqrMagnitude>.25f) _stick=StickToward(motor,away);
            if(away.magnitude>3f && _evadeUntil-Time.time<.55f && !motor.IsDashing &&
                motor.Stamina>=motor.Tuning.dashCost) _pulse=GamepadButton.East;
            return true;
        }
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
        var state = new GamepadState { leftStick = _stick, rightStick = _lookStick,
            leftTrigger = _zoom ? 1f : 0f, rightTrigger = _rt && _releaseFrame ? 1f : 0f };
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
            if (run.Phase == RunPhase.TeamBattle) _enteredAltar = _loggedShot = _loggedHit = false;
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
