using System;
using FishNet;
using FishNet.Managing.Server;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

/// <summary>Spawns session-wide network objects (run manager, boss) once the server starts.</summary>
public class ServerSpawner : MonoBehaviour
{
    [Serializable]
    public struct Entry
    {
        public NetworkObject prefab;
        public Vector3 position;
    }

    [SerializeField] Entry[] entries;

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
        foreach (var e in entries)
            _server.Spawn(Instantiate(e.prefab, e.position, Quaternion.identity));
    }
}
