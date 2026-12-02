using System;

/// <summary>
/// 育成記録の一覧用概要データ（review-records.md 6.2・antigravity-life-recorder.md 依頼L2）。
/// records.json にはこの概要のリストだけを保存し、1件ぶんの詳細（EndingResult 全部）は records/&lt;id&gt;.json に保存する。
/// </summary>
[Serializable]
public class RecordSummary
{
    public string id = "";
    public string finishedAt = "";
    public string childName = "";
    public GameEndReason reason;
    public string careerName = "";
    public int endAgeDays;
    public long totalChildCost;
    public bool isRunaway;

    /// <summary>「○歳○か月」。</summary>
    public string GetAgeText()
    {
        GameDate.FromAgeDays(endAgeDays, out int y, out int m, out _);
        int months = m - 1;
        return months > 0 ? $"{y}歳{months}か月" : $"{y}歳";
    }

    public static RecordSummary From(EndingResult r, string id)
    {
        if (r == null) return new RecordSummary { id = id ?? "" };
        return new RecordSummary
        {
            id = id ?? "",
            finishedAt = r.finishedAt ?? "",
            childName = r.childName ?? "",
            reason = r.reason,
            careerName = r.careerName ?? "",
            endAgeDays = r.endAgeDays,
            totalChildCost = r.totalChildCost,
            isRunaway = r.reason == GameEndReason.Runaway
        };
    }
}
