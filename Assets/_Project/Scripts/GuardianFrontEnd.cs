using System.Collections;
using System.Collections.Generic;
using FishNet;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GuardianFrontEnd : MonoBehaviour
{
    public const string Foundry = "TempestFoundry", Ruins = "GuardianArena";
    public Button foundryButton, ruinsButton, settingsButton, quitButton, leaveLobby, leaveSession;
    public Button musicButton, soundButton;
    public Text mapName, mapDetail, heroTitle, heroKit, musicValue, soundValue, leaveLabel;
    public Image selectedPortrait;
    public Image[] rosterPortraits;
    public KitDef[] rosterKits;
    public CanvasGroup titleGroup, lobbyGroup;
    public GameObject buildPanel;
    public Button openBuild, chooseA, chooseB, closeBuild;
    public Text buildLabel, buildTitle, buildAHeading, buildBHeading;
    public Text[] routeNames, routeDetails;
    readonly Dictionary<KitDef, byte> _routes = new();
    static GuardianFrontEnd _active;
    public bool BuildOpen => buildPanel && buildPanel.activeSelf;
    public GuardianHeroInspection Inspection { get; private set; }
    public static int SelectedRoute => _active ? RouteFor(_active._shown) : 1;
    public static byte RouteFor(KitDef kit) => _active && kit && _active._routes.TryGetValue(kit, out byte route) ? route : (byte)1;
    public string CurrentMap => gameObject.scene.name == Foundry ? "폭풍 주조소" : "삼문 유적";
    bool _loading, _leaving;
    float _confirmUntil;
    KeyBindingsMenu _settings;
    KitDef _shown;
    int _bindingRevision = -1;

    void Awake() => _active = this;
    void OnDestroy() { if (_active == this) _active = null; }

    void Start()
    {
        Inspection = gameObject.AddComponent<GuardianHeroInspection>();
        Inspection.Install(this);
        bool forge = gameObject.scene.name == Foundry;
        mapName.text = CurrentMap;
        mapDetail.text = forge ? "본진 기류를 타고 거점으로 진입하세요. 동쪽 제련소에서 거대 보스 아라크를 사냥할 수 있습니다."
            : "세 갈래 경사로가 만나는 중앙 고지. 양쪽 측면의 소환수를 지켜 파워를 모으세요.";
        foundryButton.interactable = !forge;
        ruinsButton.interactable = forge;
        foundryButton.onClick.AddListener(() => ChangeMap(Foundry));
        ruinsButton.onClick.AddListener(() => ChangeMap(Ruins));
        _settings = GetComponent<KeyBindingsMenu>();
        if (buildPanel)
        {
            buildPanel.SetActive(false);
            openBuild.onClick.AddListener(() =>
            {
                if (!_shown) return;
                RefreshBuild();
                buildPanel.SetActive(true);
                (RouteFor(_shown) == 1 ? chooseA : chooseB).Select();
            });
            chooseA.onClick.AddListener(() => ChooseBuild(1));
            chooseB.onClick.AddListener(() => ChooseBuild(2));
            closeBuild.onClick.AddListener(CloseBuild);
        }
        for (int i = 0; i < rosterPortraits.Length; i++)
        {
            var sprite = rosterKits[i] ? rosterKits[i].portrait : null;
            rosterPortraits[i].sprite = sprite;
            rosterPortraits[i].enabled = sprite;
        }
        settingsButton.onClick.AddListener(() => _settings.SetOpen(true));
        quitButton.onClick.AddListener(Application.Quit);
        leaveLobby.onClick.AddListener(Leave);
        leaveSession.onClick.AddListener(() =>
        {
            if (GuardianMatch.Instance && GuardianMatch.Instance.Active && Time.unscaledTime > _confirmUntil)
            {
                _confirmUntil = Time.unscaledTime + 3f;
                return;
            }
            _settings.SetOpen(false);
            Leave();
        });
        musicButton.onClick.AddListener(() => Volume(true));
        soundButton.onClick.AddListener(() => Volume(false));
        WriteVolume();
    }

    void LateUpdate()
    {
        bool settings = KeyBindingsMenu.IsOpen;
        bool intro = FoundryIntro.IsPlaying;
        bool active = InstanceFinder.IsClientStarted;
        if (BuildOpen && (!lobbyGroup.isActiveAndEnabled || intro)) CloseBuild();
        if (Inspection && Inspection.IsOpen && (!lobbyGroup.isActiveAndEnabled || intro || settings || _leaving))
            Inspection.Close();
        if (settings)
        {
            leaveSession.gameObject.SetActive(active);
            leaveLabel.text = _confirmUntil >= Time.unscaledTime ? "다시 눌러 나가기" : "메인 메뉴";
        }
        else _confirmUntil = 0f;
        titleGroup.alpha = lobbyGroup.alpha = intro ? 0 : 1;
        titleGroup.interactable = titleGroup.blocksRaycasts = !settings && !intro && !_loading && !_leaving;
        lobbyGroup.interactable = lobbyGroup.blocksRaycasts = !settings && !intro && !BuildOpen &&
            (!Inspection || !Inspection.IsOpen) && !_leaving;
    }

    public void RefreshLobby(Text info, Button[] choices)
    {
        var me = PlayerHealth.Local;
        var kit = me && me.TryGetComponent<PlayerSkills>(out var skills) ? skills.Kit : null;
        if (!kit)
        {
            _shown = null;
            heroTitle.text = "영웅 준비 중";
            heroKit.text = "";
            selectedPortrait.enabled = false;
            return;
        }
        if (_shown == kit && _bindingRevision == KeyBindingsMenu.BindingRevision) return;
        _shown = kit;
        _bindingRevision = KeyBindingsMenu.BindingRevision;
        selectedPortrait.sprite = kit.portrait;
        selectedPortrait.enabled = kit.portrait;
        string role = kit.role == Role.Dealer ? "딜러" : kit.role == Role.Tank ? "탱커" : "지원";
        heroTitle.text = kit.characterName + "   /   " + role;
        RefreshHeroControls();
        info.text = CurrentMap + "   ·   가디언 팀전\n나 + 아군 AI 4명  vs  적 AI 5명";
        RefreshBuild();
        for (int i = 0; i < choices.Length; i++)
        {
            bool selected = Roster.Labels[i].StartsWith(kit.characterName + " ");
            choices[i].image.color = selected ? new Color(.15f, .58f, .59f) : new Color(.12f, .20f, .26f);
        }
    }

    void RefreshHeroControls()
    {
        var kit = _shown;
        string Line(string action, SkillSlot slot) => $"[{KeyBindingsMenu.KeyboardLabel(action)}]  {kit[slot].name}";
        heroKit.text = Line("Attack", SkillSlot.Attack) + "\n" + Line("SkillQ", SkillSlot.Q) + "\n" +
            Line(kit.eSlotIsDash ? "Dash" : "SkillE", SkillSlot.E) + "\n" + Line("SkillC", SkillSlot.C) + "\n" + Line("Ultimate", SkillSlot.Ult);
        var me = PlayerHealth.Local;
        if (me && me.TryGetComponent<RifleWeapon>(out var weapon))
        {
            var profile = RouteFor(kit) == 1 ? weapon.marksman : weapon.burstFire;
            if (profile.zoomFov > 0) heroKit.text += $"\n[{KeyBindingsMenu.KeyboardLabel("Aim")}]  조준";
            if (profile.magazine > 0) heroKit.text += $"\n[{KeyBindingsMenu.KeyboardLabel("Reload")}]  장전";
            else heroKit.text += "\n탄약 무제한";
        }
        else if (me && (me.GetComponent<BearKit>() || me.GetComponent<TurtleKit>()))
            heroKit.text += $"\n[{KeyBindingsMenu.KeyboardLabel("Aim")}]  방어";
    }

    void ChooseBuild(byte route)
    {
        if (!_shown) return;
        _routes[_shown] = route;
        RefreshHeroControls();
        RefreshBuild();
        CloseBuild();
    }

    public void CloseBuild()
    {
        if (!BuildOpen) return;
        buildPanel.SetActive(false);
        if (lobbyGroup.isActiveAndEnabled) openBuild.Select();
    }

    void RefreshBuild()
    {
        if (!buildPanel || !_shown) return;
        int selected = RouteFor(_shown);
        var ult = _shown[SkillSlot.Ult];
        buildLabel.text = $"스킬 구성  {(selected == 1 ? "A" : "B")}   /   {(selected == 1 ? ult.routeA.name : ult.routeB.name)}";
        buildTitle.text = _shown.characterName + "   /   출전 스킬 구성";
        buildAHeading.text = selected == 1 ? "구성 A   ·   장착 중" : "구성 A";
        buildBHeading.text = selected == 2 ? "구성 B   ·   장착 중" : "구성 B";
        for (int side = 0; side < 2; side++)
        for (int i = 0; i < _shown.skills.Length; i++)
        {
            var ability = _shown.skills[i];
            var branch = side == 0 ? ability.routeA : ability.routeB;
            int index = side * _shown.skills.Length + i;
            routeNames[index].text = ability.name + "   /   " + branch.name;
            routeDetails[index].text = branch.description;
        }
    }

    public void ChangeMap(string scene)
    {
        if (_loading || _leaving || InstanceFinder.IsClientStarted || InstanceFinder.IsServerStarted ||
            (scene != Foundry && scene != Ruins) || gameObject.scene.name == scene) return;
        _loading = true;
        if (KeyBindingsMenu.IsOpen) _settings.SetOpen(false);
        SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
    }

    void Leave()
    {
        if (!_leaving) StartCoroutine(Disconnect());
    }

    IEnumerator Disconnect()
    {
        _leaving = true;
        var net = InstanceFinder.NetworkManager;
        if (net.ClientManager.Started) net.ClientManager.StopConnection();
        if (net.ServerManager.Started) net.ServerManager.StopConnection(true);
        while (net && (net.ClientManager.Started || net.ServerManager.Started)) yield return null;
        _shown = null;
        _leaving = false;
    }

    void Volume(bool music)
    {
        float current = music ? GuardianSoundscape.MusicGain : GuardianSoundscape.EffectsGain;
        float next = Mathf.Round(current * 4) / 4 - .25f;
        GuardianSoundscape.SetGain(music, next < 0 ? 1 : next);
        WriteVolume();
    }

    void WriteVolume()
    {
        musicValue.text = $"음악   {GuardianSoundscape.MusicGain * 100:0}%";
        soundValue.text = $"효과음   {GuardianSoundscape.EffectsGain * 100:0}%";
    }
}
