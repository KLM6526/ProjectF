using UnityEngine;

/// <summary>Short-lived bullet line. Local visual only.</summary>
public class Tracer : MonoBehaviour
{
    const float Life = 0.06f;
    static Material _material;

    LineRenderer _line;
    float _dieAt;

    public static void Draw(Vector3 from, Vector3 to)
    {
        // ponytail: dash-streak material as a stand-in until the VFX_Tracer texture lands.
        var mat = Fx.TracerMaterial;
        if (!mat) mat = _material ? _material : _material = new Material(Shader.Find("Sprites/Default"));
        var go = new GameObject("Tracer");
        var t = go.AddComponent<Tracer>();
        t._line = go.AddComponent<LineRenderer>();
        t._line.sharedMaterial = mat;
        t._line.positionCount = 2;
        t._line.SetPosition(0, from);
        t._line.SetPosition(1, to);
        t._line.widthMultiplier = 0.04f;
        t._line.startColor = new Color(1f, 0.95f, 0.6f, 0.9f);
        t._line.endColor = new Color(1f, 0.8f, 0.4f, 0.2f);
        t._dieAt = Time.time + Life;
    }

    void Update()
    {
        if (Time.time >= _dieAt) Destroy(gameObject);
    }
}
