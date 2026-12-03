using UnityEngine;

public sealed class FoundryWindVent : MonoBehaviour
{
    public Vector3 landing;
    public Transform impeller;
    public Transform[] currents;
    public int Departures { get; private set; }
    float nextUse;

    void Update()
    {
        if (impeller) impeller.Rotate(0, 100 * Time.deltaTime, 0, Space.Self);
        for (int i = 0; i < currents.Length; i++)
        {
            float t = Mathf.Repeat(Time.time * .46f + i / (float)currents.Length, 1);
            var ring = currents[i];
            ring.localPosition = Vector3.up * (.2f + 2.9f * t);
            ring.localScale = Vector3.one * (1f - .55f * t);
            ring.localRotation = Quaternion.Euler(0, 160 * t + i * 40, 0);
        }
        if (Time.time < nextUse || !GuardianMatch.Instance || !GuardianMatch.Instance.Active) return;
        var player = PlayerHealth.Local;
        if (!player || !player.IsAlive) return;
        Vector3 relative = player.transform.position - transform.position;
        if (relative.y < -.3f || relative.y > 2.4f || relative.x * relative.x + relative.z * relative.z > 5f) return;
        var motor = player.GetComponent<PlayerMotor>();
        if (!motor.BeginWindRide(landing)) return;
        Departures++;
        nextUse = Time.time + 1.8f;
        GuardianSoundscape.WindLift();
        Fx.Play(FxEvent.Dash, player.transform.position, Quaternion.LookRotation(Vector3.up, Vector3.forward));
    }
}
