using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Main シーンにある値から EndingResult を作る（result-scene.md 3章・review-records.md 6.1）。計算はここに1か所。
/// 見つからない部品の項目は 0・空にして警告を出す。
/// </summary>
public static class EndingResultBuilder
{
    /// <summary>働き方の区切り（review-records.md 3.4。たたき台）。</summary>
    public const float LifeSide = 0.35f, WorkSide = 0.65f;

    public static EndingResult Build(GameEndReason reason)
    {
        var r = new EndingResult
        {
            reason = reason,
            finishedAt = System.DateTime.Now.ToString("yyyy/MM/dd HH:mm"),
        };

        var gs = GameState.I;
        if (gs != null)
        {
            r.endAgeDays = Mathf.FloorToInt(gs.AgeDays);
            r.finalMoney = gs.Money;
        }
        else Debug.LogWarning("[EndingResultBuilder] GameState がありません。");

        // プレイ中の記録（LifeRecorder.I.Data の深いコピー。参照は渡さない）
        r.record = CopyRecord(LifeRecorder.I != null ? LifeRecorder.I.Data : null);
        r.deficitMonths = CountDeficitMonths(r.record);

        // お金（Ledger は static なのでシーンが変わっても残るが、ここで写しておく）
        var ledger = Ledger.I;
        r.totalChildCost = ledger.TotalChildCost;
        r.totalSupport = ledger.TotalSupport;
        int lastAge = r.endAgeDays / GameDate.DaysPerYear;
        r.ledgerYears = new List<LedgerYearSummary>();
        for (int age = 0; age <= lastAge; age++)
        {
            var ys = ledger.YearSummary(age);
            r.totalIncome += ys.income;
            r.ledgerYears.Add(ys);
        }

        // 奨学金（借りたお金・もらったお金）。「稼いだお金」には入れない（家計簿には入金として載っているので引く）
        var sch = ScholarshipManager.I;
        if (sch != null && sch.State != null)
        {
            var st = sch.State;
            r.totalScholarship = st.TotalBorrowed;
            r.totalKyufu = st.TotalReceived;
            r.totalIncome = System.Math.Max(0, r.totalIncome - st.TotalInflow);
            var cfg = sch.Config;
            if (cfg != null)
            {
                r.repaymentStartMonthsAfter = cfg.repaymentStartMonthsAfter;
                foreach (var kind in new[] { ScholarshipKind.Daiisshu, ScholarshipKind.Dainishu, ScholarshipKind.NyugakuZogaku })
                {
                    var e = st.Get(kind, false);
                    if (e == null || e.borrowedTotal <= 0) continue;
                    var plan = ScholarshipRules.Plan(kind, e.borrowedTotal, cfg);
                    if (plan != null) r.loans.Add(plan);
                }
            }
        }

        // 子ども
        var child = Household.I != null ? Household.I.Child : null;
        r.childName = StoryTextFormatter.ChildName;
        if (child != null)
        {
            r.grade = child.Grade;
            r.health = child.Health;
            r.childStress = child.Stress;
            r.hobby = child.Hobby == HobbyKind.なし ? "" : HobbyDisplayName.Get(child.Hobby);
            r.hobbyLevel = child.HobbyLevel;
            foreach (var t in child.Traits.All)
                if (t != null) r.traits.Add(string.IsNullOrEmpty(t.displayName) ? t.id : t.displayName);
        }
        else Debug.LogWarning("[EndingResultBuilder] 子どもが見つかりません。");

        // 親（働き方・平均は FamilyStats で月の記録から出す。表の stress は終わった日の値のまま）
        var stats = new FamilyStats(r.record);
        if (Household.I != null)
        {
            r.mother = ParentOf(Household.I.Mother, ParentRole.Mother, stats);
            r.father = ParentOf(Household.I.Father, ParentRole.Father, stats);
        }

        // 進路（子の希望と違う進路を親が選んだか）
        if (PathSystem.I != null && PathSystem.I.State != null)
        {
            r.pathDecidedByParent = PathSystem.I.State.decidedByParent;
        }

        // 将来の夢・なった職業
        var ds = DreamSystem.I;
        if (ds != null && ds.HasDream)
        {
            r.dreamId = ds.Dream.id;
            r.dreamName = ds.Dream.DisplayNameOrName;
        }
        if (reason == GameEndReason.GoalReached && ds != null)
        {
            // 進路の職業の候補から判定する（ending.md 5.1）。進路に候補が無ければ全部の職業から（夢と同じ）
            var path = PathSystem.I != null ? PathSystem.I.CareerPath : null;
            bool hasCandidates = path != null && path.careers != null && path.careers.Count > 0;
            var fallback = path != null && path.fallbackCareer != null ? path.fallbackCareer : ds.Fallback;
            var career = CareerJudge.Judge(hasCandidates ? (IEnumerable<CareerDefinition>)path.careers : ds.AllCareers,
                                           fallback, CareerJudge.Input.From(child, GameContext.Current()));
            if (career != null)
            {
                r.careerId = career.id;
                r.careerName = career.DisplayNameOrName;
                r.epilogue = career.epilogue ?? "";
            }
        }

        // きっかけ
        if (reason == GameEndReason.Runaway)
        {
            var rw = Object.FindFirstObjectByType<RunawayWatcher>();
            if (rw != null) r.causeDays = rw.DangerDays;
            r.causeValue = r.childStress;
        }
        else if (reason == GameEndReason.Bankrupt)
        {
            var bw = Object.FindFirstObjectByType<BankruptcyWatcher>();
            if (bw != null) r.causeDays = bw.DeficitMonths;
            r.causeValue = -r.finalMoney;
        }

        // 家庭の結末の一文（家計の一文・子育ての一文）
        FamilyEndingJudge.Judge(r, FamilyEndingTable.LoadFromResources());
        return r;
    }

