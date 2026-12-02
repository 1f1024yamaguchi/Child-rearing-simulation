using UnityEngine;

/// <summary>
/// EndingResult と FamilyEndingTable から、家計の一文（familyLine）と子育ての一文（parentingLine）を判定する純粋なクラス（review-records.md 3章・antigravity-life-recorder.md 依頼L3）。
/// 画面もセーブも触らない。条件の判定はそれぞれ switch 1か所にまとめる。
/// </summary>
public static class FamilyEndingJudge
{
    /// <summary>
    /// テーブルを上から順に見て、最初に当てはまった行の文を r.familyLine と r.parentingLine に入れる。
    /// </summary>
    public static void Judge(EndingResult r, FamilyEndingTable t)
    {
        if (r == null) return;
        if (t == null)
        {
            t = FamilyEndingTable.LoadFromResources();
            if (t == null)
            {
                Debug.LogWarning("[FamilyEndingJudge] FamilyEndingTable が見つかりません。Resources/FamilyEndingTable.asset を確認してください。");
                return;
            }
        }

        r.familyLine = JudgeFamilyLine(r, t);
        r.parentingLine = JudgeParentingLine(r, t);
    }

    public static string JudgeFamilyLine(EndingResult r, FamilyEndingTable t)
    {
        if (r == null || t == null || t.familyRows == null) return "";

        foreach (var row in t.familyRows)
        {
            if (row == null) continue;
            if (MatchesFamilyCondition(r, row.condition, row.threshold))
                return row.text ?? "";
        }
        return "";
    }

    public static string JudgeParentingLine(EndingResult r, FamilyEndingTable t)
    {
        if (r == null || t == null || t.parentingRows == null) return "";

        var stats = new FamilyStats(r.record);
        float s = stats.ChildStressAverage();
        float b = stats.ChildStudyPlayAverage();
        float w = stats.ParentsBalanceAverage();

        foreach (var row in t.parentingRows)
        {
            if (row == null) continue;
            if (MatchesParentingCondition(r, row.condition, row.threshold, s, b, w))
                return row.text ?? "";
        }
        return "";
    }

    /// <summary>家計の一文の条件判定（後から条件を足せるよう switch 1か所にまとめる）。</summary>
    private static bool MatchesFamilyCondition(EndingResult r, FamilyLineCondition condition, float x)
    {
        switch (condition)
        {
            case FamilyLineCondition.家計破綻:
                return r.reason == GameEndReason.Bankrupt;

            case FamilyLineCondition.所持金がX以下:
                return r.finalMoney <= x;

            case FamilyLineCondition.赤字の月がX以上:
                return r.deficitMonths >= Mathf.RoundToInt(x);

            case FamilyLineCondition.支援が子育て費のX倍以上:
                return r.totalChildCost > 0 && r.totalSupport >= r.totalChildCost * x;

            case FamilyLineCondition.所持金が子育て費のX倍以上:
                return r.totalChildCost > 0 && r.finalMoney >= r.totalChildCost * x;

            case FamilyLineCondition.それ以外:
                return true;

            default:
                return false;
        }
    }

    /// <summary>子育ての一文の条件判定（後から条件を足せるよう switch 1か所にまとめる）。</summary>
    private static bool MatchesParentingCondition(EndingResult r, ParentingLineCondition condition, float x, float s, float b, float w)
    {
        switch (condition)
        {
            case ParentingLineCondition.家出:
                return r.reason == GameEndReason.Runaway;

            case ParentingLineCondition.子の希望と違う進路:
                return r.pathDecidedByParent;

            case ParentingLineCondition.子ストレス平均X以上:
                return s >= x;

            case ParentingLineCondition.勉強遊び平均X以上:
                return b >= x;

            case ParentingLineCondition.勉強遊び平均X以下:
                return b <= x;

            case ParentingLineCondition.親バランス平均X以下:
                return w <= x;

            case ParentingLineCondition.親バランス平均X以上:
                return w >= x;

            case ParentingLineCondition.それ以外:
                return true;

            default:
                return false;
        }
    }
}
