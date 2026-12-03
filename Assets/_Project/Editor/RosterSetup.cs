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
        /// <summary>Rifle users (owl): fire profiles for a new prefab's RifleWeapon; null = no rifle.</summary>
        public Action<RifleWeapon> rifle;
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
        MothSpec(),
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
                S("도발 포효", "8m 안 적 도발, 보스 어그로 4초 고정", "수호의 포효", "주변 아군에게 보호막 (최대 HP 15%)", "분노", "도발 중 받은 피해에 비례해 공격력 증가", 12f, 0f, 8f, 4f, 0.15f),
                S("방패 돌진", "방패 전개 중 대시하면 5m 돌진, 부딪힌 적 기절 (Space, 강화 Ctrl+Space)", "밀쳐내기", "돌진 끝에 주변 잡몹을 밀쳐내고 기절", "철벽", "방패 돌진 대신 방패 전개로 막는 양 1.5배", 8f, 30f, 5f, 0.3f, 3f),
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
        new()
        {
            key = "Turtle", name = "거북", role = Role.Tank, color = new Color(0.35f, 0.6f, 0.45f), kit = typeof(TurtleKit),
            maxHp = 200f, melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.2f;
                t.combo = new[]
                {
                    Step(35, 0.12f, 0.08f, 0.25f, 0.08f, 2.8f, 1.2f, 2f, 0.06f, 0.4f, 40f),
                    Step(40, 0.12f, 0.08f, 0.25f, 0.08f, 2.8f, 1.2f, 2f, 0.06f, 0.4f, 40f),
                    Step(60, 0.18f, 0.10f, 0.40f, 0.00f, 3.0f, 1.4f, 3f, 0.10f, 0.8f, 70f),
                };
                t.comboFlurry = t.combo;
                t.routeBCharge = false;
                t.comboB = t.combo;
            },
            skills = () => new[]
            {
                S("정권 찌르기", "물을 두른 정권 3타 (리치가 긺). 우클릭 웅크리기: 전방위 피해 80% 감소, 이동 불가, 스태미나 소모", "방진", "적중마다 자신에게 보호막 소량", "물살", "웅크리는 동안 물이 차오르고, 우클릭을 놓으면 주변 피해 + 기절 (차지 비례)", 0f, 70f, 3.5f, 0f, 5f),
                S("물의 벽", "전방 6m 벽 6초: 적 투사체 차단, 통과한 적 둔화", "성채", "벽이 반원형으로 아군을 감쌈", "밀물", "벽이 앞으로 밀려가며 잡몹을 밀어내고 피해", 12f, 40f, 6f, 6f),
                S("보호 거품", "조준한 아군(없으면 자신)에게 보호막", "연쇄 거품", "주변 아군 전원에게 약한 보호막", "반사 거품", "보호막이 깨질 때 주변 적 피해 + 넉백", 10f, 0f, 20f, 8f, 40f),
                S("등껍질 울림", "10m 도발 5초, 자신 받는 피해 20% 감소", "단단한 등껍질", "도발 중 받은 피해의 30%를 보호막으로 전환", "등껍질 회전", "도발 끝에 등껍질 회전 돌진 (피해 + 넉백)", 12f, 50f, 10f, 5f, 0.8f),
                S("심해의 결계", "반경 8m 돔 8초: 안의 아군 받는 피해 50% 감소 + 지속 회복", "불침 결계", "피해 감소 70%, 대신 거북 이동 불가", "대해일", "결계 대신 전방 거대 파도: 광역 넉백 + 피해 + 경직치", 70f, 90f, 8f, 8f, 12f),
            },
        },
        new()
        {
            key = "Tiger", name = "호랑이", role = Role.Dealer, color = new Color(0.95f, 0.65f, 0.15f), kit = typeof(TigerKit),
            melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.6f;
                t.combo = new[]
                {
                    Step(45, 0.20f, 0.10f, 0.35f, 0.10f, 3.0f, 1.6f, 3f, 0.10f, 0.6f, 40f),
                    Step(55, 0.22f, 0.10f, 0.38f, 0.10f, 3.0f, 1.6f, 3f, 0.10f, 0.7f, 50f),
                    Step(90, 0.30f, 0.12f, 0.50f, 0.00f, 3.2f, 1.8f, 4f, 0.14f, 1.1f, 90f),
                };
                t.comboFlurry = t.combo;
                t.routeBCharge = true;
                t.chargeTime = 1.2f;
                t.chargedPartBonus = 2f;
                t.chargedStrike = Step(200, 0.10f, 0.12f, 0.50f, 0.00f, 3.4f, 2.0f, 5f, 0.18f, 1.5f, 250f);
            },
            skills = () => new[]
            {
                S("대도", "대도 3타 (느림, 타당 피해 큼). 적중마다 기합이 쌓여 차지와 공격이 빨라지고, 피격되면 줄어듦", "발도술", "잠시 쉬면 납도, 납도 상태의 첫 타가 순간 전진 + 치명타", "차지 참격", "길게 눌러 차지 참격, 부위 피해 2배", 0f, 80f, 4f),
                S("범 도약", "조준 대상에게 도약해 내려 벰", "맹호", "착지 후 1회 추가 도약 가능", "일도양단", "도약 대신 전방 일직선 돌파 참격 (관통)", 9f, 70f, 10f),
                S("호랑이 기백", "5초 차지 속도 2배", "투지", "지속 중 피격될수록 공격력 증가", "피의 칼날", "지속 중 적중마다 체력 흡수", 14f, 0f, 3f, 5f, 4f),
                S("회전 베기", "360도 참격", "폭풍 베기", "회전 3회, 이동 가능", "충격 베기", "전방 넓은 부채꼴, 큰 경직치", 10f, 60f, 3.5f),
                S("백호 강림", "8초간 모든 차지가 즉시, 공격 속도와 범위 증가", "백호난무", "지속 중 참격마다 검기 발사 (원거리)", "일섬", "3초 차지 후 전방을 가로지르는 일섬, 부위 초거대 피해 (차지 중 받는 피해 50% 감소)", 60f, 50f, 20f, 8f),
            },
        },
        new()
        {
            key = "Owl", name = "부엉이", role = Role.Healer, color = new Color(0.55f, 0.45f, 0.35f), kit = typeof(OwlKit),
            rifle = r =>
            {
                r.auto = new RifleWeapon.FireProfile
                {
                    name = "치유 볼트", damage = 24f, interval = 0.35f, automatic = false, burst = 1,
                    magazine = 8, reloadTime = 1.6f, zoomFov = 35f, hipSpread = 1.5f, aimSpread = 0.2f, weakPointBonus = 1f,
                };
                r.marksman = new RifleWeapon.FireProfile
                {
                    name = "정밀 사격", damage = 30f, interval = 0.35f, automatic = false, burst = 1,
                    magazine = 8, reloadTime = 1.6f, zoomFov = 22f, hipSpread = 2f, aimSpread = 0.05f, weakPointBonus = 1.6f,
                };
                r.burstFire = new RifleWeapon.FireProfile
                {
                    name = "확산 볼트", damage = 10f, interval = 0.45f, automatic = true, burst = 1,
                    magazine = 0, reloadTime = 0f, zoomFov = 0f, hipSpread = 1.5f, aimSpread = 1.5f, weakPointBonus = 1f,
                };
            },
            skills = () => new[]
            {
                S("치유 볼트", "반자동 석궁, 탄창 8, 줌 가능. 아군을 맞히면 치유 (다운된 아군은 부활 진행), 적은 피해", "정밀 사격", "줌 명중 시 치유 2배, 약점 피해 증가", "확산 볼트", "줌 불가, 장전 없음, 착탄 지점 소범위 치유/피해", 0f, 12f, 3f, 0f, 18f),
                S("수면 다트", "잡몹 3초 수면 (피해 받으면 깸), 보스는 공격 간격 증가", "전염 수면", "주변 잡몹에게 번짐", "각성 다트", "아군에게 쏘면 공격·이동 속도 버프", 12f, 0f, 40f, 3f, 1.4f),
                S("깃털 보호막", "조준한 아군(없으면 자신)에게 보호막", "깃털 폭풍", "보호막이 깨질 때 주변 적 넉백", "지혜의 눈", "보호막 대상 치명타 확률 증가", 10f, 0f, 30f, 6f, 40f),
                S("올빼미 눈", "5초간 적 약점 표시 + 팀 약점 피해 증가", "예지", "대신 5초간 보스 공격 예고 시간 +0.3초", "표적 지정", "조준 대상 1체 받는 피해 +20%", 16f, 0f, 60f, 5f, 0.25f),
                S("만월", "날아올라 6초간 공중 조준, 모든 사격이 범위 치유/피해", "달빛 비", "넓은 범위 지속 치유", "심판의 볼트", "단일 볼트: 아군이면 완전 회복 + 2초 무적, 적이면 거대 피해", 70f, 30f, 60f, 6f, 25f),
            },
        },
        new()
        {
            key = "Turtle", name = "거북", role = Role.Tank, color = new Color(0.35f, 0.6f, 0.45f), kit = typeof(TurtleKit),
            maxHp = 200f, melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.2f;
                t.combo = new[]
                {
                    Step(35, 0.12f, 0.08f, 0.25f, 0.08f, 2.8f, 1.2f, 2f, 0.06f, 0.4f, 40f),
                    Step(40, 0.12f, 0.08f, 0.25f, 0.08f, 2.8f, 1.2f, 2f, 0.06f, 0.4f, 40f),
                    Step(60, 0.18f, 0.10f, 0.40f, 0.00f, 3.0f, 1.4f, 3f, 0.10f, 0.8f, 70f),
                };
                t.comboFlurry = t.combo;
                t.routeBCharge = false;
                t.comboB = t.combo;
            },
            skills = () => new[]
            {
                S("정권 찌르기", "물을 두른 정권 3타 (리치가 긺). 우클릭 웅크리기: 전방위 피해 80% 감소, 이동 불가, 스태미나 소모", "방진", "적중마다 자신에게 보호막 소량", "물살", "웅크리는 동안 물이 차오르고, 우클릭을 놓으면 주변 피해 + 기절 (차지 비례)", 0f, 70f, 3.5f, 0f, 5f),
                S("물의 벽", "전방 6m 벽 6초: 적 투사체 차단, 통과한 적 둔화", "성채", "벽이 반원형으로 아군을 감쌈", "밀물", "벽이 앞으로 밀려가며 잡몹을 밀어내고 피해", 12f, 40f, 6f, 6f),
                S("보호 거품", "조준한 아군(없으면 자신)에게 보호막", "연쇄 거품", "주변 아군 전원에게 약한 보호막", "반사 거품", "보호막이 깨질 때 주변 적 피해 + 넉백", 10f, 0f, 20f, 8f, 40f),
                S("등껍질 울림", "10m 도발 5초, 자신 받는 피해 20% 감소", "단단한 등껍질", "도발 중 받은 피해의 30%를 보호막으로 전환", "등껍질 회전", "도발 끝에 등껍질 회전 돌진 (피해 + 넉백)", 12f, 50f, 10f, 5f, 0.8f),
                S("심해의 결계", "반경 8m 돔 8초: 안의 아군 받는 피해 50% 감소 + 지속 회복", "불침 결계", "피해 감소 70%, 대신 거북 이동 불가", "대해일", "결계 대신 전방 거대 파도: 광역 넉백 + 피해 + 경직치", 70f, 90f, 8f, 8f, 12f),
            },
        },
        new()
        {
            key = "Tiger", name = "호랑이", role = Role.Dealer, color = new Color(0.95f, 0.65f, 0.15f), kit = typeof(TigerKit),
            melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.6f;
                t.combo = new[]
                {
                    Step(45, 0.20f, 0.10f, 0.35f, 0.10f, 3.0f, 1.6f, 3f, 0.10f, 0.6f, 40f),
                    Step(55, 0.22f, 0.10f, 0.38f, 0.10f, 3.0f, 1.6f, 3f, 0.10f, 0.7f, 50f),
                    Step(90, 0.30f, 0.12f, 0.50f, 0.00f, 3.2f, 1.8f, 4f, 0.14f, 1.1f, 90f),
                };
                t.comboFlurry = t.combo;
                t.routeBCharge = true;
                t.chargeTime = 1.2f;
                t.chargedPartBonus = 2f;
                t.chargedStrike = Step(200, 0.10f, 0.12f, 0.50f, 0.00f, 3.4f, 2.0f, 5f, 0.18f, 1.5f, 250f);
            },
            skills = () => new[]
            {
                S("대도", "대도 3타 (느림, 타당 피해 큼). 적중마다 기합이 쌓여 차지와 공격이 빨라지고, 피격되면 줄어듦", "발도술", "잠시 쉬면 납도, 납도 상태의 첫 타가 순간 전진 + 치명타", "차지 참격", "길게 눌러 차지 참격, 부위 피해 2배", 0f, 80f, 4f),
                S("범 도약", "조준 대상에게 도약해 내려 벰", "맹호", "착지 후 1회 추가 도약 가능", "일도양단", "도약 대신 전방 일직선 돌파 참격 (관통)", 9f, 70f, 10f),
                S("호랑이 기백", "5초 차지 속도 2배", "투지", "지속 중 피격될수록 공격력 증가", "피의 칼날", "지속 중 적중마다 체력 흡수", 14f, 0f, 3f, 5f, 4f),
                S("회전 베기", "360도 참격", "폭풍 베기", "회전 3회, 이동 가능", "충격 베기", "전방 넓은 부채꼴, 큰 경직치", 10f, 60f, 3.5f),
                S("백호 강림", "8초간 모든 차지가 즉시, 공격 속도와 범위 증가", "백호난무", "지속 중 참격마다 검기 발사 (원거리)", "일섬", "3초 차지 후 전방을 가로지르는 일섬, 부위 초거대 피해 (차지 중 받는 피해 50% 감소)", 60f, 50f, 20f, 8f),
            },
        },
        new()
        {
            key = "Owl", name = "부엉이", role = Role.Healer, color = new Color(0.55f, 0.45f, 0.35f), kit = typeof(OwlKit),
            rifle = r =>
            {
                r.auto = new RifleWeapon.FireProfile
                {
                    name = "치유 볼트", damage = 24f, interval = 0.35f, automatic = false, burst = 1,
                    magazine = 8, reloadTime = 1.6f, zoomFov = 35f, hipSpread = 1.5f, aimSpread = 0.2f, weakPointBonus = 1f,
                };
                r.marksman = new RifleWeapon.FireProfile
                {
                    name = "정밀 사격", damage = 30f, interval = 0.35f, automatic = false, burst = 1,
                    magazine = 8, reloadTime = 1.6f, zoomFov = 22f, hipSpread = 2f, aimSpread = 0.05f, weakPointBonus = 1.6f,
                };
                r.burstFire = new RifleWeapon.FireProfile
                {
                    name = "확산 볼트", damage = 10f, interval = 0.45f, automatic = true, burst = 1,
                    magazine = 0, reloadTime = 0f, zoomFov = 0f, hipSpread = 1.5f, aimSpread = 1.5f, weakPointBonus = 1f,
                };
            },
            skills = () => new[]
            {
                S("치유 볼트", "반자동 석궁, 탄창 8, 줌 가능. 아군을 맞히면 치유 (다운된 아군은 부활 진행), 적은 피해", "정밀 사격", "줌 명중 시 치유 2배, 약점 피해 증가", "확산 볼트", "줌 불가, 장전 없음, 착탄 지점 소범위 치유/피해", 0f, 12f, 3f, 0f, 18f),
                S("수면 다트", "잡몹 3초 수면 (피해 받으면 깸), 보스는 공격 간격 증가", "전염 수면", "주변 잡몹에게 번짐", "각성 다트", "아군에게 쏘면 공격·이동 속도 버프", 12f, 0f, 40f, 3f, 1.4f),
                S("깃털 보호막", "조준한 아군(없으면 자신)에게 보호막", "깃털 폭풍", "보호막이 깨질 때 주변 적 넉백", "지혜의 눈", "보호막 대상 치명타 확률 증가", 10f, 0f, 30f, 6f, 40f),
                S("올빼미 눈", "5초간 적 약점 표시 + 팀 약점 피해 증가", "예지", "대신 5초간 보스 공격 예고 시간 +0.3초", "표적 지정", "조준 대상 1체 받는 피해 +20%", 16f, 0f, 60f, 5f, 0.25f),
                S("만월", "날아올라 6초간 공중 조준, 모든 사격이 범위 치유/피해", "달빛 비", "넓은 범위 지속 치유", "심판의 볼트", "단일 볼트: 아군이면 완전 회복 + 2초 무적, 적이면 거대 피해", 70f, 30f, 60f, 6f, 25f),
            },
        },
        new()
        {
            key = "Dragon", name = "용", role = Role.Tank, color = new Color(0.75f, 0.2f, 0.15f), kit = typeof(DragonKit),
            maxHp = 200f, melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.6f;
                t.combo = new[]
                {
                    Step(40, 0.14f, 0.08f, 0.28f, 0.08f, 2.6f, 1.3f, 2f, 0.07f, 0.5f, 40f),
                    Step(45, 0.14f, 0.08f, 0.28f, 0.08f, 2.6f, 1.3f, 2f, 0.07f, 0.5f, 40f),
                    Step(70, 0.22f, 0.12f, 0.45f, 0.00f, 3.2f, 2.2f, 2f, 0.10f, 0.9f, 80f),
                };
                t.comboFlurry = t.combo;
                t.routeBCharge = false;
                t.comboB = new[]
                {
                    Step(40, 0.14f, 0.08f, 0.28f, 0.08f, 2.6f, 1.3f, 2f, 0.07f, 0.5f, 40f),
                    Step(45, 0.14f, 0.08f, 0.28f, 0.08f, 2.6f, 1.3f, 2f, 0.07f, 0.5f, 40f),
                    Step(110, 0.26f, 0.12f, 0.50f, 0.00f, 4.0f, 2.6f, 2f, 0.12f, 1.1f, 110f),
                };
            },
            skills = () => new[]
            {
                S("발톱", "발톱 2타 → 꼬리 휩쓸기. 받거나 막은 피해가 열기(0~100)로 쌓임", "화염 발톱", "공격 속도 증가, 적중마다 체력 흡수", "꼬리 강타", "3타 피해와 리치 증가", 0f, 0f, 3f, 0f, 4f),
                S("화염 숨결", "전방 부채꼴 브레스 2초. 열기 50 이상이면 소모하고 피해 2배", "지옥불", "브레스 자리에 불 장판 4초", "집중 화염", "일직선 장거리, 부위 피해 증가", 9f, 10f, 12f, 2f),
                S("날개 감싸기", "2초 전방위 피해 60% 감소, 막은 피해만큼 열기", "수호 날개", "날개를 펼쳐 주변 아군도 피해 감소", "폭열", "종료 시 막은 피해에 비례한 주변 폭발", 12f, 30f, 0f, 2f),
                S("용의 위압", "10m 도발 4초", "위압", "도발 중 주변 아군 받는 피해 20% 감소", "급강하", "지정 지점으로 도약해 착지하며 도발 + 범위 피해", 12f, 60f, 10f, 4f),
                S("용화", "8초 용 형태: HP 30% 회복, 기본 공격이 브레스, 받는 피해 50% 감소", "불멸의 비늘", "지속 중 HP가 1 아래로 내려가지 않음", "대화염", "변신 대신 날아올라 넓은 지역 화염 폭격, 열기 비례 피해", 70f, 15f, 10f, 8f),
            },
        },
        new()
        {
            key = "Shark", name = "상어", role = Role.Dealer, color = new Color(0.4f, 0.5f, 0.65f), kit = typeof(SharkKit),
            melee = true,
            tuning = t =>
            {
                t.moveSpeed = 6.2f;
                t.combo = new[]
                {
                    Step(35, 0.12f, 0.08f, 0.25f, 0.08f, 3.4f, 1.0f, 2f, 0.06f, 0.4f, 30f),
                    Step(35, 0.12f, 0.08f, 0.25f, 0.08f, 3.4f, 1.0f, 2f, 0.06f, 0.4f, 30f),
                    Step(55, 0.16f, 0.10f, 0.35f, 0.00f, 3.6f, 1.1f, 3f, 0.08f, 0.6f, 50f),
                };
                t.comboFlurry = new[]
                {
                    Step(24, 0.08f, 0.06f, 0.18f, 0.06f, 3.4f, 1.0f, 1.5f, 0.04f, 0.3f, 20f),
                    Step(24, 0.08f, 0.06f, 0.18f, 0.06f, 3.4f, 1.0f, 1.5f, 0.04f, 0.3f, 20f),
                    Step(24, 0.08f, 0.06f, 0.18f, 0.06f, 3.4f, 1.0f, 1.5f, 0.04f, 0.3f, 20f),
                    Step(24, 0.08f, 0.06f, 0.18f, 0.06f, 3.4f, 1.0f, 1.5f, 0.04f, 0.3f, 20f),
                    Step(40, 0.12f, 0.08f, 0.30f, 0.00f, 3.6f, 1.1f, 2f, 0.06f, 0.5f, 40f),
                };
                t.routeBCharge = false;
                t.comboB = t.combo;
            },
            skills = () => new[]
            {
                S("작살 찌르기", "긴 리치의 작살 3타. HP 50% 이하 적에게 피해 +20% (피 냄새)", "연속 찌르기", "빠른 5타", "투척", "작살 투척(관통)으로 변경, 다시 누르면 당겨서 회수하며 경로 피해", 0f, 45f, 14f),
                S("작살 갈고리", "잡몹은 끌어오고, 보스에 맞으면 자신이 끌려감", "추격", "적중 시 쿨다운 50% 감소", "그물 작살", "관통하며 여러 잡몹을 한데 끌어옴", 8f, 30f, 14f),
                S("지중 잠행", "3초간 땅속 헤엄 (피격 불가, 빠른 이동), 솟구치며 피해", "급습", "솟구치기 범위·피해 증가, 잡몹 띄우기", "회유", "지속 5초, 잠행 중 HP·스태미나 회복", 14f, 60f, 3f, 3f, 8f),
                S("물어뜯기", "대상에게 출혈, 피 냄새 대상은 2배", "피의 광란", "출혈 대상 처치 시 쿨다운 초기화", "깊은 상처", "보스 출혈 피해 증가", 10f, 30f, 3f, 4f),
                S("심해의 포식자", "반경 10m 바닥이 8초간 바다로 변함, 그 안에서 잠행 쿨다운 없음", "소용돌이", "중앙 소용돌이가 잡몹을 빨아들임", "메갈로돈", "거대 상어가 한 번 솟구쳐 삼킴 (보스 거대 피해, 잡몹 처치)", 60f, 80f, 16f, 8f),
            },
        },
        new()
        {
            key = "Panda", name = "판다", role = Role.Healer, color = new Color(0.92f, 0.92f, 0.92f), kit = typeof(PandaKit),
            maxHp = 170f, melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.6f;
                t.combo = new[]
                {
                    Step(30, 0.12f, 0.08f, 0.25f, 0.08f, 2.4f, 1.3f, 2f, 0.06f, 0.4f, 40f),
                    Step(30, 0.12f, 0.08f, 0.25f, 0.08f, 2.4f, 1.3f, 2f, 0.06f, 0.4f, 40f),
                    Step(45, 0.16f, 0.10f, 0.35f, 0.00f, 2.6f, 1.5f, 3f, 0.08f, 0.7f, 60f),
                };
                t.comboFlurry = new[]
                {
                    Step(20, 0.08f, 0.06f, 0.16f, 0.06f, 2.4f, 1.2f, 1.5f, 0.04f, 0.3f, 25f),
                    Step(20, 0.08f, 0.06f, 0.16f, 0.06f, 2.4f, 1.2f, 1.5f, 0.04f, 0.3f, 25f),
                    Step(20, 0.08f, 0.06f, 0.16f, 0.06f, 2.4f, 1.2f, 1.5f, 0.04f, 0.3f, 25f),
                    Step(20, 0.08f, 0.06f, 0.16f, 0.06f, 2.4f, 1.2f, 1.5f, 0.04f, 0.3f, 25f),
                    Step(35, 0.12f, 0.08f, 0.30f, 0.00f, 2.6f, 1.4f, 2f, 0.06f, 0.6f, 50f),
                };
                t.routeBCharge = false;
                t.comboB = t.combo;
            },
            skills = () => new[]
            {
                S("장타", "장타 3타. 적중마다 주변 5m 아군 치유 + 기 충전, 기가 가득 차면 다음 스킬 치유 2배", "연환장", "빠른 5타 (치유 빈도 증가)", "발경", "3타째 장풍 발사, 아군을 통과하면 치유", 0f, 30f, 10f, 0f, 3f),
                S("기공 파동", "주변 6m 파동: 적 넉백 + 아군 치유", "정화 파동", "치유량 증가 + 아군 스태미나 회복", "진각", "적 기절 + 보스 경직치", 10f, 30f, 6f, 0f, 25f),
                S("구르기", "앞으로 굴러 돌진, 부딪힌 적 피해, 아군과 부딪히면 둘 다 보호막", "데굴데굴", "2회 충전", "바위 구르기", "크기·넉백 증가", 12f, 35f, 8f, 0f, 25f),
                S("대나무 심기", "치유 포탑 30초: 반경 6m 아군 체력 지속 회복 (동시에 1개)", "활력", "지속 회복량 증가", "생기", "치유받은 아군 5초간 공격 속도 증가", 30f, 0f, 8f, 30f, 6f),
                S("천지 기공", "6초 기 폭주: 모든 공격이 광역 치유 파동, 받는 피해 30% 감소", "만물 회생", "범위 안 다운 아군 부활 + 치유량 증가", "백보신권", "거대 장풍 1발: 보스 경직 대량 + 경로상 아군 완전 회복", 70f, 150f, 25f, 6f, 15f),
            },
        },
        new()
        {
            key = "Bat", name = "박쥐", role = Role.Healer, color = new Color(0.35f, 0.25f, 0.45f), kit = typeof(BatKit),
            skills = () => new[]
            {
                S("음파탄", "중거리 음파탄, 적중 피해의 20%로 자신·링크 아군 치유", "공명", "음파가 적 사이를 최대 3회 튕김", "초음파", "길게 눌러 지속 빔, 흡혈 증가, 이동 느림", 0f, 16f, 18f, 0.3f),
                S("흡혈 링크", "조준한 적과 가장 가까운 아군을 5초 연결, 매초 적 피해만큼 아군 치유", "이중 링크", "아군 2명에게 나눔", "포식", "적 피해 2배, 치유는 자신만", 10f, 15f, 20f, 5f),
                S("박쥐 떼", "2초간 박쥐 떼로 흩어져 이동 (피격 불가)", "피의 박쥐", "경로상 적 흡혈", "구원 비행", "도착 지점의 다운 아군 부활 진행 50%", 12f, 10f, 0f, 2f),
                S("반향 탐지", "적 약점 노출 + 팀 약점 피해 증가", "소리 벽", "전방 음파 벽 3초, 투사체 차단", "비명", "범위 잡몹 2초 행동 불가", 14f, 0f, 8f, 5f, 0.2f),
                S("핏빛 달", "반경 12m 8초: 모든 적 지속 피해, 총 피해만큼 아군 전원 분배 치유", "피의 계약", "초과 치유가 보호막", "흡혈귀", "자신만 대상: 흡혈 100% + 공중 전투", 70f, 15f, 12f, 8f),
            },
        },
        new()
        {
            key = "Lion", name = "사자", role = Role.Tank, color = new Color(0.85f, 0.65f, 0.3f), kit = typeof(LionKit),
            maxHp = 200f, melee = true,
            tuning = t =>
            {
                t.moveSpeed = 5.8f;
                t.combo = new[]
                {
                    Step(40, 0.14f, 0.08f, 0.28f, 0.08f, 3.2f, 1.1f, 2.5f, 0.07f, 0.5f, 50f),
                    Step(45, 0.14f, 0.08f, 0.28f, 0.08f, 3.2f, 1.1f, 2.5f, 0.07f, 0.5f, 50f),
                    Step(65, 0.20f, 0.10f, 0.40f, 0.00f, 3.4f, 1.2f, 3f, 0.10f, 0.8f, 80f),
                };
                t.comboFlurry = t.combo;
                t.routeBCharge = false;
                t.comboB = t.combo;
            },
            skills = () => new[]
            {
                S("창술", "창 3타. 8m 안 아군 1명당 받는 피해 -5% (왕의 곁)", "돌격 창술", "3타째 전진 찌르기 (관통)", "수호 창술", "적중마다 주변 아군 보호막 소량", 0f, 50f, 4f, 0f, 6f),
                S("사자후", "전방 부채꼴 도발 4초 + 잡몹 경직", "대포효", "원형 범위로 확대", "위엄", "도발 대상 받는 피해 +15%", 10f, 0f, 8f, 4f),
                S("전장의 깃발", "깃발 8초: 주변 아군 공격력 +15%", "진군의 깃발", "공격·이동 속도도 증가", "수호의 깃발", "공격력 대신 받는 피해 -20% + 재생", 16f, 0f, 8f, 8f, 0.15f),
                S("곁으로", "가장 가까운 아군 옆으로 돌진, 둘 다 보호막", "맹세", "5초간 그 아군이 받는 피해의 절반을 사자가 대신 받음", "합격", "5초간 둘 다 공격력 증가", 14f, 0f, 15f, 5f, 40f),
                S("왕의 행진", "10초간 주변 아군 공격력 증가 + 받는 피해 감소", "왕의 가호", "지속 중 아군이 다운되지 않음 (HP 1 유지)", "사자왕", "자신에게 집중: 공격력·방어 증가, 모든 공격에 도발", 70f, 0f, 10f, 10f),
            },
        },
    };

    static Spec MothSpec() => new()
    {
        key = "Moth", name = "월광 나방", role = Role.Healer,
        color = new Color(.43f, .40f, .68f), kit = typeof(MothKit), maxHp = 145f,
        skills = () => new[]
        {
            S("초승침", "조준한 부위에 달빛침을 꽂아 8초간 인분을 최대 3개 남긴다.",
                "겹날개", "같은 부위에 두 번 연속 명중하면 인분이 3개 쌓인다.",
                "꿀이슬", "명중한 부위 주변의 아군을 조금 회복한다.", 0, 19, 34, .39f, 6),
            S("월흔 파열", "가장 최근에 표식한 부위를 다시 타격한다. 인분을 모두 소모해 개수당 피해가 증가한다. 표식이 없으면 조준 지점에서 폭발한다.",
                "메아리", "인분을 소모하면 잠시 후 그 자리에 작은 폭발이 한 번 더 일어난다.",
                "달샘", "인분을 소모한 지점에서 주변 아군을 회복한다.", 6, 34, 36, .33f, 14),
            S("비단 도약", "이동 방향으로 짧게 활공한다. 출발 순간 피격을 회피한다.",
                "긴 항해", "활공 거리가 3m 늘어나고 회피 시간이 길어진다.",
                "인분 꼬리", "출발 지점에 남은 인분이 아군을 즉시 회복한다.", 8, 0, 7, .32f, 21),
            S("포근한 인분", "시전자 주위에 회복 인분을 세 번 뿌린다. 아군 영웅과 AI 모두 회복한다.",
                "넓은 날개", "회복 반경이 2m 늘어나고 회복량이 증가한다.",
                "화분폭풍", "각 회복 파동이 같은 범위의 적에게도 피해를 준다.", 12, 12, 6, .62f, 14),
            S("월식 궤도", "표식 또는 조준 지점에 달 두 개가 차례로 떨어진 뒤 광선이 해당 지점을 꿰뚫는다.",
                "삼중 궤도", "마지막 광선에 앞서 세 번째 달이 떨어진다.",
                "은빛 보호", "달이 떨어질 때마다 궤도 안 아군도 회복한다.", 40, 68, 38, .42f, 16)
        }
    };

    public static NetworkObject BuildMoth(AugmentLibrary augments) => Setup(MothSpec(), augments);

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
        bool built = !AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (built) Build(spec, path);

        var root = PrefabUtility.LoadPrefabContents(path);
        if (built && spec.rifle != null) spec.rifle(root.GetComponent<RifleWeapon>());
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
        if (spec.rifle != null) go.AddComponent<RifleWeapon>();
        go.AddComponent(spec.kit);
        go.AddComponent<PlayerAugments>();
        go.AddComponent<LockOn>();
        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
    }
}

