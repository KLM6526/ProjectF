using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

// One local host, four allied bots and five opposing bots. PvP networking is a later step.
public partial class GuardianMatch : NetworkBehaviour
{
    public static GuardianMatch Instance { get; private set; }
    [SerializeField] NetworkObject blueBot, redBot, blueGuardian, redGuardian;
    [SerializeField] NetworkObject blueCreature, redCreature;
    [SerializeField] Font font;
    [SerializeField] Material objectiveMaterial;
    public float respawnSeconds = 7f, rampageSeconds = 35f;
    [Min(1)] public float heroHealthMultiplier = 2.5f;
    [Range(0.1f, 1)] public float playerVsHeroDamageMultiplier = 0.3f;
    public Vector3[] Points => GuardianArenaMap.Points;
    public readonly List<GuardianActor> Actors = new();
    public readonly GuardianActor[] Guardians = new GuardianActor[2];
    public readonly GuardianActor[] Creatures = new GuardianActor[3];
    public GuardianRules Rules { get; private set; } = new();
    public bool Active { get; private set; }
    readonly float[] _capture = new float[3];
    readonly List<GameObject> _markers = new();
    float _powerAt, _rampageEnd, _playerRespawnAt, _resultAt;
    InputAction _interact, _choice1, _choice2;
    int _selectedPoint = -1;
    bool _registeredInteraction;
    readonly int[] _wardenReserve = new int[2];
    public bool SelectionOpen => _selectedPoint >= 0;

    public override void OnStartNetwork() => Instance = this;
    public override void OnStopNetwork()
    {
        DisposeTacticalMap();
        if (_registeredInteraction)
        {
            ContextInput.Unregister("Interact");
            ContextInput.Unregister("Rally");
        }
        foreach (var marker in _markers) if (marker) Destroy(marker);
        _markers.Clear();
        if (Instance == this) Instance = null;
    }

