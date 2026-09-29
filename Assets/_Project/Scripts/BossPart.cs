using UnityEngine;

/// <summary>
/// Hurtbox on a boss collider. Part HP is owned by <see cref="Boss"/>; this only holds tuning and visuals.
/// </summary>
[RequireComponent(typeof(Collider))]
public class BossPart : MonoBehaviour
{
    [Tooltip("Multiplier on damage dealt to the boss's total HP. Weak points > 1.")]
    public float damageMultiplier = 1f;
    [Tooltip("Part HP until it breaks. 0 = unbreakable (main body).")]
    public float breakHp;
    [Tooltip("HUD icons. Parts without an icon are not listed.")]
    public Sprite icon, iconBroken;

    public Boss Boss { get; private set; }
    public int Index { get; private set; }
    public Collider Collider { get; private set; }
    public bool IsBroken { get; private set; }

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Renderer _renderer;
    MaterialPropertyBlock _block;
    Color _color;
    Vector3 _restPos;
    float _flashUntil, _shake;

    public void Init(Boss boss, int index)
    {
        Boss = boss;
        Index = index;
        _restPos = transform.localPosition;
        Collider = GetComponent<Collider>();
        _renderer = GetComponent<Renderer>();
        _block = new MaterialPropertyBlock();
        if (_renderer) _color = _renderer.sharedMaterial.GetColor(BaseColor);
    }

    public void SetBroken(bool broken)
    {
        IsBroken = broken;
        Collider.enabled = !broken;
        if (_renderer) _renderer.enabled = !broken;
    }

    /// <summary>Local-only hit reaction for the attacker: white flash and jitter, lasting the hitstop.</summary>
    public void Flash(float duration, float shake)
    {
        if (!_renderer) return;
        // Floor keeps very short hitstops visible for at least a couple of frames.
        _flashUntil = Time.time + Mathf.Max(duration, 0.05f);
        _shake = shake;
        SetColor(Color.white);
    }

    void Update()
    {
        if (_flashUntil <= 0f) return;
        if (Time.time < _flashUntil)
        {
            transform.localPosition = _restPos + Random.insideUnitSphere * _shake;
            return;
        }
        _flashUntil = 0f;
        transform.localPosition = _restPos;
        SetColor(_color);
    }

    void SetColor(Color c)
    {
        _block.SetColor(BaseColor, c);
        _renderer.SetPropertyBlock(_block);
    }
}
