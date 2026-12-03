using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class HeroPaintTests
{
    [Test]
    public void PlayableSculptsUseTheirOwnBrushworkAndTheTwoTeamsShareTheSameUvAtlas()
    {
        const string folder="Assets/_Project/Art/Characters/ArenaFigures";
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(folder+"/ArenaFighterLibrary.asset");
        var shader=Shader.Find("ProjectF/Painted Hero");
        Assert.IsNotNull(shader);
        Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        var atlases=new HashSet<Texture>();
        foreach(string key in Roster.Keys)
        {
            string hero=key.ToLowerInvariant();
            int i=ArenaFighterModel.Index(hero);
            Material tide=library.MaterialFor(i,0),ember=library.MaterialFor(i,1);
            Assert.AreSame(shader,tide.shader,hero);
            Assert.AreSame(shader,ember.shader,hero);
            Assert.AreNotSame(tide,ember,hero);
            Texture paint=tide.GetTexture("_BaseMap");
            Assert.AreSame(paint,ember.GetTexture("_BaseMap"),hero);
            Assert.AreEqual(folder+"/PortraitSculpts/"+hero+"_Albedo.png",AssetDatabase.GetAssetPath(paint));
            Assert.AreEqual(2048,paint.width);
            Assert.AreEqual(2048,paint.height);
            var pigmentImport=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(paint));
            Assert.AreEqual(TextureImporterMipFilter.KaiserFilter,pigmentImport.mipmapFilter,hero+" downsampled brushwork");
            var cloth=tide.GetTexture("_SashMap");
            Assert.AreSame(cloth,ember.GetTexture("_SashMap"));
            Assert.AreEqual(512,cloth.width);
            var surface=tide.GetTexture("_SurfaceMap");
            Assert.AreSame(surface,ember.GetTexture("_SurfaceMap"),hero);
            var surfacePath=folder+"/PortraitSculpts/"+hero+"_Surface.png";
            Assert.AreEqual(surfacePath,AssetDatabase.GetAssetPath(surface),hero);
            Assert.AreEqual(1024,surface.width,hero);
            Assert.AreEqual(1024,surface.height,hero);
            var importer=(TextureImporter)AssetImporter.GetAtPath(surfacePath);
            Assert.IsFalse(importer.sRGBTexture,hero+" linear surface mask");
            Assert.IsTrue(importer.mipmapEnabled,hero+" surface mips");
            Assert.AreEqual(1,tide.GetFloat("_HasSurface"),hero);
            Texture relief=tide.GetTexture("_BumpMap");
            Assert.AreSame(relief,ember.GetTexture("_BumpMap"),hero);
            string reliefPath=folder+"/PortraitSculpts/"+hero+"_Normal.png";
            Assert.AreEqual(reliefPath,AssetDatabase.GetAssetPath(relief));
            var normalImport=(TextureImporter)AssetImporter.GetAtPath(reliefPath);
            Assert.AreEqual(TextureImporterType.NormalMap,normalImport.textureType,hero);
            Assert.IsTrue(normalImport.mipmapEnabled,hero);
            Assert.That(relief.width,Is.GreaterThanOrEqualTo(1024),hero);
            Assert.AreEqual(library.models[i].vertexCount,library.models[i].tangents.Length,hero);
            bool equipped=System.IO.File.Exists(folder+"/Source~/Regalia/"+hero+".bin");
            foreach(var side in new[]{tide,ember})
            {
                Assert.AreEqual(equipped,side.IsKeywordEnabled("_HERO_REGALIA"),hero);
                if(equipped)
                {
                    Assert.AreEqual(folder+"/PortraitSculpts/Equipment_Pigment.png",
                        AssetDatabase.GetAssetPath(side.GetTexture("_GearMap")),hero);
                    Assert.AreEqual(folder+"/PortraitSculpts/Equipment_Surface.png",
                        AssetDatabase.GetAssetPath(side.GetTexture("_GearSurface")),hero);
                    var gearDetail=side.GetTexture("_GearNormal");
                    Assert.AreEqual(folder+"/PortraitSculpts/Equipment_Normal.png",AssetDatabase.GetAssetPath(gearDetail),hero);
                    Assert.That(gearDetail.width,Is.GreaterThanOrEqualTo(1024),hero);
                }
            }
            Assert.IsTrue(atlases.Add(paint),hero);
            Assert.AreEqual(0,tide.GetFloat("_DyeAmount"));
            Assert.AreEqual(1,ember.GetFloat("_DyeAmount"));
            Assert.AreEqual(library.models[i].vertexCount,library.models[i].uv.Length);
        }
        foreach(var key in new[]{"guardian","collector","sentry","emberguard"})
        {
            int i=ArenaFighterModel.Index(key);
            for(int side=0;side<2;side++)Assert.AreSame(library.teams[side],library.MaterialFor(i,side));
        }
    }
}
