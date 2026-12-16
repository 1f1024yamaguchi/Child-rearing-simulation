using System.Collections.Generic;

/// <summary>
/// できごとの記録元（ILifeLogSource）の登録場所（antigravity-life-recorder.md 1.3・2章）。
/// 記録する元を足すときは Sources/ にクラスを1つ作り、ここの一覧に1行足すだけ。
/// </summary>
public static class LifeLogSourceRegistry
{
    public static List<ILifeLogSource> CreateAll()
    {
        return new List<ILifeLogSource>
        {
            new EventLogSource(),
            new TraitLogSource(),
            new ConditionLogSource(),
            new HobbyLogSource(),
            new SupportLogSource(),
            new PromotionLogSource(),
            new DeficitLogSource(),
            new DreamLogSource(),
            new PathLogSource(),
            new ScholarshipLogSource(),
        };
    }
}
