/// <summary>
/// 世帯の所持金（マイナスあり）を記録する項目。
/// </summary>
public class MoneyMetric : IMonthlyMetric
{
    public string Key => "money";
    public string Label => "所持金";

    public int Read()
    {
        if (GameState.I == null) return MonthlyTable.NoValue;
        return GameState.I.Money;
    }
}
