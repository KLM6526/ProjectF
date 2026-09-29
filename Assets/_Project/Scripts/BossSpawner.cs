using FishNet;
using FishNet.Managing.Server;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

/// <summary>Spawns the boss prefab once the server starts.</summary>
public class BossSpawner : MonoBehaviour
{
    [SerializeField] NetworkObject bossPrefab;
    [SerializeField] Vector3 position = new(0f, 0f, 6f);

    // Cached so OnDestroy never goes through InstanceFinder after the NetworkManager is gone.
    ServerManager _server;

    // Start, not OnEnable: NetworkManager must have run Awake first.
    void Start()
    {
        _server = InstanceFinder.ServerManager;
        _server.OnServerConnectionState += OnServerState;
    }

    void OnDestroy()
    {
        if (_server != null) _server.OnServerConnectionState -= OnServerState;
    }

    void OnServerState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState != LocalConnectionState.Started) return;
        var boss = Instantiate(bossPrefab, position, Quaternion.identity);
        _server.Spawn(boss);
    }
}
