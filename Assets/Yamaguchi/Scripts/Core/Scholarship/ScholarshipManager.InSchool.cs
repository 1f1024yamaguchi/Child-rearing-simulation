using System.Collections.Generic;
using Maruyama.Core;
using UnityEngine;

/// <summary>
/// 奨学金：入学してから（scholarship.md 5章・依頼S4）。ScholarshipManager の続き。
///
/// - 月の初め（在学中＝入学した学年度の4月から）
///   1. 採用候補になっている制度の振り込みを始める（入学した学校の額に合わせる。在学採用は次の月から）
///   2. 区分の見直しの月（10月）：給付型の区分を前の年の所得で決め直す
///   3. 給付型と第一種の併給調整（給付型を受けていれば第一種を減らす。0円もある）
///   4. 振り込み：給付型 → 家計簿「支援制度」、第一種・第二種・入学時特別増額 → 家計簿「奨学金」（借りたお金）
///   5. 1年目の還付の月（5月）：入学前（3月）に払った入学金・前期の授業料を、授業料等減免のぶん戻す
///   6. 1年生の在学採用の月（4月）：まだ採用されていない制度を、もう一度だけ申し込める
/// - 月の終わり（成績の判定の月＝3月。最後の年はしない）：給付型の適格認定（継続／警告／停止／廃止）
/// - 留年（PathSystem.OnRepeatYear）：給付型を廃止
/// - 授業料等減免：ExpenseManager が支出を引くときに CoveredAmount を聞く（家計簿は「支援 −○円」）
/// 巣立ち・家出・家計破綻でゲームが終わると、月の処理が来ないので止まる。
/// </summary>
public partial class ScholarshipManager
{
    public const string LedgerKyufu = "給付型奨学金";
    public const string LedgerDaiisshu = "第一種奨学金（借りたお金）";
    public const string LedgerDainishu = "第二種奨学金（借りたお金）";
    public const string LedgerZogaku = "入学時特別増額（借りたお金）";
    public const string LedgerKyufuReturn = "給付型奨学金の返還";
    public const string LedgerRefund = "授業料等減免（還付）";

    /// <summary>
    /// 在学中か（入学した学年度が始まってから、巣立ちの日の前まで。合格した2月・3月は含めない）。
    /// 巣立ちの日（卒業した次の4月1日。留年すれば延びる）は含めない。含めると、その日にも1か月ぶん振り込まれてしまう（B8 で見つけた）。
    /// </summary>
    public bool IsInSchoolNow
    {
        get
        {
            var ps = PathSystem.I;
            if (ps == null || !ps.IsEnrolled) return false;
            if (GameState.I != null && Today >= GameState.I.GoalAgeDays) return false;
            return GameDate.SchoolYear(Today) >= ps.State.enrolledSchoolYear;
        }
    }

    /// <summary>入学した学校の組（まだ無ければ null）。</summary>
    public ScholarshipSchool? School => state.school >= 0 ? (ScholarshipSchool)state.school : (ScholarshipSchool?)null;

    // 在学採用で画面に出すときに、選考の結果をこの回のものだけにする（セーブしない）
    private List<ScholarshipKind> lastScreened;
    public IReadOnlyList<ScholarshipKind> LastScreened => lastScreened;

    private static bool IsFirstYear(int sy)
    {
        var ps = PathSystem.I;
        return ps != null && ps.State.enrolledSchoolYear == sy;
    }

    private static bool IsFinalYear(int sy)
    {
        var ps = PathSystem.I;
        var p = ps != null ? ps.CurrentPath : null;
        return p != null && sy >= ps.State.enrolledSchoolYear + p.years + ps.State.repeatCount - 1;
    }

    private void EnsureSchool()
    {
        if (state.school >= 0) return;
        var ps = PathSystem.I;
        var p = ps != null ? ps.CurrentPath : null;
        if (p == null) return;
        var s = ScholarshipRules.SchoolOf(p.kind, p.ownership);
        if (s.HasValue) state.school = (int)s.Value;
    }

    /// <summary>給付型を今受けているときの区分（併給調整・減免に使う）。受けていなければ -1。</summary>
    public int EffectiveKyufuTier
    {
        get
        {
            var k = state.Get(ScholarshipKind.Kyufu, false);
            if (k == null || !k.active || k.suspended || k.abolished || k.tier < 0) return -1;
            return k.tier;
        }
    }

