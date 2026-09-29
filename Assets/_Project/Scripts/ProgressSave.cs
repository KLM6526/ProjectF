using System.IO;
using UnityEngine;

/// <summary>
/// Local meta progression (design doc 8-9): crystals earned per run, saved as JSON per machine.
/// Phase 2 only earns and stores; the shop comes in Phase 3.
/// </summary>
public static class ProgressSave
{
    [System.Serializable]
    class Data
    {
        public int crystals;
        public string character = "Wolf";
    }

    static Data _data;
    /// <summary>Automated runs (QA bots, command-line sessions) use their own file, never the player's.</summary>
    public static bool Sandbox { get; set; }
    static string FilePath => Path.Combine(Application.persistentDataPath, Sandbox ? "progress_qa.json" : "progress.json");

    static Data Current
    {
        get
        {
            if (_data != null) return _data;
            try { _data = File.Exists(FilePath) ? JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)) : null; }
            catch (IOException) { _data = null; }
            return _data ??= new Data();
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
        Current.crystals += Mathf.Max(0, amount);
        Save();
        return Current.crystals;
    }

    static void Save()
    {
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(Current)); }
        catch (IOException e) { Debug.LogWarning($"Progress not saved: {e.Message}"); }
    }
}
