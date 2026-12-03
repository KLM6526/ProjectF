using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class FoundryEnvironmentArtTests
{
    const string Art="Assets/_Project/Art/Maps/TempestFoundry/";

    [TestCase("TempestFoundry")]
    [TestCase("GuardianArena")]
    public void ShippedArenaSurfacesUseWorldScaleMineralPigment(string scene)
    {
        bool courtyard=scene=="GuardianArena";
        var dependencies=AssetDatabase.GetDependencies("Assets/_Project/Scenes/"+scene+".unity",true);
        const string image=Art+"Mineral wash.png";
        var wash=LinearSurface(image,768,768,TextureImporterType.Default);
        CollectionAssert.Contains(dependencies,image);
        string folder=courtyard?"Assets/_Project/Art/Maps/Arena/ThreeGateScenery/":Art;
        string[] names=courtyard?new[]{"Paved limestone","Altar sandstone","Carved basalt"}:
            new[]{"Slate","Sandstone","Basalt","Pale strata","Glazed city mosaic"};
        foreach(string name in names)
        {
            string path=folder+name+".mat";
            CollectionAssert.Contains(dependencies,path);
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.AreEqual(courtyard?"Universal Render Pipeline/Lit":"ProjectF/Foundry painted surfaces",material.shader.name,name);
            Assert.IsFalse(ShaderUtil.ShaderHasError(material.shader),name);
            Assert.AreEqual(wash,material.GetTexture(courtyard?"_DetailAlbedoMap":"_MineralWash"),name);
            if(courtyard)
            {
                Assert.IsTrue(material.IsKeywordEnabled("_DETAIL_MULX2"),name);
                Assert.Less(Vector2.Distance(Vector2.one/(136f*.16f),material.GetTextureScale("_DetailAlbedoMap")),.00001f,name);
            }
        }
    }

    [Test]
    public void ShippedWardenUsesLinearReliefAndPolishForSixEnamels()
    {
        const string folder="Assets/_Project/Materials/TempestWarden/";
        var normal=LinearSurface(folder+"Rolled enamel relief.png",1536,1024,TextureImporterType.NormalMap);
        var finish=LinearSurface(folder+"Rolled enamel finish.png",1536,1024,TextureImporterType.Default);
        var dependencies=AssetDatabase.GetDependencies("Assets/_Project/Scenes/TempestFoundry.unity",true);
        var offsets=new HashSet<Vector2>();
        foreach(string name in new[]{"Porcelain armour","Storm ivory","Burnished oxide","Midnight steel","Brass inlay","Dusk lacquer"})
        {
            string path=folder+name+".mat";
            CollectionAssert.Contains(dependencies,path);
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.AreEqual("Universal Render Pipeline/Lit",material.shader.name,name);
            Assert.AreEqual(normal,material.GetTexture("_BumpMap"),name);
            Assert.AreEqual(finish,material.GetTexture("_MetallicGlossMap"),name);
            Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP") && material.IsKeywordEnabled("_METALLICSPECGLOSSMAP"),name);
            Assert.IsTrue(offsets.Add(material.GetTextureOffset("_BaseMap")),name+" duplicated an enamel UV cell.");
        }
    }

    static Texture2D LinearSurface(string path,int width,int height,TextureImporterType kind)
    {
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        Assert.IsNotNull(importer,path);
        Assert.AreEqual(kind,importer.textureType,path);
        Assert.IsFalse(importer.sRGBTexture,path);
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Assert.IsTrue(texture,path);
        Assert.AreEqual(new Vector2Int(width,height),new Vector2Int(texture.width,texture.height),path);
        Assert.Greater(texture.mipmapCount,1,path);
        return texture;
    }

    [Test]
    public void ProductionMasonryRockAndCopperHaveIndependentBrushPlates()
    {
        var plates=new HashSet<Texture2D>();
        foreach(string name in new[]{"Slate","Basalt","Hammered copper"})
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(Art+name+".mat");
            Assert.IsTrue(material,name);
            Assert.AreEqual("ProjectF/Foundry painted surfaces",material.shader.name,name);
            Assert.IsFalse(ShaderUtil.ShaderHasError(material.shader),name);
            var atlas=material.GetTexture("_BaseMap") as Texture2D;
            Assert.IsTrue(atlas,name);
            Assert.IsTrue(plates.Add(atlas),name+" reused an unrelated brush plate");
            Assert.AreEqual(TextureWrapMode.Repeat,atlas.wrapMode);
            Assert.Greater(atlas.mipmapCount,1);
            int low=255,high=0;
            foreach(var pixel in atlas.GetPixels32(2))
            {
                low=Mathf.Min(low,pixel.r);
                high=Mathf.Max(high,pixel.r);
            }
            Assert.Greater(high-low,55,name+" contains no visible pigment variation");
        }
    }

    [TestCase("Canyon pillars")]
    [TestCase("Signal pennants")]
    [TestCase("Rotor vanes")]
    public void LitSideOfNewSculptFacesOutward(string asset)
    {
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+asset+".asset");
        Assert.IsTrue(mesh,asset);
        var positions=mesh.vertices;
        var normals=mesh.normals;
        var triangles=mesh.triangles;
        Assert.AreEqual(positions.Length,normals.Length,asset);
        int valid=0,facing=0;
        for(int i=0;i<triangles.Length;i+=3)
        {
            int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
            Vector3 face=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
            if(face.sqrMagnitude<.000000001f) continue;
            valid++;
            if(Vector3.Dot(face,normals[a]+normals[b]+normals[c])>0) facing++;
        }
        Assert.Greater(valid,100);
        Assert.Greater((float)facing/valid,.985f,asset+" has dark or inward-facing painted surfaces");
    }
}
