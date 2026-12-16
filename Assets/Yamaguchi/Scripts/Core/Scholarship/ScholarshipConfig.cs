using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 奨学金の数値をすべて持つ（scholarship.md 8章）。コードに数字を書かず、ここだけで調整する。数値はすべてたたき台。
/// アセット置き場：Assets/Yamaguchi/Resources/ScholarshipConfig.asset（メニュー「子育て/奨学金/設定アセットを作る」）。
///
/// 家計の基準は「年収」ではなく、JASSO と同じ「算定基準額」（＝課税標準額 × 6% − 調整控除。親1人ずつ出して合計）で見る（ADR 0058）。
/// 課税標準額は TaxManager が親ごとの前の年の給料と控除から出す。下の円の基準は JASSO の公表値（2026年度・予約採用）。
/// </summary>
[CreateAssetMenu(fileName = "ScholarshipConfig", menuName = "子育て/奨学金/設定")]
public class ScholarshipConfig : ScriptableObject
{
    public const string ResourcePath = "ScholarshipConfig";

    // ------------------------------------------------------------
    // 型
    // ------------------------------------------------------------

    /// <summary>国公立大学・私立大学・専門学校で違う額（school-ownership.md 2.3）。自宅通学の額だけ。</summary>
    [Serializable]
    public class SchoolAmounts
    {
        public ScholarshipSchool school;

        [Header("給付型（月額・第Ⅰ／Ⅱ／Ⅲ区分）")]
        public int[] kyufuMonthly = new int[3];

        [Header("授業料等減免の上限（第Ⅰ区分・年額／1回）。第Ⅱ・Ⅲは reductionRates を掛ける")]
        public int tuitionReductionCap;
        public int entranceReductionCap;

        [Header("第一種（選べる月額。最後が最高月額）")]
        public int[] daiisshuMonthlyOptions = new int[0];

        [Header("給付型と一緒に使うときの第一種の月額（併給調整後・第Ⅰ／Ⅱ／Ⅲ区分）")]
        [Tooltip("専門学校の第Ⅲ区分は要確認（たたき台）")]
        public int[] daiisshuAdjustedByTier = new int[3];

        /// <summary>第一種の最高月額（選べる月額の最後）。</summary>
        public int DaiisshuMax => daiisshuMonthlyOptions != null && daiisshuMonthlyOptions.Length > 0
            ? daiisshuMonthlyOptions[daiisshuMonthlyOptions.Length - 1] : 0;
    }

    /// <summary>返還年数算出表の1行（借りた合計がこの額以下なら、この基礎額で割る）。</summary>
    [Serializable]
    public class RepaymentRow
    {
        public int totalUpTo;
        public int baseAmount;
    }

    // ------------------------------------------------------------
    // 家計の基準（算定基準額）
    // ------------------------------------------------------------

    [Header("算定基準額の計算（課税標準額 × rate − 調整控除。100円未満切り捨て）")]
    [Range(0f, 0.2f)] public float kijunRate = 0.06f;
    [Tooltip("市町村民税の調整控除（親1人あたり・簡略）。課税標準額が200万円を超える人は実際も 1,500円")]
    [Min(0)] public int adjustmentDeductionPerPerson = 1500;
    [Min(1)] public int kijunRoundUnit = 100;

    [Header("給付型の区分の境目（算定基準額が この額『未満』なら その区分。第Ⅰ／Ⅱ／Ⅲ）")]
    public int[] kyufuTierLimits = { 100, 25600, 51300 };

    [Header("貸与型の境目（算定基準額が この額『以下』なら 通る）")]
    public int daiisshuKijunLimit = 189400;
    public int dainishuKijunLimit = 381500;
    [Tooltip("第一種＋第二種の併用。第一種の最高月額を選べるのも この基準を満たす家だけ（JASSO）")]
    public int heiyoKijunLimit = 164600;

    // ------------------------------------------------------------
    // 成績の基準
    // ------------------------------------------------------------

    [Header("評定平均の線（申込時。以上なら通る）")]
    [Range(0f, 5f)] public float daiisshuHyoteiLine = 3.5f;
    [Tooltip("「平均水準以上」の置き換え（たたき台）")]
    [Range(0f, 5f)] public float dainishuHyoteiLine = 3.0f;

    // ------------------------------------------------------------
    // 学校ごとの額
    // ------------------------------------------------------------

