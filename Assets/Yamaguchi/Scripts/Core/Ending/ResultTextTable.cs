using UnityEngine;

/// <summary>
/// リザルト画面（end シーン）で使う見出し・本文・副文・右上の文言を持つテーブル（antigravity-debug-and-tuning.md 段階2）。
/// アセット置き場：Assets/Yamaguchi/Resources/ResultTextTable.asset
/// </summary>
[CreateAssetMenu(fileName = "ResultTextTable", menuName = "子育て/リザルトの文言")]
public class ResultTextTable : ScriptableObject
{
    public const string ResourcePath = "ResultTextTable";

    [Header("見出し")]
    [Tooltip("巣立ちのときの見出し（置き換え文字：{name} {career} {age} {days} {value}）")]
    [TextArea(1, 2)]
    public string headingGoal = "巣立ちの日";

    [Tooltip("家出のときの見出し（置き換え文字：{name} {career} {age} {days} {value}）")]
    [TextArea(1, 2)]
    public string headingRunaway = "家出";

    [Tooltip("家計破綻のときの見出し（置き換え文字：{name} {career} {age} {days} {value}）")]
    [TextArea(1, 2)]
    public string headingBankrupt = "家計破綻";

    [Header("巣立ち")]
    [Tooltip("職業があるときの本文（置き換え文字：{name}=子の名前, {career}=職業名, {age}=年齢）")]
    [TextArea(1, 3)]
    public string goalMainWithCareer = "{name} は {career} になりました";

    [Tooltip("職業が空のときの本文（置き換え文字：{name}=子の名前, {age}=年齢）")]
    [TextArea(1, 3)]
    public string goalMainNoCareer = "{name} は 巣立っていきました";

    [Tooltip("巣立ちのときの副文（置き換え文字：{name}=子の名前, {career}=職業名, {age}=年齢）")]
    [TextArea(1, 3)]
    public string goalSub = "{age}で巣立ちました";

    [Header("家出")]
    [Tooltip("家出のときの本文（置き換え文字：{name}=子の名前, {age}=年齢, {days}=限界ストレス継続日数, {value}=最後のストレス）")]
    [TextArea(1, 3)]
    public string runawayMain = "{name} は {age}で、家を出ていきました";

    [Tooltip("家出のときの副文（置き換え文字：{name}=子の名前, {age}=年齢, {days}=限界ストレス継続日数, {value}=最後のストレス）")]
    [TextArea(1, 3)]
    public string runawaySub = "ストレスが限界のまま {days}日 が過ぎました（最後のストレス {value}）";

    [Header("家計破綻")]
    [Tooltip("家計破綻のときの本文（置き換え文字：{name}=子の名前, {age}=年齢, {days}=連続赤字月数, {value}=最後の不足額・3桁区切り）")]
    [TextArea(1, 3)]
    public string bankruptMain = "{age}のとき、家計が立ち行かなくなりました";

    [Tooltip("家計破綻のときの副文（置き換え文字：{name}=子の名前, {age}=年齢, {days}=連続赤字月数, {value}=最後の不足額・3桁区切り）")]
    [TextArea(1, 3)]
    public string bankruptSub = "赤字が {days}か月 続きました（最後の不足額 {value}円）";

    [Header("右上")]
    [Tooltip("巣立ちのときの右上の文字（置き換え文字：{name} {career} {age} {days} {value}）")]
    [TextArea(1, 2)]
    public string cornerGoal = "巣立ちの日";

    [Tooltip("家出・家計破綻のときの右上の文字（置き換え文字：{name} {career} {age} {days} {value}）")]
    [TextArea(1, 2)]
    public string cornerOther = "終わった日";

    /// <summary>Resources/ResultTextTable を読み込む。</summary>
    public static ResultTextTable LoadFromResources()
    {
        return Resources.Load<ResultTextTable>(ResourcePath);
    }

    /// <summary>
    /// テンプレート内の置き換え文字（{name} / {career} / {age} / {days} / {value}）を EndingResult の値で埋める。
    /// ※ end シーンには Household が無いため、{name} の置き換えは StoryTextFormatter ではなく
    ///   EndingResult.childName を使う（ここだけの例外）。
    /// </summary>
    public static string Fill(string template, EndingResult r)
    {
        if (string.IsNullOrEmpty(template)) return "";
        if (r == null) return template;

        string name = r.childName ?? "";
        string career = r.careerName ?? "";
        string age = r.GetAgeText() ?? "";
        string days = r.causeDays.ToString();
        string value = r.reason == GameEndReason.Bankrupt
            ? r.causeValue.ToString("N0")
            : r.causeValue.ToString();

        return template
            .Replace("{name}", name)
            .Replace("{career}", career)
            .Replace("{age}", age)
            .Replace("{days}", days)
            .Replace("{value}", value);
    }
}
