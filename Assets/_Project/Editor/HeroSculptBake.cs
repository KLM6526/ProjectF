using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Imports the source sculpt and its conventional UV0 remap without touching the shipped mesh GUID.
// The albedo is already baked from the three registered illustrations by paint_sculpts.py.
static class HeroSculptBake
{
    const string Figures="Assets/_Project/Art/Characters/ArenaFigures";
    const string Sources=Figures+"/Source~/Sculpts/";
    const string Finishes=Figures+"/PortraitSculpts/";

    public static Mesh Load(int index,out Material friendly,out Material opposing)
    {
        friendly=null;opposing=null;
        string key=ArenaFighterModel.Keys[index];
        string remapPath=Sources+key+".pfuv";
        if(!File.Exists(remapPath))return null;
        HeroTextureImport.Prepare(Finishes+key+"_Albedo.png",true);
        HeroTextureImport.Prepare(Finishes+key+"_Surface.png",false);
        HeroTextureImport.Prepare(Finishes+key+"_Normal.png",false,true);
        var paint=AssetDatabase.LoadAssetAtPath<Texture2D>(Finishes+key+"_Albedo.png");
        if(!paint)throw new FileNotFoundException(key+" sculpt is missing its painted albedo");
        var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(Finishes+key+"_Sash.png");
        if(!mask)throw new FileNotFoundException(key+" sculpt is missing its team cloth mask");
        var surface=AssetDatabase.LoadAssetAtPath<Texture2D>(Finishes+key+"_Surface.png");
        if(!surface)throw new FileNotFoundException(key+" sculpt is missing its surface map");
        var relief=AssetDatabase.LoadAssetAtPath<Texture2D>(Finishes+key+"_Normal.png");
        if(!relief)throw new FileNotFoundException(key+" sculpt is missing its normal map");
        friendly=Finish(key,paint,mask,surface,relief,false);
        opposing=Finish(key,paint,mask,surface,relief,true);
        using var source=new BinaryReader(File.OpenRead(Sources+key+".bin"));
        using var seams=new BinaryReader(File.OpenRead(remapPath));
        if(source.ReadUInt32()!=0x43534650 || source.ReadInt32()!=1 ||
            seams.ReadUInt32()!=0x56554650 || seams.ReadInt32()!=2)
            throw new InvalidDataException(key+" sculpt format");
        int original=source.ReadInt32(),sourceTriangles=source.ReadInt32();
        int expected=seams.ReadInt32(),vertices=seams.ReadInt32(),faces=seams.ReadInt32();
        if(original<3 || vertices<3 || expected!=original || faces!=sourceTriangles ||
            source.BaseStream.Length!=16L+68L*original+12L*faces || seams.BaseStream.Length!=52L+12L*vertices+12L*faces)
            throw new InvalidDataException(key+" sculpt and unwrap counts disagree");
        byte[] expectedHash=seams.ReadBytes(32);
        using(var hash=SHA256.Create())
        {
            source.BaseStream.Position=0;
            byte[] actual=hash.ComputeHash(source.BaseStream);
            for(int i=0;i<actual.Length;i++)
                if(actual[i]!=expectedHash[i])throw new InvalidDataException(key+" changed since its paint bake");
            source.BaseStream.Position=16;
        }
        var sculptPositions=new Vector3[original];
        var sculptNormals=new Vector3[original];
        var sculptWeights=new BoneWeight[original];
        var face=HeroFaceSculpt.For(key);
        for(int i=0;i<original;i++)
        {
            sculptPositions[i]=ReadVector(source);
            sculptNormals[i]=ReadVector(source).normalized;
            var front=new Vector2(source.ReadSingle(),source.ReadSingle());
            if(face.Enabled)face.Shape(front,ref sculptPositions[i],ref sculptNormals[i]);
            source.BaseStream.Position+=16;
            sculptWeights[i]=new BoneWeight{
                boneIndex0=source.ReadByte(),boneIndex1=source.ReadByte(),boneIndex2=source.ReadByte(),boneIndex3=source.ReadByte(),
                weight0=source.ReadSingle(),weight1=source.ReadSingle(),weight2=source.ReadSingle(),weight3=source.ReadSingle()
            };
        }
        var points=new Vector3[vertices];var normals=new Vector3[vertices];
        var weights=new BoneWeight[vertices];var uv=new Vector2[vertices];
        for(int i=0;i<vertices;i++)
        {
            int from=seams.ReadInt32();
            if((uint)from>=original)throw new InvalidDataException(key+" invalid UV remap");
            points[i]=sculptPositions[from];normals[i]=sculptNormals[from];weights[i]=sculptWeights[from];
            uv[i]=new Vector2(seams.ReadSingle(),seams.ReadSingle());
        }
        var triangles=new int[faces*3];
        for(int i=0;i<triangles.Length;i++)triangles[i]=seams.ReadInt32();
        HeroEquipmentBake.Append(key,ref points,ref normals,ref uv,ref weights,ref triangles,out var region);
        var mesh=new Mesh{name="Arena "+key,indexFormat=points.Length>=65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.vertices=points;mesh.normals=normals;mesh.uv=uv;mesh.triangles=triangles;
        mesh.RecalculateTangents();
        if(region!=null)mesh.uv2=region;
        var bind=new Matrix4x4[ArenaFighterModel.Pivots.Length];
        for(int i=0;i<bind.Length;i++)bind[i]=Matrix4x4.Translate(-ArenaFighterModel.RigPivot(index,i));
        mesh.bindposes=bind;mesh.boneWeights=weights;mesh.RecalculateBounds();
        return mesh;
    }

    static Vector3 ReadVector(BinaryReader reader) => new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());

