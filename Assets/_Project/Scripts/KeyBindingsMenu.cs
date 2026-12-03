using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Esc opens the controls menu: rebind keyboard and gamepad per action. The same key may be bound to
/// several actions on purpose: <see cref="ContextInput"/> gives it to whichever is relevant right now.
/// Overrides persist in PlayerPrefs. Gameplay input is paused while the menu is open.
/// </summary>
public class KeyBindingsMenu : MonoBehaviour
{
    static string PrefsKey => ProgressSave.PreferenceKey("ProjectF.Bindings");
    const string KeyboardGroup = "Keyboard&Mouse", GamepadGroup = "Gamepad";

    static readonly (string action, string label)[] Rows =
    {
        ("Attack", "공격"), ("Aim", "조준 / 방어"), ("Dash", "대시"),
        ("SkillQ", "Q 스킬"), ("SkillE", "E 스킬"), ("SkillC", "C 스킬"), ("Ultimate", "궁극기"),
        ("RankUp", "강화 보조키"), ("Interact", "상호작용 / 부활"), ("Reload", "장전 (매·부엉이)"),
        ("LockOn", "락온"), ("LockSwitch", "락온 대상 전환"),
        ("Choice1", "선택 1"), ("Choice2", "선택 2"), ("Choice3", "선택 3"), ("Rally", "아군 전술 지시"),
    };

    [SerializeField] GameObject panel;
    [SerializeField] RectTransform list;
    [SerializeField] GameObject rowTemplate;
    [SerializeField] Button resetButton, closeButton;
    [SerializeField] Text hint;

    public static bool IsOpen { get; private set; }
    internal static int BindingRevision { get; private set; }

    readonly List<(InputAction action, Text keyboard, Text gamepad, Text dupe)> _rows = new();
    InputActionRebindingExtensions.RebindingOperation _rebind;
    CursorLockMode _cursorBefore;
    int _rebindEndedFrame = -1; // the Esc that cancels a rebind must not also close the menu
    bool _lookBefore;
    bool _pausedArena;
    float _timeBefore;
    Unity.Cinemachine.CinemachineInputAxisController _look;

    /// <summary>Apply saved overrides before any gameplay reads the actions.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void LoadOverrides()
    {
        string json = PlayerPrefs.GetString(PrefsKey, "");
        var actions = InputSystem.actions;
        if (json.Length == 0 || actions == null) return;
        if (!RestoreBindings(actions, json)) Debug.LogWarning("저장한 키 설정을 읽지 못해 기존 키 배치를 유지합니다.");
        ContextInput.Invalidate();
        BindingRevision++;
    }

    static bool RestoreBindings(InputActionAsset actions, string json)
    {
        string previous = actions.SaveBindingOverridesAsJson();
        try { actions.LoadBindingOverridesFromJson(json); return true; }
        catch (System.Exception e) when (e is System.ArgumentException || e is System.NullReferenceException || e is System.FormatException)
        {
            // The Input System clears live overrides before reading the saved list.
            actions.LoadBindingOverridesFromJson(previous);
            return false;
        }
    }

    void Start()
    {
        rowTemplate.SetActive(false);
        foreach (var (name, label) in Rows)
        {
            var action = InputSystem.actions.FindAction($"Player/{name}");
            if (action == null) continue;
            var row = Instantiate(rowTemplate, list);
            row.SetActive(true);
            var texts = row.GetComponentsInChildren<Text>(true);
            texts.First(t => t.name == "Label").text = label;
            var buttons = row.GetComponentsInChildren<Button>(true);
            var kb = buttons.First(b => b.name == "Keyboard");
            var pad = buttons.First(b => b.name == "Gamepad");
            kb.onClick.AddListener(() => StartRebind(action, KeyboardGroup));
            pad.onClick.AddListener(() => StartRebind(action, GamepadGroup));
            _rows.Add((action, kb.GetComponentInChildren<Text>(), pad.GetComponentInChildren<Text>(),
                texts.First(t => t.name == "Dupe")));
        }
        _look = FindAnyObjectByType<Unity.Cinemachine.CinemachineInputAxisController>();
        resetButton.onClick.AddListener(ResetAll);
        closeButton.onClick.AddListener(() => SetOpen(false));
        panel.SetActive(false);
        Refresh();
    }

    void Update()
    {
        var kb = Keyboard.current;
        bool pause = kb != null && kb.escapeKey.wasPressedThisFrame ||
            Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
        if (_rebind != null || Time.frameCount == _rebindEndedFrame || !pause || FoundryIntro.IsPlaying) return;
        if (!IsOpen && TryGetComponent(out GuardianFrontEnd front))
        {
            if (front.Inspection && front.Inspection.IsOpen) { front.Inspection.Close(); return; }
            if (front.BuildOpen) { front.CloseBuild(); return; }
        }
        SetOpen(!IsOpen);
    }

