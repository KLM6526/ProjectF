using UnityEngine;
using UnityEngine.AI;

// Bake the scene's walkable surfaces once so the minimap matches each map and its upper routes.
public static class GuardianTacticalMap
{
    public static Texture2D Bake(Vector2 halfExtents)
    {
        const int size = 192;
        var triangles = NavMesh.CalculateTriangulation();
        var heights = new float[size * size];
        System.Array.Fill(heights, float.NegativeInfinity);
        Vector2 Pixel(Vector3 v) => new((v.x / halfExtents.x + 1f) * .5f * (size - 1),
            (v.z / halfExtents.y + 1f) * .5f * (size - 1));
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        for (int i = 0; i < triangles.indices.Length; i += 3)
        {
            var va = triangles.vertices[triangles.indices[i]];
            var vb = triangles.vertices[triangles.indices[i + 1]];
            var vc = triangles.vertices[triangles.indices[i + 2]];
            var a = Pixel(va); var b = Pixel(vb); var c = Pixel(vc);
            var ab = b - a; var ac = c - a;
            float area = Cross(ab, ac);
            if (Mathf.Abs(area) < .001f) continue;
            Vector2 lo = Vector2.Max(Vector2.zero, Vector2.Min(a, Vector2.Min(b, c)));
            Vector2 hi = Vector2.Min(Vector2.one * (size - 1), Vector2.Max(a, Vector2.Max(b, c)));
            for (int y = Mathf.CeilToInt(lo.y); y <= hi.y; y++)
            for (int x = Mathf.CeilToInt(lo.x); x <= hi.x; x++)
            {
                Vector2 p = new Vector2(x, y) - a;
                float u = Cross(p, ac) / area;
                float v = Cross(ab, p) / area;
                if (u < 0 || v < 0 || u + v > 1) continue;
                int at = x + y * size;
                heights[at] = Mathf.Max(heights[at], va.y + (vb.y - va.y) * u + (vc.y - va.y) * v);
            }
        }
        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float level = heights[i];
            if (float.IsNegativeInfinity(level)) { pixels[i] = new Color32(12, 22, 31, 255); continue; }
            bool border = i > size && (heights[i - size] + 1.6f < level || (i % size > 0 && heights[i - 1] + 1.6f < level));
            pixels[i] = border ? new Color32(108, 131, 139, 255) :
                (Color32)Color.Lerp(new Color32(29, 47, 59, 255), new Color32(78, 102, 113, 255), Mathf.Clamp01(level / 9f));
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "전술 지도 · 보행 가능 지형", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
