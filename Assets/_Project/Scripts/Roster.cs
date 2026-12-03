using System;

/// <summary>
/// Playable characters in lobby order (캐릭터 기획.md). The index is what RunManager.characterPrefabs,
/// the lobby buttons, the save file and CommandLineBoot's -character agree on.
/// </summary>
public static class Roster
{
    public static readonly string[] Keys =
    {
        "Wolf", "Hawk", "Bear", "Rhino", "Turtle", "Dragon", "Fox", "Tiger",
        "Shark", "Deer", "Rabbit", "Owl", "Panda", "Bat", "Lion", "Moth",
    };

    /// <summary>Lobby button labels, same order as <see cref="Keys"/>.</summary>
    public static readonly string[] Labels =
    {
        "늑대 · 딜러", "매 · 딜러", "곰 · 탱커", "코뿔소 · 탱커", "거북 · 탱커", "용 · 탱커", "여우 · 딜러", "호랑이 · 딜러",
        "상어 · 딜러", "사슴 · 힐러", "토끼 · 힐러", "부엉이 · 힐러", "판다 · 힐러", "박쥐 · 힐러", "사자 · 탱커", "월광 나방 · 힐러",
    };

    /// <summary>Index for a key (case-insensitive), or -1.</summary>
    public static int IndexOf(string key) =>
        Array.FindIndex(Keys, k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
}