    public void SetOpen(bool open)
    {
        if (open == IsOpen) return;
        IsOpen = open;
        panel.SetActive(open);
        var map = InputSystem.actions.FindActionMap("Player");
        if (open)
        {
            _cursorBefore = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            if (_look) { _lookBefore = _look.enabled; _look.enabled = false; }
            map.Disable();
            _pausedArena = GuardianMatch.Instance && GuardianMatch.Instance.Active;
            if (_pausedArena) { _timeBefore = Time.timeScale; Time.timeScale = 0; }
            Refresh();
            closeButton.Select();
        }
        else
        {
            _rebind?.Cancel();
            map.Enable();
            if (_pausedArena) Time.timeScale = _timeBefore;
            _pausedArena = false;
            Cursor.lockState = _cursorBefore;
            if (_look) _look.enabled = _lookBefore;
        }
    }

    void OnDestroy()
    {
        if (_pausedArena) Time.timeScale = _timeBefore;
        if (IsOpen && panel && panel.activeSelf)
        {
            IsOpen = false;
            InputSystem.actions?.FindActionMap("Player")?.Enable();
        }
        _rebind?.Dispose();
        _rebind = null;
    }

    /// <summary>Wait for the next key/button and bind it to the action's binding in that control group.</summary>
    public void StartRebind(InputAction action, string group)
    {
        int index = BindingIndex(action, group);
        if (index < 0) return;
        _rebind?.Cancel();
        hint.text = "새 키를 누르세요  (Esc 취소)";
        _rebind = action.PerformInteractiveRebinding(index)
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Pointer>/position")
            .WithCancelingThrough("<Keyboard>/escape")
            .WithBindingGroup(group)
            .OnComplete(_ => EndRebind())
            .OnCancel(_ => EndRebind())
            .Start();
    }

    void EndRebind()
    {
        _rebind?.Dispose();
        _rebind = null;
        _rebindEndedFrame = Time.frameCount;
        hint.text = "";
        Save();
        Refresh();
    }

    void ResetAll()
    {
        InputSystem.actions.RemoveAllBindingOverrides();
        Save();
        Refresh();
    }

    static void Save()
    {
        ContextInput.Invalidate();
        BindingRevision++;
        PlayerPrefs.SetString(PrefsKey, InputSystem.actions.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
    }

    /// <summary>Effective paths of every listed action, to flag keys shared between actions.</summary>
    public static Dictionary<string, List<string>> Usage()
    {
        var usage = new Dictionary<string, List<string>>();
        foreach (var (name, _) in Rows)
        {
            var action = InputSystem.actions.FindAction($"Player/{name}");
            if (action == null) continue;
            foreach (var b in action.bindings)
            {
                if (b.isComposite || string.IsNullOrEmpty(b.effectivePath)) continue;
                if (!usage.TryGetValue(b.effectivePath, out var users)) usage[b.effectivePath] = users = new List<string>();
                if (!users.Contains(name)) users.Add(name);
            }
        }
        return usage;
    }

    void Refresh()
    {
        var usage = Usage();
        foreach (var (action, keyboard, gamepad, dupe) in _rows)
        {
            keyboard.text = Display(action, KeyboardGroup);
            gamepad.text = Display(action, GamepadGroup);
            var shared = action.bindings
                .Where(b => !b.isComposite && usage.TryGetValue(b.effectivePath ?? "", out var u) && u.Count > 1)
                .SelectMany(b => usage[b.effectivePath]).Where(n => n != action.name).Distinct()
                .Select(n => Rows.First(r => r.action == n).label).ToList();
            dupe.text = shared.Count > 0 ? $"상황별: {string.Join(", ", shared)}" : "";
        }
    }

    static string Display(InputAction action, string group)
    {
        int index = BindingIndex(action, group);
        return index < 0 ? "-" : action.GetBindingDisplayString(index);
    }

    internal static string KeyboardLabel(string name)
    {
        var action = InputSystem.actions?.FindAction("Player/" + name);
        string key = action == null ? "—" : Display(action, KeyboardGroup);
        return key.Replace("Left Button", "좌클릭").Replace("LMB", "좌클릭")
            .Replace("Right Button", "우클릭").Replace("RMB", "우클릭");
    }

    /// <summary>First plain (non-composite) binding of the action in a control group, or -1.</summary>
    public static int BindingIndex(InputAction action, string group)
    {
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var b = action.bindings[i];
            if (!b.isComposite && !b.isPartOfComposite && b.groups != null && b.groups.Contains(group)) return i;
        }
        return -1;
    }
}
