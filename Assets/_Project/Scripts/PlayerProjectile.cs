using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Skill projectile (fox fire, seeds, potions, sonic waves, harpoons, ki blasts). The caster's copy moves,
/// judges hits and calls back into the kit (owner-side judgement, like melee); other clients get a
/// cosmetic copy without callbacks via the kit's RPC.
/// </summary>
public class PlayerProjectile : MonoBehaviour
{
    /// <summary>Enemy hurtbox touched (each target once). Return true to stop here, false to pierce.</summary>
    public Func<Hurtbox, Vector3, bool> OnEnemy;
    /// <summary>Ally passed through (heal-on-pass skills), each ally once.</summary>
    public Action<PlayerHealth> OnAlly;
    /// <summary>Where it ended: hit, ground or out of time. Called once.</summary>
    public Action<Vector3> OnEnd;
    /// <summary>Optional homing target and turn rate in degrees per second.</summary>
    public Transform Homing;
    public float HomingRate;

    Vector3 _velocity;
    float _gravity, _dieAt, _radius;
    PlayerHealth _owner;
    Material _mat;
    bool _ended;
    readonly HashSet<Damageable> _hit = new();
    readonly HashSet<PlayerHealth> _allies = new();

    public static PlayerProjectile Launch(Vector3 origin, Vector3 velocity, float gravity, float life, float radius,
        Color color, float size, PlayerHealth owner = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var visualCollider = go.GetComponent<Collider>();
        visualCollider.enabled = false;
        Destroy(visualCollider);
        go.name = "SkillProjectile";
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * size;
        var rend = go.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var p = go.AddComponent<PlayerProjectile>();
        p._mat = rend.material;
        p._mat.color = color;
        p._velocity = velocity;
        p._gravity = gravity;
        p._dieAt = Time.time + life;
        p._radius = radius;
        p._owner = owner;
        return p;
    }

    void Update()
    {
        if (Homing && HomingRate > 0f)
        {
            Vector3 to = Homing.position - transform.position;
            _velocity = Vector3.RotateTowards(_velocity, to.normalized * _velocity.magnitude, HomingRate * Mathf.Deg2Rad * Time.deltaTime, 0f);
        }
        _velocity.y += _gravity * Time.deltaTime;
        Vector3 pos = transform.position + _velocity * Time.deltaTime;
        transform.position = pos;

        if (OnEnemy != null)
            foreach (var col in Physics.OverlapSphere(pos, _radius))
            {
                if (!col.TryGetComponent<Hurtbox>(out var box) || !box.Hittable || !_hit.Add(box.Owner)) continue;
                if (OnEnemy(box, col.ClosestPoint(pos)))
                {
                    End();
                    return;
                }
            }
        if (OnAlly != null)
        {
            float reach = _radius + 0.8f; // capsule radius and height slack
            foreach (var p in PlayerHealth.All)
                if (p != _owner && p.IsAlive && (p.transform.position - pos).sqrMagnitude < reach * reach && _allies.Add(p))
                    OnAlly(p);
        }
        if (pos.y <= 0.05f || Time.time >= _dieAt) End();
    }

    void End()
    {
        if (_ended) return;
        _ended = true;
        OnEnd?.Invoke(transform.position);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (_mat) Destroy(_mat);
    }
}
