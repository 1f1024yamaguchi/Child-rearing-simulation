/// <summary>
/// 親（母または父）のストレスを記録する項目。
/// </summary>
public class ParentStressMetric : IMonthlyMetric
{
    private readonly ParentRole role;

    public ParentStressMetric(ParentRole role)
    {
        this.role = role;
    }

    public string Key => role == ParentRole.Mother ? "motherStress" : "fatherStress";
    public string Label => role == ParentRole.Mother ? "母ストレス" : "父ストレス";

    public int Read()
    {
        if (Household.I == null) return MonthlyTable.NoValue;
        var parent = Household.I.Get(role);
        if (parent == null) return MonthlyTable.NoValue;
        return parent.Stress;
    }
}
