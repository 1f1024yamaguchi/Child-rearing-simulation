/// <summary>
/// 子どものストレスを記録する項目。
/// </summary>
public class ChildStressMetric : IMonthlyMetric
{
    public string Key => "childStress";
    public string Label => "子ストレス";

    public int Read()
    {
        var child = Household.I != null ? Household.I.Child : null;
        if (child == null) return MonthlyTable.NoValue;
        return child.Stress;
    }
}
