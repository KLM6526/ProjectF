using FishNet.Component.Transforming;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Wires Phase 1 combat into the existing Player prefab and Arena scene. Safe to re-run.
public static class Phase1CombatSetup
{
    const string PlayerPath = "Assets/_Project/Prefabs/Player.prefab";
    const string BossPath = "Assets/_Project/Prefabs/Boss.prefab";
    const string ScenePath = "Assets/_Project/Scenes/Arena.unity";
    const string MatDir = "Assets/_Project/Materials";
    const string TuningDir = "Assets/_Project/Tuning";

    [MenuItem("ProjectF/Setup Phase 1 Combat")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Exit Play Mode before running ProjectF setup.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        SetupPlayer();
        var bossPrefab = SetupBoss();
        SetupScene(bossPrefab);
        AssetDatabase.SaveAssets();
        // Rebuild FishNet's prefab collection so every NetworkObject prefab has its AssetPathHash set.
        FishNet.Editing.RefreshDefaultPrefabsMenu.RebuildDefaultPrefabs();
        Debug.Log("Phase 1 combat setup done.");
    }

    static void SetupPlayer()
    {
        var root = PrefabUtility.LoadPrefabContents(PlayerPath);
        if (!root.TryGetComponent<CinemachineImpulseSource>(out _)) root.AddComponent<CinemachineImpulseSource>();
        if (!root.TryGetComponent<PlayerHealth>(out _)) root.AddComponent<PlayerHealth>();
        if (!root.TryGetComponent<PlayerCombat>(out var combat)) combat = root.AddComponent<PlayerCombat>();
        if (!root.TryGetComponent<LockOn>(out _)) root.AddComponent<LockOn>();

        var so = new SerializedObject(combat);
        so.FindProperty("weapon").objectReferenceValue = root.transform.GetChild(0);
        so.ApplyModifiedPropertiesWithoutUndo();
        Assign(root.GetComponent<PlayerMotor>(), "tuning", Tuning<PlayerTuning>("PlayerTuning"));

        PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    // Built only once: re-saving a fresh GameObject over the prefab resets FishNet's AssetPathHash.
    // Delete Boss.prefab to rebuild it from scratch.
    static GameObject SetupBoss()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BossPath) == null) BuildBoss();
        var root = PrefabUtility.LoadPrefabContents(BossPath);
        Assign(root.GetComponent<Boss>(), "tuning", Tuning<BossTuning>("BossTuning"));
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, BossPath);
        PrefabUtility.UnloadPrefabContents(root);
        return prefab;
    }

    static void BuildBoss()
    {
        System.IO.Directory.CreateDirectory(MatDir);
        var boss = new GameObject("Boss");
        boss.AddComponent<NetworkObject>();
        boss.AddComponent<NetworkTransform>();
        boss.AddComponent<Boss>();

        // Everything within melee reach of a ground-level player (hit sphere sits ~1m up).
        AddPart(boss, "Body", PrimitiveType.Cube, new Vector3(0f, 2f, 0f), new Vector3(4f, 4f, 4f), Mat("BossBody", new Color(0.35f, 0.35f, 0.4f)), 1f, 0f);
        AddPart(boss, "LeftArm", PrimitiveType.Cube, new Vector3(-2.8f, 1.5f, 0.5f), new Vector3(1.2f, 3f, 1.2f), Mat("BossArm", new Color(0.5f, 0.3f, 0.2f)), 1.2f, 400f);
        AddPart(boss, "RightArm", PrimitiveType.Cube, new Vector3(2.8f, 1.5f, 0.5f), new Vector3(1.2f, 3f, 1.2f), Mat("BossArm", new Color(0.5f, 0.3f, 0.2f)), 1.2f, 400f);
        AddPart(boss, "Core", PrimitiveType.Sphere, new Vector3(0f, 1.2f, 2.1f), Vector3.one * 1.2f, Mat("BossCore", new Color(0.2f, 0.9f, 1f)), 2.5f, 150f);

        PrefabUtility.SaveAsPrefabAsset(boss, BossPath);
        Object.DestroyImmediate(boss);
    }

    static void AddPart(GameObject boss, string name, PrimitiveType shape, Vector3 pos, Vector3 scale, Material mat, float multiplier, float breakHp)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = name;
        go.transform.SetParent(boss.transform);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var part = go.AddComponent<BossPart>();
        part.damageMultiplier = multiplier;
        part.breakHp = breakHp;
    }

    static Material Mat(string name, Color color)
    {
        string path = $"{MatDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mat = new Material(prim.GetComponent<Renderer>().sharedMaterial) { color = color };
        Object.DestroyImmediate(prim);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static T Tuning<T>(string name) where T : ScriptableObject
    {
        System.IO.Directory.CreateDirectory(TuningDir);
        string path = $"{TuningDir}/{name}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static void Assign(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetupScene(GameObject bossPrefab)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var spawner = Object.FindAnyObjectByType<BossSpawner>();
        if (spawner == null) spawner = new GameObject("BossSpawner").AddComponent<BossSpawner>();

        var so = new SerializedObject(spawner);
        so.FindProperty("bossPrefab").objectReferenceValue = bossPrefab.GetComponent<NetworkObject>();
        so.ApplyModifiedPropertiesWithoutUndo();

        Phase1FxSetup.Run();
        EditorSceneManager.SaveScene(scene);
    }
}
