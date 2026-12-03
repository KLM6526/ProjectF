using System.IO;
using System;
using UnityEngine;

/// <summary>
/// Local meta progression (design doc 8-9): crystals earned per run, saved as JSON per machine.
/// Phase 2 only earns and stores; the shop comes in Phase 3.
/// </summary>
public static class ProgressSave
{
    [System.Serializable]
    public sealed class Data
    {
        public int crystals;
        public string character = "Wolf";
    }

    static Data _data;
    static string _loadedPath;
    static readonly string QaProfile=ReadQaProfile();
    static string ReadQaProfile()
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-qa-profile");
        return i>=0&&i+1<args.Length&&Guid.TryParseExact(args[i+1],"N",out var id)?id.ToString("N"):null;
    }
    public static string PreferenceKey(string key)=>QaProfile==null?key:key+"."+QaProfile;
    /// <summary>Automated runs (QA bots, command-line sessions) use their own file, never the player's.</summary>
    public static bool Sandbox { get; set; }
    static string FilePath => QaProfile==null
        ?Path.Combine(Application.persistentDataPath,Sandbox?"progress_qa.json":"progress.json")
        :Path.Combine(Application.temporaryCachePath,"BetaProfiles",QaProfile,"progress.json");

    static Data Current
    {
        get
        {
            string path=FilePath;
            if(_data!=null && _loadedPath==path)return _data;
            _loadedPath=path;
            return _data=ReadFile(path)??ReadFile(path+".bak")??new Data();
        }
    }

    public static int Crystals => Current.crystals;

    /// <summary>Last picked character, so the lobby remembers it.</summary>
    public static string Character
    {
        get => Current.character;
        set { Current.character = value; Save(); }
    }

    /// <returns>New total.</returns>
    public static int AddCrystals(int amount)
    {
        Current.crystals=(int)Math.Min(int.MaxValue,(long)Current.crystals+Mathf.Max(0,amount));
        Save();
        return Current.crystals;
    }

    static void Save()
    {
        try { WriteFile(FilePath,Current); }
        catch (Exception e) when(e is IOException||e is UnauthorizedAccessException)
        { Debug.LogWarning($"Progress not saved: {e.Message}"); }
    }

    public static Data ReadFile(string path)
    {
        try
        {
            if(!File.Exists(path))return null;
            var data=JsonUtility.FromJson<Data>(File.ReadAllText(path));
            if(data==null)return null;
            data.crystals=Mathf.Max(0,data.crystals);
            if(string.IsNullOrWhiteSpace(data.character))data.character="Wolf";
            return data;
        }
        catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException)
        { return null; }
    }

    public static void WriteFile(string path,Data data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,JsonUtility.ToJson(data));
            if(File.Exists(path)) File.Replace(temp,path,ReadFile(path)==null?null:path+".bak");
            else File.Move(temp,path);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
