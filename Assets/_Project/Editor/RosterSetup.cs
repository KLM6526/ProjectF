using System;
using System.Collections.Generic;
using FishNet.Component.Transforming;
using FishNet.Object;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using static Phase1CombatSetup;

// The roster beyond wolf and hawk (캐릭터 기획.md): one kit asset, prefab and (for melee) tuning per
// character. Prefabs are created once and then only edited in place, like the other network prefabs.
// Kit and tuning assets get the design numbers when first created; later inspector edits are kept.
static class RosterSetup
{
    const string PrefabDir = "Assets/_Project/Prefabs";

    class Spec
    {
        public string key, name;
        public Role role;
        public Color color;
        public Type kit;
        public float maxHp = 150f;
        public bool eSlotIsDash;
        public float reviveSpeed = 1f;
        /// <summary>Melee characters: their own PlayerTuning with these combo tables.</summary>
        public Action<PlayerTuning> melee;
        public Func<SkillDef[]> skills;
    }

    static SkillDef S(string name, string desc, string aName, string aDesc, string bName, string bDesc,
        float cooldown, float damage, float range, float duration = 1f, float amount = 0f) => new()
    {
        name = name, description = desc,
        routeA = new SkillRoute { name = aName, description = aDesc },
        routeB = new SkillRoute { name = bName, description = bDesc },
        cooldown = cooldown, damage = damage, range = range, duration = duration, amount = amount,
    };

    static AttackStep Step(float damage, float windup, float active, float recovery, float chain, float range, float radius,
        float lunge, float hitstop, float shake, float stagger = 0f) => new()
    {
        damage = damage, windup = windup, active = active, recovery = recovery, chainDelay = chain, range = range,
        radius = radius, lungeSpeed = lunge, hitstop = hitstop, shake = shake, stagger = stagger,
    };

    static readonly Spec[] Specs =
    {
        new()
        {
            key = "Bear", name = "곰", role = Role.Tank, color = new Color(0.45f, 0.3f, 0.2f), kit = typeof(BearKit),
            maxHp = 200f, eSlotIsDash = true,
            melee = t =>
            {
                t.moveSpeed = 5.5f;
                t.combo = new[]
                {
                    Step(45, 0.12f, 0.08f, 0.25f, 0.10f, 2.2f, 1.1f, 3f, 0.06f, 0.4f, 20f),
                    Step(80, 0.18f, 0.10f, 0.38f, 0.00f, 2.6f, 1.4f, 5f, 0.10f, 0.9f, 40f),
                };
                t.comboFlurry = t.combo; // route A (sentinel) swings the same combo behind the shield
                t.routeBCharge = false;
                t.comboB = new[]
                {
                    Step(45, 0.12f, 0.08f, 0.25f, 0.10f, 2.2f, 1.1f, 3f, 0.06f, 0.4f, 20f),
                    Step(110, 0.30f, 0.12f, 0.50f, 0.00f, 2.4f, 2.4f, 2f, 0.12f, 1.2f, 120f),
                };
            },
            skills = () => new[]
            {
                S("앞발 콤보", "2타 콤보. 우클릭: 방패 전개(정면 피해 70% 감소, 스태미나 소모)", "파수꾼", "방패 전개 중에도 공격 가능, 막은 직후 공격 강화", "분쇄", "2타째가 지면 강타: 범위 피해 + 큰 경직치", 0f, 0f, 3f),
                S("방패 돌진", "방패 전개 중 대시하면 5m 돌진, 부딪힌 적 기절 (Space, 강화 Ctrl+Space)", "밀쳐내기", "돌진 끝에 주변 잡몹을 밀쳐내고 기절", "철벽", "방패 돌진 대신 방패 전개로 막는 양 1.5배", 8f, 30f, 5f, 0.3f, 3f),
                S("도발 포효", "8m 안 적 도발, 보스 어그로 4초 고정", "수호의 포효", "주변 아군에게 보호막 (최대 HP 15%)", "분노", "도발 중 받은 피해에 비례해 공격력 증가", 12f, 0f, 8f, 4f, 0.15f),
                S("붙잡기", "잡몹을 붙잡아 내던져 범위 피해, 보스에게는 강한 할퀴기", "내던지기", "던진 잡몹의 착지점에 범위 기절", "곰의 포옹", "붙잡는 동안 받는 피해 50% 감소 + HP 회복", 12f, 60f, 2.5f, 1f, 3f),
                S("대지의 수호자", "8초 동안 받는 피해 50% 감소", "수호신", "주변 아군도 받는 피해 30% 감소", "폭주", "피해 감소 대신 모든 공격에 충격파", 70f, 25f, 10f, 8f, 0.5f),
            },
        },
        new()
        {
            key = "Deer", name = "사슴", role = Role.Healer, color = new Color(0.75f, 0.6f, 0.4f), kit = typeof(DeerKit),
            skills = () => new[]
            {
                S("가시 씨앗", "중거리 투사체, 적중 시 가장 가까운 아군 치유", "생명의 씨앗", "적중 3초 후 씨앗이 터져 주변 아군 치유", "가시 덤불", "짧은 부채꼴 3발", 0f, 22f, 28f, 0.45f, 4f),
                S("치유의 숲", "조준 지점 반경 4m 장판 5초, 아군 지속 치유", "생장", "치유량 +30%, 장판 안 아군 이동 속도 증가", "걷는 숲", "장판이 사슴을 따라다님 (반경 3m)", 10f, 0f, 4f, 5f, 3f),
                S("뿌리 속박", "조준 지점 잡몹 2초 속박, 보스는 둔화 + 받는 피해 증가", "엉킨 뿌리", "범위 확대", "독 가시", "속박 대상 지속 피해", 12f, 40f, 3.5f, 2f, 0.1f),
                S("사슴 도약", "8m 도약, 착지 지점에 작은 치유 장판", "수호 도약", "조준한 아군에게 도약해 보호막", "발굽 충격", "착지 시 주변 적 넉백 + 피해", 12f, 30f, 8f, 0.35f, 0.15f),
                S("세계수", "거대 나무 10초: 반경 10m 아군 대량 치유 + 다운 아군 부활 진행", "세계수의 품", "범위 안 다운 아군 즉시 부활", "숲의 분노", "치유량 절반, 나무가 주변 적 공격", 70f, 30f, 10f, 10f, 10f),
            },
        },
    };

