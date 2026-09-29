using UnityEditor;

// FishNet's network state does not survive a domain reload, so a script change landing mid-play
// (from us or an external tool) breaks the session with NullReferenceExceptions in TransportManager.
// Hold reloads until Play Mode exits; project-scoped, unlike the editor-wide preference.
[InitializeOnLoad]
static class NoReloadDuringPlay
{
    static NoReloadDuringPlay()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) EditorApplication.LockReloadAssemblies();
            else if (state == PlayModeStateChange.ExitingPlayMode) EditorApplication.UnlockReloadAssemblies();
        };
    }
}