    [Header("学校ごとの額（国公立大学・私立大学・専門学校の3組）")]
    public List<SchoolAmounts> schools = new List<SchoolAmounts>
    {
        new SchoolAmounts
        {
            school = ScholarshipSchool.国公立大学,
            kyufuMonthly = new[] { 29200, 19500, 9800 },
            tuitionReductionCap = 535800, entranceReductionCap = 282000,
            daiisshuMonthlyOptions = new[] { 20000, 30000, 45000 },
            daiisshuAdjustedByTier = new[] { 0, 0, 20300 },
        },
        new SchoolAmounts
        {
            school = ScholarshipSchool.私立大学,
            kyufuMonthly = new[] { 38300, 25600, 12800 },
            tuitionReductionCap = 700000, entranceReductionCap = 260000,
            daiisshuMonthlyOptions = new[] { 20000, 30000, 40000, 54000 },
            daiisshuAdjustedByTier = new[] { 0, 0, 21700 },
        },
        new SchoolAmounts
        {
            school = ScholarshipSchool.専門学校,
            kyufuMonthly = new[] { 38300, 25600, 12800 },
            tuitionReductionCap = 590000, entranceReductionCap = 160000,
            daiisshuMonthlyOptions = new[] { 20000, 30000, 40000, 53000 },
            daiisshuAdjustedByTier = new[] { 0, 0, 21700 },   // 第Ⅲ区分は要確認（私立大学と同じ値を仮に置く）
        },
    };

    [Header("授業料等減免の割合（第Ⅰ／Ⅱ／Ⅲ区分）")]
    public float[] reductionRates = { 1f, 2f / 3f, 1f / 3f };

    [Header("授業料等減免で減らす支出（ExpenseItem の id）")]
    [Tooltip("授業料。1回（半期）あたり「年の上限 × 区分の割合 ÷ tuitionPaymentsPerYear」まで減らす")]
    public string[] tuitionExpenseIds = { "univ_public_tuition", "univ_private_tuition", "senmon_tuition" };
    [Tooltip("入学金。「上限 × 区分の割合」まで減らす。施設設備費は減免の対象外（現実どおり）")]
    public string[] entranceExpenseIds = { "univ_public_entrance", "univ_private_entrance", "senmon_entrance" };
    [Min(1)] public int tuitionPaymentsPerYear = 2;
    [Tooltip("入学前（高3の3月）に払った入学金と前期の授業料を、減免のぶん戻す月（1年目）")]
    [Range(1, 12)] public int refundMonth = 5;

    // ------------------------------------------------------------
    // 第二種・入学時特別増額
    // ------------------------------------------------------------

    [Header("第二種（画面に出す月額）")]
    public int[] dainishuMonthlyOptions = { 30000, 50000, 80000, 100000, 120000 };

    [Header("利率（年。借り終わった月の利率・固定方式）")]
    [Tooltip("2026年7〜11月に借り終わった人の固定方式は 3.000%")]
    [Range(0f, 0.1f)] public float dainishuAnnualRate = 0.030f;
    [Tooltip("入学時特別増額の上乗せ（2026年10・11月の固定方式は基本より +0.1%）")]
    [Range(0f, 0.05f)] public float zogakuRateExtra = 0.001f;

    [Header("入学時特別増額（選べる額・1回）")]
    public int[] zogakuOptions = { 100000, 300000, 500000 };

    // ------------------------------------------------------------
    // 返済
    // ------------------------------------------------------------

