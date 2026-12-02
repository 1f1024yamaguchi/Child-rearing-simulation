using System;
using System.Collections.Generic;

/// <summary>
/// 毎月の表（monthly）とできごとの一覧（log）をまとめた記録データ（review-records.md 6章）。
/// LifeRecorder のセーブと EndingResult の両方で同じ型を使う。
/// </summary>
[Serializable]
public class LifeRecordData
{
    public MonthlyTable monthly = new MonthlyTable();
    public List<LifeLogEntry> log = new List<LifeLogEntry>();

    /// <summary>記録をすべて空にする。</summary>
    public void Clear()
    {
        if (monthly == null) monthly = new MonthlyTable();
        else monthly.Clear();

        if (log == null) log = new List<LifeLogEntry>();
        else log.Clear();
    }
}
