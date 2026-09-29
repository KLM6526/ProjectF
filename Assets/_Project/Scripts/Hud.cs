using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Screen HUD: local player HP/stamina, boss HP with part icons, lock-on marker and banners.
/// Reads state every frame; nothing pushes into it except <see cref="Banner"/>.
/// </summary>
public class Hud : MonoBehaviour
{
    /// <summary>Bumped by the setup menu when the layout changes, so the HUD is rebuilt only then.</summary>
    public int layoutVersion;

    [SerializeField] RectTransform playerHpFill, staminaFill, bossHpFill, xpFill;
    [SerializeField] Text levelText, phaseText;
    [SerializeField] GameObject bossBar;
    [SerializeField] RectTransform partRow;
    [SerializeField] Image partIconTemplate;
    [SerializeField] RectTransform lockMarker;
    [SerializeField] Text banner;
    [SerializeField] float bannerTime = 2f;

    static Hud _instance;
    float _bannerUntil;

    PlayerHealth _me;
    PlayerMotor _motor;
    LockOn _lockOn;
    Boss _boss;
    readonly List<(BossPart part, Image icon)> _icons = new();

    void Awake()
    {
        _instance = this;
        banner.text = "";
        partIconTemplate.gameObject.SetActive(false);
    }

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

    void LateUpdate()
    {
        if (_me != PlayerHealth.Local)
        {
            _me = PlayerHealth.Local;
            _motor = _me ? _me.GetComponent<PlayerMotor>() : null;
            _lockOn = _me ? _me.GetComponent<LockOn>() : null;
        }
        if (_me)
        {
            SetFill(playerHpFill, _me.Hp / _me.MaxHp);
            SetFill(staminaFill, _motor.Stamina / _motor.Tuning.maxStamina);
        }

        if (!_boss)
        {
            _boss = FindAnyObjectByType<Boss>();
            if (_boss) BuildIcons();
        }
        bossBar.SetActive(_boss);
        if (_boss)
        {
            SetFill(bossHpFill, _boss.Hp / _boss.MaxHp);
            foreach (var (part, icon) in _icons)
            {
                icon.sprite = part.IsBroken ? part.iconBroken : part.icon;
                icon.color = part.IsBroken ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
            }
        }

        var run = RunManager.Instance;
        if (run)
        {
            SetFill(xpFill, run.XpToNext > 0 ? (float)run.Xp / run.XpToNext : 1f);
            levelText.text = $"Lv {run.Level}";
            phaseText.text = run.Phase switch
            {
                RunPhase.Waves => $"WAVE {run.Stage + 1}/{run.Tuning.stages.Length}   {run.SecondsLeft / 60}:{run.SecondsLeft % 60:00}",
                RunPhase.Prep => $"PREPARE   {run.SecondsLeft}",
                RunPhase.Boss => "GUARDIAN",
                RunPhase.Victory => "VICTORY",
                RunPhase.Defeat => "DEFEAT",
                _ => "",
            };
        }

        var target = _lockOn ? _lockOn.Target : null;
        Vector3 screen = target ? Camera.main.WorldToScreenPoint(target.transform.position) : default;
        bool showMarker = target && screen.z > 0f;
        lockMarker.gameObject.SetActive(showMarker);
        if (showMarker) lockMarker.position = new Vector3(screen.x, screen.y, 0f);

        if (banner.text.Length > 0 && Time.time >= _bannerUntil) banner.text = "";
    }

    static void SetFill(RectTransform fill, float t) =>
        fill.anchorMax = new Vector2(Mathf.Clamp01(t), fill.anchorMax.y);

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
