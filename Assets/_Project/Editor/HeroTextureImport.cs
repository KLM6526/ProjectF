using System.IO;
using UnityEditor;
using UnityEngine;

internal static class HeroTextureImport
{
    // Preserve brush colour gradients in the Windows build. Two-channel compression
    // keeps both axes of the normal field rather than compressing the blue channel.
    internal static void Prepare(string path,bool srgb,bool normal=false)
    {
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        if(!importer)throw new FileNotFoundException("Missing character texture",path);
        var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        var format=normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7;
        var mipFilter=srgb?TextureImporterMipFilter.KaiserFilter:TextureImporterMipFilter.BoxFilter;
        var pc=importer.GetPlatformTextureSettings("Standalone");
        if(importer.textureType==type&&importer.sRGBTexture==srgb&&importer.mipmapEnabled&&
            importer.wrapMode==TextureWrapMode.Clamp&&importer.filterMode==FilterMode.Trilinear&&
            importer.mipmapFilter==mipFilter&&importer.anisoLevel==4&&pc.overridden&&pc.format==format&&pc.compressionQuality==75)return;
        importer.textureType=type;
        importer.sRGBTexture=srgb;
        importer.mipmapEnabled=true;
        importer.mipmapFilter=mipFilter;
        importer.wrapMode=TextureWrapMode.Clamp;
        importer.filterMode=FilterMode.Trilinear;
        importer.anisoLevel=4;
        pc.overridden=true;pc.format=format;pc.compressionQuality=75;
        importer.SetPlatformTextureSettings(pc);
        importer.SaveAndReimport();
    }
}
