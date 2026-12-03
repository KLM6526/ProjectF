using UnityEngine;
using UnityEngine.InputSystem;

public partial class GuardianMatch
{
    static readonly Color BlueInk = new(.27f, .91f, .93f), RedInk = new(1f, .43f, .36f),
        VioletInk = new(.85f, .63f, 1f), GoldInk = new(1f, .83f, .44f),
        PanelInk = new(.039f, .071f, .114f, .94f), DimInk = new(.14f, .22f, .30f, .94f);
    GuardianOverlayCanvas _arenaCanvas;
    Texture2D _navigationMap;
    FoundryWindVent[] _mapVents;
    static readonly string[] PointLetters = { "A", "B", "C" };

    void LateUpdate()
    {
        if (!IsServerInitialized || !RunManager.Instance || KeyBindingsMenu.IsOpen ||
            RunManager.Instance.Phase == RunPhase.Lobby || (!Active && !Rules.Finished))
        {
            _arenaCanvas?.Hide();
            return;
        }
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        if (scale <= 0) return;
        float width = Screen.width / scale, height = Screen.height / scale;
        _arenaCanvas ??= new GuardianOverlayCanvas(font);
        _arenaCanvas.Begin(scale);
        try
        {
            if (Rules.Finished) { Results(width, height); return; }
            if (!Active) return;
            HealthLabels(scale);
            float mid = width * .5f;
            Box(mid - 235, 12, 470, 68, PanelInk);
            TeamScore(mid - 224, 0);
            TeamScore(mid + 92, 1);
            string phase = Rules.AttackingTeam < 0 ? "거점 쟁탈" : Rules.AttackingTeam == 0 ? "가디언 공격" : "가디언 방어";
            Ink(mid - 82, 17, 164, 27, phase, 21, Color.white);
            string phaseDetail = Rules.AttackingTeam < 0 ? "파워 100 달성" : $"{Mathf.Max(0, Mathf.CeilToInt(_rampageEnd - Time.time))}초 남음";
            Ink(mid - 75, 47, 150, 23, phaseDetail, 14, GoldInk);
            for (int i = 0; i < 3; i++)
            {
                float x = mid - 143 + i * 98;
                var c = Creatures[i];
                Color tint = c ? (c.team == 0 ? BlueInk : RedInk) : Color.white;
                Box(x, 84, 91, 25, PanelInk);
                string state = c ? (c.team == 0 ? "아군" : "적군") :
                    Mathf.Abs(_capture[i]) > .01f ? $"{Mathf.Abs(_capture[i]) * 100:0}%" : "중립";
                Ink(x, 84, 91, 25, PointLetters[i] + "  " + state, 15, tint);
            }
            MiniMap(width - 164, 14);
            RallyPanel();
            var warden = TempestWarden.Instance;
            if (warden) BossCallout(warden, width);
            if (_playerRespawnAt > 0)
                Tag(mid, height * .58f, $"부활까지  {Mathf.Max(0, Mathf.CeilToInt(_playerRespawnAt - Time.time))}초");
            int point = NearbyOwnedPoint();
            if (point >= 0 && !SelectionOpen)
                Tag(mid, height * .70f, $"[{Binding(_interact)}]  {PointLetters[point]} 거점 소환수 관리");
            if (SelectionOpen) CreaturePanel(mid, height * .5f);
        }
        finally { _arenaCanvas.End(); }
    }

    void TeamScore(float x, int team)
    {
        Color color = team == 0 ? BlueInk : RedInk;
        Ink(x, 17, 126, 22, (team == 0 ? "아군" : "적군") + $"   {Rules.Power[team]} / 100", 16, color);
        Meter(x, 43, 126, 5, Rules.Power[team] / 100f, color);
        Ink(x, 51, 126, 22, $"가디언 생명   {GuardianRules.WoundsToWin - Rules.Wounds[team]} / 3", 14, Color.white);
    }

    void RallyPanel()
    {
        const float x = 14, y = 15, w = 186;
        bool ordered = Rally != GuardianRally.None;
        Color tint = ordered ? GoldInk : BlueInk;
        Box(x, y, w, 47, PanelInk);
        Box(x, y, 3, 47, tint);
        string key = Binding(_rallyButton);
        string mode = (ordered ? Rally : NextRally) == GuardianRally.Raid ? "보스 공략" : "내게 집결";
        string title = ordered ? $"전술 지시   /   {mode}" : $"[{key}]   {mode}";
        Ink(x + 10, y + 2, w - 17, 23, title, 16, tint, TextAnchor.MiddleLeft);
        string status = ordered ? $"아군 {RallySquadCount}명  ·  {Mathf.CeilToInt(RallySecondsLeft)}초" :
            RallyCooldownLeft > 0 ? $"재지시까지 {Mathf.CeilToInt(RallyCooldownLeft)}초" :
            CanIssueRally ? "가까운 아군 최대 2명" : "전술 지시 대기";
        Ink(x + 10, y + 24, w - 17, 20, status, 13, Color.white, TextAnchor.MiddleLeft);
    }

