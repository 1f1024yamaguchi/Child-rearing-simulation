using UnityEngine;

/// <summary>
/// 開いているシーンから調整対象のコンポーネント（非表示含む）を探す窓口。
/// 見つからなければ null を返す。
/// </summary>
public static class TuningSceneLookup
{
    public const string OpenMainSceneMessage = "本編のシーン（Main_test2）を開いてください";

    public static PathSystem PathSystem => Find<PathSystem>();
    public static TermTestSystem TermTestSystem => Find<TermTestSystem>();
    public static ChildStatus ChildStatus => Find<ChildStatus>();
    public static ChildGrowthSystem ChildGrowthSystem => Find<ChildGrowthSystem>();
    public static RunawayWatcher RunawayWatcher => Find<RunawayWatcher>();
    public static BankruptcyWatcher BankruptcyWatcher => Find<BankruptcyWatcher>();
    public static DreamSystem DreamSystem => Find<DreamSystem>();

    /// <summary>本編シーン上の主要コンポーネントが1つでも見つかっているか。</summary>
    public static bool HasMainScene =>
        ChildStatus != null ||
        ChildGrowthSystem != null ||
        RunawayWatcher != null ||
        BankruptcyWatcher != null ||
        PathSystem != null ||
        TermTestSystem != null ||
        DreamSystem != null;

    private static T Find<T>() where T : Component
    {
        return Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
    }
}
