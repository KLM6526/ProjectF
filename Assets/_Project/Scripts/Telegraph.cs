using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Ground warning shared by the boss and mobs. Runs on every client: shows a decal that ramps up,
/// then the local player judges whether it was hit (dodged on your screen = dodged).
/// </summary>
public static class Telegraph
{
    static readonly Quaternion Flat = Quaternion.Euler(90f, 0f, 0f); // quad faces up

    /// <summary>Warnings currently on the ground (this client): centre, radius, safe inner radius, impact time.</summary>
    public static readonly List<(Vector3 center, float radius, float inner, float impactAt)> Active = new();

    /// <param name="cancelled">Checked every frame; the owner aborts on death or stagger.</param>
    /// <param name="live">Owner's list of live decals so it can clear them when it stops.</param>
    /// <param name="innerRadius">&gt; 0 makes a ring: standing inside the inner circle is safe (boss sweep).</param>
    public static IEnumerator Run(Vector3 center, float radius, float warn, float damage,
        Func<bool> cancelled, List<GameObject> live, FxEvent? startFx = null, FxEvent? impactFx = null,
        float innerRadius = 0f)
    {
        center.y = 0.02f;
        if (startFx is FxEvent s) Fx.Play(s, center);

        var entry = (center, radius, innerRadius, Time.time + warn);
        Active.Add(entry);
        var disk = Decal(center, radius, live, out var mat);
        Material safeMat = null;
        var safe = innerRadius > 0f ? Decal(center + Vector3.up * 0.01f, innerRadius, live, out safeMat) : null;
        if (safeMat) safeMat.color = new Color(0.3f, 0.9f, 1f, 0.8f);

        for (float t = 0f; t < warn && !cancelled(); t += Time.deltaTime)
        {
            mat.color = Color.Lerp(new Color(0.5f, 0f, 0f, 0.4f), new Color(1f, 0.15f, 0.05f, 1f), t / warn);
            yield return null;
        }
        Active.Remove(entry);
        Remove(disk, mat, live);
        if (safe) Remove(safe, safeMat, live);
        if (cancelled()) yield break;
        if (impactFx is FxEvent i) Fx.Play(i, center, Flat, radius * 2f);

        var me = PlayerHealth.Local;
        if (me == null) yield break;
        Vector3 d = me.transform.position - center;
        d.y = 0f;
        // 0.5 = CharacterController radius, so grazing the edge counts.
        float dist = d.magnitude;
        if (dist <= radius + 0.5f && dist > innerRadius - 0.5f)
        {
            if (QaBot.Active) Debug.Log($"[HIT] telegraph r={radius:0.0} dmg={damage:0}");
            me.ReceiveHit(damage, center);
        }
    }

    static GameObject Decal(Vector3 center, float radius, List<GameObject> live, out Material mat)
    {
        var disk = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(disk.GetComponent<Collider>());
        disk.transform.SetPositionAndRotation(center, Flat);
        disk.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        var rend = disk.GetComponent<Renderer>();
        if (Fx.TelegraphMaterial) rend.sharedMaterial = Fx.TelegraphMaterial;
        mat = rend.material;
        live.Add(disk);
        return disk;
    }

    static void Remove(GameObject disk, Material mat, List<GameObject> live)
    {
        live.Remove(disk);
        Object.Destroy(disk);
        Object.Destroy(mat);
    }

    /// <summary>A persistent, non-damaging ring decal (boss barrier). Caller destroys it.</summary>
    public static GameObject Marker(Vector3 center, float radius, Color color)
    {
        var live = new List<GameObject>();
        var disk = Decal(center + Vector3.up * 0.02f, radius, live, out var mat);
        mat.color = color;
        return disk;
    }

    public static void Clear(List<GameObject> live)
    {
        foreach (var d in live)
            if (d) Object.Destroy(d);
        live.Clear();
    }
}
