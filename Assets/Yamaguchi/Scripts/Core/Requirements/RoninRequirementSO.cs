using UnityEngine;

/// <summary>
/// 浪人中かで判定する条件（ending.md 3.5・ADR 0056）。予備校代の支出の段や、浪人中のイベントの条件（RequirementCondition）に使う。
/// 浪人中 = 浪人したことがあり、まだ合格・入学しておらず、進路が大学・専門（就職に切り替えていない）。
/// </summary>
[CreateAssetMenu(menuName = "子育て/申請条件/浪人中")]
public class RoninRequirementSO : RequirementSO
{
    public enum YobikouFilter { どちらでも, 予備校に通う, 自宅で勉強 }

    [Tooltip("予備校に通っているか")]
    public YobikouFilter yobikou = YobikouFilter.どちらでも;
    [Tooltip("浪人何年目から（0 = 問わない）")]
    [Min(0)] public int minRonin = 0;
    [Tooltip("浪人何年目まで（0 = 問わない）")]
    [Min(0)] public int maxRonin = 0;

    public override bool IsSatisfied(GameContext ctx)
    {
        var ps = PathSystem.I;
        if (ps == null || !ps.IsRonin) return false;
        var st = ps.State;
        if (yobikou == YobikouFilter.予備校に通う && !st.yobikou) return false;
        if (yobikou == YobikouFilter.自宅で勉強 && st.yobikou) return false;
        if (minRonin > 0 && st.roninCount < minRonin) return false;
        if (maxRonin > 0 && st.roninCount > maxRonin) return false;
        return true;
    }

    public override string Describe()
    {
        string y = yobikou == YobikouFilter.どちらでも ? "" : (yobikou == YobikouFilter.予備校に通う ? "（予備校）" : "（自宅で勉強）");
        string n = "";
        if (minRonin > 0 && maxRonin > 0) n = minRonin == maxRonin ? $"{minRonin}年目" : $"{minRonin}〜{maxRonin}年目";
        else if (minRonin > 0) n = $"{minRonin}年目以降";
        else if (maxRonin > 0) n = $"{maxRonin}年目まで";
        return "浪人中" + n + y;
    }
}
