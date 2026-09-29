using FishNet;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

/// <summary>Spawns the boss prefab once the server starts.</summary>
public class BossSpawner : MonoBehaviour
{
    [SerializeField] NetworkObject bossPrefab;
    [SerializeField] Vector3 position = new(0f, 0f, 6f);

    // Start, not OnEnable: NetworkManager must have run Awake first.
    void Start() => InstanceFinder.ServerManager.OnServerConnectionState += OnServerState;

    void OnDestroy()
    {
        if (InstanceFinder.ServerManager != null)
            InstanceFinder.ServerManager.OnServerConnectionState -= OnServerState;
    }

    void OnServerState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState != LocalConnectionState.Started) return;
        var boss = Instantiate(bossPrefab, position, Quaternion.identity);
        InstanceFinder.ServerManager.Spawn(boss);
    }
}
