using UnityEngine;

/// <summary>
/// 月の記録（LifeRecordData）から親・子の平均ステータスを算出する純粋なクラス（review-records.md 3.3・3.4・antigravity-life-recorder.md 依頼L2）。
/// 画面やセーブは触らない。記録が1件も無いときは、今の値（Household.I の現在値）を返す。
/// </summary>
public class FamilyStats
{
    private readonly LifeRecordData record;

    public FamilyStats(LifeRecordData record)
    {
        this.record = record;
    }

    private MonthlyTable Table => record != null ? record.monthly : null;

    // ─── インスタンスメソッド ─────────────────────────────────────

    /// <summary>
    /// 親1人ぶんの平均ストレス（0〜100）と平均ライフ⇔ワークバランス（0〜1）。
    /// 記録が1件も無いときは ParentStatus の現在値を返す。
    /// </summary>
    public (float avgStress, float avgBalance) ParentAverage(ParentRole role)
    {
        string stressKey = role == ParentRole.Mother ? "motherStress" : "fatherStress";
        string balanceKey = role == ParentRole.Mother ? "motherBalance" : "fatherBalance";

        float? s = Table != null ? Table.Average(stressKey) : null;
        float? b = Table != null ? Table.Average(balanceKey) : null;

        var parent = Household.I != null ? Household.I.Get(role) : null;

        float avgStress = s.HasValue
            ? s.Value
            : (parent != null ? parent.Stress : 0f);

        float avgBalance = b.HasValue
            ? Mathf.Clamp01(b.Value / 100f)
            : (parent != null ? parent.WorkLifeBalance : 0.5f);

        return (avgStress, avgBalance);
    }

    /// <summary>
    /// 子どもの勉強⇔遊びバランスの平均（0＝勉強／1＝遊び。review-records.md 3.3 の b）。
    /// 成績が動き出した月（grade が NoValue でない月）だけで studyPlay を平均する。
    /// 該当する月が1件も無いときは studyPlay 全体の平均、それも無ければ ChildStatus の現在値を返す。
    /// </summary>
    public float ChildStudyPlayAverage()
    {
        var table = Table;
        if (table != null && table.keys != null && table.rows != null)
        {
            int gradeIdx = table.keys.IndexOf("grade");
            int spIdx = table.keys.IndexOf("studyPlay");

            if (gradeIdx >= 0 && spIdx >= 0)
            {
                long sum = 0;
                int count = 0;
                foreach (var r in table.rows)
                {
                    if (r == null || r.values == null) continue;
                    if (gradeIdx >= r.values.Count || spIdx >= r.values.Count) continue;
                    if (r.values[gradeIdx] == MonthlyTable.NoValue) continue;
                    int sp = r.values[spIdx];
                    if (sp == MonthlyTable.NoValue) continue;

                    sum += sp;
                    count++;
                }
                if (count > 0)
                {
                    return Mathf.Clamp01((float)((double)sum / count) / 100f);
                }
            }

            // 2歳前に終わったなどで grade が有効な月が1件も無い場合、記録されている studyPlay があればその平均を使う
            float? allSp = table.Average("studyPlay");
            if (allSp.HasValue)
            {
                return Mathf.Clamp01(allSp.Value / 100f);
            }
        }

        var child = Household.I != null ? Household.I.Child : null;
        return child != null ? child.StudyPlayBalance : 0.5f;
    }

    /// <summary>
    /// 子ストレスの平均（0〜100。review-records.md 3.3 の s）。
    /// 記録が1件も無いときは ChildStatus の現在値を返す。
    /// </summary>
    public float ChildStressAverage()
    {
        float? s = Table != null ? Table.Average("childStress") : null;
        if (s.HasValue) return s.Value;

        var child = Household.I != null ? Household.I.Child : null;
        return child != null ? child.Stress : 0f;
    }

    /// <summary>
    /// 母・父2人のライフ⇔ワークを合わせた平均（0＝ライフ／1＝ワーク。review-records.md 3.3 の w）。
    /// 記録が1件も無いときは Household.I の現在値を返す。
    /// </summary>
    public float ParentsBalanceAverage()
    {
        var table = Table;
        if (table != null && table.keys != null && table.rows != null)
        {
            int mIdx = table.keys.IndexOf("motherBalance");
            int fIdx = table.keys.IndexOf("fatherBalance");

            long sum = 0;
            int count = 0;
            foreach (var r in table.rows)
            {
                if (r == null || r.values == null) continue;
                if (mIdx >= 0 && mIdx < r.values.Count && r.values[mIdx] != MonthlyTable.NoValue)
                {
                    sum += r.values[mIdx];
                    count++;
                }
                if (fIdx >= 0 && fIdx < r.values.Count && r.values[fIdx] != MonthlyTable.NoValue)
                {
                    sum += r.values[fIdx];
                    count++;
                }
            }
            if (count > 0)
            {
                return Mathf.Clamp01((float)((double)sum / count) / 100f);
            }
        }

        return Household.I != null ? Household.I.AverageParentWorkLifeBalance : 0.5f;
    }

    // ─── static オーバーロード（どちらの呼び方でも使えるように） ───

    public static (float avgStress, float avgBalance) ParentAverage(LifeRecordData data, ParentRole role)
        => new FamilyStats(data).ParentAverage(role);

    public static float ChildStudyPlayAverage(LifeRecordData data)
        => new FamilyStats(data).ChildStudyPlayAverage();

    public static float ChildStressAverage(LifeRecordData data)
        => new FamilyStats(data).ChildStressAverage();

    public static float ParentsBalanceAverage(LifeRecordData data)
        => new FamilyStats(data).ParentsBalanceAverage();
}
