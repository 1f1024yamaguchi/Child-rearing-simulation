/// <summary>
/// 子どもの趣味の熟練度（レベル）を記録する項目。
/// </summary>
public class HobbyLevelMetric : IMonthlyMetric
{
    public string Key => "hobbyLevel";
    public string Label => "趣味の熟練度";

    public int Read()
    {
        var child = Household.I != null ? Household.I.Child : null;
        if (child == null) return MonthlyTable.NoValue;
        return child.HobbyLevel;
    }
}