    void MiniMap(float x, float y)
    {
        const float size = 150;
        Box(x, y, size, size + 7, PanelInk);
        var warden = TempestWarden.Instance;
        Vector2 extents = GuardianArenaMap.HalfExtents;
        if (!_navigationMap) _navigationMap = GuardianTacticalMap.Bake(extents);
        _mapVents ??= FindObjectsByType<FoundryWindVent>(FindObjectsSortMode.None);
        _arenaCanvas.Map(_navigationMap, new Rect(x + 9, y + 23, 132, 124));
        Vector2 Map(Vector3 pos) => new(x + 75 + Mathf.Clamp(pos.x / extents.x, -1, 1) * 66,
            y + 85 - Mathf.Clamp(pos.z / extents.y, -1, 1) * 62);
        Ink(x + 7, y + 2, 136, 18, "전술 지도  ·  북", 12, Color.white, TextAnchor.MiddleLeft);
        foreach (var vent in _mapVents)
        {
            var a = Map(vent.transform.position); var b = Map(vent.landing);
            var mid = (a + b) * .5f; var delta = b - a;
            _arenaCanvas.Box(mid.x - delta.magnitude * .5f, mid.y - .7f, delta.magnitude, 1.4f, new Color(.6f, .8f, .7f),
                Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            Box(a.x - 1.5f, a.y - 1.5f, 3, 3, GoldInk);
        }
        foreach (var actor in Actors)
        {
            if (!actor || !actor.Alive || actor.creature) continue;
            var p = Map(actor.transform.position);
            float s = actor.guardian ? 8 : 3;
            Box(p.x - s / 2, p.y - s / 2, s, s, actor.team == 0 ? BlueInk : RedInk);
        }
        for (int i = 0; i < Points.Length; i++)
        {
            var p = Map(Points[i]);
            Box(p.x - 7, p.y - 8, 14, 16, DimInk);
            var c = Creatures[i];
            Ink(p.x - 7, p.y - 8, 14, 16, PointLetters[i], 12, !c ? Color.white : c.team == 0 ? BlueInk : RedInk);
        }
        if (warden && warden.State != TempestState.Defeated)
        {
            var p = Map(warden.transform.position);
            Ink(p.x - 9, p.y - 9, 18, 18, "◆", 12, VioletInk);
        }
        var me = PlayerHealth.Local;
        if (Rally != GuardianRally.None)
        {
            var target = Map(RallyPosition);
            Box(target.x - 6, target.y - 6, 12, 1.5f, GoldInk);
            Box(target.x - 6, target.y + 5, 12, 1.5f, GoldInk);
            Box(target.x - 6, target.y - 6, 1.5f, 12, GoldInk);
            Box(target.x + 5, target.y - 6, 1.5f, 12, GoldInk);
        }
        if (me && me.IsAlive)
        {
            var p = Map(me.transform.position);
            Ink(p.x - 8, p.y - 9, 16, 18, "▲", 14, GoldInk, TextAnchor.MiddleCenter, me.transform.eulerAngles.y);
        }
    }

    void BossCallout(TempestWarden boss, float width)
    {
        var me = PlayerHealth.Local;
        bool near = me && (me.transform.position - boss.transform.position).sqrMagnitude < 31 * 31;
        bool active = boss.State == TempestState.Guarded || boss.State == TempestState.Exposed;
        if (!near || !active)
        {
            float x = width - 205, y = 178;
            Box(x, y, 191, 45, PanelInk);
            Box(x, y, 3, 45, VioletInk);
            Ink(x + 6, y + 2, 179, 21, "동쪽 제련소  ·  아라크", 15, VioletInk);
            string status = boss.State switch
            {
                TempestState.Dormant => $"출현까지 {Mathf.CeilToInt(boss.SecondsLeft)}초",
                TempestState.Defeated => (boss.LastClaimTeam == 0 ? "아군" : "적군") + $" 처치  ·  재출현 {Mathf.CeilToInt(boss.SecondsLeft)}초",
                _ => "사냥 가능   ·   파워 +30"
            };
            Ink(x + 5, y + 22, 181, 20, status, 13, Color.white);
            return;
        }
        float cx = width * .5f, top = 117;
        bool exposed = boss.State == TempestState.Exposed;
        Color accent = exposed ? GoldInk : boss.Enraged ? RedInk : VioletInk;
        Box(cx - 188, top, 376, 76, PanelInk);
        Box(cx - 188, top, 3, 76, accent);
        Ink(cx - 177, top + 2, 225, 25, boss.Enraged ? "뇌전의 아라크   /   격노" : "뇌전의 아라크", 19, accent, TextAnchor.MiddleLeft);
        Ink(cx + 85, top + 2, 90, 24, $"{boss.HpFraction * 100:0}%", 15, Color.white, TextAnchor.MiddleRight);
        Meter(cx - 174, top + 30, 348, 6, boss.HpFraction, accent);
        for (int i = 1; i < 5; i++) Box(cx - 174 + 348 * i / 5f, top + 30, 2, 6, PanelInk);
        if (string.IsNullOrEmpty(boss.WarningName))
        {
            string action = exposed ? $"내려온 핵을 공격  ·  {Mathf.CeilToInt(boss.SecondsLeft)}초" :
                $"발밑 코일 {boss.CoilsLeft}개 파괴  ·  핵 노출";
            Ink(cx - 174, top + 44, 348, 25, action, 16, Color.white);
        }
        else
        {
            Ink(cx - 175, top + 43, 350, 26,
                $"{boss.WarningName}   {Mathf.Max(0, boss.ImpactAt - Time.time):0.0}초", 17, GoldInk);
        }
    }

    void DisposeTacticalMap()
    {
        _arenaCanvas?.Dispose();
        _arenaCanvas = null;
        if (_navigationMap) Destroy(_navigationMap);
        _navigationMap = null;
        _mapVents = null;
    }

    void HealthLabels(float scale)
    {
        var cam = Camera.main;
        if (!cam) return;
        foreach (var actor in Actors)
        {
            if (!actor || !actor.Alive) continue;
            var pos = actor.transform.position + Vector3.up * (actor.guardian ? 6.6f : 1.65f);
            var p = cam.WorldToScreenPoint(pos);
            if (p.z <= 0 || p.z > (actor.guardian ? 74 : 32) || p.x < 0 || p.x > Screen.width || p.y < 0 || p.y > Screen.height) continue;
            if (Physics.Linecast(cam.transform.position, pos, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(actor.transform) && (hit.point - pos).sqrMagnitude > 1) continue;
            float w = actor.guardian ? 75 : 41;
            float x = p.x / scale - w / 2, y = (Screen.height - p.y) / scale;
            Meter(x, y, w, actor.guardian ? 5 : 4, actor.HpFraction, actor.team == 0 ? BlueInk : RedInk);
            if (actor.creature || actor.guardian || p.z < 16)
                Ink(x - 36, y - 20, w + 72, 18, actor.guardian ? "가디언" :
                    actor.creature ? actor.CreatureName + " " + actor.creatureTier : actor.HeroName, 13, Color.white);
        }
    }

    void Results(float w, float h)
    {
        bool win = Rules.Winner == 0;
        float cx = w * .5f, cy = h * .46f;
        Box(0, 0, w, h, new Color(.015f, .03f, .06f, .57f));
        Box(cx - 219, cy - 123, 438, 246, PanelInk);
        Box(cx - 219, cy - 123, 438, 4, win ? BlueInk : RedInk);
        Ink(cx - 190, cy - 98, 380, 28, "가디언 팀전  /  경기 종료", 18, Color.white);
        Ink(cx - 190, cy - 65, 380, 65, win ? "승 리" : "패 배", 50, win ? BlueInk : RedInk);
        Ink(cx - 190, cy + 13, 380, 33, $"가디언 공격 성공   {Rules.Wounds[1]}  :  {Rules.Wounds[0]}", 23, Color.white);
        Ink(cx - 190, cy + 75, 380, 24, $"{Mathf.Max(0, Mathf.CeilToInt(_resultAt - Time.time))}초 후 영웅 선택으로", 16, GoldInk);
    }

    void CreaturePanel(float x, float y)
    {
        Box(x - 255, y - 95, 510, 190, PanelInk);
        Ink(x - 245, y - 87, 490, 31, PointLetters[_selectedPoint] + " 거점  /  소환수 관리", 22, Color.white);
        Ink(x - 245, y - 54, 490, 23, "교체 또는 2단계 강화에 파워 20 소모", 15, GoldInk);
        _arenaCanvas.Button($"[{Binding(_choice1)}]  수집형\n파워 2 → 4 / 초", new Rect(x - 237, y - 17, 230, 62), SelectCollector);
        _arenaCanvas.Button($"[{Binding(_choice2)}]  방어형\n원거리 방어  ·  파워 1 → 2 / 초", new Rect(x + 7, y - 17, 230, 62), SelectSentry);
        _arenaCanvas.Button("닫기", new Rect(x - 54, y + 54, 108, 32), CloseSelection);
    }

    void SelectCollector() => SelectCreature(_selectedPoint, GuardianCreatureKind.Collector);
    void SelectSentry() => SelectCreature(_selectedPoint, GuardianCreatureKind.Sentry);
    void CloseSelection() => _selectedPoint = -1;

    static string Binding(InputAction action) => action?.GetBindingDisplayString(group: "Keyboard&Mouse") ?? "";

    void Tag(float x, float y, string message)
    {
        Box(x - 165, y, 330, 31, PanelInk);
        Ink(x - 165, y, 330, 31, message, 17, GoldInk);
    }

    void Meter(float x, float y, float w, float h, float t, Color color)
    {
        Box(x, y, w, h, DimInk);
        Box(x, y, w * Mathf.Clamp01(t), h, color);
    }

    void Box(float x, float y, float w, float h, Color color) => _arenaCanvas.Box(x, y, w, h, color);

    void Ink(float x, float y, float w, float h, string message, int size, Color color,
        TextAnchor alignment = TextAnchor.MiddleCenter, float angle = 0) =>
        _arenaCanvas.Text(x, y, w, h, message, size, color, alignment, angle);
}