    public override void OnStartServer()
    {
        foreach (var point in Points)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = "Power objective";
            marker.transform.position = point + Vector3.up * 0.035f;
            marker.transform.localScale = new Vector3(8, 0.025f, 8);
            marker.GetComponent<Renderer>().sharedMaterial = objectiveMaterial;
            Destroy(marker.GetComponent<Collider>());
            _markers.Add(marker);
        }
    }

    [Server]
    public void Begin()
    {
        Clear();
        Rules = new GuardianRules();
        System.Array.Clear(_capture, 0, _capture.Length);
        Active = true;
        if (TempestWarden.Instance) TempestWarden.Instance.BeginRound();
        _powerAt = Time.time + 1;
        _playerRespawnAt = _resultAt = 0;
        _selectedPoint = -1;
        _interact = InputSystem.actions.FindAction("Player/Interact");
        _choice1 = InputSystem.actions.FindAction("Player/Choice1");
        _choice2 = InputSystem.actions.FindAction("Player/Choice2");
        BeginRallyInput();
        ContextInput.Register("Interact", () => NearbyOwnedPoint() >= 0);
        _registeredInteraction = true;
        for (int team = 0; team < 2; team++)
        {
            Guardians[team] = Spawn(team == 0 ? blueGuardian : redGuardian, Base(team), team, 0);
            for (int i = 0; i < (team == 0 ? 4 : 5); i++)
                Spawn(team == 0 ? blueBot : redBot, Base(team) + new Vector3((i - 2) * 2, 1, team == 0 ? 5 : -5), team, i);
        }
        var p = PlayerHealth.Local;
        if (p)
        {
            p.ServerRevive(1);
            p.GetComponent<PlayerMotor>().Teleport(Base(0) + new Vector3(0, 1, 6));
            if (p.TryGetComponent<PlayerSkills>(out var skills)) skills.ServerDebugMaxOut((byte)GuardianFrontEnd.RouteFor(skills.Kit));
        }
        Hud.Banner("거점을 점령하고 가디언 파워를 모으세요");
        Debug.Log("[TEAM QA] match started: blue=5 red=5 objectives=3");
    }

    GuardianActor Spawn(NetworkObject prefab, Vector3 pos, int team, int lane,
        GuardianCreatureKind kind = GuardianCreatureKind.Collector)
    {
        var obj = Instantiate(prefab, pos, Quaternion.identity);
        var actor = obj.GetComponent<GuardianActor>();
        actor.team = team;
        actor.lane = lane;
        actor.creatureKind = kind;
        ServerManager.Spawn(obj);
        Actors.Add(actor);
        return actor;
    }

    public static Vector3 Base(int team) => GuardianArenaMap.Base(team);

    [Server]
    public void Clear()
    {
        Active = false;
        EndRally();
        _rallyReady = 0;
        if (TempestWarden.Instance) TempestWarden.Instance.StandDown();
        System.Array.Clear(_wardenReserve, 0, _wardenReserve.Length);
        _selectedPoint = -1;
        foreach (var actor in Actors) if (actor && actor.IsSpawned) ServerManager.Despawn(actor.NetworkObject);
        Actors.Clear();
        Guardians[0] = Guardians[1] = null;
        System.Array.Clear(Creatures, 0, Creatures.Length);
    }

    GuardianActor SummonCreature(int team, int index, GuardianCreatureKind kind)
    {
        var actor = Spawn(team == 0 ? blueCreature : redCreature, Points[index] + new Vector3(1.8f, 1f, 0), team, index, kind);
        Creatures[index] = actor;
        Debug.Log($"[TEAM QA] creature summoned team={team} point={index} kind={kind}");
        return actor;
    }

    public void CreatureDestroyed(GuardianActor actor, int killerTeam)
    {
        int index = actor.lane;
        if (index < 0 || index >= Creatures.Length || Creatures[index] != actor) return;
        Creatures[index] = null;
        _capture[index] = 0;
        Actors.Remove(actor);
        GainPower(killerTeam, 20);
        Debug.Log($"[TEAM QA] creature destroyed team={actor.team} point={index}");
        ServerManager.Despawn(actor.NetworkObject);
    }

    public int NearbyOwnedPoint()
    {
        var player = PlayerHealth.Local;
        if (!Active || !player || !player.IsAlive) return -1;
        for (int i = 0; i < Points.Length; i++)
            if (_capture[i] >= 1 && Near(player.transform.position, Points[i])) return i;
        return -1;
    }

    public bool SelectCreature(int index, GuardianCreatureKind kind)
    {
        if (!IsServerInitialized || index < 0 || index >= Points.Length || NearbyOwnedPoint() != index ||
            (kind != GuardianCreatureKind.Collector && kind != GuardianCreatureKind.Sentry)) return false;
        var current = Creatures[index];
        if (current && current.team != 0) return false;
        if (!current) SummonCreature(0, index, kind);
        else
        {
            if (current.creatureKind == kind && current.creatureTier >= 2) return false;
            if (!Rules.SpendPower(0, 20)) { Hud.Banner("파워 20 필요 · 공격 기회 중에는 강화할 수 없습니다"); return false; }
            if (current.creatureKind == kind)
            {
                current.creatureTier = 2;
                current.maxHp *= 1.5f;
                current.ResetHealth();
                current.transform.GetChild(0).localScale *= 1.2f;
            }
            else
            {
                Actors.Remove(current);
                ServerManager.Despawn(current.NetworkObject);
                SummonCreature(0, index, kind);
            }
        }
        _selectedPoint = -1;
        Debug.Log($"[TEAM QA] creature selected point={index} kind={kind} tier={Creatures[index].creatureTier}");
        return true;
    }

    public void GainPower(int team, int amount)
    {
        if (!Active || !Rules.AddPower(team, amount)) return;
        EndRally();
        _rampageEnd = Time.time + (GuardianArenaMap.IsTempest ? Mathf.Max(50f,rampageSeconds) : rampageSeconds);
        Guardians[1 - team].ResetHealth();
        Guardians[1 - team].TakeDamage(team, 60f);
        Hud.Banner(team == 0 ? "공격 기회! 적 가디언을 공략하세요" : "방어! 우리 가디언을 지키세요");
        Debug.Log($"[TEAM QA] rampage team={team}");
    }

    public void ClaimWarden(int team)
    {
        if (!Active || team < 0 || team > 1) return;
        if (Rally == GuardianRally.Raid) EndRally();
        if (Rules.AttackingTeam >= 0) _wardenReserve[team] += TempestWarden.PowerReward;
        else GainPower(team, TempestWarden.PowerReward);
        Hud.Banner($"{(team == 0 ? "아군" : "적군")}이 아라크 격파 · 파워 +{TempestWarden.PowerReward}");
    }

    public void WoundGuardian(int team)
    {
        if (!Rules.Wound(team)) return;
        foreach (var g in Guardians) if (g) g.ResetHealth();
        Debug.Log($"[TEAM QA] wound team={team} wounds={Rules.Wounds[team]}");
        if (!Rules.Finished) return;
        Active = false;
        EndRally();
        if (TempestWarden.Instance) TempestWarden.Instance.StandDown();
        _resultAt = Time.time + 8;
        RunManager.Instance.ServerTeamResult(Rules.Winner == 0);
        Debug.Log($"[TEAM QA] complete winner={Rules.Winner}");
    }

    void Update()
    {
        if (!IsServerInitialized) return;
        if (SelectionOpen)
        {
            if (NearbyOwnedPoint() != _selectedPoint || KeyBindingsMenu.IsOpen) _selectedPoint = -1;
            else if (_choice1.WasPressedThisFrame()) SelectCreature(_selectedPoint, GuardianCreatureKind.Collector);
            else if (_choice2.WasPressedThisFrame()) SelectCreature(_selectedPoint, GuardianCreatureKind.Sentry);
        }
        else if (Active && ContextInput.Pressed(_interact)) _selectedPoint = NearbyOwnedPoint();
        if (!Active)
        {
            if (_resultAt > 0 && Time.time >= _resultAt)
            {
                _resultAt = 0;
                RunManager.Instance.ServerDebugToLobby();
            }
            return;
        }
        var p = PlayerHealth.Local;
        TickRally(p);
        if (p && !p.IsAlive)
        {
            if (_playerRespawnAt == 0)
            {
                _playerRespawnAt = Time.time + respawnSeconds;
                if (!p.LastDeathWasNeutral) GainPower(1, 10);
            }
            if (Time.time >= _playerRespawnAt)
            {
                p.ServerRevive(1);
                var motor = p.GetComponent<PlayerMotor>();
                motor.Teleport(Base(0) + new Vector3(0, 1, 6));
                motor.GrantIFrames(2);
                _playerRespawnAt = 0;
            }
        }
        else _playerRespawnAt = 0;
        for (int i = 0; i < Points.Length; i++)
        {
            int blue = p && p.IsAlive && Near(p.transform.position, Points[i]) ? 1 : 0, red = 0;
            foreach (var actor in Actors)
            {
                if (!actor.IsHero || !actor.Alive || !Near(actor.transform.position, Points[i])) continue;
                if (actor.team == 0) blue++; else red++;
            }
            var creature = Creatures[i];
            if (!creature || !creature.Alive)
            {
                _capture[i] = GuardianRules.Capture(_capture[i], blue, red, Time.deltaTime);
                if (Mathf.Abs(_capture[i]) >= 1)
                    SummonCreature(_capture[i] > 0 ? 0 : 1, i,
                        _capture[i] < 0 && i == 1 ? GuardianCreatureKind.Sentry : GuardianCreatureKind.Collector);
            }
            _markers[i].GetComponent<Renderer>().material.color = Color.Lerp(Color.gray,
                _capture[i] > 0 ? Color.cyan : new Color(1, 0.25f, 0.2f), Mathf.Abs(_capture[i]));
        }
        if (Rules.AttackingTeam >= 0 && Time.time >= _rampageEnd)
        {
            Rules.EndRampage();
            foreach (var g in Guardians) if (g) g.ResetHealth();
            Hud.Banner("다시 거점을 확보하세요");
        }
        if (Time.time >= _powerAt)
        {
            _powerAt = Time.time + 1;
            for (int team = 0; team < 2 && Rules.AttackingTeam < 0; team++)
            {
                int reserve = _wardenReserve[team];
                _wardenReserve[team] = 0;
                if (reserve > 0) GainPower(team, reserve);
            }
            foreach (var creature in Creatures)
                if (creature && creature.Alive) GainPower(creature.team, creature.PowerPerSecond);
        }
    }

    static bool Near(Vector3 a, Vector3 b) => GuardianArenaMap.NearObjective(a, b);

}
