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

    public Boss Boss { get; private set; }
    public int Index { get; private set; }
    public Collider Collider { get; private set; }
    public bool IsBroken { get; private set; }

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Renderer _renderer;
    MaterialPropertyBlock _block;
    Color _color;
    float _flashUntil;

    public void Init(Boss boss, int index)
    {
        Boss = boss;
        Index = index;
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

    /// <summary>Local-only hit flash for the attacker.</summary>
    public void Flash()
    {
        if (!_renderer) return;
        _flashUntil = Time.time + 0.08f;
        SetColor(Color.white);
    }

    void Update()
    {
        if (_flashUntil > 0f && Time.time >= _flashUntil)
        {
            _flashUntil = 0f;
            SetColor(_color);
        }
    }

    void SetColor(Color c)
    {
        _block.SetColor(BaseColor, c);
        _renderer.SetPropertyBlock(_block);
    }
}
