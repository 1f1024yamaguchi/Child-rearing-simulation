using System.Collections.Generic;

/// <summary>
/// 毎月記録する項目（IMonthlyMetric）の登録場所（antigravity-life-recorder.md 1.2）。
/// 項目を足すときは Metrics/ にクラスを1つ作り、ここの一覧に1行足すだけ。
/// </summary>
public static class MonthlyMetricRegistry
{
    public static List<IMonthlyMetric> CreateAll()
    {
        return new List<IMonthlyMetric>
        {
            new GradeMetric(),
            new ChildStressMetric(),
            new HealthMetric(),
            new HobbyLevelMetric(),
            new StudyPlayMetric(),
            new MoneyMetric(),
            new ParentStressMetric(ParentRole.Mother),
            new ParentStressMetric(ParentRole.Father),
            new ParentBalanceMetric(ParentRole.Mother),
            new ParentBalanceMetric(ParentRole.Father),
        };
    }
}
