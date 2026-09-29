using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Catches prefab states that only fail at Play time (FishNet hash errors, unwired tuning, missing scripts).</summary>
public class PrefabIntegrityTests
{
    static IEnumerable<GameObject> ProjectPrefabs() =>
        AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" })
            .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)));

    [Test]
    public void NetworkPrefabsHaveAssetPathHash()
    {
        foreach (var nob in ProjectPrefabs().Select(p => p.GetComponent<NetworkObject>()).Where(n => n))
            Assert.AreNotEqual(0UL, nob.AssetPathHash, $"{nob.name}: run Tools/Fish-Networking/Utility/Refresh Default Prefabs");
    }

    [Test]
    public void PrefabsHaveNoMissingScripts()
    {
        foreach (var p in ProjectPrefabs())
        foreach (var t in p.GetComponentsInChildren<Transform>(true))
            Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), $"{p.name}/{t.name}");
    }

    [Test]
    public void TuningIsAssigned()
    {
        AssertAssigned<PlayerMotor>("Assets/_Project/Prefabs/Player.prefab");
        AssertAssigned<Boss>("Assets/_Project/Prefabs/Boss.prefab");
        AssertAssigned<RunManager>("Assets/_Project/Prefabs/RunManager.prefab");
        AssertAssigned<PlayerMotor>("Assets/_Project/Prefabs/Player_Hawk.prefab");
        foreach (var player in new[] { "Player", "Player_Hawk" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{player}.prefab");
            Assert.IsNotNull(go.GetComponent<PlayerSkills>().Kit, $"{player} kit");
            Assert.IsNotNull(go.GetComponent<PlayerAugments>().Library, $"{player} augments");
            Assert.IsNotNull(go.GetComponent<CharacterKit>(), $"{player} character kit");
        }
        foreach (var mob in new[] { "Mob_Grunt", "Mob_Shooter", "Mob_Elite" })
            AssertAssigned<Mob>($"Assets/_Project/Prefabs/{mob}.prefab");
    }

    [Test]
    public void FxLibraryCoversEveryEvent()
    {
        var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>("Assets/_Project/Tuning/FxLibrary.asset");
        Assert.IsNotNull(lib, "FxLibrary missing: run ProjectF/Setup Phase 1 Combat");
        Assert.IsNotNull(lib.bgm, "bgm");
        Assert.IsNotNull(lib.telegraph, "telegraph material");
        foreach (FxEvent evt in System.Enum.GetValues(typeof(FxEvent)))
        {
            var e = lib.entries.FirstOrDefault(x => x.evt == evt);
            Assert.IsNotNull(e, $"{evt} entry");
            Assert.IsTrue(e.clips.Length > 0 && e.clips.All(c => c), $"{evt} clips");
        }
    }

    static void AssertAssigned<T>(string path) where T : Component
    {
        var c = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<T>();
        Assert.IsNotNull(new SerializedObject(c).FindProperty("tuning").objectReferenceValue, $"{path} {typeof(T).Name}.tuning");
    }
}
