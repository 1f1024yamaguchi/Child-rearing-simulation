using System;
using System.Collections.Generic;

/// <summary>
/// 奨学金の判定と計算だけをする（scholarship.md 1・4・5・6章）。画面・セーブ・時間・シーンには触らない。
/// 数値はすべて ScholarshipConfig から読む。
///
/// 家計の基準は「算定基準額」（課税標準額 × 6% − 調整控除。親1人ずつ出して合計。100円未満切り捨て）で見る（ADR 0058）。
/// 課税標準額は ScholarshipIncome（TaxManager の前の年の記録）から渡す。
/// </summary>
public static class ScholarshipRules
{
    // 不採用の理由の文（scholarship.md 4章）
    public const string ReasonIncome = "世帯の収入が基準を超えていました";
    public const string ReasonHyoteiFormat = "評定が基準（{0:0.0}）に届きませんでした";
    public const string ReasonHeiyo = "両方を一緒に借りる基準は超えていました。どちらか1つを選んでください";

    // ------------------------------------------------------------
    // 学校の組
    // ------------------------------------------------------------

    /// <summary>進路から額の組を決める。大学で公立なら国公立大学、推薦・私立大学は私立大学、専門学校は専門学校。学校でなければ null。</summary>
    public static ScholarshipSchool? SchoolOf(PathKind kind, SchoolOwnership ownership)
    {
        switch (kind)
        {
            case PathKind.大学: return ownership == SchoolOwnership.公立 ? ScholarshipSchool.国公立大学 : ScholarshipSchool.私立大学;
            case PathKind.推薦: return ScholarshipSchool.私立大学;
            case PathKind.専門学校: return ScholarshipSchool.専門学校;
            default: return null;
        }
    }

    // ------------------------------------------------------------
    // 算定基準額
    // ------------------------------------------------------------

    /// <summary>親1人の算定基準額。課税標準額 × rate − 調整控除（100円未満切り捨て・0未満は0）。非課税（課税標準額0）は0。</summary>
    public static int KijunGakuOfPerson(int taxableBase, ScholarshipConfig c)
    {
        if (c == null || taxableBase <= 0) return 0;
        double v = taxableBase * (double)c.kijunRate - c.adjustmentDeductionPerPerson;
        if (v <= 0) return 0;
        int unit = Math.Max(1, c.kijunRoundUnit);
        long r = (long)v / unit * unit;
        return (int)Math.Min(r, int.MaxValue);
    }

    /// <summary>世帯の算定基準額（親ごとに出して合計）。</summary>
    public static int KijunGaku(IEnumerable<int> taxableBases, ScholarshipConfig c)
    {
        if (taxableBases == null) return 0;
        long sum = 0;
        foreach (var b in taxableBases) sum += KijunGakuOfPerson(b, c);
        return (int)Math.Min(sum, int.MaxValue);
    }

    /// <summary>給付型の区分（0=第Ⅰ〜2=第Ⅲ）。対象外は -1。</summary>
    public static int TierByKijun(int kijunGaku, ScholarshipConfig c)
    {
        if (c == null || c.kyufuTierLimits == null) return -1;
        for (int i = 0; i < c.kyufuTierLimits.Length; i++)
            if (kijunGaku < c.kyufuTierLimits[i]) return i;
        return -1;
    }

    /// <summary>第一種の最高月額を選べるか（併用貸与の基準を満たす家だけ。JASSO）。</summary>
    public static bool CanChooseDaiisshuMax(int kijunGaku, ScholarshipConfig c)
    {
        return c != null && kijunGaku <= c.heiyoKijunLimit;
    }

    // ------------------------------------------------------------
    // 選考
    // ------------------------------------------------------------

    /// <summary>
    /// 1つの制度の選考（scholarship.md 4章）。条件を満たしていなくても申し込める前提で、結果だけを返す。
    /// 入学時特別増額は第二種と同じ条件で見る（第一種か第二種と一緒にしか借りられない点は呼ぶ側で見る）。
    /// </summary>
    public static ScreeningResult Screen(ScholarshipKind kind, int kijunGaku, float hyoteiAverage, ScholarshipConfig c)
    {
        var r = new ScreeningResult { passed = false, tier = -1, reason = "" };
        if (c == null) { r.reason = "設定がありません"; return r; }

        switch (kind)
        {
            case ScholarshipKind.Kyufu:
            {
                // 成績は問わない（学修計画書の道があるため）。区分も決まる
                int tier = TierByKijun(kijunGaku, c);
                r.passed = tier >= 0;
                r.tier = tier;
                if (!r.passed) r.reason = ReasonIncome;
                return r;
            }
            case ScholarshipKind.Daiisshu:
                return Loan(kijunGaku <= c.daiisshuKijunLimit, hyoteiAverage, c.daiisshuHyoteiLine);
            case ScholarshipKind.Dainishu:
            case ScholarshipKind.NyugakuZogaku:
                return Loan(kijunGaku <= c.dainishuKijunLimit, hyoteiAverage, c.dainishuHyoteiLine);
        }
        return r;
    }

