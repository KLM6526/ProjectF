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
        /// <summary>Melee characters swing PlayerCombat combos from their own tuning.</summary>
        public bool melee;
        /// <summary>Defaults for the character's own PlayerTuning (combos, speed); null = shared tuning.</summary>
        public Action<PlayerTuning> tuning;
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
            maxHp = 200f, eSlotIsDash = true, melee = true,
            tuning = t =>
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
        new()
        {
            key = "Rhino", name = "코뿔소", role = Role.Tank, color = new Color(0.55f, 0.55f, 0.6f), kit = typeof(RhinoKit),
            maxHp = 200f, melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.8f;
                t.combo = new[]
                {
                    Step(60, 0.16f, 0.10f, 0.32f, 0.10f, 2.4f, 1.3f, 4f, 0.08f, 0.6f, 60f),
                    Step(95, 0.22f, 0.12f, 0.42f, 0.00f, 2.6f, 1.5f, 5f, 0.12f, 1.0f, 100f),
                };
                t.comboFlurry = new[]
                {
                    Step(84, 0.16f, 0.10f, 0.32f, 0.10f, 2.4f, 1.3f, 4f, 0.08f, 0.6f, 90f),
                    Step(133, 0.22f, 0.12f, 0.42f, 0.00f, 2.6f, 1.5f, 5f, 0.12f, 1.0f, 150f),
                };
                t.routeBCharge = false;
                t.comboB = new[]
                {
                    Step(60, 0.16f, 0.10f, 0.32f, 0.10f, 2.4f, 1.3f, 4f, 0.08f, 0.6f, 60f),
                    Step(95, 0.22f, 0.12f, 0.42f, 0.10f, 2.6f, 1.5f, 5f, 0.12f, 1.0f, 100f),
                    Step(120, 0.30f, 0.12f, 0.50f, 0.00f, 2.6f, 1.6f, 2f, 0.12f, 1.2f, 120f),
                };
            },
            skills = () => new[]
            {
                S("해머", "해머 2타 (느림, 경직치 높음). 2초 이상 한 방향으로 달리면 가속: 다음 공격이 돌진 강타", "중량", "2타 피해 +40%, 경직치 +50%", "지진", "3타째 추가, 내려찍기가 전방 일직선 충격파", 0f, 60f, 7f),
                S("돌격", "8m 뿔 돌진, 경로상 적을 밀쳐내고 도발 3초", "폭주 기관차", "누르는 동안 계속 달림, 방향 전환 가능 (스태미나 소모)", "충돌", "거리 5m, 부딪힌 적 기절 + 경직치 3배", 10f, 50f, 8f, 0.4f, 3f),
                S("발구르기", "주변 6m 잡몹 띄우기 + 보스 경직치", "여진", "1초 간격 충격파 2회 추가", "땅울림 도발", "범위 도발 + 주변 아군 받는 피해 20% 감소 4초", 12f, 40f, 6f, 1f),
                S("철갑 피부", "4초 받는 피해 40% 감소", "가시 갑주", "받은 피해를 주변 적에게 반사", "돌파", "이동 속도 +30%, 발동 즉시 돌격 쿨다운 초기화", 14f, 0f, 3f, 4f, 0.6f),
                S("전차 돌격", "8초 전차 모드: 이동 속도 증가, 부딪힌 적 피해 + 넉백 + 경직치", "파괴 전차", "잡몹 처치마다 지속 +0.5초", "뿔 일격", "장거리 돌진 1회: 보스 부위 거대 피해 + 경직 게이지 50%", 70f, 60f, 16f, 8f),
            },
        },
        new()
        {
            key = "Fox", name = "여우", role = Role.Dealer, color = new Color(0.95f, 0.55f, 0.2f), kit = typeof(FoxKit),
            skills = () => new[]
            {
                S("여우불", "조준 방향으로 약하게 유도되는 여우불 연발. 적중마다 구슬 1개 (최대 9)", "유도 여우불", "락온 대상 강한 유도, 피해 -15%", "구슬 차지", "누르고 있으면 구슬을 모아 관통 폭발탄 1발", 0f, 18f, 30f, 0.22f),
                S("여우불 폭발", "조준 지점 폭발", "연쇄 폭발", "작은 불꽃 3개가 튀어 추가 폭발", "도깨비불", "폭발 자리에 불 장판 4초", 8f, 70f, 25f, 1f, 3f),
                S("환영 분신", "분신을 남기고 6m 순간이동, 분신은 잡몹을 끌고 2초 후 폭발", "미끼", "분신 4초, 그동안 보스가 여우를 노리지 않음", "분신술", "분신이 3초간 기본 공격을 따라 함", 12f, 50f, 6f, 2f, 3f),
                S("홀림", "조준 대상 잡몹 3초 행동 불가, 보스는 받는 피해 +15% 5초", "현혹", "조준 지점 범위의 잡몹 전체", "여우의 저주", "보스 표식 +25%, 끝날 때 쌓인 피해의 10% 폭발", 14f, 0f, 25f, 3f, 0.15f),
                S("구미호 강림", "8초간 여우불이 주변 적에게 자동 발사, 이동 속도 증가", "여우비", "주변 넓은 지역에 여우불 비", "천호", "구슬 전부 소모, 거대 여우불 1발 (구슬 수 비례)", 60f, 25f, 60f, 8f),
            },
        },
        new()
        {
            key = "Rabbit", name = "토끼", role = Role.Healer, color = new Color(0.95f, 0.92f, 0.9f), kit = typeof(RabbitKit),
            reviveSpeed = 2f,
            tuning = t =>
            {
                t.moveSpeed = 6.5f;
                t.dashCost = 12f; // quick feet: about twice the dashes
            },
            skills = () => new[]
            {
                S("약병 투척", "착탄 범위 아군 치유, 적 피해", "명약", "치유량 +40%, 적 피해 -50%", "폭약병", "치유 없음, 피해 증가 + 투척 속도 증가", 0f, 20f, 20f, 0.6f, 8f),
                S("구급 도약", "조준한 아군(15m)에게 도약, 착지하며 치유", "연속 도약", "2회 충전", "착지 충격", "착지 시 주변 적 기절 1초", 10f, 0f, 15f, 0.5f, 25f),
                S("약초 뿌리기", "바닥에 약초 3개, 밟은 아군 치유 (자신 포함)", "만능 약초", "스태미나도 회복", "아드레날린", "이동·공격 속도 버프", 14f, 0f, 4f, 12f, 20f),
                S("연막", "조준 지점 연막 4초, 안으로 들어온 적 투사체 소멸", "안개 숨기", "안의 잡몹 행동 불가", "최루 연막", "안의 적 둔화 + 지속 피해", 14f, 10f, 20f, 4f, 4f),
                S("달토끼의 비약", "조준 지점 거대 약병: 범위 아군 대량 치유 + 다운 아군 즉시 부활", "불사의 비약", "초과 치유가 보호막, 5초간 받는 피해 감소", "떡방아", "거대 절구로 3회 내려찍기: 피해 + 치유", 70f, 90f, 20f, 1f, 60f),
            },
        },
        new()
        {
            key = "Rhino", name = "코뿔소", role = Role.Tank, color = new Color(0.55f, 0.55f, 0.6f), kit = typeof(RhinoKit),
            maxHp = 200f, melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.8f;
                t.combo = new[]
                {
                    Step(60, 0.16f, 0.10f, 0.32f, 0.10f, 2.4f, 1.3f, 4f, 0.08f, 0.6f, 60f),
                    Step(95, 0.22f, 0.12f, 0.42f, 0.00f, 2.6f, 1.5f, 5f, 0.12f, 1.0f, 100f),
                };
                t.comboFlurry = new[]
                {
                    Step(84, 0.16f, 0.10f, 0.32f, 0.10f, 2.4f, 1.3f, 4f, 0.08f, 0.6f, 90f),
                    Step(133, 0.22f, 0.12f, 0.42f, 0.00f, 2.6f, 1.5f, 5f, 0.12f, 1.0f, 150f),
                };
                t.routeBCharge = false;
                t.comboB = new[]
                {
                    Step(60, 0.16f, 0.10f, 0.32f, 0.10f, 2.4f, 1.3f, 4f, 0.08f, 0.6f, 60f),
                    Step(95, 0.22f, 0.12f, 0.42f, 0.10f, 2.6f, 1.5f, 5f, 0.12f, 1.0f, 100f),
                    Step(120, 0.30f, 0.12f, 0.50f, 0.00f, 2.6f, 1.6f, 2f, 0.12f, 1.2f, 120f),
                };
            },
            skills = () => new[]
            {
                S("해머", "해머 2타 (느림, 경직치 높음). 2초 이상 한 방향으로 달리면 가속: 다음 공격이 돌진 강타", "중량", "2타 피해 +40%, 경직치 +50%", "지진", "3타째 추가, 내려찍기가 전방 일직선 충격파", 0f, 60f, 7f),
                S("돌격", "8m 뿔 돌진, 경로상 적을 밀쳐내고 도발 3초", "폭주 기관차", "누르는 동안 계속 달림, 방향 전환 가능 (스태미나 소모)", "충돌", "거리 5m, 부딪힌 적 기절 + 경직치 3배", 10f, 50f, 8f, 0.4f, 3f),
                S("발구르기", "주변 6m 잡몹 띄우기 + 보스 경직치", "여진", "1초 간격 충격파 2회 추가", "땅울림 도발", "범위 도발 + 주변 아군 받는 피해 20% 감소 4초", 12f, 40f, 6f, 1f),
                S("철갑 피부", "4초 받는 피해 40% 감소", "가시 갑주", "받은 피해를 주변 적에게 반사", "돌파", "이동 속도 +30%, 발동 즉시 돌격 쿨다운 초기화", 14f, 0f, 3f, 4f, 0.6f),
                S("전차 돌격", "8초 전차 모드: 이동 속도 증가, 부딪힌 적 피해 + 넉백 + 경직치", "파괴 전차", "잡몹 처치마다 지속 +0.5초", "뿔 일격", "장거리 돌진 1회: 보스 부위 거대 피해 + 경직 게이지 50%", 70f, 60f, 16f, 8f),
            },
        },
        new()
        {
            key = "Fox", name = "여우", role = Role.Dealer, color = new Color(0.95f, 0.55f, 0.2f), kit = typeof(FoxKit),
            skills = () => new[]
            {
                S("여우불", "조준 방향으로 약하게 유도되는 여우불 연발. 적중마다 구슬 1개 (최대 9)", "유도 여우불", "락온 대상 강한 유도, 피해 -15%", "구슬 차지", "누르고 있으면 구슬을 모아 관통 폭발탄 1발", 0f, 18f, 30f, 0.22f),
                S("여우불 폭발", "조준 지점 폭발", "연쇄 폭발", "작은 불꽃 3개가 튀어 추가 폭발", "도깨비불", "폭발 자리에 불 장판 4초", 8f, 70f, 25f, 1f, 3f),
                S("환영 분신", "분신을 남기고 6m 순간이동, 분신은 잡몹을 끌고 2초 후 폭발", "미끼", "분신 4초, 그동안 보스가 여우를 노리지 않음", "분신술", "분신이 3초간 기본 공격을 따라 함", 12f, 50f, 6f, 2f, 3f),
                S("홀림", "조준 대상 잡몹 3초 행동 불가, 보스는 받는 피해 +15% 5초", "현혹", "조준 지점 범위의 잡몹 전체", "여우의 저주", "보스 표식 +25%, 끝날 때 쌓인 피해의 10% 폭발", 14f, 0f, 25f, 3f, 0.15f),
                S("구미호 강림", "8초간 여우불이 주변 적에게 자동 발사, 이동 속도 증가", "여우비", "주변 넓은 지역에 여우불 비", "천호", "구슬 전부 소모, 거대 여우불 1발 (구슬 수 비례)", 60f, 25f, 60f, 8f),
            },
        },
        new()
        {
            key = "Rabbit", name = "토끼", role = Role.Healer, color = new Color(0.95f, 0.92f, 0.9f), kit = typeof(RabbitKit),
            reviveSpeed = 2f,
            tuning = t =>
            {
                t.moveSpeed = 6.5f;
                t.dashCost = 12f; // quick feet: about twice the dashes
            },
            skills = () => new[]
            {
                S("약병 투척", "착탄 범위 아군 치유, 적 피해", "명약", "치유량 +40%, 적 피해 -50%", "폭약병", "치유 없음, 피해 증가 + 투척 속도 증가", 0f, 20f, 20f, 0.6f, 8f),
                S("구급 도약", "조준한 아군(15m)에게 도약, 착지하며 치유", "연속 도약", "2회 충전", "착지 충격", "착지 시 주변 적 기절 1초", 10f, 0f, 15f, 0.5f, 25f),
                S("약초 뿌리기", "바닥에 약초 3개, 밟은 아군 치유 (자신 포함)", "만능 약초", "스태미나도 회복", "아드레날린", "이동·공격 속도 버프", 14f, 0f, 4f, 12f, 20f),
                S("연막", "조준 지점 연막 4초, 안으로 들어온 적 투사체 소멸", "안개 숨기", "안의 잡몹 행동 불가", "최루 연막", "안의 적 둔화 + 지속 피해", 14f, 10f, 20f, 4f, 4f),
                S("달토끼의 비약", "조준 지점 거대 약병: 범위 아군 대량 치유 + 다운 아군 즉시 부활", "불사의 비약", "초과 치유가 보호막, 5초간 받는 피해 감소", "떡방아", "거대 절구로 3회 내려찍기: 피해 + 치유", 70f, 90f, 20f, 1f, 60f),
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
        if (spec.tuning != null)
        {
            string name = $"PlayerTuning_{spec.key}";
            bool newTuning = !AssetDatabase.LoadAssetAtPath<PlayerTuning>($"Assets/_Project/Tuning/{name}.asset");
            tuning = Tuning<PlayerTuning>(name);
            if (newTuning)
            {
                spec.tuning(tuning);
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
        if (spec.melee) go.AddComponent<PlayerCombat>();
        go.AddComponent(spec.kit);
        go.AddComponent<PlayerAugments>();
        go.AddComponent<LockOn>();
        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
    }
}
