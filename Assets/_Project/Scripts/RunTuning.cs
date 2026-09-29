using System;
using UnityEngine;

[Serializable]
public struct WaveStage
{
    public float duration;
    [Tooltip("Seconds between spawn batches.")]
    public float spawnInterval;
    [Tooltip("Per batch at 3 players; scaled down for fewer (design doc 8-7).")]
    public int grunts, shooters;
    [Tooltip("Elites spawned over the stage.")]
    public int elites;
}

/// <summary>Run-wide values: wave schedule, XP curve, player-count scaling (design doc 8-1, 8-2, 8-7).</summary>
[CreateAssetMenu(menuName = "ProjectF/Run Tuning")]
public class RunTuning : ScriptableObject
{
    public WaveStage[] stages =
    {
        new() { duration = 90f, spawnInterval = 4f, grunts = 3, shooters = 0, elites = 0 },
        new() { duration = 90f, spawnInterval = 4f, grunts = 3, shooters = 1, elites = 1 },
        new() { duration = 120f, spawnInterval = 3.5f, grunts = 3, shooters = 1, elites = 2 },
    };
    public float spawnRadius = 26f;
    public int maxAlive = 40;

    [Header("XP (team shared)")]
    public int maxLevel = 15;
    public int xpBase = 10;
    public int xpStep = 8;

    [Header("Player-count scaling, index = players - 1")]
    public float[] mobCountScale = { 0.5f, 0.75f, 1f };
    public float[] bossHpScale = { 0.6f, 0.8f, 1f };

    public int XpToNext(int level) => xpBase + xpStep * (level - 1);

    public float Scale(float[] table, int players) => table[Mathf.Clamp(players, 1, table.Length) - 1];
}
