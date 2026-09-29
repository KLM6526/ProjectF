using UnityEngine;

/// <summary>
/// A collider that takes hits for a <see cref="Damageable"/> (boss part, mob body).
/// Holds the per-box damage multiplier and the attacker-side hit reaction.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Hurtbox : MonoBehaviour
{
    [Tooltip("Multiplier on damage dealt through this box. Weak points > 1.")]
    public float damageMultiplier = 1f;

    public Damageable Owner { get; private set; }
    public int Index { get; private set; }
    public Collider Collider { get; private set; }
    public virtual bool IsBroken => false;
    /// <summary>Broken parts and dormant owners are skipped by every attack and by lock-on.</summary>
    public bool Hittable => !IsBroken && Owner && Owner.CanBeHit;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    Renderer _renderer;
    MaterialPropertyBlock _block;
    Color _color;
    Vector3 _restPos;
    float _flashUntil, _shake;

    public void Init(Damageable owner, int index)
    {
        Owner = owner;
        Index = index;
        _restPos = transform.localPosition;
        Collider = GetComponent<Collider>();
        _renderer = GetComponent<Renderer>();
        _block = new MaterialPropertyBlock();
        if (_renderer) _color = _renderer.sharedMaterial.GetColor(BaseColor);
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
