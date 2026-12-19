using System.Collections.Generic;
using Maruyama.Core;
using UnityEngine;
using UnityEngine.Serialization;

public enum LoanForgivenessCondition
{
    None,
    HighSchoolEnrollment,
    HigherEducationEnrollment
}

/// <summary>
/// 支援制度のデータ（制度1つ ＝ アセット1つ）。support-systems.md 3.5 ＋ support-apply.md 5.1。
/// 申請済み／受給中といった「今の状態」はここに書かない（SupportSchemeRuntime に id をキーにして持つ）。
/// covers（支出の肩代わり）は受給中のあいだだけ ExpenseManager が使う（expenses.md 4章）。空なら今までどおり。
/// </summary>
[CreateAssetMenu(menuName = "子育て/支援制度")]
public class SupportScheme : ScriptableObject
{
    [Header("表示")]
    public string id;                        // 例 "child_allowance"（セーブ用。後から変えない）
    public string title;                     // 例 "児童手当"
    [TextArea] public string description;    // 例 "高校生年代まで毎月もらえる"
    public Sprite icon;
    public SupportCategory category;         // 政府 / 地方自治体 / 会社 / アプリ（タブ用）
    public List<string> merits = new List<string>();     // 緑のチップ
    public List<string> demerits = new List<string>();   // 赤のチップ

    [Header("効果")]
    public EffectTiming effectTiming = EffectTiming.OnApply;   // 申請したとき1回／受給中は毎月
    [Tooltip("OnApply：申請したとき1回。Monthly：申請したとき1回だけ起きること（手間のストレスなど。空でよい）")]
    public List<Effect> effects = new List<Effect>();
    [FormerlySerializedAs("forgivableLoanOnExamPass")]
    [Tooltip("申請時の給付を貸付として記録する")]
    public bool isForgivableLoan;
    [Tooltip("返済免除に必要な対象校への進学")]
    public LoanForgivenessCondition loanForgivenessCondition;
    [Min(1)] public int loanRepaymentMonths = 30;

    [Header("申請条件")]
    [Tooltip("全部満たしたら申請できる（空＝条件なし）")]
    public List<RequirementSO> applyRequirements = new List<RequirementSO>();

    [Header("毎月の支給（Monthly のとき）")]
    public List<PaymentTier> monthlyTiers = new List<PaymentTier>();   // 3.2 の支給表

    [Header("支給月")]
    [Tooltip("空の場合は毎月支給。指定したゲーム内暦の月に、対象月分をまとめて支給する")]
    public List<int> payoutMonths = new List<int>();

    [Header("支出の肩代わり（受給中のあいだ有効）")]
    [Tooltip("無償化など。支給表が空で covers だけの制度は、お金は払わず支出を減らす（申請の翌月から）")]
    public List<ExpenseCover> covers = new List<ExpenseCover>();   // expenses.md 4章

    [Header("医療費の助成")]
    [Tooltip("病気イベントで発生する健康保険適用後の自己負担に対する助成")]
    public List<MedicalExpenseCover> medicalExpenseCovers = new List<MedicalExpenseCover>();

    [Header("働き方（会社の制度）")]
    public bool changesWorkMode;
    public ParentRole workTarget;
    public WorkMode workMode = WorkMode.ParentalLeave;
    public GameDay workModeUntil = new GameDay { year = 0, month = 12, day = 31 };
    public WageTarget wageTarget = WageTarget.WorkTarget;
    public List<WageLinkedTier> wageLinkedTiers = new List<WageLinkedTier>();
    public bool requiresWorkMode;
    public WorkMode requiredWorkMode = WorkMode.ShortTime;
    public GameDay wageBenefitUntil;

    [Header("申請できる期間")]
    public GameDay      start    = new GameDay { year = 0, month = 1, day = 1 };
    public DeadlineType deadlineType = DeadlineType.None;
    public GameDay      deadline = new GameDay { year = 0, month = 1, day = 1 };  // Once のとき
    public MonthDay     yearly   = new MonthDay { month = 8, day = 31 };          // Yearly のとき
    [Min(1)] public int lapseYears = 2;   // Yearly：期限から何年手続きしないと受給資格を失うか

