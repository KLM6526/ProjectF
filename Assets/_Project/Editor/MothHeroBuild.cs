using UnityEditor;
using UnityEngine;

/// <summary>Registers the new slot without rebuilding the legacy arena/menu or changing saved roster indices.</summary>
public static class MothHeroBuild
{
    public static void Provision()
    {
        var augments = AssetDatabase.LoadAssetAtPath<AugmentLibrary>("Assets/_Project/Tuning/AugmentLibrary.asset");
        var moth = RosterSetup.BuildMoth(augments);
        const string managerPath = "Assets/_Project/Prefabs/RunManager.prefab";
        var root = PrefabUtility.LoadPrefabContents(managerPath);
        try
        {
            var so = new SerializedObject(root.GetComponent<RunManager>());
            var choices = so.FindProperty("characterPrefabs");
            int slot = Roster.IndexOf("Moth");
            if (choices.arraySize <= slot) choices.arraySize = slot + 1;
            choices.GetArrayElementAtIndex(slot).objectReferenceValue = moth;
            if (so.ApplyModifiedPropertiesWithoutUndo())
                PrefabUtility.SaveAsPrefabAsset(root, managerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }
}