    private static EndingResult.ParentResult ParentOf(ParentStatus p, ParentRole role, FamilyStats stats)
    {
        var pr = new EndingResult.ParentResult();
        if (p == null) return pr;
        pr.exists = true;
        pr.rank = p.Rank.ToString();
        pr.salary = p.MonthlySalary;
        pr.stress = p.Stress;

        var (avgStress, avgBalance) = stats.ParentAverage(role);
        pr.avgStress = avgStress;
        pr.avgBalance = avgBalance;
        pr.workStyle = avgBalance <= LifeSide ? "ライフ寄り" : avgBalance >= WorkSide ? "ワーク寄り" : "半々";
        return pr;
    }

    /// <summary>LifeRecordData の深いコピーを作る（参照を渡さない）。</summary>
    private static LifeRecordData CopyRecord(LifeRecordData src)
    {
        var dst = new LifeRecordData();
        if (src == null) return dst;

        if (src.monthly != null)
        {
            if (src.monthly.keys != null)
                dst.monthly.keys.AddRange(src.monthly.keys);

            if (src.monthly.rows != null)
            {
                foreach (var row in src.monthly.rows)
                {
                    if (row == null) continue;
                    var newRow = new MonthlyTable.MonthRow { ageDays = row.ageDays };
                    if (row.values != null) newRow.values.AddRange(row.values);
                    dst.monthly.rows.Add(newRow);
                }
            }
        }

        if (src.log != null)
        {
            foreach (var e in src.log)
            {
                if (e == null) continue;
                dst.log.Add(new LifeLogEntry
                {
                    ageDays = e.ageDays,
                    kind = e.kind,
                    who = e.who,
                    text = e.text,
                    amount = e.amount
                });
            }
        }

        return dst;
    }

    /// <summary>月の表の money が 0 未満の月の数を数える。</summary>
    private static int CountDeficitMonths(LifeRecordData rec)
    {
        if (rec == null || rec.monthly == null) return 0;
        int count = 0;
        foreach (var pt in rec.monthly.Series("money"))
        {
            if (pt.y < 0) count++;
        }
        return count;
    }
}
