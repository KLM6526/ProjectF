using System;
using UnityEngine;

public enum AugmentKind : byte
{
    AttackDamage, AttackSpeed, MoveSpeed, MaxHp, MaxStamina, StaminaRegen, CritChance, WeakPointDamage,
    Burn, Shock, SkillCooldown, UltCooldown, TeamDamageAura, ReviveSpeed, Magazine,
}

/// <summary>When a card may be offered (design doc 8-3 conditional pool).</summary>
public enum AugmentRequirement : byte { None, UsesMagazine }

[Serializable]
public class AugmentDef
{
    public AugmentKind kind;
    public string name;
    [TextArea] public string description; // "{0}" is replaced with the rolled value
    [Tooltip("Value per pick at common rarity; rare ×1.5, epic ×2.")]
    public float value;
    [Tooltip("Show the value as a percentage (0.1 = 10%).")]
    public bool percent = true;
    public int maxStacks = 5;
    public AugmentRequirement requires;
    public Sprite icon;
}

/// <summary>The augment card pool. Rarity weights: common 70 / rare 25 / epic 5.</summary>
[CreateAssetMenu(menuName = "ProjectF/Augment Library")]
public class AugmentLibrary : ScriptableObject
{
    public AugmentDef[] augments;
    public float[] rarityWeights = { 70f, 25f, 5f };
    public float[] rarityValueMult = { 1f, 1.5f, 2f };
    public string[] rarityNames = { "일반", "희귀", "영웅" };

    public AugmentDef Get(AugmentKind kind) => Array.Find(augments, a => a.kind == kind);
}
