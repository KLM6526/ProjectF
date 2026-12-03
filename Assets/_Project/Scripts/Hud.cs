using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Screen HUD (design doc 8-10). Reads state every frame from the local player, RunManager and boss;
/// nothing pushes into it except <see cref="Banner"/> and <see cref="Result"/>. Built by the setup menu.
/// </summary>
public class Hud : MonoBehaviour
{
    /// <summary>Bumped by the setup menu when the layout changes, so the HUD is rebuilt only then.</summary>
    public int layoutVersion;

    [SerializeField] RectTransform playerHpFill, staminaFill, bossHpFill, xpFill;
    [SerializeField] Text guardianHealth, guardianStamina;
    [SerializeField] Text levelText, phaseText;
    [SerializeField] GameObject bossBar;
    [SerializeField] RectTransform partRow;
    [SerializeField] Image partIconTemplate;
    [SerializeField] RectTransform lockMarker;
    [SerializeField] Text banner;
    [SerializeField] float bannerTime = 2f;

    [Header("Skills")]
    [SerializeField] Text[] slotNames = new Text[5];
    [SerializeField] Text[] slotRanks = new Text[5];
    [SerializeField] RectTransform[] slotCooldowns = new RectTransform[5];
    [SerializeField] Image[] slotIcons = new Image[5];
    [SerializeField] GameObject[] slotPlus = new GameObject[5];
    [SerializeField] Text pointsText;
    [SerializeField] GameObject routePanel;
    [SerializeField] Text routeTitle, routeA, routeB;

    [Header("Augments")]
    [SerializeField] GameObject augmentPanel;
    [SerializeField] Text augmentTitle;
    [SerializeField] Text[] augmentCards = new Text[3];

    [Header("Team, status, weapon, result")]
    [SerializeField] Text allyText, statusText, ammoText;
    [SerializeField] GameObject crosshair;
    [SerializeField] GameObject resultPanel;
    [SerializeField] Text resultText;

    static readonly string[] SlotActions = { "Attack", "SkillQ", "SkillE", "SkillC", "Ultimate", "Dash" };
    readonly string[] _slotKeys = new string[6];
    bool _bindingsOpen;
    Canvas _canvas;
    int _lastHealth = -1, _lastMaxHealth = -1, _lastStamina = -1;
    static readonly Color[] RarityColors = { Color.white, new(0.4f, 0.75f, 1f), new(1f, 0.7f, 0.25f) };

    static Hud _instance;
    float _bannerUntil, _resultUntil;

    PlayerHealth _me;
    PlayerMotor _motor;
    PlayerSkills _skills;
    PlayerAugments _augments;
    RifleWeapon _rifle;
    WeaponReticle _weaponReticle;
    CharacterKit _kit;
    LockOn _lockOn;
    Boss _boss;
    readonly List<(BossPart part, Image icon)> _icons = new();
    readonly StringBuilder _sb = new();

    void Awake()
    {
        _instance = this;
        _canvas = GetComponent<Canvas>();
        banner.text = "";
        partIconTemplate.gameObject.SetActive(false);
        resultPanel.SetActive(false);
    }

    void Start() => RefreshKeys();

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    public static void Banner(string text)
    {
        if (!_instance) return;
        _instance.banner.text = text;
        _instance._bannerUntil = Time.time + _instance.bannerTime;
    }

    public static void Result(bool victory, int crystals, int total)
    {
        if (!_instance) return;
        _instance.resultText.text = $"{(victory ? "승리" : "패배")}\n\n획득 결정 +{crystals}\n보유 결정 {total}";
        _instance.resultPanel.SetActive(true);
        _instance._resultUntil = Time.time + 7f;
    }

    void LateUpdate()
    {
        var match = GuardianMatch.Instance;
        bool guardianScene = gameObject.scene.name == GuardianFrontEnd.Foundry || gameObject.scene.name == GuardianFrontEnd.Ruins;
        if (guardianScene)
        {
            if (_bindingsOpen && !KeyBindingsMenu.IsOpen) RefreshKeys();
            _bindingsOpen = KeyBindingsMenu.IsOpen;
            _canvas.enabled = match && match.Active && !_bindingsOpen;
            if (!_canvas.enabled) return;
        }
        if (_me != PlayerHealth.Local)
        {
            _me = PlayerHealth.Local;
            _motor = _me ? _me.GetComponent<PlayerMotor>() : null;
            _skills = _me ? _me.GetComponent<PlayerSkills>() : null;
            _augments = _me ? _me.GetComponent<PlayerAugments>() : null;
            _rifle = _me ? _me.GetComponent<RifleWeapon>() : null;
            _kit = _me ? _me.GetComponent<CharacterKit>() : null;
            _lockOn = _me ? _me.GetComponent<LockOn>() : null;
        }
        if (_me)
        {
            SetFill(playerHpFill, _me.Hp / _me.MaxHp);
            SetFill(staminaFill, _motor.Stamina / _motor.MaxStamina);
            if (guardianHealth)
            {
                int hp = Mathf.CeilToInt(_me.Hp), max = Mathf.CeilToInt(_me.MaxHp), stamina = Mathf.FloorToInt(_motor.Stamina);
                if (hp != _lastHealth || max != _lastMaxHealth) guardianHealth.text = $"체력   {hp} / {max}";
                if (stamina != _lastStamina) guardianStamina.text = $"기력   {stamina}";
                _lastHealth = hp; _lastMaxHealth = max; _lastStamina = stamina;
            }
        }

        Run();
        if (!match) Boss(); else bossBar.SetActive(false);
        Skills();
        AugmentOffer();
        Team();
        Weapon();
        LockMarker();

        if (banner.text.Length > 0 && Time.time >= _bannerUntil) banner.text = "";
        if (resultPanel.activeSelf && Time.time >= _resultUntil) resultPanel.SetActive(false);
    }

