using UnityEngine;
using UnityEngine.Rendering;

/// <summary>The lunar school has a single visual vocabulary: curled bolts, orbiting crescents, scales and a final vertical beam.</summary>
public sealed class MothMoonlight : MonoBehaviour
{
    public enum Cue : byte { Needle, Mark, Echo, Fold, Bloom, Orbit, Beam }
    const int Nodes = 19;
    static readonly Color Pearl = new(.83f, 1f, .91f), Iris = new(.68f, .48f, 1f), Gold = new(1f, .84f, .48f);
    static Material fallback;
    readonly Vector3[] points = new Vector3[Nodes];
    LineRenderer[] lines;
    Cue cue;
    float began, duration, radius;
    Vector3 end;

    public static void Needle(Vector3 from, Vector3 to)
    {
        var fx = Create(Cue.Needle, from, .08f, .16f);
        fx.end = to - from;
        fx.Draw(0);
    }

    public static void Show(Cue kind, Vector3 center, float reach, float seconds)
    {
        var fx = Create(kind, center, reach, seconds);
        fx.Draw(0);
    }

    static MothMoonlight Create(Cue kind, Vector3 center, float reach, float seconds)
    {
        var go = new GameObject("Moth " + kind);
        go.transform.position = center;
        var fx = go.AddComponent<MothMoonlight>();
        fx.cue = kind;
        fx.radius = reach;
        fx.duration = Mathf.Max(.04f, seconds);
        fx.began = Time.time;
        int count = kind == Cue.Orbit || kind == Cue.Bloom ? 5 : kind == Cue.Needle ? 2 : 3;
        fx.lines = new LineRenderer[count];
        var ink = Fx.TracerMaterial;
        if (!ink) ink = fallback ? fallback : fallback = new Material(Shader.Find("Sprites/Default"));
        for (int i = 0; i < count; i++)
        {
            Transform part = new GameObject("Filament").transform;
            part.SetParent(go.transform, false);
            var line = part.gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = ink;
            line.useWorldSpace = false;
            line.positionCount = Nodes;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.startColor = i % 2 == 0 ? Pearl : Iris;
            line.endColor = i == 0 ? Gold : Iris;
            line.numCornerVertices = 1;
            fx.lines[i] = line;
        }
        return fx;
    }

    void Update()
    {
        float t = (Time.time - began) / duration;
        if (t >= 1) { Destroy(gameObject); return; }
        Draw(t);
    }

    void Draw(float t)
    {
        float fade = Mathf.Clamp01(1.3f - t);
        for (int j = 0; j < lines.Length; j++)
        {
            float phase = j * Mathf.PI * 2f / lines.Length;
            var line = lines[j];
            line.startWidth = (cue == Cue.Beam ? .43f : cue == Cue.Needle ? .067f : .075f) * fade;
            line.endWidth = line.startWidth * .16f;
            for (int i = 0; i < Nodes; i++)
            {
                float u = (float)i / (Nodes - 1);
                float turn = phase + u * 1.9f + t * 2.7f;
                Vector3 dir = new(Mathf.Cos(turn), 0, Mathf.Sin(turn));
                switch (cue)
                {
                    case Cue.Needle:
                        Vector3 side = Vector3.Cross(end.normalized, Vector3.up);
                        float v = Mathf.Clamp01(t * 1.38f + u * .50f);
                        points[i] = end * v + side * ((j == 0 ? -1 : 1) * Mathf.Sin(u * Mathf.PI) * .13f);
                        break;
                    case Cue.Beam:
                        float r = Mathf.Lerp(.25f, radius * .36f, u) * (1 - .68f * t);
                        points[i] = dir * r + Vector3.up * (u * 8f);
                        break;
                    case Cue.Orbit:
                        float orbit = phase + t * 5.5f + u * .92f;
                        points[i] = new Vector3(Mathf.Cos(orbit) * radius, .55f + Mathf.Sin(orbit * 2) * .45f + u * .55f,
                            Mathf.Sin(orbit) * radius) * (1 - t * .53f);
                        break;
                    case Cue.Bloom:
                        points[i] = dir * radius * (.14f + .79f * t + u * .11f) +
                            Vector3.up * (-.64f + .42f * t + Mathf.Sin(u * Mathf.PI) * .85f);
                        break;
                    case Cue.Fold:
                        points[i] = dir * (radius * Mathf.Sin(u * Mathf.PI)) + Vector3.up * (u * 1.7f - .48f + t);
                        break;
                    case Cue.Mark:
                        points[i] = new Vector3(dir.x, Mathf.Sin(turn), dir.z * .26f) * (radius * (.85f + t * .47f));
                        break;
                    default:
                        points[i] = dir * radius * (.20f + t * .85f) + Vector3.up * (.11f + u * .29f);
                        break;
                }
            }
            line.SetPositions(points);
        }
    }
}
