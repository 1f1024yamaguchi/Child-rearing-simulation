/// <summary>
/// 子どもの成績を記録する項目（2歳前など IsGradeActive が false の間は NoValue）。
/// </summary>
public class GradeMetric : IMonthlyMetric
{
    public string Key => "grade";
    public string Label => "成績";

    public int Read()
    {
        var child = Household.I != null ? Household.I.Child : null;
        if (child == null || !child.IsGradeActive) return MonthlyTable.NoValue;
        return child.Grade;
    }
}
