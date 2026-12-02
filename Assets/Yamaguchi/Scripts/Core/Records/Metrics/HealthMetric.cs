/// <summary>
/// 子どもの体調を記録する項目。
/// </summary>
public class HealthMetric : IMonthlyMetric
{
    public string Key => "health";
    public string Label => "体調";

    public int Read()
    {
        var child = Household.I != null ? Household.I.Child : null;
        if (child == null) return MonthlyTable.NoValue;
        return child.Health;
    }
}