    void RefreshKeys()
    {
        for (int i = 0; i < SlotActions.Length; i++)
        {
            _slotKeys[i] = KeyBindingsMenu.KeyboardLabel(SlotActions[i]);
        }
    }

    void Run()
    {
        var run = RunManager.Instance;
        if (!run) return;
        SetFill(xpFill, run.XpToNext > 0 ? (float)run.Xp / run.XpToNext : 1f);
        levelText.text = $"Lv {run.Level}";
        phaseText.gameObject.SetActive(!GuardianMatch.Instance);
        phaseText.text = run.Phase switch
        {
            RunPhase.Lobby => "LOBBY",
            RunPhase.Waves => $"WAVE {run.Stage + 1}/{run.Tuning.stages.Length}   {run.SecondsLeft / 60}:{run.SecondsLeft % 60:00}",
            RunPhase.Prep => $"PREPARE   {run.SecondsLeft}",
            RunPhase.Boss => _boss && _boss.IsAwake ? $"GUARDIAN   경직 {_boss.StaggerFraction * 100f:0}%" : "GUARDIAN",
            RunPhase.Victory => "VICTORY",
            RunPhase.Defeat => "DEFEAT",
            RunPhase.TeamBattle => "TEAM GUARDIAN BATTLE",
            _ => "",
        };
    }

    void Boss()
    {
        if (!_boss)
        {
            _boss = FindAnyObjectByType<Boss>();
            if (_boss) BuildIcons();
        }
        bool show = _boss && _boss.IsAwake;
        bossBar.SetActive(show);
        if (!show) return;
        SetFill(bossHpFill, _boss.Hp / _boss.MaxHp);
        foreach (var (part, icon) in _icons)
        {
            icon.sprite = part.IsBroken ? part.iconBroken : part.icon;
            icon.color = part.IsBroken ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
        }
    }

    void Skills()
    {
        bool has = _skills && _skills.Kit;
        for (int i = 0; i < 5; i++)
        {
            slotNames[i].transform.parent.gameObject.SetActive(has);
            if (!has) continue;
            var slot = (SkillSlot)i;
            var def = _skills.Kit[slot];
            if (slotIcons != null && i < slotIcons.Length && slotIcons[i])
            {
                slotIcons[i].sprite = def.icon;
                slotIcons[i].enabled = def.icon;
            }
            int rank = _skills.Rank(slot), route = _skills.Route(slot);
            string routeName = route == 1 ? def.routeA.name : route == 2 ? def.routeB.name : null;
            string key = _slotKeys[slot == SkillSlot.E && _skills.Kit.eSlotIsDash ? 5 : i];
            bool team = GuardianMatch.Instance;
            slotNames[i].text = team ? $"<color=#91e1e4>{key}</color>\n{def.name}" :
                $"{key}  {def.name}" + (routeName != null ? $"\n<color=#8fd3ff>{routeName}</color>" : "");
            float left = _skills.CooldownLeft(slot);
            slotRanks[i].text = team ? (left > 0 ? $"{Mathf.CeilToInt(left)}초" : "준비") :
                new string('●', rank) + new string('○', PlayerSkills.MaxRank - rank);
            float cd = _skills.Cooldown(slot);
            SetFillY(slotCooldowns[i], slot == SkillSlot.Attack || cd <= 0f ? 0f : _skills.CooldownLeft(slot) / cd);
            // Locked skills (rank 0) read as dark; the basic attack is usable at rank 0.
            slotNames[i].color = rank > 0 || slot == SkillSlot.Attack ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            slotPlus[i].SetActive(_skills.CanRankUp(slot));
        }
        int points = has ? _skills.PointsAvailable : 0;
        pointsText.text = points > 0 ? $"스킬 포인트 {points}  (Ctrl + 키)" : "";

        var pending = has ? _skills.PendingRoute : null;
        routePanel.SetActive(pending != null);
        if (pending is SkillSlot p)
        {
            var def = _skills.Kit[p];
            routeTitle.text = $"{def.name} — 루트 선택   (같은 강화 키: 취소)";
            routeA.text = $"[1] {def.routeA.name}\n\n{def.routeA.description}";
            routeB.text = $"[2] {def.routeB.name}\n\n{def.routeB.description}";
        }
    }