    /// <summary>
    /// 第一種＋第二種の併用の選考。両方それぞれの条件と、併用の家計の基準を見る。
    /// 併用の基準だけ超えていて、それぞれ単独なら通るとき：passed=false・reason=ReasonHeiyo（→ どちらか1つを選ばせる）。
    /// </summary>
    public static ScreeningResult ScreenHeiyo(int kijunGaku, float hyoteiAverage, ScholarshipConfig c)
    {
        var a = Screen(ScholarshipKind.Daiisshu, kijunGaku, hyoteiAverage, c);
        var b = Screen(ScholarshipKind.Dainishu, kijunGaku, hyoteiAverage, c);
        var r = new ScreeningResult { passed = false, tier = -1, reason = "" };
        if (!a.passed || !b.passed)
        {
            r.reason = !a.passed ? a.reason : b.reason;
            return r;
        }
        if (c != null && kijunGaku <= c.heiyoKijunLimit) { r.passed = true; return r; }
        r.reason = ReasonHeiyo;
        return r;
    }

    private static ScreeningResult Loan(bool incomeOk, float hyoteiAverage, float hyoteiLine)
    {
        var r = new ScreeningResult { passed = false, tier = -1, reason = "" };
        bool hyoteiOk = hyoteiAverage >= hyoteiLine;
        r.passed = incomeOk && hyoteiOk;
        if (r.passed) return r;
        var reasons = new List<string>();
        if (!hyoteiOk) reasons.Add(string.Format(ReasonHyoteiFormat, hyoteiLine));
        if (!incomeOk) reasons.Add(ReasonIncome);
        r.reason = string.Join("\n", reasons);
        return r;
    }

    // ------------------------------------------------------------
    // 月額
    // ------------------------------------------------------------

    /// <summary>
    /// 第一種の月額をその学校の選べる額に合わせる（scholarship.md 3章）。選んだ額が無ければ直近の下の額。
    /// それより下が無ければ一番小さい額。0以下は0。canChooseMax=false なら最高月額は選べない（その下にする）。
    /// </summary>
    public static int SnapDaiisshu(int wanted, ScholarshipSchool school, bool canChooseMax, ScholarshipConfig c)
    {
        if (wanted <= 0 || c == null) return 0;
        var s = c.Get(school);
        if (s == null || s.daiisshuMonthlyOptions == null || s.daiisshuMonthlyOptions.Length == 0) return 0;
        int max = s.DaiisshuMax;
        int best = -1;
        foreach (var o in s.daiisshuMonthlyOptions)
        {
            if (!canChooseMax && o == max) continue;
            if (o <= wanted && o > best) best = o;
        }
        if (best >= 0) return best;
        int min = int.MaxValue;
        foreach (var o in s.daiisshuMonthlyOptions) if (o < min) min = o;
        return min == int.MaxValue ? 0 : min;
    }

    /// <summary>
    /// 給付型と一緒に使うときの第一種の月額（併給調整）。kyufuTier が -1（給付型なし）ならそのまま。
    /// 調整後の額は上限として扱い、希望がそれより小さければ希望のまま（たたき台）。
    /// </summary>
    public static int AdjustDaiisshu(int kyufuTier, int wantedMonthly, ScholarshipSchool school, ScholarshipConfig c)
    {
        if (kyufuTier < 0 || c == null) return wantedMonthly;
        var s = c.Get(school);
        if (s == null || s.daiisshuAdjustedByTier == null || kyufuTier >= s.daiisshuAdjustedByTier.Length) return wantedMonthly;
        return Math.Min(wantedMonthly, s.daiisshuAdjustedByTier[kyufuTier]);
    }

    /// <summary>給付型の月額（区分 0〜2）。対象外は 0。</summary>
    public static int KyufuMonthly(int tier, ScholarshipSchool school, ScholarshipConfig c)
    {
        var s = c != null ? c.Get(school) : null;
        if (s == null || s.kyufuMonthly == null || tier < 0 || tier >= s.kyufuMonthly.Length) return 0;
        return s.kyufuMonthly[tier];
    }

    /// <summary>授業料等減免の上限（区分の割合を掛けたもの）。tuition=true で授業料（年）、false で入学金。</summary>
    public static int ReductionCap(int tier, ScholarshipSchool school, bool tuition, ScholarshipConfig c)
    {
        var s = c != null ? c.Get(school) : null;
        if (s == null) return 0;
        float rate = c.ReductionRate(tier);
        int cap = tuition ? s.tuitionReductionCap : s.entranceReductionCap;
        return (int)Math.Round(cap * (double)rate);
    }

    // ------------------------------------------------------------
    // 在学中の判定
    // ------------------------------------------------------------

