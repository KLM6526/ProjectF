using UnityEngine;

/// <summary>
/// Client-local cosmetic shapes for skills: ground zones, placed objects (walls, flags, trees, turrets)
/// and tethers. Everything cleans itself up (object and material) after its duration.
/// ponytail: primitives and flat colors until skill VFX art lands.
/// </summary>
public class SkillVisual : MonoBehaviour
{
    static Material _lineFallback;

    float _dieAt;
    Transform _follow;
    bool _following;
    Vector3 _offset;
    Material _mat;
    LineRenderer _line;
    Transform _a, _b;

    /// <summary>Flat colored disc on the ground; optionally rides along with a transform.</summary>
    public static GameObject Zone(Vector3 center, float radius, Color color, float duration, Transform follow = null)
    {
        var disk = Telegraph.Marker(center, radius, color);
        var v = disk.AddComponent<SkillVisual>();
        v.Init(duration, disk.GetComponent<Renderer>().material);
        if (follow)
        {
            v._follow = follow;
            v._following = true;
            v._offset = disk.transform.position - follow.position;
            v._offset.x = v._offset.z = 0f;
        }
        return disk;
    }

    /// <summary>A placed primitive (wall, flag, tree...). Walls can stop mob projectiles.</summary>
    public static GameObject Block(PrimitiveType shape, Vector3 position, Quaternion rotation, Vector3 scale, Color color,
        float duration, bool blocksProjectiles = false)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = "SkillBlock";
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = scale;
        var col = go.GetComponent<Collider>();
        // Trigger only: never pushes players or stops shots/melee overlaps (they ignore triggers).
        col.isTrigger = true;
        if (blocksProjectiles) go.AddComponent<ProjectileBlocker>();
        else Destroy(col);
        var rend = go.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var mat = rend.material;
        mat.color = color;
        go.AddComponent<SkillVisual>().Init(duration, mat);
        return go;
    }

    /// <summary>A line between two transforms (links, tethers) for a while.</summary>
    public static void Link(Transform a, Transform b, Color color, float duration)
    {
        if (!a || !b) return;
        var go = new GameObject("SkillLink");
        var v = go.AddComponent<SkillVisual>();
        v._line = go.AddComponent<LineRenderer>();
        v._line.sharedMaterial = Fx.TracerMaterial ? Fx.TracerMaterial : _lineFallback ? _lineFallback : _lineFallback = new Material(Shader.Find("Sprites/Default"));
        v._line.positionCount = 2;
        v._line.widthMultiplier = 0.12f;
        v._line.startColor = v._line.endColor = color;
        v._a = a;
        v._b = b;
        v.Init(duration, null);
        v.LateUpdate();
    }

    void Init(float duration, Material mat)
    {
        _dieAt = Time.time + duration;
        _mat = mat;
    }

    void LateUpdate()
    {
        if (Time.time >= _dieAt || (_line && (!_a || !_b)))
        {
            Destroy(gameObject);
            return;
        }
        if (_following)
        {
            if (!_follow) { Destroy(gameObject); return; } // followed object is gone
            transform.position = _follow.position + _offset;
        }
        if (_line)
        {
            _line.SetPosition(0, _a.position + Vector3.up);
            _line.SetPosition(1, _b.position + Vector3.up);
        }
    }

    void OnDestroy()
    {
        if (_mat) Destroy(_mat);
    }
}

/// <summary>Marks a skill object that destroys mob projectiles entering it (walls, smoke).</summary>
public class ProjectileBlocker : MonoBehaviour { }
