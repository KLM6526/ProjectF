using FishNet;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Connect screen (host / join by IP over Tugboat) and lobby (character pick, host starts the run),
/// design doc 8-9. Frees the cursor and pauses camera look while a menu is up. Built by the setup menu.
/// </summary>
public class MenuUI : MonoBehaviour
{
    [SerializeField] GameObject connectPanel, lobbyPanel;
    [SerializeField] InputField addressField;
    [SerializeField] Button hostButton, joinButton, startButton;
    [SerializeField] Button[] characterButtons;
    [SerializeField] Text lobbyInfo, crystalsText;


    /// <summary>Set by command-line sessions that pick their own character.</summary>
    public static bool SkipCharacterRestore { get; set; }

    CinemachineInputAxisController _look;
    bool _menuWasUp;
    bool _requestedSaved;
    GuardianFrontEnd _guardian;

    void Start()
    {
        _look = FindAnyObjectByType<CinemachineInputAxisController>();
        _guardian = GetComponent<GuardianFrontEnd>();
        addressField.text = "localhost";
        hostButton.onClick.AddListener(() =>
        {
            InstanceFinder.ServerManager.StartConnection();
            InstanceFinder.ClientManager.StartConnection();
        });
        joinButton.onClick.AddListener(() => InstanceFinder.ClientManager.StartConnection(addressField.text.Trim()));
        startButton.onClick.AddListener(() =>
        {
            var run = RunManager.Instance;
            if (!run || FoundryIntro.IsPlaying) return;
            if (_guardian && GuardianArenaMap.IsTempest && FoundryIntro.TryPlay(() =>
                { if (run && run.Phase == RunPhase.Lobby) run.CmdRequestStart(); })) return;
            run.CmdRequestStart();
        });
        for (int i = 0; i < characterButtons.Length; i++)
        {
            byte index = (byte)i;
            characterButtons[i].onClick.AddListener(() => Select(index));
        }
    }

    void Select(byte index)
    {
        ProgressSave.Character = Roster.Keys[index];
        if (RunManager.Instance) RunManager.Instance.CmdSelectCharacter(index);
    }

    void Update()
    {
        var client = InstanceFinder.ClientManager;
        bool connected = client && client.Started;
        var run = RunManager.Instance;
        bool lobby = connected && run && run.Phase == RunPhase.Lobby;

        connectPanel.SetActive(!connected);
        lobbyPanel.SetActive(lobby);

        // Start controller navigation on a visible control after loading or returning from a modal.
        if (_guardian && !KeyBindingsMenu.IsOpen && !FoundryIntro.IsPlaying && !_guardian.BuildOpen &&
            (!_guardian.Inspection || !_guardian.Inspection.IsOpen) && EventSystem.current)
        {
            var selected = EventSystem.current.currentSelectedGameObject;
            if (!selected || !selected.activeInHierarchy)
            {
                if (lobby) startButton.Select();
                else if (!connected) hostButton.Select();
            }
        }

        // Once per session, put the player back on the character they last picked.
        if (lobby && !_requestedSaved && PlayerHealth.Local && !SkipCharacterRestore)
        {
            _requestedSaved = true;
            int saved = Roster.IndexOf(ProgressSave.Character);
            if (saved > 0) Select((byte)saved);
        }
        if (!connected) _requestedSaved = false;

        bool result = _guardian && run && (run.Phase == RunPhase.Victory || run.Phase == RunPhase.Defeat);
        bool menuUp = !connected || lobby || result || KeyBindingsMenu.IsOpen ||
            (GuardianMatch.Instance && GuardianMatch.Instance.SelectionOpen);
        ContextInput.Suspended = menuUp;
        Cursor.visible = menuUp;
        if (menuUp) Cursor.lockState = CursorLockMode.None;
        else if (_menuWasUp) Cursor.lockState = CursorLockMode.Locked;
        if (_look && menuUp != _menuWasUp) _look.enabled = !menuUp;
        _menuWasUp = menuUp;

        if (!lobby) return;
        startButton.interactable = InstanceFinder.IsServerStarted && PlayerHealth.Local;
        for (int i = 0; i < characterButtons.Length; i++) characterButtons[i].interactable = run.HasCharacter(i);
        if (_guardian) { _guardian.RefreshLobby(lobbyInfo, characterButtons); return; }
        crystalsText.text = $"보유 결정 {ProgressSave.Crystals}";
        var sb = new System.Text.StringBuilder(GuardianMatch.Instance
            ? "가디언 팀전 · 나 + AI 4명 vs AI 5명\n"
            : $"접속 인원 {PlayerHealth.All.Count}/3\n");
        foreach (var p in PlayerHealth.All)
        {
            string name = p.TryGetComponent<PlayerSkills>(out var s) && s.Kit ? s.Kit.characterName : "?";
            sb.AppendLine(p == PlayerHealth.Local ? $"▶ {name} (나)" : $"  {name}");
        }
        sb.Append(InstanceFinder.IsServerStarted ? "\n준비되면 시작을 누르세요" : "\n호스트가 시작하기를 기다리는 중");
        lobbyInfo.text = sb.ToString();
    }
}