    [Header("返還年数算出表（JASSO。借りた合計 ÷ 基礎額 の小数点以下切り捨て＝年数）")]
    public List<RepaymentRow> repaymentTable = new List<RepaymentRow>
    {
        new RepaymentRow { totalUpTo = 200000,  baseAmount = 30000 },
        new RepaymentRow { totalUpTo = 400000,  baseAmount = 40000 },
        new RepaymentRow { totalUpTo = 500000,  baseAmount = 50000 },
        new RepaymentRow { totalUpTo = 600000,  baseAmount = 60000 },
        new RepaymentRow { totalUpTo = 700000,  baseAmount = 70000 },
        new RepaymentRow { totalUpTo = 900000,  baseAmount = 80000 },
        new RepaymentRow { totalUpTo = 1100000, baseAmount = 90000 },
        new RepaymentRow { totalUpTo = 1300000, baseAmount = 100000 },
        new RepaymentRow { totalUpTo = 1500000, baseAmount = 110000 },
        new RepaymentRow { totalUpTo = 1700000, baseAmount = 120000 },
        new RepaymentRow { totalUpTo = 1900000, baseAmount = 130000 },
        new RepaymentRow { totalUpTo = 2100000, baseAmount = 140000 },
        new RepaymentRow { totalUpTo = 2300000, baseAmount = 150000 },
        new RepaymentRow { totalUpTo = 2500000, baseAmount = 160000 },
        new RepaymentRow { totalUpTo = 3400000, baseAmount = 170000 },
    };
    [Tooltip("表の最後の行を超えたら『合計 ÷ この数』を基礎額にする（＝この年数）")]
    [Min(1)] public int repaymentOverDivisor = 20;
    [Tooltip("返し始めるのは借り終わってから何か月後か（リザルトの文用）")]
    [Min(0)] public int repaymentStartMonthsAfter = 7;
    [Tooltip("有利子（第二種・入学時特別増額）で、借り終わってから返し始めるまでに利息が付く月数（据置期間）。その利息を元金に足して返す（JASSO の返還例に合わせた近似）")]
    [Min(0)] public int graceInterestMonths = 6;

    [Header("画面の目安")]
    [Tooltip("予約の画面で「卒業までに借りる合計」「返す合計」を出すときに、何か月借りる想定にするか（進路はまだ決まっていないので4年）")]
    [Min(1)] public int previewMonths = 48;

    // ------------------------------------------------------------
    // 給付型の在学中の判定
    // ------------------------------------------------------------

    [Header("給付型の判定（毎年3月。子の成績で置き換え・たたき台）")]
    [Tooltip("成績がこれ未満なら警告（「GPA が下位1/4」の置き換え）")]
    [Range(0f, 100f)] public float kyufuWarningGradeLine = 40f;
    [Tooltip("成績がこれ未満なら廃止＋その年度の分を返す（「修得単位が極端に少ない」の置き換え）")]
    [Range(0f, 100f)] public float kyufuAbolishGradeLine = 20f;
    [Tooltip("警告が何年続いたら停止にするか")]
    [Min(1)] public int warningsToSuspend = 2;
    [Tooltip("警告が何年続いたら廃止にするか")]
    [Min(1)] public int warningsToAbolish = 3;

    // ------------------------------------------------------------
    // 日付
    // ------------------------------------------------------------

    [Header("時期（月。月の初めに出す。成績の判定と予約の締めは月の終わり）")]
    [Range(1, 12)] public int reservationMonth = 5;         // 予約採用の案内（高3・浪人中）
    [Range(1, 12)] public int screeningMonth = 9;           // 選考の結果
    [Range(1, 12)] public int reservationEndMonth = 3;      // 入学しなかったら予約を「使わずに終わる」にする（月の終わり）
    [Range(1, 12)] public int tierReviewMonth = 10;         // 給付型の区分の見直し（S4）
    [Range(1, 12)] public int yearEndReviewMonth = 3;       // 給付型の成績の判定（月の終わり。S4）
    [Range(1, 12)] public int inSchoolMonth = 4;            // 在学採用の案内（1年生のこの月の初め。S4）
    [Tooltip("高校卒業後、何年まで予約採用に申し込めるか")]
    [Min(0)] public int reservationYearsAfterGraduation = 2;

    // ------------------------------------------------------------
    // 読み込み・引き出し
    // ------------------------------------------------------------

    /// <summary>Resources/ScholarshipConfig を読む。無ければ null（呼ぶ側で警告を出す）。</summary>
    public static ScholarshipConfig LoadFromResources()
    {
        return Resources.Load<ScholarshipConfig>(ResourcePath);
    }

    /// <summary>学校の組の額。無ければ null。</summary>
    public SchoolAmounts Get(ScholarshipSchool school)
    {
        if (schools == null) return null;
        foreach (var s in schools)
            if (s != null && s.school == school) return s;
        return null;
    }

    /// <summary>区分（0〜2）の減免の割合。範囲外は 0。</summary>
    public float ReductionRate(int tier)
    {
        if (reductionRates == null || tier < 0 || tier >= reductionRates.Length) return 0f;
        return reductionRates[tier];
    }
}
