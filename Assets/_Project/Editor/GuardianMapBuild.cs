using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Unity.Cinemachine;

public static class GuardianMapBuild
{
    const string NavPath = "Assets/_Project/Scenes/GuardianArenaNavigation.asset";
    const string RampPath = "Assets/_Project/Materials/GuardianRamp";

    public static void Create()
    {
        foreach (string name in new[] { "Ground", "ArenaWalls", "ArenaDecals" })
        {
            var old = GameObject.Find(name);
            if (old) old.SetActive(false);
        }
        var root = new GameObject("Three Gate Ruins — 120 x 104m");
        var stone = Phase1CombatSetup.Mat("GuardianStone", new Color(0.34f, 0.39f, 0.36f));
        var upper = Phase1CombatSetup.Mat("GuardianUpperStone", new Color(0.62f, 0.55f, 0.39f));
        var cover = Phase1CombatSetup.Mat("GuardianCover", new Color(0.23f, 0.29f, 0.31f));
        Box(root, "Lower courtyards", new(0, -0.5f, 0), new(120, 1, 104), stone);
        foreach (float x in new[] { -30f, 30f })
        {
            Box(root, "Side sanctuary", new(x, 1.5f, 0), new(24, 3, 20), upper);
            Ramp(root, x, -26, 16, 12, 3, upper);
            Ramp(root, x, 26, -16, 12, 3, upper);
            // Broken walls provide cover without closing the broad sanctuary exits.
            foreach (float z in new[] { -5f, 5f })
                Box(root, "Sanctuary cover", new(x + (x < 0 ? -8 : 8), 4.2f, z), new(2, 2.4f, 5), cover);
        }
        Box(root, "Central high terrace", new(0, 3, 0), new(18, 6, 18), upper);
        Ramp(root, 0, -29, 20, 10, 6, upper);
        Ramp(root, 0, 29, -20, 10, 6, upper);
        foreach (float x in new[] { -16f, 16f })
        foreach (float z in new[] { -22f, 22f })
        {
            Box(root, "Courtyard cover", new(x, 1.5f, z), new(3, 3, 8), cover);
            Box(root, "Route landmark", new(x, 4.5f, z), new(1.5f, 3, 1.5f), upper);
        }
        for (int team = 0; team < 2; team++)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Team" + (team == 0 ? "Blue" : "Red") + ".mat");
            Vector3 at = GuardianArenaMap.Base(team);
            Box(root, "Guardian plaza", at + Vector3.up * 0.03f, new(24, 0.06f, 14), material);
            foreach (float x in new[] { -11f, 11f })
                Box(root, "Base gate", at + new Vector3(x, 3, 0), new(2, 6, 2), upper);
        }
        Box(root, "West boundary", new(-60, 2, 0), new(1, 5, 105), cover);
        Box(root, "East boundary", new(60, 2, 0), new(1, 5, 105), cover);
        Box(root, "South boundary", new(0, 2, -52), new(120, 5, 1), cover);
        Box(root, "North boundary", new(0, 2, 52), new(120, 5, 1), cover);
        ThreeGateScenery.Dress(root,stone,upper,cover);
        ConfigureCameraCollision(root);
        var surface = root.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.overrideVoxelSize = true;
        surface.voxelSize = 0.15f;
        surface.BuildNavMesh();
        var previous = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavPath);
        if (previous)
        {
            EditorUtility.CopySerialized(surface.navMeshData, previous);
            surface.RemoveData();
            Object.DestroyImmediate(surface.navMeshData);
            surface.navMeshData = previous;
            surface.AddData();
            EditorUtility.SetDirty(previous);
        }
        else AssetDatabase.CreateAsset(surface.navMeshData, NavPath);
        ValidateRoutes();
    }

    public static void SavePreview()
    {
        System.IO.Directory.CreateDirectory("Builds/GuardianArena");
        var go = new GameObject("Map preview camera");
        var camera = go.AddComponent<Camera>();
        go.transform.position = new Vector3(-85, 100, -100);
        go.transform.LookAt(new Vector3(0, 0, 0));
        camera.orthographic = true;
        camera.orthographicSize = 73;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.08f, 0.1f, 0.12f);
        var rt = new RenderTexture(1600, 1000, 24);
        var texture = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
            texture.Apply();
            System.IO.File.WriteAllBytes("Builds/GuardianArena/map-overview.png", texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }

    public static void ConfigureCameraCollision(GameObject geometry)
    {
        int layer=LayerMask.NameToLayer("ArenaStructure");
        if(layer<0) throw new System.Exception("ArenaStructure layer is missing");
        foreach(var collider in geometry.GetComponentsInChildren<Collider>()) collider.gameObject.layer=layer;
        var camera=GameObject.Find("PlayerCamera");
        if(!camera.TryGetComponent<CinemachineDeoccluder>(out var guard)) guard=camera.AddComponent<CinemachineDeoccluder>();
        guard.CollideAgainst=1<<layer;
        guard.AvoidObstacles.Enabled=true;
        guard.AvoidObstacles.CameraRadius=.68f;
        guard.AvoidObstacles.UseFollowTarget.Enabled=true;
        guard.AvoidObstacles.UseFollowTarget.YOffset=.65f;
        guard.AvoidObstacles.DampingWhenOccluded=0;
        guard.AvoidObstacles.Damping=.35f;
        guard.AvoidObstacles.Strategy=CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward;
    }

    static void Box(GameObject root, string name, Vector3 position, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(root.transform, false);
        go.transform.position = position;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    static void Ramp(GameObject root, float x, float lowZ, float run, float width, float height, Material material)
    {
        string path = RampPath + height + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh)
        {
            float w = width / 2, length = Mathf.Abs(run);
            mesh = new Mesh { name = "Walkable ramp " + height + "m" };
            mesh.vertices = new[] {
                new Vector3(-w,-0.5f,0), new(w,-0.5f,0), new(w,-0.5f,length), new(-w,-0.5f,length),
                new(-w,0,0), new(w,0,0), new(w,height,length), new(-w,height,length) };
            mesh.triangles = new[] { 4,6,5, 4,7,6, 0,1,2, 0,2,3,
                0,5,1, 0,4,5, 3,2,6, 3,6,7, 0,3,7, 0,7,4, 1,5,6, 1,6,2 };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
        }
        var go = new GameObject("Walkable ramp " + height + "m");
        go.transform.SetParent(root.transform, false);
        go.transform.position = new Vector3(x, 0, lowZ);
        if (run < 0) go.transform.rotation = Quaternion.Euler(0, 180, 0);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    public static void ValidateRoutes()
    {
        var path = new NavMeshPath();
        float longest = 0;
        for (int team = 0; team < 2; team++)
        foreach (var point in GuardianArenaMap.Points)
        {
            Vector3 start = GuardianArenaMap.Base(team) + new Vector3(0, 0, team == 0 ? 6 : -6);
            if (!NavMesh.SamplePosition(start, out var from, 2, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(point, out var to, 1, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                throw new System.Exception($"Unreachable map route: team={team}, point={point}");
            float length = 0;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i-1], path.corners[i]);
            longest = Mathf.Max(longest, length);
        }
        if (!NavMesh.CalculatePath(GuardianArenaMap.Base(0), GuardianArenaMap.Base(1), NavMesh.AllAreas, path) ||
            path.status != NavMeshPathStatus.PathComplete) throw new System.Exception("Bases are disconnected");
        Debug.Log($"[MAP QA] 6 objective routes + base crossing complete. Longest spawn-to-point {longest:0.0}m");
    }
}
