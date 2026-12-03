using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Segmented hazard marks stay aligned with the eventual hit even when the target moves.
public sealed class TempestWarning : MonoBehaviour
{
    readonly List<Vector3> _vertices = new();
    readonly List<int> _indices = new();
    Mesh _mesh;
    MeshRenderer _renderer;
    Material _impactMaterial;
    TempestAttack _attack;
    float _born, _impactEnd;

    public static TempestWarning Show(TempestAttack attack, Material warning, Material impact, Transform encounter)
    {
        var go = new GameObject("아라크 · 공격 예고");
        go.transform.SetParent(encounter, true);
        go.transform.SetPositionAndRotation(attack.Origin + Vector3.up * 0.14f, Quaternion.LookRotation(attack.Direction));
        var v = go.AddComponent<TempestWarning>();
        v._renderer = go.AddComponent<MeshRenderer>();
        v._renderer.shadowCastingMode = ShadowCastingMode.Off;
        v._renderer.receiveShadows = false;
        v._renderer.sharedMaterial = warning;
        v._impactMaterial = impact;
        v._attack = attack;
        v._born = Time.time;
        v._mesh = new Mesh { name = "아라크 · 공격 범위" };
        go.AddComponent<MeshFilter>().sharedMesh = v._mesh;
        v.Build();
        return v;
    }

    void Build()
    {
        if (_attack.Pattern is TempestPattern.ArcLance or TempestPattern.CrossDischarge)
        {
            int arms = _attack.Pattern == TempestPattern.CrossDischarge ? 4 : 1;
            for(int arm=0;arm<arms;arm++)
            {
                float w = _attack.HalfWidth, length = _attack.Outer;
                Quaternion turn = Quaternion.Euler(0,90*arm,0);
                void Line(float x,float z,float endX,float endZ,float stroke) =>
                    Strip(turn*new Vector3(x,0,z),turn*new Vector3(endX,0,endZ),stroke);
                Line(-w,0,-w,length,.18f); Line(w,0,w,length,.18f); Line(-w,length,w,length,.16f);
                for(float z=1;z<length;z+=1.65f)
                {
                    Line(-w+.2f,z-.55f,0,z,.12f);
                    Line(0,z,w-.2f,z-.55f,.12f);
                }
            }
        }
        else
        {
            Band(_attack.Outer - 0.16f, _attack.Outer, 1);
            if (_attack.Inner > 0) Band(_attack.Inner, _attack.Inner + 0.16f, 1);
            for (float r = _attack.Inner + 0.45f; r < _attack.Outer - 0.35f; r += 0.85f)
                Band(r, r + 0.09f, 0.68f);
            int marks = _attack.Inner > 0 ? 24 : 12;
            for (int i = 0; i < marks; i++)
            {
                Vector3 ray = Direction(i / (float)marks * 360);
                Strip(ray * (_attack.Outer - 0.8f), ray * (_attack.Outer - 0.24f), 0.12f);
            }
        }
        _mesh.SetVertices(_vertices);
        _mesh.SetTriangles(_indices, 0);
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
    }

    void Band(float inner, float outer, float fraction)
    {
        const int segments = 60;
        for (int i = 0; i < segments; i++)
        {
            Vector3 a = Direction(i * 360f / segments), b = Direction((i + fraction) * 360f / segments);
            Quad(a * inner, a * outer, b * outer, b * inner);
        }
    }

    static Vector3 Direction(float angle) => Quaternion.Euler(0, angle, 0) * Vector3.forward;

    void Strip(Vector3 a, Vector3 b, float width)
    {
        Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized * (width * 0.5f);
        Quad(a - side, b - side, b + side, a + side);
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int i = _vertices.Count;
        _vertices.Add(a); _vertices.Add(b); _vertices.Add(c); _vertices.Add(d);
        _indices.Add(i); _indices.Add(i + 1); _indices.Add(i + 2);
        _indices.Add(i); _indices.Add(i + 2); _indices.Add(i + 3);
    }

    public void Impact()
    {
        _impactEnd = Time.time + 0.32f;
        _renderer.sharedMaterial = _impactMaterial;
        _renderer.enabled = true;
        if (_attack.Pattern == TempestPattern.CrossDischarge)
        {
            for(int arm=0;arm<4;arm++)
            {
                Vector3 direction=Quaternion.Euler(0,90*arm,0)*_attack.Direction;
                Vector3 emitter=_attack.Origin+Vector3.up*9;
                Vector3 knee=_attack.Origin+direction*8+Vector3.up*(arm%2+2);
                Tracer.Draw(emitter,knee);
                Tracer.Draw(knee,_attack.Origin+direction*_attack.Outer+Vector3.up*.25f);
            }
            return;
        }
        Vector3 from = _attack.Origin + Vector3.up * (_attack.Pattern == TempestPattern.ArcLance ? 10f : 17f);
        Vector3 to = _attack.Origin + (_attack.Pattern == TempestPattern.ArcLance ? _attack.Direction * _attack.Outer : Vector3.up * 0.3f);
        for (int i = 0; i < 3; i++)
        {
            Vector3 mid = Vector3.Lerp(from, to, 0.48f) + new Vector3(Mathf.Sin(i * 2.1f), 0, Mathf.Cos(i * 2.1f)) * 1.3f;
            Tracer.Draw(from, mid);
            Tracer.Draw(mid, to);
        }
    }

    void Update()
    {
        if (_impactEnd > 0)
        {
            if (Time.time >= _impactEnd) Destroy(gameObject);
            return;
        }
        // Keep the edges continuously legible. The final pulse brightens without hiding the footprint.
        _renderer.sharedMaterial = Time.time - _born > _attack.Duration - 0.22f ? _impactMaterial : _renderer.sharedMaterial;
    }

    void OnDestroy() { if (_mesh) Destroy(_mesh); }
}
