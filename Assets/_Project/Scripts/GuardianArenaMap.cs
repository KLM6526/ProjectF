using UnityEngine;
using UnityEngine.SceneManagement;

public static class GuardianArenaMap
{
    public const string FoundryScene = "TempestFoundry";
    static readonly Vector3[] RuinPoints = { new(-30, 3, 0), new(0, 6, 0), new(30, 3, 0) };
    public const int FoundryWidth = 296, FoundryDepth = 264;
    static readonly Vector3[] FoundryPoints = { new(-58, 7, 0), new(0, 8, 0), new(58, 7, 0) };
    static int lastScene = -1;
    static bool foundry;
    public static bool IsTempest
    {
        get
        {
            var scene=SceneManager.GetActiveScene();
            if (scene.handle != lastScene)
            {
                lastScene=scene.handle;
                foundry=scene.name == FoundryScene;
            }
            return foundry;
        }
    }
    public static Vector3[] Points => IsTempest ? FoundryPoints : RuinPoints;
    public static Vector2 HalfExtents => IsTempest ? new(FoundryWidth * .5f, FoundryDepth * .5f) : new(60,52);
    public static Vector3 WardenAltar => new(101, 0, 0);
    public static Vector3 Base(int team) => Vector3.forward * ((team == 0 ? -1 : 1) * (IsTempest ? 106 : 42));
    public static bool NearObjective(Vector3 actor, Vector3 point) =>
        Mathf.Abs(actor.y - point.y) < 2.5f && Vector3.ProjectOnPlane(actor - point, Vector3.up).sqrMagnitude < 16;
}
