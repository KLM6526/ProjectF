using System.IO;
using UnityEditor;
using UnityEngine;

public static class ArenaFighterArtBake
{
    const string Art="Assets/_Project/Art/Characters/ArenaFigures";
    const string LibraryPath=Art+"/ArenaFighterLibrary.asset";

    [MenuItem("ProjectF/Art/Bake arena figures and animations")]
    public static void Bake()
    {
        HeroEquipmentBake.ImportMaps();
        Folder(Art);
        Folder(Art+"/Models");
        Folder(Art+"/Motion");
        Folder(Art+"/Palettes");
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(LibraryPath);
        if(!library)
        {
            library=ScriptableObject.CreateInstance<ArenaFighterLibrary>();
            AssetDatabase.CreateAsset(library,LibraryPath);
        }
        int count=ArenaFighterModel.Keys.Length;
        library.models=new Mesh[count];
        library.tideFigures=new Material[count];
        library.emberFigures=new Material[count];
        for(int i=0;i<count;i++)
        {
            string path=Art+"/Models/"+ArenaFighterModel.Keys[i]+".asset";
            var sculpt=HeroSculptBake.Load(i,out library.tideFigures[i],out library.emberFigures[i]);
            library.models[i]=SaveMesh(sculpt ? sculpt : ArenaFighterModel.Make(i),path);
        }
        var clips=ArenaFighterMotion.MakeClips();
        for(int i=0;i<clips.Length;i++) clips[i]=Save(clips[i],Art+"/Motion/"+clips[i].name+".anim");
        library.motions=clips;
        library.teams=new Material[2];
        var swatches=ReadStudy("Swatches");
        var membranes=ReadStudy("Luna membranes");
        try
        {
        for(int i=0;i<2;i++)
        {
            string name=i==0?"Tide":"Ember";
            var template=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Team"+(i==0?"Blue":"Red")+".mat");
            var material=ArenaFighterVisual.PaletteMaterial(template,i,swatches,membranes);
            var palette=SavePalette((Texture2D)material.GetTexture("_BaseMap"),Art+"/Palettes/"+name+".asset");
            material.SetTexture("_BaseMap",palette);
            var sigils=SavePalette((Texture2D)material.GetTexture("_EmissionMap"),Art+"/Palettes/Inlay.asset");
            material.SetTexture("_EmissionMap",sigils);
            library.teams[i]=Save(material,Art+"/Palettes/"+name+".mat");
        }
        }
        finally { Object.DestroyImmediate(swatches); Object.DestroyImmediate(membranes); }
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        ArenaRosterPortraits.Bake(library,Art);
        if(System.Array.Exists(System.Environment.GetCommandLineArgs(),arg=>arg=="-heroturnarounds"))
            ArenaFighterGallery.Export();
        string[] guids=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project/Prefabs"});
        int attached=0;
        foreach(string guid in guids)
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab.GetComponent<PlayerSkills>()&&!prefab.GetComponent<GuardianActor>())continue;
            var saved=prefab.GetComponent<ArenaFighterVisual>();
            if(saved&&saved.library==library){attached++;continue;}
            var contents=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view=contents.GetComponent<ArenaFighterVisual>();
                if(!view)view=contents.AddComponent<ArenaFighterVisual>();
                view.library=library;
                PrefabUtility.SaveAsPrefabAsset(contents,path);
                attached++;
            }
            finally {PrefabUtility.UnloadPrefabContents(contents);}
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ARENA FIGURES] {count} weighted meshes, {clips.Length} clips, {attached} actor prefabs");
    }

    static Texture2D ReadStudy(string name)
    {
        var texture=new Texture2D(2,2,TextureFormat.RGB24,false,true);
        var path=Art+"/Source~/"+name+".png";
        if(!texture.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException(path);
        return texture;
    }

    static Texture2D SavePalette(Texture2D fresh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (!existing)
        {
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }
        if (existing.width != fresh.width || existing.height != fresh.height || existing.mipmapCount != fresh.mipmapCount)
            existing.Reinitialize(fresh.width, fresh.height, TextureFormat.RGBA32, fresh.mipmapCount > 1);
        existing.SetPixels32(fresh.GetPixels32());
        existing.filterMode = fresh.filterMode;
        existing.anisoLevel = fresh.anisoLevel;
        existing.wrapMode = TextureWrapMode.Clamp;
        existing.Apply();
        Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static Mesh SaveMesh(Mesh fresh,string path)
    {
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!existing)
        {
            AssetDatabase.CreateAsset(fresh,path);
            return fresh;
        }
        // Mesh buffers are native allocations. Rebuild their channels in place when topology changes
        // so an importer refresh cannot leave a new index buffer referencing the old vertex buffer.
        existing.Clear();
        existing.indexFormat=fresh.indexFormat;
        existing.vertices=fresh.vertices;
        existing.normals=fresh.normals;
        existing.tangents=fresh.tangents;
        existing.uv=fresh.uv;
        existing.uv2=fresh.uv2;
        existing.bindposes=fresh.bindposes;
        existing.boneWeights=fresh.boneWeights;
        existing.triangles=fresh.triangles;
        existing.bounds=fresh.bounds;
        Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static T Save<T>(T fresh,string path) where T:Object
    {
        var existing=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!existing)
        {
            AssetDatabase.CreateAsset(fresh,path);
            return fresh;
        }
        EditorUtility.CopySerialized(fresh,existing);
        Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(existing);
        return existing;
    }
    static void Folder(string path)
    {
        if(!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path));
    }
}
