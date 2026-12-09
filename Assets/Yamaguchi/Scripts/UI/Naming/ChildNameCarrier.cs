/// <summary>
/// name_scene で決めた子どもの名前を、本編シーン（Main_test2）まで運ぶ static の入れ物。
/// GameStartup が NewGame のときに1回だけ取り出して ChildStatus に入れる。
/// （GameLaunchRequest / ResultCarrier と同じ考え方。シーンをまたいで残る）
/// </summary>
public static class ChildNameCarrier
{
    private static string pending;

    /// <summary>決まった名前を預ける。</summary>
    public static void Set(string name)
    {
        pending = name;
    }

    /// <summary>預かった名前を取り出す。取り出したら空に戻る（1回だけ読める）。</summary>
    public static bool TryConsume(out string name)
    {
        name = pending;
        pending = null;
        return !string.IsNullOrEmpty(name);
    }

    /// <summary>預かっている名前を捨てる（続きから、など名前を使わない開始のとき）。</summary>
    public static void Clear()
    {
        pending = null;
    }
}
