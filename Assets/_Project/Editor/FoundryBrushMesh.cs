using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Grid patches carry brush color and wind weight independently of the collider mesh.
internal sealed class FoundryBrushMesh
{
    readonly List<Vector3> positions = new();
    readonly List<Color32> paint = new();
    readonly List<Vector2> coordinates = new();
    readonly List<int> triangles = new();

    internal static Color Pigment(string hex)
    {
        if (!ColorUtility.TryParseHtmlString("#" + hex, out var color)) throw new ArgumentException(hex);
        color.a = 0;
        return color;
    }

    internal void Patch(int columns, int rows, Func<float,float,(Vector3 position, Color color)> sample)
    {
        int start = positions.Count;
        for (int row = 0; row <= rows; row++)
        for (int col = 0; col <= columns; col++)
        {
            float u = col / (float)columns, v = row / (float)rows;
            var point = sample(u,v);
            positions.Add(point.position);
            paint.Add(point.color);
            coordinates.Add(new Vector2(u,v));
            if (row == 0 || col == 0) continue;
            int d = start + row * (columns + 1) + col;
            int a = d - columns - 2;
            triangles.Add(a); triangles.Add(d - 1); triangles.Add(a + 1);
            triangles.Add(a + 1); triangles.Add(d - 1); triangles.Add(d);
        }
    }

    internal Mesh Save(string name)
    {
        string path = TempestFoundryBuild.Art + "/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) { mesh = new Mesh { name = name }; AssetDatabase.CreateAsset(mesh,path); }
        mesh.Clear();
        mesh.indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(positions); mesh.SetUVs(0,coordinates);
        mesh.SetColors(paint); mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    internal static Material Material(string name,float flow = 0)
    {
        string path = TempestFoundryBuild.Art + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("ProjectF/Foundry painted garden");
        if (!shader) throw new InvalidOperationException("Missing Foundry garden shader");
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material,path); }
        material.shader = shader;
        material.enableInstancing = true;
        material.SetFloat("_Flow",flow);
        EditorUtility.SetDirty(material);
        return material;
    }

    internal static GameObject Place(GameObject parent, Mesh mesh, Material paint, Vector3 at, float scale = 1, float yaw = 0)
    {
        var instance = new GameObject(mesh.name);
        instance.transform.SetParent(parent.transform,false);
        instance.transform.localPosition = at;
        instance.transform.localRotation = Quaternion.Euler(0,yaw,0);
        instance.transform.localScale = Vector3.one * scale;
        instance.AddComponent<MeshFilter>().sharedMesh = mesh;
        instance.AddComponent<MeshRenderer>().sharedMaterial = paint;
        return instance;
    }
}