    // ─── 月の初め ─────────────────────────────────
    private void OnMonthStartInSchool(int month, int sy)
    {
        if (!IsInSchoolNow) return;
        EnsureSchool();
        if (!School.HasValue) return;

        var started = ActivatePending();
        var messages = new List<string>();
        if (month == config.tierReviewMonth) TierReview(messages);
        RecalcDaiisshu(started.Contains(ScholarshipKind.Daiisshu) ? null : messages);
        Deposit();
        if (IsFirstYear(sy) && month == config.refundMonth && !state.refundDone) RefundBeforeEntry();

        if (started.Count > 0) ScholarshipDialogs.ShowStarted(this, started);
        if (messages.Count > 0) ScholarshipDialogs.ShowInfo("scholar_change", null, "変わったこと", messages);
        if (IsFirstYear(sy) && month == config.inSchoolMonth && !state.inSchoolAsked) AskInSchool();
        Changed();
    }

    /// <summary>採用候補で、まだ振り込みが始まっていない制度を始める。入学した学校の額に合わせる。</summary>
    private List<ScholarshipKind> ActivatePending()
    {
        var started = new List<ScholarshipKind>();
        var school = School.Value;
        foreach (var e in state.entries)
        {
            if (e == null || !e.candidate || e.active || e.abolished) continue;
            switch (e.Kind)
            {
                case ScholarshipKind.Kyufu:
                    e.baseMonthly = ScholarshipRules.KyufuMonthly(e.tier, school, config);
                    break;
                case ScholarshipKind.Daiisshu:
                    int wanted = e.requestedMax || e.requestedBelowMax ? int.MaxValue : e.requestedMonthly;
                    e.baseMonthly = ScholarshipRules.SnapDaiisshu(wanted, school, e.requestedMax, config);
                    break;
                default:
                    e.baseMonthly = e.requestedMonthly;
                    break;
            }
            e.currentMonthly = e.baseMonthly;
            e.active = true;
            started.Add(e.Kind);
        }
        return started;
    }

    /// <summary>給付型と第一種の併給調整。messages があれば、額が変わったときの文を足す。</summary>
    private void RecalcDaiisshu(List<string> messages)
    {
        var d1 = state.Get(ScholarshipKind.Daiisshu, false);
        if (d1 == null || !d1.active || !School.HasValue) return;
        int next = ScholarshipRules.AdjustDaiisshu(EffectiveKyufuTier, d1.baseMonthly, School.Value, config);
        if (next == d1.currentMonthly) return;
        if (messages != null)
            messages.Add(next < d1.currentMonthly
                ? $"給付型を受けるので、第一種は毎月 {ScholarshipDialogs.Yen(next)} になった（前は {ScholarshipDialogs.Yen(d1.currentMonthly)}）。"
                : $"給付型が止まったので、第一種は毎月 {ScholarshipDialogs.Yen(next)} に戻った。");
        d1.currentMonthly = next;
    }

    /// <summary>今月の振り込み。</summary>
    private void Deposit()
    {
        var school = School.Value;
        foreach (var e in state.entries)
        {
            if (e == null || !e.active || e.abolished) continue;
            if (e.Kind == ScholarshipKind.Kyufu)
            {
                if (e.suspended || e.tier < 0) continue;
                int amount = ScholarshipRules.KyufuMonthly(e.tier, school, config);
                if (amount <= 0) continue;
                Pay(LedgerKyufu, ExpenseCategory.支援制度, amount);
                e.receivedTotal += amount;
                e.receivedThisYear += amount;
                continue;
            }
            if (e.currentMonthly <= 0) continue;
            string name = e.Kind == ScholarshipKind.Daiisshu ? LedgerDaiisshu : e.Kind == ScholarshipKind.Dainishu ? LedgerDainishu : LedgerZogaku;
            Pay(name, ExpenseCategory.奨学金, e.currentMonthly);
            e.borrowedTotal += e.currentMonthly;
            if (e.Kind == ScholarshipKind.NyugakuZogaku) e.currentMonthly = 0;   // 1回だけ
        }
    }

    /// <summary>お金を動かす（支援制度の入金と同じく Effect で。家計簿にも残る）。</summary>
    private static void Pay(string name, ExpenseCategory category, long amount)
    {
        if (amount == 0) return;
        var effects = new List<Effect> { new Effect { kind = EffectKind.Money, value = amount } };
        EffectApplier.Apply(effects, new LedgerSource(name, category));
    }

    // ─── 授業料等減免 ─────────────────────────────────

