using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using static Phase1CombatSetup;

// Phase 2 wiring: mob tunings/prefabs, run tuning, RunManager prefab and the scene's ServerSpawner.
// Called from Phase1CombatSetup.Run with the Arena scene open. Prefabs are created once and then only
// edited in place (re-saving a fresh NetworkObject over a prefab churns it and resets FishNet's hash).
static class Phase2Setup
{
    const string PrefabDir = "Assets/_Project/Prefabs";

    public static void Run(NetworkObject boss)
    {
        var grunt = MobPrefab("Mob_Grunt", "MobGrunt", BuildGrunt, t =>
        {
            t.maxHp = 60f; t.moveSpeed = 3.8f; t.xp = 2;
            t.attackRange = 1.8f; t.windup = 0.45f; t.cooldown = 1.6f; t.damage = 8f; t.attackRadius = 1.2f;
        });
        var shooter = MobPrefab("Mob_Shooter", "MobShooter", BuildShooter, t =>
        {
            t.maxHp = 45f; t.moveSpeed = 2.8f; t.xp = 3;
            t.attackRange = 14f; t.windup = 0.6f; t.cooldown = 2.4f; t.damage = 10f;
            t.ranged = true; t.projectileSpeed = 11f;
        });
        var elite = MobPrefab("Mob_Elite", "MobElite", BuildElite, t =>
        {
            t.maxHp = 350f; t.moveSpeed = 3.2f; t.xp = 20;
            t.attackRange = 2.4f; t.windup = 0.6f; t.cooldown = 1.8f; t.damage = 18f; t.attackRadius = 1.8f;
        });

        var run = RunManagerPrefab(grunt, shooter, elite);

        var spawner = Object.FindAnyObjectByType<ServerSpawner>();
        if (!spawner) spawner = new GameObject("ServerSpawner").AddComponent<ServerSpawner>();
        var so = new SerializedObject(spawner);
        var entries = so.FindProperty("entries");
        entries.arraySize = 2;
        SetEntry(entries.GetArrayElementAtIndex(0), run, Vector3.zero);
        SetEntry(entries.GetArrayElementAtIndex(1), boss, new Vector3(0f, 0f, 6f));
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetEntry(SerializedProperty e, NetworkObject prefab, Vector3 pos)
    {
        e.FindPropertyRelative("prefab").objectReferenceValue = prefab;
        e.FindPropertyRelative("position").vector3Value = pos;
    }

    /// <param name="defaults">Applied only when the tuning asset is first created; later edits are kept.</param>
    static NetworkObject MobPrefab(string name, string tuningName, System.Action<GameObject> build, System.Action<MobTuning> defaults)
    {
        bool isNew = !AssetDatabase.LoadAssetAtPath<MobTuning>($"Assets/_Project/Tuning/{tuningName}.asset");
        var tuning = Tuning<MobTuning>(tuningName);
        if (isNew)
        {
            defaults(tuning);
            EditorUtility.SetDirty(tuning);
        }

        string path = $"{PrefabDir}/{name}.prefab";
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            var go = new GameObject(name);
            go.AddComponent<NetworkObject>();
            var nt = go.AddComponent<NetworkTransform>();
            var ntSo = new SerializedObject(nt);
            ntSo.FindProperty("_interval").intValue = 2; // 60 mobs: half-rate transform sync
            ntSo.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<Mob>();
            build(go);
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
        var root = PrefabUtility.LoadPrefabContents(path);
        Assign(root.GetComponent<Mob>(), "tuning", tuning);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }

    // Root sits on the ground; hurtbox children carry colliders. Placeholders until mob art lands.
    static void BuildGrunt(GameObject root) =>
        Part(root, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.7f, 0f), new Vector3(0.9f, 0.7f, 0.9f),
            Mat("MobStone", new Color(0.45f, 0.5f, 0.55f)), 1f);

    static void BuildShooter(GameObject root)
    {
        Part(root, "Body", PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), new Vector3(0.8f, 0.75f, 0.8f),
            Mat("MobStone", new Color(0.45f, 0.5f, 0.55f)), 1f);
        Part(root, "Crystal", PrimitiveType.Sphere, new Vector3(0f, 1.75f, -0.1f), Vector3.one * 0.5f,
            Mat("BossCore", new Color(0.2f, 0.9f, 1f)), 2f);
    }

    static void BuildElite(GameObject root)
    {
        Part(root, "Body", PrimitiveType.Capsule, new Vector3(0f, 1.05f, 0f), new Vector3(1.35f, 1.05f, 1.35f),
            Mat("MobElite", new Color(0.3f, 0.3f, 0.35f)), 1f);
        Part(root, "Core", PrimitiveType.Sphere, new Vector3(0f, 1.1f, 0.65f), Vector3.one * 0.55f,
            Mat("BossCore", new Color(0.2f, 0.9f, 1f)), 2f);
    }

    static void Part(GameObject root, string name, PrimitiveType shape, Vector3 pos, Vector3 scale, Material mat, float multiplier)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = name;
        go.transform.SetParent(root.transform);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.AddComponent<Hurtbox>().damageMultiplier = multiplier;
    }

    static NetworkObject RunManagerPrefab(NetworkObject grunt, NetworkObject shooter, NetworkObject elite)
    {
        string path = $"{PrefabDir}/RunManager.prefab";
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            var go = new GameObject("RunManager");
            go.AddComponent<NetworkObject>();
            go.AddComponent<RunManager>();
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
        var root = PrefabUtility.LoadPrefabContents(path);
        var rm = root.GetComponent<RunManager>();
        Assign(rm, "tuning", Tuning<RunTuning>("RunTuning"));
        Assign(rm, "gruntPrefab", grunt);
        Assign(rm, "shooterPrefab", shooter);
        Assign(rm, "elitePrefab", elite);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }
}
