using UnityEngine;

public sealed class FoundryTurbine : MonoBehaviour
{
    public float speed = 17;
    void Update() => transform.Rotate(Vector3.forward, speed * Time.deltaTime, Space.Self);
}
