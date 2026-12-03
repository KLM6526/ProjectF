using UnityEngine;

public sealed class ArenaFighterLibrary : ScriptableObject
{
    public Mesh[] models;
    public Material[] teams;
    public Material[] tideFigures,emberFigures;
    public AnimationClip[] motions;

    public Material MaterialFor(int model,int team)
    {
        var finishes=team==0?tideFigures:emberFigures;
        if(finishes!=null && (uint)model<finishes.Length && finishes[model])return finishes[model];
        return teams!=null && (uint)team<teams.Length?teams[team]:null;
    }
}
