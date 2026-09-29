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

    /// <param name="cancelled">Checked every frame; the owner aborts on death or stagger.</param>
    /// <param name="live">Owner's list of live decals so it can clear them when it stops.</param>
    public static IEnumerator Run(Vector3 center, float radius, float warn, float damage,
        Func<bool> cancelled, List<GameObject> live, FxEvent? startFx = null, FxEvent? impactFx = null)
    {
        center.y = 0.02f;
        if (startFx is FxEvent s) Fx.Play(s, center);

        var disk = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(disk.GetComponent<Collider>());
        disk.transform.SetPositionAndRotation(center, Flat);
        disk.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        var rend = disk.GetComponent<Renderer>();
        if (Fx.TelegraphMaterial) rend.sharedMaterial = Fx.TelegraphMaterial;
        var mat = rend.material;
        live.Add(disk);

        for (float t = 0f; t < warn && !cancelled(); t += Time.deltaTime)
        {
            mat.color = Color.Lerp(new Color(0.5f, 0f, 0f, 0.4f), new Color(1f, 0.15f, 0.05f, 1f), t / warn);
            yield return null;
        }
        live.Remove(disk);
        Object.Destroy(disk);
        Object.Destroy(mat);
        if (cancelled()) yield break;
        if (impactFx is FxEvent i) Fx.Play(i, center, Flat, radius * 2f);

        var me = PlayerHealth.Local;
        if (me == null) yield break;
        Vector3 d = me.transform.position - center;
        d.y = 0f;
        // 0.5 = CharacterController radius, so grazing the edge counts.
        if (d.magnitude <= radius + 0.5f) me.ReceiveHit(damage);
    }

    public static void Clear(List<GameObject> live)
    {
        foreach (var d in live)
            if (d) Object.Destroy(d);
        live.Clear();
    }
}
