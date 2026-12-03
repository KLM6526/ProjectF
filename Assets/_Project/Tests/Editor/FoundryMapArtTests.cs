using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal class FoundryMapArtTests
{
    const string Directory = "Assets/_Project/Art/Maps/TempestFoundry";

    [Test]
    public void ShippedFoundryReferencesPaintedSkyAndGalleryMeshes()
    {
        string scenePath = "Assets/_Project/Scenes/TempestFoundry.unity";
        var scene = SceneManager.GetSceneByPath(scenePath);
        bool openedHere = !scene.isLoaded;
        if (openedHere) scene = EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive);
        try
        {
            var dependencies = AssetDatabase.GetDependencies(scenePath,true);
            CollectionAssert.Contains(dependencies,Directory + "/Canyon cloud sea.png");
            CollectionAssert.Contains(dependencies,Directory + "/Arach at the Foundry.png");
            var filters = scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MeshFilter>(true)).ToArray();
            foreach (var name in new[]{"Windshear juniper","Leeward acacia","Amber oatgrass","Canyon aqueduct arcades","Spillway cascades"})
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Directory + "/" + name + ".asset");
                Assert.IsTrue(mesh,name);
                Assert.Greater(mesh.vertexCount,450,name);
                Assert.AreEqual(mesh.vertexCount,mesh.colors32.Length,name);
                var instance = filters.FirstOrDefault(filter=>filter.sharedMesh==mesh);
                Assert.IsTrue(instance,name + " missing from playable scene");
                Assert.IsFalse(instance.GetComponent<Collider>(),name + " must keep routes open");
                var shader = instance.GetComponent<MeshRenderer>().sharedMaterial.shader;
                Assert.AreEqual("ProjectF/Foundry painted garden",shader.name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader),shader.name);
            }
            Assert.IsFalse(ShaderUtil.ShaderHasError(Shader.Find("ProjectF/Foundry sky")));
        }
        finally { if (openedHere) EditorSceneManager.CloseScene(scene,true); }
    }
}
