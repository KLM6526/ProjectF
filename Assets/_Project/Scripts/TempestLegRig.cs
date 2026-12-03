using UnityEngine;

// Telescoping shoulders carry the moving furnace while the six talons retain fixed ground contacts.
public sealed class TempestLegRig : MonoBehaviour
{
    public Transform arm, pauldron, shin, piston, ceiling, heelPlate, midBand, darkRail, joint, foot;

    public void Pose(float height, float impulse, int leg, Vector3 footOffset = default)
    {
        float extension = Mathf.Clamp01(height / TempestWarden.RaisedHeight);
        Vector3 shoulder = new(0, height + 2.08f, 2.2f);
        float wave = Mathf.Sin(leg * 1.73f) * impulse;
        Vector3 knee = new(wave * 0.22f, 3.8f + extension * 5.95f + impulse * 0.38f,
            6.62f + (1 - extension) * 1.30f);
        Vector3 ankle = new(0,1.33f,8.85f);
        knee += new Vector3(footOffset.x*.40f,footOffset.y*.56f,footOffset.z*.49f);
        ankle += footOffset;
        Span(arm, shoulder,knee,1.13f);
        Span(pauldron,Vector3.Lerp(shoulder,knee,.07f)+Vector3.up*.44f,knee+Vector3.up*.32f,1.13f);
        Span(shin,ankle,knee,.79f);
        Vector3 shinTop=Vector3.Lerp(ankle,knee,.90f), shinMiddle=Vector3.Lerp(ankle,knee,.52f);
        Span(ceiling,shinMiddle,shinTop+Vector3.forward*.12f,1.07f);
        Span(heelPlate,Vector3.Lerp(ankle,knee,.13f),Vector3.Lerp(ankle,knee,.47f)+Vector3.forward*.14f,.82f);
        Span(midBand,Vector3.Lerp(ankle,knee,.46f),Vector3.Lerp(ankle,knee,.52f),.83f);
        Span(piston,Vector3.Lerp(ankle,knee,.12f) + Vector3.right*.68f,
            Vector3.Lerp(ankle,knee,.79f) + Vector3.right*.68f,.23f);
        Span(darkRail,Vector3.Lerp(ankle,knee,.07f)-Vector3.right*.62f,
            Vector3.Lerp(ankle,knee,.82f)-Vector3.right*.62f,.23f);
        joint.localPosition=knee;
        foot.localPosition = new Vector3(0,0,8.85f) + footOffset;
    }

    static void Span(Transform part,Vector3 from,Vector3 to,float radius)
    {
        Vector3 axis=to-from;
        part.localPosition=(from+to)*.5f;
        part.localRotation=Quaternion.FromToRotation(Vector3.up,axis.normalized);
        part.localScale=new Vector3(radius,axis.magnitude,radius);
    }
}
