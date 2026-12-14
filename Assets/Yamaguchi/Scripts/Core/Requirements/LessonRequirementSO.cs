using UnityEngine;

/// <summary>
/// 通い事（塾・予備校・習い事）に通っているかで判定する条件（docs/design/lessons.md・ADR 0057）。
/// イベントの条件（RequirementCondition に入れる）・支援制度の申請条件・支出の段の条件に、そのまま使える。
/// 通い事を空にすると「種類（塾など）のどれかに通っている」で判定する。
/// </summary>
[CreateAssetMenu(menuName = "子育て/申請条件/通い事に通っている")]
public class LessonRequirementSO : RequirementSO
{
    public enum Mode { 通っている, 通っていない }

    [Tooltip("どの通い事か。空なら下の「種類」で判定する")]
    public LessonDefinition lesson;
    [Tooltip("通い事が空のときに使う種類")]
    public LessonKind kind = LessonKind.塾;
    public Mode mode = Mode.通っている;
    [Tooltip("通って何か月目から（0 = 問わない）。通っている のときだけ見る。月末を迎えるたびに1増える")]
    [Min(0)] public int minMonths = 0;

    public override bool IsSatisfied(GameContext ctx)
    {
        var ls = LessonSystem.I;
        bool attending;
        int months = 0;
        if (lesson != null)
        {
            attending = ls != null && ls.IsAttending(lesson);
            if (attending) months = ls.MonthsOf(lesson.id);
        }
        else
        {
            attending = ls != null && ls.IsAttendingKind(kind);
            if (attending)
                foreach (var a in ls.Attending)
                {
                    var d = ls.Find(a.id);
                    if (d != null && d.kind == kind) months = Mathf.Max(months, a.months);
                }
        }

        if (mode == Mode.通っていない) return !attending;
        return attending && months >= minMonths;
    }

    public override string Describe()
    {
        string what = lesson != null ? lesson.DisplayNameOrName : kind.ToString() + "（どれでも）";
        if (mode == Mode.通っていない) return $"{what}に通っていない";
        return minMonths > 0 ? $"{what}に通って{minMonths}か月以上" : $"{what}に通っている";
    }
}
