using System;
using UnityEngine;

// Socket centres in the fitted right forearm's bind frame. Both weapons share
// the forearm's skin weights, including when a hero is aiming or recoiling.
public static class ArenaRangedSockets
{
    public static bool TryGet(string key, out Vector3 muzzle, out Vector3 forward)
    {
        if (string.Equals(key, "hawk", StringComparison.OrdinalIgnoreCase))
        {
            muzzle = new Vector3(-.166304f, -.714318f, .623447f);
            forward = new Vector3(-.199938f, -.729775f, .653799f);
            return true;
        }
        if (string.Equals(key, "owl", StringComparison.OrdinalIgnoreCase))
        {
            muzzle = new Vector3(-.015580f, -.489475f, .359645f);
            forward = new Vector3(-.371391f, -.656532f, .656532f);
            return true;
        }
        muzzle = Vector3.zero;
        forward = Vector3.forward;
        return false;
    }
}
