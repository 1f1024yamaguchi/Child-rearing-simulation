using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 合格した／在学中の進路で判定する条件（school-ownership.md 3章・scholarship.md 7章）。
/// 大学・専門の学費（ExpenseItem の段）や、奨学金の額の切り替えに使う。
/// ・PathSystem.Admit は合格の時点（一般入試は2月、推薦は11月）で enrolled = true・yearInSchool = 1 にする。
///   なので「入学前」は「合格済み かつ 入学年度の4月1日より前」で見分ける（3月の入学金・前期分の先払い）。
/// </summary>
[CreateAssetMenu(menuName = "子育て/申請条件/合格・在学中の進路")]
public class EnrolledPathRequirementSO : RequirementSO
{
    public enum OwnershipFilter { どちらでも, 公立, 私立 }
    public enum StageFilter { どちらでも, 入学前, 在学中 }

    [Tooltip("進路の種類（例：大学と推薦）。空ならどの進路でも")]
    public List<PathKind> kinds = new List<PathKind> { PathKind.大学, PathKind.推薦 };
    [Tooltip("進路の id（例 senmon_game）。空なら kinds で判定。あとで専門学校を職業ごとの進路に分けたとき、その進路だけの学費の段を作るのに使う")]
    public List<string> pathIds = new List<string>();
    [Tooltip("国公立／私立")]
    public OwnershipFilter ownership = OwnershipFilter.どちらでも;
    [Tooltip("入学前（合格したが4月1日より前）／在学中")]
    public StageFilter stage = StageFilter.どちらでも;
    [Tooltip("在学何年目から（0 = 問わない）。入学前は0年目として扱う")]
    [Min(0)] public int minYear = 0;
    [Tooltip("在学何年目まで（0 = 問わない）")]
    [Min(0)] public int maxYear = 0;

    public override bool IsSatisfied(GameContext ctx)
    {
        var ps = PathSystem.I;
        if (ps == null || ctx == null) return false;
        var st = ps.State;
        if (st == null || !st.enrolled) return false;

        var p = ps.CurrentPath;
        if (p == null) return false;
        if (kinds != null && kinds.Count > 0 && !kinds.Contains(p.kind)) return false;
        if (pathIds != null && pathIds.Count > 0 && !pathIds.Contains(p.id)) return false;
        if (ownership == OwnershipFilter.公立 && p.ownership != SchoolOwnership.公立) return false;
        if (ownership == OwnershipFilter.私立 && p.ownership != SchoolOwnership.私立) return false;

        bool beforeEntry = ctx.ChildAgeDays < GameDate.SchoolYearStart(st.enrolledSchoolYear);
        if (stage == StageFilter.入学前 && !beforeEntry) return false;
        if (stage == StageFilter.在学中 && beforeEntry) return false;

        int year = beforeEntry ? 0 : st.yearInSchool;
        if (minYear > 0 && year < minYear) return false;
        if (maxYear > 0 && year > maxYear) return false;
        return true;
    }

    public override string Describe()
    {
        string what = pathIds != null && pathIds.Count > 0 ? string.Join("・", pathIds)
                    : kinds == null || kinds.Count == 0 ? "進路" : string.Join("・", kinds);
        string own = ownership == OwnershipFilter.どちらでも ? "" : (ownership == OwnershipFilter.公立 ? "国公立の" : "私立の");
        string when;
        switch (stage)
        {
            case StageFilter.入学前: when = "に合格済み（入学前）"; break;
            case StageFilter.在学中: when = "に在学中"; break;
            default: when = "に合格・在学中"; break;
        }
        string years = "";
        if (minYear > 0 && maxYear > 0) years = minYear == maxYear ? $"（{minYear}年目）" : $"（{minYear}〜{maxYear}年目）";
        else if (minYear > 0) years = $"（{minYear}年目以降）";
        else if (maxYear > 0) years = $"（{maxYear}年目まで）";
        return own + what + when + years;
    }
}