    [Header("毎年の手続き（Yearly のとき）")]
    [Min(1)] public int renewWindowDays = 31;   // 期限日の何日前から［更新する］を押せるか

    public int StartAgeDays    => start.ToAgeDays();
    public int DeadlineAgeDays => deadline.ToAgeDays();

    // 入力ミスを自動で直す（2月30日 → 2月28日 など）
    private void OnValidate()
    {
        start    = Fix(start);
        deadline = Fix(deadline);
        loanRepaymentMonths = Mathf.Max(1, loanRepaymentMonths);
        yearly.month = Mathf.Clamp(yearly.month, 1, 12);
        yearly.day   = Mathf.Clamp(yearly.day, 1, GameDate.DaysInMonth(yearly.month));

        if (monthlyTiers != null)
        {
            for (int i = 0; i < monthlyTiers.Count; i++)
            {
                if (monthlyTiers[i] == null) continue;
                monthlyTiers[i].fromAge = Fix(monthlyTiers[i].fromAge);
                monthlyTiers[i].toAge   = Fix(monthlyTiers[i].toAge);
            }
        }

        if (payoutMonths != null)
        {
            for (int i = 0; i < payoutMonths.Count; i++)
                payoutMonths[i] = Mathf.Clamp(payoutMonths[i], 1, 12);
        }

        if (covers != null)
        {
            for (int i = 0; i < covers.Count; i++)
            {
                if (covers[i] == null) continue;
                covers[i].fromAge = Fix(covers[i].fromAge);
                covers[i].toAge   = Fix(covers[i].toAge);
                if (covers[i].type == CoverType.Rate) covers[i].value = Mathf.Clamp01(covers[i].value);
                else if (covers[i].value < 0f)        covers[i].value = 0f;
            }

        }

        if (medicalExpenseCovers != null)
        {
            for (int i = 0; i < medicalExpenseCovers.Count; i++)
            {
                if (medicalExpenseCovers[i] == null) continue;
                medicalExpenseCovers[i].fromAge = Fix(medicalExpenseCovers[i].fromAge);
                medicalExpenseCovers[i].toAge = Fix(medicalExpenseCovers[i].toAge);
                if (medicalExpenseCovers[i].type == CoverType.Rate)
                    medicalExpenseCovers[i].value = Mathf.Clamp01(medicalExpenseCovers[i].value);
                else if (medicalExpenseCovers[i].value < 0f)
                    medicalExpenseCovers[i].value = 0f;
            }
        }

        if (wageLinkedTiers != null)
        {
            foreach (var tier in wageLinkedTiers)
            {
                if (tier == null) continue;
                tier.fromDay = Mathf.Max(1, tier.fromDay);
                tier.toDay = Mathf.Max(-1, tier.toDay);
                tier.rate = Mathf.Clamp01(tier.rate);
            }
        }
        workModeUntil = Fix(workModeUntil);
        wageBenefitUntil = Fix(wageBenefitUntil);
    }

    private static GameDay Fix(GameDay d)
    {
        d.year  = Mathf.Clamp(d.year, 0, 29);   // 大学生の間の制度も作れるように（ending.md 依頼1）
        d.month = Mathf.Clamp(d.month, 1, 12);
        d.day   = Mathf.Clamp(d.day, 1, GameDate.DaysInMonth(d.month));
        return d;
    }
}

[System.Serializable]
public class MedicalExpenseCover
{
    public CoverType type = CoverType.Full;
    [Tooltip("Rate なら 0〜1、UpTo なら円。Full では使わない")]
    public float value;
    public GameDay fromAge;
    public GameDay toAge;

    public bool Contains(int ageDays) =>
        ageDays >= fromAge.ToAgeDays() && ageDays <= toAge.ToAgeDays();

    public int CoveredAmount(int copay)
    {
        if (copay <= 0) return 0;

        int covered;
        switch (type)
        {
            case CoverType.Full:
                covered = copay;
                break;
            case CoverType.Rate:
                covered = Mathf.RoundToInt(copay * Mathf.Clamp01(value));
                break;
            case CoverType.UpTo:
                covered = Mathf.RoundToInt(Mathf.Max(0f, value));
                break;
            default:
                return 0;
        }
        return Mathf.Clamp(covered, 0, copay);
    }
}
