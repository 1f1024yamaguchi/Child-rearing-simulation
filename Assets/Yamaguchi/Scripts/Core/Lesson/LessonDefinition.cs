using System.Collections.Generic;
using Maruyama.Core;
using UnityEngine;

/// <summary>通い事の種類。値はセーブ・条件アセットに数字で残るので、足すときは末尾に。</summary>
public enum LessonKind
{
    塾 = 0,
    予備校 = 1,
    習い事 = 2,
}

/// <summary>
/// 通い事（塾・予備校・習い事）の定義。アセット1つ＝通い事1つ（docs/design/lessons.md・ADR 0057）。
/// 置き場所は Resources/Lessons（LessonSystem がまとめて読む）。作る・数値を変えるのはメニュー「子育て/通い事（塾・予備校）」。
///
/// 通い始めるのは：イベントの選択肢の効果「通い事を始める」、進路の画面（予備校）、デバッグ。
/// 通っている間：払う月に月謝を引く・毎月の効果・勉強の伸びの倍率・状態（子カードのバッジ）。
/// 「通い続けられる条件」を満たさなくなった日に自動でやめる（中学を卒業した、浪人が終わった など）。
/// </summary>
[CreateAssetMenu(menuName = "子育て/通い事（塾・予備校）", fileName = "Lesson_")]
public class LessonDefinition : ScriptableObject
{
    [Tooltip("プログラム用の識別子（英数字）。セーブ・条件が参照するので、作ったあとは変えない")]
    public string id;
    [Tooltip("画面に出す名前（例：塾）")]
    public string displayName;
    public LessonKind kind = LessonKind.塾;
    [TextArea] public string description;

    [Header("条件")]
    [Tooltip("通い始められる条件（すべて満たすとき）。空ならいつでも")]
    public List<RequirementSO> joinRequirements = new List<RequirementSO>();
    [Tooltip("通い続けられる条件（すべて満たすとき）。満たさなくなった日に自動でやめる。空なら、やめる効果を使うまで続く")]
    public List<RequirementSO> stayRequirements = new List<RequirementSO>();

    [Header("お金（円）")]
    [Tooltip("入学金。通い始めたときに1回引く（すでに通っているときは引かない）")]
    [Min(0)] public int entranceFee;
    [Tooltip("1回に払う額。払う月が空なら毎月この額")]
    [Min(0)] public int feePerCharge;
    [Tooltip("払う月（1〜12）。空なら毎月。半期払いなら 4 と 10")]
    public List<int> chargeMonths = new List<int>();
    [Tooltip("家計簿の種類")]
    public ExpenseCategory ledgerCategory = ExpenseCategory.塾習い事;

    [Header("効果")]
    [Tooltip("勉強の伸び（プラスのとき）にかける倍率。1 で変わらない。通い事が2つ以上あるときは大きいほう")]
    [Min(0f)] public float studyMultiplier = 1f;
    [Tooltip("月末（月謝を引くとき）に毎月かかる効果。例：子ストレス +2。払う月だけでなく毎月かかる")]
    public List<Effect> monthlyEffects = new List<Effect>();
    [Tooltip("通っている間、子に付ける状態（子カードのバッジ・補正）。空でもよい")]
    public ConditionDefinition condition;

    public string DisplayNameOrName => string.IsNullOrEmpty(displayName) ? name : displayName;

    /// <summary>この月に月謝を払うか。</summary>
    public bool ChargesIn(int month) => chargeMonths == null || chargeMonths.Count == 0 || chargeMonths.Contains(month);

    /// <summary>1年に払う月謝の合計（入学金は含まない）。</summary>
    public int FeePerYear => feePerCharge * (chargeMonths == null || chargeMonths.Count == 0 ? 12 : chargeMonths.Count);

    /// <summary>「4月・10月に払う」「毎月払う」。</summary>
    public string ChargeText()
    {
        if (chargeMonths == null || chargeMonths.Count == 0) return "毎月払う";
        var parts = new List<string>();
        foreach (var m in chargeMonths) parts.Add(m + "月");
        return string.Join("・", parts) + "に払う";
    }

    public bool CanJoin(GameContext ctx) => AllSatisfied(joinRequirements, ctx);
    public bool CanStay(GameContext ctx) => AllSatisfied(stayRequirements, ctx);

    private static bool AllSatisfied(List<RequirementSO> list, GameContext ctx)
    {
        if (list == null) return true;
        foreach (var r in list)
            if (r != null && !r.IsSatisfied(ctx)) return false;
        return true;
    }

    /// <summary>条件の説明をつなげたもの（例「子どもが 12歳4月1日〜15歳3月31日」）。空なら ""。</summary>
    public static string DescribeAll(List<RequirementSO> list)
    {
        if (list == null) return "";
        var parts = new List<string>();
        foreach (var r in list) if (r != null) parts.Add(r.Describe());
        return string.Join("／", parts);
    }
}
