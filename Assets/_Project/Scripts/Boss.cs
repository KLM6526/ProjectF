using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

/// <summary>
/// Phase 1 target boss. Server owns HP, part HP and pattern choice; clients only get
/// "pattern at X in N seconds" and each client judges the hit against its own player.
/// </summary>
public class Boss : NetworkBehaviour
{
    [SerializeField] BossTuning tuning;

    readonly SyncVar<float> _hp = new();
    readonly SyncList<float> _partHp = new();

    BossPart[] _parts;
    Coroutine _ai;          // server
    Transform _faceTarget;  // server
    int _telegraphGen;      // client: bump to cancel in-flight telegraphs
    readonly List<GameObject> _disks = new(); // client: live telegraph visuals
    string _banner;
    float _bannerUntil;

    void Awake()
    {
        _parts = GetComponentsInChildren<BossPart>();
        for (int i = 0; i < _parts.Length; i++) _parts[i].Init(this, i);
        _partHp.OnChange += (op, index, oldHp, newHp, asServer) =>
        {
            if (index >= 0 && index < _parts.Length && _parts[index].breakHp > 0f)
                _parts[index].SetBroken(newHp <= 0f);
        };
    }

    public float Hp => _hp.Value;
    public float MaxHp => tuning.maxHp;

    public bool TryGetPart(int index, out BossPart part)
    {
        part = index >= 0 && index < _parts.Length ? _parts[index] : null;
        return part != null;
    }

    public override void OnStartServer()
    {
        ResetState();
        _ai = StartCoroutine(AiLoop(1f));
    }

    // In host mode this also kills the client-side telegraph coroutines, so clear their visuals too.
    public override void OnStopServer()
    {
        StopAllCoroutines();
        ClearTelegraphs();
    }

    public override void OnStopClient() => ClearTelegraphs();

    void ClearTelegraphs()
    {
        _telegraphGen++;
        foreach (var d in _disks)
            if (d) Destroy(d);
        _disks.Clear();
    }

    [Server]
    void ResetState()
    {
        _hp.Value = tuning.maxHp;
        _partHp.Clear();
        foreach (var p in _parts) _partHp.Add(p.breakHp);
    }

    [Server]
    public void ApplyHit(int partIndex, float damage)
    {
        if (_hp.Value <= 0f || !TryGetPart(partIndex, out var part) || part.IsBroken) return;

        _hp.Value = Mathf.Max(0f, _hp.Value - damage * part.damageMultiplier);
        if (_hp.Value <= 0f)
        {
            Interrupt("DEFEATED");
            StartCoroutine(Respawn());
            return;
        }

        if (part.breakHp > 0f)
        {
            _partHp[partIndex] -= damage;
            if (_partHp[partIndex] <= 0f)
            {
                Interrupt("PART BROKEN - STAGGER");
                _ai = StartCoroutine(AiLoop(tuning.staggerTime));
            }
        }
    }

    [Server]
    void Interrupt(string banner)
    {
        if (_ai != null) StopCoroutine(_ai);
        _ai = null;
        RpcInterrupt(banner);
    }

    IEnumerator Respawn()
    {
        yield return new WaitForSeconds(tuning.respawnDelay);
        ResetState();
        _ai = StartCoroutine(AiLoop(1f));
    }

    IEnumerator AiLoop(float delay)
    {
        yield return new WaitForSeconds(delay);
        while (true)
        {
            var players = FindObjectsByType<PlayerHealth>();
            _faceTarget = players.Length > 0 ? players[Random.Range(0, players.Length)].transform : null;
            yield return new WaitForSeconds(tuning.idleTime);

            if (players.Length == 0 || Random.value < 0.5f)
            {
                RpcTelegraph(transform.position, tuning.slamRadius, tuning.slamWarn, tuning.slamDamage);
                yield return new WaitForSeconds(tuning.slamWarn + 0.5f);
                continue;
            }

            for (int i = 0; i < tuning.stompCount; i++)
            {
                var target = players[Random.Range(0, players.Length)];
                if (target == null) break; // player left mid-pattern
                RpcTelegraph(target.transform.position, tuning.stompRadius, tuning.stompWarn, tuning.stompDamage);
                yield return new WaitForSeconds(tuning.stompInterval);
            }
            yield return new WaitForSeconds(tuning.stompWarn);
        }
    }

    void Update()
    {
        if (!IsServerInitialized || _faceTarget == null || _ai == null) return;
        Vector3 dir = Vector3.ProjectOnPlane(_faceTarget.position - transform.position, Vector3.up);
        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), tuning.turnSpeed * Time.deltaTime);
    }

    [ObserversRpc]
    void RpcTelegraph(Vector3 center, float radius, float warn, float damage) =>
        StartCoroutine(Telegraph(center, radius, warn, damage));

    [ObserversRpc]
    void RpcInterrupt(string banner)
    {
        _telegraphGen++;
        _banner = banner;
        _bannerUntil = Time.time + 2f;
    }

    IEnumerator Telegraph(Vector3 center, float radius, float warn, float damage)
    {
        int gen = _telegraphGen;
        center.y = 0.02f;

        // ponytail: primitive disk + runtime material, swap for a decal/VFX prefab when art lands.
        var disk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(disk.GetComponent<Collider>());
        disk.transform.position = center;
        disk.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
        var mat = disk.GetComponent<Renderer>().material;
        _disks.Add(disk);

        for (float t = 0f; t < warn && gen == _telegraphGen; t += Time.deltaTime)
        {
            mat.color = Color.Lerp(new Color(0.3f, 0f, 0f), new Color(1f, 0.1f, 0f), t / warn);
            yield return null;
        }
        _disks.Remove(disk);
        Destroy(disk);
        Destroy(mat);
        if (gen != _telegraphGen) yield break;

        var me = PlayerHealth.Local;
        if (me == null) yield break;
        Vector3 d = me.transform.position - center;
        d.y = 0f;
        // 0.5 = CharacterController radius, so grazing the edge counts.
        if (d.magnitude <= radius + 0.5f) me.ReceiveBossHit(damage);
    }

    // ponytail: IMGUI debug readout, replace with real boss HUD when UI work starts.
    void OnGUI()
    {
        if (!IsClientInitialized) return;
        float w = 400f, x = (Screen.width - w) / 2f;
        GUI.Box(new Rect(x, 10, w * Mathf.Clamp01(_hp.Value / tuning.maxHp), 20), GUIContent.none);
        GUI.Label(new Rect(x, 10, w, 20), $"  GUARDIAN  {_hp.Value:0} / {tuning.maxHp:0}");
        for (int i = 0; i < _parts.Length && i < _partHp.Count; i++)
        {
            if (_parts[i].breakHp <= 0f) continue;
            string state = _partHp[i] <= 0f ? "BROKEN" : $"{_partHp[i]:0}";
            GUI.Label(new Rect(x, 32 + 18 * i, w, 20), $"  {_parts[i].name} x{_parts[i].damageMultiplier}: {state}");
        }
        if (Time.time < _bannerUntil)
            GUI.Label(new Rect(Screen.width / 2f - 100, Screen.height / 3f, 300, 30), _banner);
    }
}