    /// <summary>
    /// 給付型の年度末の判定（scholarship.md 5.2。状態は変えない。結果を見て呼ぶ側が直す）。
    /// 成績 &lt; 廃止の線 → 廃止_返還。成績 &lt; 警告の線 → 警告が続いた回数で 警告／停止／廃止。それ以外は継続。
    /// </summary>
    public static KyufuReviewResult YearEndReview(float grade, ScholarshipEntry kyufu, ScholarshipConfig c)
    {
        if (c == null) return KyufuReviewResult.継続;
        if (grade < c.kyufuAbolishGradeLine) return KyufuReviewResult.廃止_返還;
        if (grade < c.kyufuWarningGradeLine)
        {
            int w = (kyufu != null ? kyufu.warningCount : 0) + 1;
            if (w >= c.warningsToAbolish) return KyufuReviewResult.廃止;
            if (w >= c.warningsToSuspend) return KyufuReviewResult.停止;
            return KyufuReviewResult.警告;
        }
        return KyufuReviewResult.継続;
    }

    // ------------------------------------------------------------
    // 返済
    // ------------------------------------------------------------

    /// <summary>返す年数（返還年数算出表。合計 ÷ 基礎額 の小数点以下切り捨て。最低1年）。</summary>
    public static int RepaymentYears(long total, ScholarshipConfig c)
    {
        if (total <= 0 || c == null) return 0;
        long baseAmount = 0;
        if (c.repaymentTable != null)
        {
            foreach (var row in c.repaymentTable)
            {
                if (row == null || total > row.totalUpTo) continue;
                baseAmount = row.baseAmount;
                break;
            }
        }
        if (baseAmount <= 0) return Math.Max(1, c.repaymentOverDivisor);   // 表を超えた：合計の 1/20 が基礎額 ＝ 20年
        return (int)Math.Max(1, total / baseAmount);
    }

    /// <summary>
    /// 返済の計画（scholarship.md 6章）。給付型は返さないので null。
    /// 第一種：毎月 = 合計 ÷ 回数（円未満切り捨て。端数は最後の回で調整）。
    /// 第二種・入学時特別増額：元利均等（月利 = 年利/12）。毎月の利息は円未満切り捨て、最後の回で残りを払う。
    /// 有利子は、借り終わってから返し始めるまで（graceInterestMonths）の単利の利息を元金に足してから割る（JASSO の返還例に合わせた近似）。
    /// 返す年数は借りた合計（利息を足す前）で決める。
    /// </summary>
    public static RepaymentPlan Plan(ScholarshipKind kind, long totalBorrowed, ScholarshipConfig c)
    {
        if (kind == ScholarshipKind.Kyufu || totalBorrowed <= 0 || c == null) return null;

        int years = RepaymentYears(totalBorrowed, c);
        int n = years * 12;
        var p = new RepaymentPlan { kind = (int)kind, borrowed = totalBorrowed, years = years, months = n };

        if (kind == ScholarshipKind.Daiisshu)
        {
            long m = totalBorrowed / n;
            p.monthly = (int)m;
            p.lastMonthly = (int)(totalBorrowed - m * (n - 1));
            p.totalRepay = totalBorrowed;
            p.interest = 0;
            p.annualRate = 0f;
            return p;
        }

        float annual = c.dainishuAnnualRate + (kind == ScholarshipKind.NyugakuZogaku ? c.zogakuRateExtra : 0f);
        p.annualRate = annual;
        double rate = Math.Round((double)annual, 6);   // float の誤差（0.03 が 0.0299999…）で1円ずれないように
        double i = rate / 12.0;
        long grace = (long)Math.Floor(totalBorrowed * rate * Math.Max(0, c.graceInterestMonths) / 12.0 + 1e-6);
        long principal = totalBorrowed + grace;
        long pay = i <= 0
            ? principal / n
            : (long)Math.Floor(principal * i / (1.0 - Math.Pow(1.0 + i, -n)));

        // 1回ずつ返して、最後の回の額と利息の合計を出す
        long balance = principal, interestSum = 0, last = pay;
        for (int k = 1; k <= n; k++)
        {
            long it = (long)Math.Floor(balance * i);
            interestSum += it;
            if (k == n) { last = balance + it; balance = 0; break; }
            balance -= pay - it;
            if (balance <= 0) { last = pay + balance; balance = 0; break; }
        }
        p.monthly = (int)pay;
        p.lastMonthly = (int)last;
        p.graceInterest = grace;
        p.interest = interestSum + grace;
        p.totalRepay = totalBorrowed + p.interest;
        return p;
    }

    /// <summary>
    /// 画面の note 用の目安（scholarship.md 3章）。月額 × 月数を借りたときの計画。給付型・0円は null。
    /// 入学時特別増額は monthly を1回の額、months を 1 として渡す。
    /// </summary>
    public static RepaymentPlan Preview(ScholarshipKind kind, int monthly, int months, ScholarshipConfig c)
    {
        if (monthly <= 0 || months <= 0) return null;
        return Plan(kind, (long)monthly * months, c);
    }
}
