using UnityEngine;

/// <summary>
/// Client-local mob projectile. No network object: the shot is broadcast once and every client
/// simulates it, but only the local player's own copy can hurt them (victim-side judgement).
/// </summary>
public class Projectile : MonoBehaviour
{
    const float HitRadius = 0.7f; // CharacterController radius + projectile size
    const float Lifetime = 4f;

    /// <summary>Live projectiles on this client (QA bot dodging).</summary>
    public static readonly System.Collections.Generic.List<Projectile> Live = new();
    public Vector3 Velocity => _velocity;

    Vector3 _velocity;
    float _damage, _dieAt;

    public static void Fire(Vector3 origin, Vector3 direction, float speed, float damage)
    {
        // ponytail: primitive sphere, swap for a VFX prefab when mob art lands.
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(go.GetComponent<Collider>());
        go.transform.position = origin;
        go.transform.localScale = Vector3.one * 0.35f;
        go.GetComponent<Renderer>().material.color = new Color(0.3f, 0.95f, 1f);
        var p = go.AddComponent<Projectile>();
        p._velocity = direction.normalized * speed;
        p._damage = damage;
        p._dieAt = Time.time + Lifetime;
        Live.Add(p);
    }

    void Update()
    {
        transform.position += _velocity * Time.deltaTime;
        var me = PlayerHealth.Local;
        if (me && (me.transform.position - transform.position).sqrMagnitude < HitRadius * HitRadius)
        {
            if (QaBot.Active) Debug.Log($"[HIT] projectile dmg={_damage:0}");
            me.ReceiveHit(_damage, transform.position - _velocity.normalized);
            Destroy(gameObject);
        }
        else if (Time.time > _dieAt || Blocked()) Destroy(gameObject);
    }

    bool Blocked()
    {
        foreach (var col in Physics.OverlapSphere(transform.position, 0.2f, Physics.AllLayers, QueryTriggerInteraction.Collide))
            if (col.TryGetComponent<ProjectileBlocker>(out _)) return true;
        return false;
    }

    void OnDestroy()
    {
        Live.Remove(this);
        Destroy(GetComponent<Renderer>().material);
    }
}
