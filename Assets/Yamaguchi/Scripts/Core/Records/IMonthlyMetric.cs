/// <summary>
/// 毎月1回記録する項目のインターフェース（antigravity-life-recorder.md 1.2）。
/// 1項目＝1クラスで作り、MonthlyMetricRegistry に登録する。
/// </summary>
public interface IMonthlyMetric
{
    /// <summary>列の名前（例 "grade"）。セーブに残るので後から変えない。</summary>
    string Key { get; }

    /// <summary>表示名（例 "成績"。グラフの凡例用）。</summary>
    string Label { get; }

    /// <summary>今の値を整数で返す。取れないときは MonthlyTable.NoValue。</summary>
    int Read();
}