    static Material Finish(string key,Texture2D paint,Texture2D mask,Texture2D surface,Texture2D relief,bool opposing)
    {
        string name=key+(opposing?"_Ember":"_Tide");
        string path=Finishes+name+".mat";
        var shader=Shader.Find("ProjectF/Painted Hero");
        if(!shader)throw new InvalidOperationException("Missing ProjectF/Painted Hero shader");
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){mat=new Material(shader){name=name};AssetDatabase.CreateAsset(mat,path);}
        mat.shader=shader;mat.SetTexture("_BaseMap",paint);mat.SetTexture("_SashMap",mask);
        mat.SetTexture("_SurfaceMap",surface);mat.SetFloat("_HasSurface",1);
        mat.SetTexture("_BumpMap",relief);mat.SetFloat("_BumpScale",1);
        if(File.Exists(HeroEquipmentBake.Source+key+".bin"))
        {
            var gear=AssetDatabase.LoadAssetAtPath<Texture2D>(HeroEquipmentBake.Pigment);
            var finish=AssetDatabase.LoadAssetAtPath<Texture2D>(HeroEquipmentBake.Surface);
            var detail=AssetDatabase.LoadAssetAtPath<Texture2D>(HeroEquipmentBake.Normal);
            if(!gear||!finish||!detail)throw new InvalidDataException("Missing equipment textures for "+key);
            mat.SetTexture("_GearMap",gear);mat.SetTexture("_GearSurface",finish);
            mat.SetTexture("_GearNormal",detail);mat.EnableKeyword("_HERO_REGALIA");
        }
        else mat.DisableKeyword("_HERO_REGALIA");
        mat.SetColor("_BaseColor",Color.white);
        mat.SetColor("_DyeColor",new Color(.86f,.30f,.20f));
        mat.SetFloat("_DyeAmount",opposing?1:0);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Keep production textures GPU-only. The deterministic studio reads the authored PNG transiently.
    public static Color32[] ReadPigment(Texture2D source)
    {
        if(source.isReadable)return source.GetPixels32();
        var temporary=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            if(!ImageConversion.LoadImage(temporary,File.ReadAllBytes(AssetDatabase.GetAssetPath(source))) ||
                temporary.width!=source.width || temporary.height!=source.height)
                throw new InvalidDataException(source.name+" studio texture size differs from the exported texture");
            return temporary.GetPixels32();
        }
        finally { UnityEngine.Object.DestroyImmediate(temporary); }
    }
}
