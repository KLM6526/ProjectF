using System;

// Match rules have no Unity dependencies, so capture, vulnerability and victory can be checked directly.
public sealed class GuardianRules
{
    public const int PowerGoal = 100, WoundsToWin = 3;
    public readonly int[] Power = new int[2];
    public readonly int[] Wounds = new int[2];
    public int AttackingTeam { get; private set; } = -1;
    public int Winner { get; private set; } = -1;
    public bool Finished => Winner >= 0;

    public bool AddPower(int team, int amount)
    {
        if (team < 0 || team > 1 || amount <= 0 || Finished || AttackingTeam >= 0) return false;
        Power[team] = Math.Min(PowerGoal, Power[team] + amount);
        if (Power[team] < PowerGoal) return false;
        AttackingTeam = team;
        return true;
    }

    public bool Vulnerable(int guardianTeam) => !Finished && AttackingTeam == 1 - guardianTeam;

    public bool SpendPower(int team, int amount)
    {
        if (team < 0 || team > 1 || amount <= 0 || Finished || AttackingTeam >= 0 || Power[team] < amount) return false;
        Power[team] -= amount;
        return true;
    }

    public bool Wound(int guardianTeam)
    {
        if (!Vulnerable(guardianTeam)) return false;
        Wounds[guardianTeam]++;
        if (Wounds[guardianTeam] >= WoundsToWin) Winner = AttackingTeam;
        EndRampage();
        return true;
    }

    public void EndRampage()
    {
        AttackingTeam = -1;
        Power[0] = Power[1] = 0;
    }

    public static float Capture(float progress, int blue, int red, float seconds)
    {
        if (blue < 0 || red < 0 || seconds < 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
            throw new ArgumentOutOfRangeException();
        if (blue == red) return progress;
        return Math.Clamp(progress + Math.Sign(blue - red) * seconds / 5f, -1f, 1f);
    }
}
