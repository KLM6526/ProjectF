using System;
using UnityEngine;

public enum SkillSlot : byte { Attack, Q, E, C, Ult }

/// <summary>Role passives (캐릭터 기획 2장) key off this.</summary>
public enum Role : byte { Dealer, Tank, Healer }

[Serializable]
public struct SkillRoute
{
    public string name;
    [TextArea] public string description;
}

/// <summary>
/// One skill's data. The numeric fields are generic knobs each kit reads in its own way
/// (see the kit class for what range/duration/amount mean per slot).
/// </summary>
[Serializable]
public class SkillDef
{
    public string name;
    [TextArea] public string description;
    public SkillRoute routeA, routeB;
    public float cooldown = 8f;
    public float damage = 40f;
    public float range = 5f;
    public float duration = 1f;
    public float amount = 0.2f;
    public Sprite icon;
}

/// <summary>A character's skill kit: basic attack tree, Q/E/C, ultimate. Index with <see cref="SkillSlot"/>.</summary>
[CreateAssetMenu(menuName = "ProjectF/Kit Def")]
public class KitDef : ScriptableObject
{
    public string characterName;
    public Sprite portrait;
    public Texture2D turnaround;
    public Role role;
    [Tooltip("The E slot is a dash upgrade tree instead of a skill: Space uses it, Ctrl + Space ranks it (bear).")]
    public bool eSlotIsDash;
    [Tooltip("Extra revive speed on top of the healer passive (rabbit).")]
    public float reviveSpeed = 1f;
    public SkillDef[] skills = new SkillDef[5];

    public SkillDef this[SkillSlot slot] => skills[(int)slot];
}
