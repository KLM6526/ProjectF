using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(CinemachineOrbitalFollow),typeof(CinemachineRotationComposer))]
public sealed class FoundryRaidCamera : MonoBehaviour
{
    CinemachineOrbitalFollow orbit;
    CinemachineRotationComposer aim;
    float normalRadius;
    Vector3 normalAim;
    float raidBlend;
    PlayerHealth tracked;
    RifleWeapon rifle;

    void Awake()
    {
        orbit=GetComponent<CinemachineOrbitalFollow>();
        aim=GetComponent<CinemachineRotationComposer>();
        normalRadius=orbit.Radius;
        normalAim=aim.TargetOffset;
    }

    void Update()
    {
        var p=PlayerHealth.Local;
        if(tracked!=p) { tracked=p; rifle=p?p.GetComponent<RifleWeapon>():null; }
        float desired=0;
        if(p && p.IsAlive && GuardianMatch.Instance && GuardianMatch.Instance.Active &&
            TempestWarden.Instance && TempestWarden.Instance.CanBeHit && !(rifle && rifle.Aiming))
        {
            float d=Vector3.Distance(p.transform.position,GuardianArenaMap.WardenAltar);
            desired=Mathf.SmoothStep(1,0,Mathf.InverseLerp(18,42,d));
        }
        raidBlend=Mathf.MoveTowards(raidBlend,desired,Time.deltaTime*1.15f);
        orbit.Radius=normalRadius+raidBlend*5.7f;
        aim.TargetOffset=normalAim+Vector3.up*(1.1f*raidBlend);
    }

    void OnDisable()
    {
        if (orbit) orbit.Radius=normalRadius;
        if (aim) aim.TargetOffset=normalAim;
    }
}