    void AugmentOffer()
    {
        var offer = _augments ? _augments.CurrentOffer : null;
        // The route popup takes the number keys first, so hide cards meanwhile.
        bool show = offer != null && !(_skills && _skills.PendingRoute != null);
        augmentPanel.SetActive(show);
        if (!show) return;
        var lib = _augments.Library;
        int more = _augments.PendingOffers - 1;
        augmentTitle.text = more > 0 ? $"증강 선택  (대기 {more})" : "증강 선택";
        for (int i = 0; i < augmentCards.Length; i++)
        {
            augmentCards[i].transform.parent.gameObject.SetActive(i < offer.Length);
            if (i >= offer.Length) continue;
            var card = offer[i];
            var def = lib.Get(card.kind);
            float v = def.value * lib.rarityValueMult[card.rarity];
            string value = def.percent ? $"{v * 100f:0}%" : $"{v:0}";
            augmentCards[i].text = $"[{i + 1}] {lib.rarityNames[card.rarity]}\n{def.name}\n\n{string.Format(def.description, value)}";
            augmentCards[i].color = RarityColors[card.rarity];
        }
    }

    void Team()
    {
        if (GuardianMatch.Instance)
        {
            allyText.text = "";
            statusText.text = "";
            return;
        }
        _sb.Clear();
        foreach (var p in PlayerHealth.All)
        {
            if (p == _me) continue;
            string name = p.TryGetComponent<PlayerSkills>(out var s) && s.Kit ? s.Kit.characterName : "?";
            _sb.AppendLine(p.State switch
            {
                LifeState.Downed => $"{name}  <color=#ff6060>쓰러짐 {p.BleedLeft:0}s</color>",
                LifeState.Dead => $"{name}  <color=#888888>사망</color>",
                _ => $"{name}  {p.Hp / p.MaxHp * 100f:0}%",
            });
        }
        allyText.text = _sb.ToString();

        string status = "";
        if (_me)
        {
            if (_me.State == LifeState.Downed)
                status = $"쓰러짐 — 출혈 {_me.BleedLeft:0}초" +
                         (_me.ReviveProgress > 0f ? $"   부활 {_me.ReviveProgress * 100f:0}%" : "") +
                         (PlayerHealth.All.Count == 1 ? "\nG 길게: 자가 부활" : "");
            else if (_me.State == LifeState.Dead) status = "사망 — 구간이 끝나면 부활";
            else
                foreach (var p in PlayerHealth.All)
                    if (p != _me && p.State == LifeState.Downed &&
                        (p.transform.position - _me.transform.position).sqrMagnitude < 6.25f)
                    {
                        status = $"G 길게 눌러 부활   {p.ReviveProgress * 100f:0}%";
                        break;
                    }
        }
        statusText.text = status;
    }

    void Weapon()
    {
        crosshair.SetActive(_rifle || (_kit && _kit.ShowsCrosshair));
        if (_weaponReticle) _weaponReticle.gameObject.SetActive(_rifle);
        if (!_rifle)
        {
            ammoText.text = _kit ? _kit.GaugeText ?? "" : "";
            return;
        }
        if (!_weaponReticle)
            _weaponReticle = WeaponReticle.Install(crosshair.transform);
        _weaponReticle.Display(_rifle);
        var p = _rifle.Profile;
        ammoText.text = _rifle.Reloading ? $"장전 중  {Mathf.CeilToInt(_rifle.ReloadProgress*100f)}%   {_rifle.Ammo} / {_rifle.MagazineSize}" :
            p.magazine > 0 ? $"{p.name}  {_rifle.Ammo} / {_rifle.MagazineSize}" : $"{p.name}  ∞";
    }

    void LockMarker()
    {
        var target = _lockOn ? _lockOn.Target : null;
        Vector3 screen = target ? Camera.main.WorldToScreenPoint(target.transform.position) : default;
        bool showMarker = target && screen.z > 0f;
        lockMarker.gameObject.SetActive(showMarker);
        if (showMarker) lockMarker.position = new Vector3(screen.x, screen.y, 0f);
    }

    static void SetFill(RectTransform fill, float t) =>
        fill.anchorMax = new Vector2(Mathf.Clamp01(t), fill.anchorMax.y);

    static void SetFillY(RectTransform fill, float t) =>
        fill.anchorMax = new Vector2(fill.anchorMax.x, Mathf.Clamp01(t));

    void BuildIcons()
    {
        foreach (var (_, icon) in _icons)
            if (icon) Destroy(icon.gameObject);
        _icons.Clear();
        foreach (var part in _boss.GetComponentsInChildren<BossPart>())
        {
            if (!part.icon) continue;
            var icon = Instantiate(partIconTemplate, partRow);
            icon.gameObject.SetActive(true);
            _icons.Add((part, icon));
        }
    }
}
