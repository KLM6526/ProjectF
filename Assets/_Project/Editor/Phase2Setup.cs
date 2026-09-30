using FishNet.Component.Transforming;
using Unity.Cinemachine;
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
            t.maxHp = 60f; t.moveSpeed = 3.8f; t.xp = 1;
            t.attackRange = 1.8f; t.windup = 0.45f; t.cooldown = 1.6f; t.damage = 8f; t.attackRadius = 1.2f;
        });
        var shooter = MobPrefab("Mob_Shooter", "MobShooter", BuildShooter, t =>
        {
            t.maxHp = 45f; t.moveSpeed = 2.8f; t.xp = 2;
            t.attackRange = 14f; t.windup = 0.6f; t.cooldown = 2.4f; t.damage = 8f;
            t.ranged = true; t.projectileSpeed = 9f;
        });
        var elite = MobPrefab("Mob_Elite", "MobElite", BuildElite, t =>
        {
            t.maxHp = 350f; t.moveSpeed = 3.2f; t.xp = 12;
            t.attackRange = 2.4f; t.windup = 0.6f; t.cooldown = 1.8f; t.damage = 15f; t.attackRadius = 1.8f;
        });

        var augments = Augments();
        var roster = RosterSetup.Run(augments);
        roster["Wolf"] = SetupWolf(augments);
        roster["Hawk"] = SetupHawk(augments);
        var run = RunManagerPrefab(grunt, shooter, elite, roster);

        ApplyToon();
        if (!Object.FindAnyObjectByType<CommandLineBoot>()) new GameObject("CommandLineBoot").AddComponent<CommandLineBoot>();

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

    static NetworkObject RunManagerPrefab(NetworkObject grunt, NetworkObject shooter, NetworkObject elite,
        System.Collections.Generic.Dictionary<string, NetworkObject> roster)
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
        var so = new SerializedObject(rm);
        var chars = so.FindProperty("characterPrefabs");
        // Lobby order is Roster.Keys; characters not built yet stay empty (their buttons are disabled).
        chars.arraySize = Roster.Keys.Length;
        for (int i = 0; i < Roster.Keys.Length; i++)
            chars.GetArrayElementAtIndex(i).objectReferenceValue = roster.TryGetValue(Roster.Keys[i], out var nob) ? nob : null;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }

    // ---------- characters (design doc 8-8) ----------

    static SkillDef S(string name, string desc, string aName, string aDesc, string bName, string bDesc,
        float cooldown, float damage, float range, float duration = 1f, float amount = 0f) => new()
    {
        name = name, description = desc,
        routeA = new SkillRoute { name = aName, description = aDesc },
        routeB = new SkillRoute { name = bName, description = bDesc },
        cooldown = cooldown, damage = damage, range = range, duration = duration, amount = amount,
    };

    /// <summary>Created with the design-doc numbers once; later inspector edits are kept.</summary>
    static KitDef Kit(string asset, string characterName, SkillDef[] skills)
    {
        bool isNew = !AssetDatabase.LoadAssetAtPath<KitDef>($"Assets/_Project/Tuning/{asset}.asset");
        var kit = Tuning<KitDef>(asset);
        if (isNew)
        {
            kit.characterName = characterName;
            kit.skills = skills;
            EditorUtility.SetDirty(kit);
        }
        return kit;
    }

    static NetworkObject SetupWolf(AugmentLibrary augments)
    {
        var kit = Kit("KitWolf", "늑대", new[]
        {
            S("기본 공격", "3타 콤보", "연격", "5타 콤보로 확장, 빠른 경타", "중격", "길게 눌러 차지 강공격, 부위 파괴 보너스", 0f, 0f, 3f),
            S("돌진 할퀴기", "6m 전진하며 3타", "사냥", "적중 시 쿨다운 50% 감소, 연속 돌진", "찢기", "거리 감소, 출혈 표식(받는 피해 증가)", 8f, 35f, 6f, 0.25f, 0.2f),
            S("포효", "주변 적 경직 + 공격 속도 증가", "울부짖음", "주변 아군 공격력 +20%", "위협", "범위 적 받는 피해 +25%", 12f, 0f, 5f, 5f, 0.3f),
            S("반격 자세", "0.8초 동안 공격을 받으면 반격", "역습", "반격 시 무적 + 2배 피해", "철벽", "자세 중 피해 70% 감소 + 보호막", 10f, 80f, 3f, 0.8f),
            S("달의 광란", "8초 변신: 공격·이동 속도 증가, 5타 콤보", "광전사", "적중 시 흡혈, 적중마다 지속 연장", "월광 일격", "변신 대신 거대한 일격 1회, 부위에 큰 피해", 60f, 500f, 3.5f, 8f),
        });
        const string path = "Assets/_Project/Prefabs/Player.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var skills = root.GetComponent<PlayerSkills>() ? root.GetComponent<PlayerSkills>() : root.AddComponent<PlayerSkills>();
        Assign(skills, "kit", kit);
        if (!root.GetComponent<WolfKit>()) root.AddComponent<WolfKit>();
        if (!root.GetComponent<PlayerBuffs>()) root.AddComponent<PlayerBuffs>();
        var aug = root.GetComponent<PlayerAugments>() ? root.GetComponent<PlayerAugments>() : root.AddComponent<PlayerAugments>();
        Assign(aug, "library", augments);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }

    static NetworkObject SetupHawk(AugmentLibrary augments)
    {
        var kit = Kit("KitHawk", "매", new[]
        {
            S("소총", "연사, 탄창 30, 우클릭 줌", "지정사수", "반자동·고배율 줌·약점 피해 증가·탄창 10", "돌격", "3점사·장전 없음·줌 불가", 0f, 0f, 90f),
            S("관통탄", "일직선 관통 사격", "저격", "약점 피해 3배", "산탄", "부채꼴 5발", 8f, 60f, 80f),
            S("비상", "수직 도약 후 체공, 공중 사격", "활공", "체공 시간 증가, 공중 사격 피해 +30%", "급강하", "조준 지점으로 급강하 공격", 14f, 90f, 3f, 2f, 12f),
            S("표식탄", "대상이 받는 피해 +15%", "사냥꾼의 표식", "표식 효과 2배", "폭발 덫", "조준 지점에 폭발 덫 설치", 12f, 120f, 3.5f, 6f, 0.15f),
            S("폭풍 사격", "지정 지역에 5초간 탄막", "탄막", "범위 확대", "천공의 일격", "1초 조준 후 초장거리 일격, 약점 2배", 60f, 25f, 6f, 5f),
        });
        const string path = "Assets/_Project/Prefabs/Player_Hawk.prefab";
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Player_Hawk";
            Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
            go.GetComponent<Renderer>().sharedMaterial = Mat("HawkBody", new Color(0.55f, 0.4f, 0.25f));
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(barrel.GetComponent<BoxCollider>());
            barrel.name = "Rifle";
            barrel.transform.SetParent(go.transform);
            barrel.transform.localPosition = new Vector3(0.35f, 0.4f, 0.6f);
            barrel.transform.localScale = new Vector3(0.12f, 0.12f, 0.9f);
            go.AddComponent<CharacterController>();
            go.AddComponent<NetworkObject>();
            go.AddComponent<NetworkTransform>();
            go.AddComponent<CinemachineImpulseSource>();
            go.AddComponent<PlayerMotor>();
            go.AddComponent<PlayerHealth>();
            go.AddComponent<PlayerSkills>();
            go.AddComponent<RifleWeapon>();
            go.AddComponent<HawkKit>();
            go.AddComponent<PlayerAugments>();
            go.AddComponent<LockOn>();
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
        var root = PrefabUtility.LoadPrefabContents(path);
        var motor = root.GetComponent<PlayerMotor>();
        Assign(motor, "tuning", Tuning<PlayerTuning>("PlayerTuning"));
        var mso = new SerializedObject(motor);
        mso.FindProperty("dashBackwardWhenIdle").boolValue = true;
        mso.ApplyModifiedPropertiesWithoutUndo();
        Assign(root.GetComponent<PlayerSkills>(), "kit", kit);
        Assign(root.GetComponent<PlayerAugments>(), "library", augments);
        if (!root.GetComponent<PlayerBuffs>()) root.AddComponent<PlayerBuffs>();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }

    static AugmentDef A(AugmentKind kind, string name, string desc, float value, bool percent = true, int maxStacks = 5,
        AugmentRequirement requires = AugmentRequirement.None) => new()
    {
        kind = kind, name = name, description = desc, value = value, percent = percent, maxStacks = maxStacks, requires = requires,
    };

    static AugmentLibrary Augments()
    {
        bool isNew = !AssetDatabase.LoadAssetAtPath<AugmentLibrary>("Assets/_Project/Tuning/AugmentLibrary.asset");
        var lib = Tuning<AugmentLibrary>("AugmentLibrary");
        if (!isNew) return lib;
        lib.augments = new[]
        {
            A(AugmentKind.AttackDamage, "맹공", "공격력 +{0}", 0.1f),
            A(AugmentKind.AttackSpeed, "속공", "공격 속도 +{0}", 0.08f),
            A(AugmentKind.MoveSpeed, "질주", "이동 속도 +{0}", 0.06f),
            A(AugmentKind.MaxHp, "강인함", "최대 HP +{0}", 0.1f),
            A(AugmentKind.MaxStamina, "지구력", "최대 스태미나 +{0}", 20f, percent: false),
            A(AugmentKind.StaminaRegen, "호흡", "스태미나 회복 +{0}", 0.15f),
            A(AugmentKind.CritChance, "급소", "치명타 확률 +{0} (피해 1.5배)", 0.08f),
            A(AugmentKind.WeakPointDamage, "약점 공략", "약점 피해 +{0}", 0.15f),
            A(AugmentKind.Burn, "화상", "적중 시 3초간 피해의 {0}만큼 화상", 0.2f),
            A(AugmentKind.Shock, "감전", "25% 확률로 주변 2명에게 피해의 {0}", 0.3f),
            A(AugmentKind.SkillCooldown, "집중", "Q/E/C 쿨다운 -{0}", 0.08f),
            A(AugmentKind.UltCooldown, "각성", "궁극기 쿨다운 -{0}", 0.12f),
            A(AugmentKind.TeamDamageAura, "무리의 힘", "주변 8m 아군 공격력 +{0}", 0.08f),
            A(AugmentKind.ReviveSpeed, "응급 처치", "부활 속도 +{0}", 0.3f),
            A(AugmentKind.Magazine, "확장 탄창", "탄창 +{0}", 0.5f, maxStacks: 2, requires: AugmentRequirement.UsesMagazine),
        };
        EditorUtility.SetDirty(lib);
        return lib;
    }

    // ---------- toon look ----------

    /// <summary>
    /// Every project material (not the particle ones under Materials/Fx) uses the cel shader.
    /// Base color and map carry over: the toon shader uses the same _BaseColor/_BaseMap names.
    /// </summary>
    static void ApplyToon()
    {
        var toon = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Toon.shader");
        Mat("WolfBody", new Color(0.45f, 0.52f, 0.62f));
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project/Materials" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("/Fx/")) continue;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat.shader == toon) continue;
            mat.shader = toon;
            EditorUtility.SetDirty(mat);
        }

        // The wolf placeholder still used Unity's default material.
        const string player = "Assets/_Project/Prefabs/Player.prefab";
        var root = PrefabUtility.LoadPrefabContents(player);
        var wolfMat = Mat("WolfBody", Color.white);
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = wolfMat;
        PrefabUtility.SaveAsPrefabAsset(root, player);
        PrefabUtility.UnloadPrefabContents(root);
    }
}