    /// <summary>Builds or updates every roster character; returns prefabs by roster key.</summary>
    public static Dictionary<string, NetworkObject> Run(AugmentLibrary augments)
    {
        var result = new Dictionary<string, NetworkObject>();
        foreach (var spec in Specs) result[spec.key] = Setup(spec, augments);
        return result;
    }

    static NetworkObject Setup(Spec spec, AugmentLibrary augments)
    {
        string kitAsset = $"Kit{spec.key}";
        bool newKit = !AssetDatabase.LoadAssetAtPath<KitDef>($"Assets/_Project/Tuning/{kitAsset}.asset");
        var kit = Tuning<KitDef>(kitAsset);
        if (newKit)
        {
            kit.characterName = spec.name;
            kit.skills = spec.skills();
        }
        // Roles and flags follow the code (they are design rules, not tuning).
        kit.role = spec.role;
        kit.eSlotIsDash = spec.eSlotIsDash;
        kit.reviveSpeed = spec.reviveSpeed;
        EditorUtility.SetDirty(kit);

        PlayerTuning tuning;
        if (spec.melee != null)
        {
            string name = $"PlayerTuning_{spec.key}";
            bool newTuning = !AssetDatabase.LoadAssetAtPath<PlayerTuning>($"Assets/_Project/Tuning/{name}.asset");
            tuning = Tuning<PlayerTuning>(name);
            if (newTuning)
            {
                spec.melee(tuning);
                EditorUtility.SetDirty(tuning);
            }
        }
        else tuning = Tuning<PlayerTuning>("PlayerTuning");

        string path = $"{PrefabDir}/Player_{spec.key}.prefab";
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(path)) Build(spec, path);

        var root = PrefabUtility.LoadPrefabContents(path);
        root.GetComponent<Renderer>().sharedMaterial = Mat($"{spec.key}Body", spec.color);
        Assign(root.GetComponent<PlayerMotor>(), "tuning", tuning);
        Assign(root.GetComponent<PlayerSkills>(), "kit", kit);
        Assign(root.GetComponent<PlayerAugments>(), "library", augments);
        var hso = new SerializedObject(root.GetComponent<PlayerHealth>());
        hso.FindProperty("maxHp").floatValue = spec.maxHp;
        hso.ApplyModifiedPropertiesWithoutUndo();
        var weapon = root.transform.Find("Weapon");
        weapon.GetComponent<Renderer>().sharedMaterial = Mat("Weapon", new Color(0.3f, 0.3f, 0.35f));
        if (root.TryGetComponent<PlayerCombat>(out var combat)) Assign(combat, "weapon", weapon);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }

    // Placeholder body: capsule + a small block as the weapon/hands, until character models land.
    static void Build(Spec spec, string path)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = $"Player_{spec.key}";
        UnityEngine.Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
        var weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.DestroyImmediate(weapon.GetComponent<BoxCollider>());
        weapon.name = "Weapon";
        weapon.transform.SetParent(go.transform);
        weapon.transform.localPosition = new Vector3(0.35f, 0.2f, 0.5f);
        weapon.transform.localScale = new Vector3(0.25f, 0.25f, 0.6f);
        go.AddComponent<CharacterController>();
        go.AddComponent<NetworkObject>();
        go.AddComponent<NetworkTransform>();
        go.AddComponent<CinemachineImpulseSource>();
        go.AddComponent<PlayerMotor>();
        go.AddComponent<PlayerHealth>();
        go.AddComponent<PlayerSkills>();
        go.AddComponent<PlayerBuffs>();
        if (spec.melee != null) go.AddComponent<PlayerCombat>();
        go.AddComponent(spec.kit);
        go.AddComponent<PlayerAugments>();
        go.AddComponent<LockOn>();
        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
    }
}
