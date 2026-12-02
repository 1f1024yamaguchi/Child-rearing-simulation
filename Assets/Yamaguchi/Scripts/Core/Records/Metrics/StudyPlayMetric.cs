using UnityEngine;

/// <summary>
/// 子どもの勉強⇔遊びバランス（0〜100 の整数）を記録する項目。
/// </summary>
public class StudyPlayMetric : IMonthlyMetric
{
    public string Key => "studyPlay";
    public string Label => "勉強⇔遊び";

    public int Read()
    {
        var child = Household.I != null ? Household.I.Child : null;
        if (child == null) return MonthlyTable.NoValue;
        return Mathf.RoundToInt(child.StudyPlayBalance * 100f);
    }
}
