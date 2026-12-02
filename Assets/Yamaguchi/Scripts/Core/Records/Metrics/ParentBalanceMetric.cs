using UnityEngine;

/// <summary>
/// 親（母または父）のライフ⇔ワークバランス（0〜100 の整数）を記録する項目。
/// </summary>
public class ParentBalanceMetric : IMonthlyMetric
{
    private readonly ParentRole role;

    public ParentBalanceMetric(ParentRole role)
    {
        this.role = role;
    }

    public string Key => role == ParentRole.Mother ? "motherBalance" : "fatherBalance";
    public string Label => role == ParentRole.Mother ? "母の働き方" : "父の働き方";

    public int Read()
    {
        if (Household.I == null) return MonthlyTable.NoValue;
        var parent = Household.I.Get(role);
        if (parent == null) return MonthlyTable.NoValue;
        return Mathf.RoundToInt(parent.WorkLifeBalance * 100f);
    }
}