    /// <summary>
    /// ExpenseManager が支出を引くときに呼ぶ：この支出のうち、授業料等減免で減る額（0〜baseCost）。
    /// 授業料は1回あたり「年の上限 × 区分の割合 ÷ 年の回数」まで。入学金は「上限 × 割合」まで（ふつうは入学前なので 5月の還付で戻す）。
    /// </summary>
    public int CoveredAmount(ExpenseItem item, int baseCost)
    {
        if (item == null || baseCost <= 0 || Config == null || !IsInSchoolNow || !School.HasValue) return 0;
        int tier = EffectiveKyufuTier;
        if (tier < 0) return 0;
        int cap = CapFor(item.id, tier);
        return Mathf.Clamp(cap, 0, baseCost);
    }

    /// <summary>この支出 id の1回あたりの減免の上限。対象外は 0。</summary>
    private int CapFor(string id, int tier)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        var school = School.Value;
        if (System.Array.IndexOf(config.tuitionExpenseIds, id) >= 0)
            return ScholarshipRules.ReductionCap(tier, school, true, config) / Mathf.Max(1, config.tuitionPaymentsPerYear);
        if (System.Array.IndexOf(config.entranceExpenseIds, id) >= 0)
            return ScholarshipRules.ReductionCap(tier, school, false, config);
        return 0;
    }

    /// <summary>1年目の5月：入学前（3月）に払った入学金と前期の授業料を、減免のぶん戻す。家計簿の3月の行から実際に払った額を読む。</summary>
    private void RefundBeforeEntry()
    {
        int tier = EffectiveKyufuTier;
        if (tier < 0 || ExpenseManager.I == null) return;
        state.refundDone = true;
        GameDate.FromAgeDays(Today, out int year, out _, out _);
        int march = year * 12 + 3 - 1;   // Ledger の月の番号（歳*12+月-1）
        var lines = Ledger.I.LinesOfMonth(march);
        long refund = 0;
        foreach (var item in ExpenseManager.I.Items)
        {
            if (item == null) continue;
            int cap = CapFor(item.id, tier);
            if (cap <= 0) continue;
            foreach (var l in lines)
            {
                if (l.source != item.title || l.category != item.category || l.amount >= 0) continue;
                refund += Mathf.Min(-l.amount, cap);
            }
        }
        if (refund <= 0) return;
        Pay(LedgerRefund, ExpenseCategory.支援制度, refund);
        SchoolNotice.Toast($"授業料等減免で、入学前に払った学費から {refund:N0}円 が戻ってきました");
    }

    // ─── 区分の見直し（10月）─────────────────────────────────
    private void TierReview(List<string> messages)
    {
        var k = state.Get(ScholarshipKind.Kyufu, false);
        if (k == null || !k.active || k.abolished) return;
        int kijun = KijunGakuNow();
        if (kijun < 0) return;
        int next = ScholarshipRules.TierByKijun(kijun, config);
        if (next == k.tier) return;
        string before = k.tier >= 0 ? $"第{ScholarshipDialogs.Roman(k.tier)}区分" : "対象外";
        if (next < 0)
            messages.Add($"給付型の区分の見直し：収入が基準を超えたので、給付型と授業料の減免が止まる（{before} → 対象外）。来年10月の見直しで戻ることがある。");
        else
            messages.Add($"給付型の区分の見直し：{before} → 第{ScholarshipDialogs.Roman(next)}区分。毎月 {ScholarshipDialogs.Yen(ScholarshipRules.KyufuMonthly(next, School.Value, config))}。");
        k.tier = next;
    }

    // ─── 成績の判定（3月の終わり）─────────────────────────────────
    private void OnMonthEndInSchool(int month, int sy)
    {
        if (!IsInSchoolNow || !School.HasValue || month != config.yearEndReviewMonth) return;
        if (IsFinalYear(sy)) return;   // 卒業する年はしない
        var k = state.Get(ScholarshipKind.Kyufu, false);
        if (k == null || !k.active || k.abolished) return;

        var child = Household.I != null ? Household.I.Child : null;
        float grade = child != null ? child.Grade : 100f;
        var result = ScholarshipRules.YearEndReview(grade, k, config);
        var lines = new List<string>();
        switch (result)
        {
            case KyufuReviewResult.継続:
                k.warningCount = 0;
                if (k.suspended)
                {
                    k.suspended = false;
                    lines.Add("成績が戻ったので、給付型と授業料の減免がまた始まる。");
                }
                break;
            case KyufuReviewResult.警告:
                k.warningCount++;
                lines.Add($"成績（{grade:0}）が基準（{config.kyufuWarningGradeLine:0}）より低かったので「警告」。続くと止まる。");
                break;
            case KyufuReviewResult.停止:
                k.warningCount++;
                k.suspended = true;
                lines.Add("警告が続いたので「停止」。次の1年、給付型と授業料の減免が止まる。成績が戻れば再開する。");
                break;
            case KyufuReviewResult.廃止:
                k.abolished = true;
                lines.Add("警告が続いたので「廃止」。給付型と授業料の減免は打ち切り。");
                break;
            case KyufuReviewResult.廃止_返還:
                k.abolished = true;
                lines.Add($"成績（{grade:0}）がとても低かったので「廃止」。この1年にもらった給付型 {k.receivedThisYear:N0}円 を返す。");
                Pay(LedgerKyufuReturn, ExpenseCategory.奨学金, -k.receivedThisYear);
                k.returnedTotal += k.receivedThisYear;
                break;
        }
        k.receivedThisYear = 0;
        RecalcDaiisshu(lines);
        Changed();
        if (lines.Count > 0) ScholarshipDialogs.ShowInfo("scholar_review", null, "判定の結果", lines);
    }

    // ─── 留年 ─────────────────────────────────
    private void HandleRepeatYear()
    {
        var k = state.Get(ScholarshipKind.Kyufu, false);
        if (k == null || !k.active || k.abolished) return;
        k.abolished = true;
        var lines = new List<string> { "留年したので、給付型と授業料の減免は打ち切り（もらった分は返さなくてよい）。" };
        RecalcDaiisshu(lines);
        Changed();
        ScholarshipDialogs.ShowInfo("scholar_repeat", null, "打ち切り", lines);
    }

    // ─── 在学採用（1年生の4月）─────────────────────────────────

    /// <summary>在学採用の画面で、すでに採用されている制度を飛ばす中身。</summary>
    public ReservationDraft InSchoolDraft()
    {
        var d = new ReservationDraft { inSchool = true };
        foreach (var e in state.entries)
        {
            if (e == null || !e.candidate) continue;
            d.skip.Add(e.Kind);
            if (e.Kind == ScholarshipKind.Daiisshu || e.Kind == ScholarshipKind.Dainishu) d.hasLoan = true;
        }
        return d;
    }

    private void AskInSchool()
    {
        state.inSchoolAsked = true;
        var d = InSchoolDraft();
        if (d.skip.Count >= 4) return;   // 全部採用されている
        state.pendingDialog = "inschool";
        ScholarshipDialogs.ShowIntro(this, d);
    }

    /// <summary>在学採用の申し込み。すぐに選考して、通った制度は次の月から振り込む。</summary>
    public void ConfirmInSchool(ReservationDraft d)
    {
        state.pendingDialog = "";
        if (d == null || !d.Any)
        {
            SchoolNotice.Toast("在学採用には申し込みませんでした");
            Changed();
            return;
        }
        if (d.kyufu) Apply(ScholarshipKind.Kyufu, 0, false);
        if (d.daiisshu > 0 || d.daiisshuMax) Apply(ScholarshipKind.Daiisshu, d.daiisshu, d.daiisshuMax);
        if (d.dainishu > 0) Apply(ScholarshipKind.Dainishu, d.dainishu, false);
        if (d.zogaku > 0 && d.AnyLoan) Apply(ScholarshipKind.NyugakuZogaku, d.zogaku, false);
        foreach (var e in state.entries) if (e != null && e.inSchoolAdoption == false && !e.screened) e.inSchoolAdoption = true;
        Screen();
    }

    // ─── 確認用 ─────────────────────────────────
    [ContextMenu("Debug/今すぐ区分の見直し")]
    public void DebugTierReview()
    {
        var messages = new List<string>();
        TierReview(messages);
        RecalcDaiisshu(messages);
        Changed();
        if (messages.Count == 0) messages.Add("区分は変わらなかった。");
        ScholarshipDialogs.ShowInfo("scholar_change", null, "変わったこと", messages);
    }

    [ContextMenu("Debug/今すぐ成績の判定")]
    public void DebugYearEndReview()
    {
        OnMonthEndInSchool(config != null ? config.yearEndReviewMonth : 3, -1);
    }

    [ContextMenu("Debug/今すぐ在学採用の案内")]
    public void DebugInSchool()
    {
        state.inSchoolAsked = false;
        AskInSchool();
    }
}
