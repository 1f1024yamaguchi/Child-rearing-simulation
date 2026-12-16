using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 奨学金を動かす（scholarship.md 2〜4章）。セーブキー "scholarship"。本編シーンでは ScholarshipBootstrap が自動で作る。
///
/// - 月の初め（MonthTicker.OnMonthChanged）
///   ・予約の月（5月）：高3、または浪人中（高校卒業後 reservationYearsAfterGraduation 年まで）なら予約の画面を出す
///   ・選考の月（9月）：申し込んだ制度ごとに選考 → 結果の画面（第一種＋第二種で併用の基準だけ超えたら、どちらか1つを選ばせる）
/// - 月の終わり（MonthTicker.OnMonthEnding）
///   ・予約の締めの月（3月）：入学が決まっていれば学校の組を覚える。入学しなければ「使わずに終わった」
/// 家計は ScholarshipIncome（前の年の税金の記録から出す算定基準額）、評定は AcademicRecord.HyoteiAverage で見る。
/// 入学してから（振り込み・併給調整・減免・在学採用・区分の見直し・成績の判定）は ScholarshipManager.InSchool.cs（S4）。リザルトは S5（まだ無い）。
/// </summary>
public partial class ScholarshipManager : MonoBehaviour, ISaveParticipant
{
    /// <summary>高3の学年度（GameDate.SchoolYear。PathSystem と同じ）。</summary>
    public const int HighSchool3SchoolYear = 17;

    public static ScholarshipManager I { get; private set; }

    /// <summary>作られたとき（できごとの記録 ScholarshipLogSource が、あとから作られる本体につなぐため）。</summary>
    public static event Action<ScholarshipManager> Created;

    public string SaveKey => "scholarship";
    public int RestoreOrder => 55;   // 成績（50）のあと、進路（60）の前

    /// <summary>状態が変わったとき（確認ツールの再描画など）。</summary>
    public event Action OnStateChanged;

    private ScholarshipState state = new ScholarshipState();
    private ScholarshipConfig config;
    private bool subscribed;
    private bool pathSubscribed;

    public ScholarshipState State => state;

    public ScholarshipConfig Config
    {
        get
        {
            if (config == null)
            {
                config = ScholarshipConfig.LoadFromResources();
                if (config == null) Debug.LogWarning($"[奨学金] Resources/{ScholarshipConfig.ResourcePath} がありません（メニュー「子育て/奨学金/設定アセットを作る」）。");
            }
            return config;
        }
    }

    private static int Today => GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;

    // ─── ライフサイクル ─────────────────────────────────
    private void Awake()
    {
        if (I != null && I != this) { Destroy(this); return; }
        I = this;
        Created?.Invoke(this);
    }

    private void OnEnable()
    {
        SaveSystem.Register(this);
        Subscribe();
    }

    private void Start() => Subscribe();

    private void OnDisable()
    {
        SaveSystem.Unregister(this);
        if (subscribed && MonthTicker.I != null)
        {
            MonthTicker.I.OnMonthChanged -= HandleMonthChanged;
            MonthTicker.I.OnMonthEnding -= HandleMonthEnding;
        }
        if (pathSubscribed && PathSystem.I != null) PathSystem.I.OnRepeatYear -= HandleRepeatYear;
        subscribed = pathSubscribed = false;
    }

    private void OnDestroy() { if (I == this) I = null; }

    private void Subscribe()
    {
        if (!subscribed && MonthTicker.I != null)
        {
            MonthTicker.I.OnMonthChanged += HandleMonthChanged;
            MonthTicker.I.OnMonthEnding += HandleMonthEnding;
            subscribed = true;
        }
        if (!pathSubscribed && PathSystem.I != null)
        {
            PathSystem.I.OnRepeatYear += HandleRepeatYear;
            pathSubscribed = true;
        }
    }

    // ─── 毎月 ─────────────────────────────────
    private void HandleMonthChanged(int age, int month)
    {
        if (GameState.I == null || GameState.I.IsGameOver || Config == null) return;
        int sy = GameDate.SchoolYear(Today);
        if (month == config.reservationMonth && CanReserve(sy)) RequestReservation(sy);
        if (month == config.screeningMonth && state.reservedSchoolYear == sy && !state.screened) Screen();
        OnMonthStartInSchool(month, sy);
    }

    private void HandleMonthEnding(int age, int month)
    {
        if (GameState.I == null || GameState.I.IsGameOver || Config == null) return;
        int sy = GameDate.SchoolYear(Today);
        if (month == config.reservationEndMonth && state.reservedSchoolYear == sy && !state.closed) CloseReservation(sy);
        OnMonthEndInSchool(month, sy);
    }

    // ─── 予約採用 ─────────────────────────────────

    /// <summary>この学年度に予約の画面を出せるか。高3（進路が就職に決まっていない）か、浪人中（申し込める年数の内）。</summary>
    public bool CanReserve(int sy)
    {
        if (state.reservedSchoolYear == sy || !string.IsNullOrEmpty(state.pendingDialog)) return false;
        var ps = PathSystem.I;
        if (ps == null || ps.IsEnrolled) return false;
        if (sy == HighSchool3SchoolYear)
        {
            var t = ps.TargetPath;
            return t == null || t.IsSchool;
        }
        int ronin = ps.State.roninCount;
        return ps.IsRonin && sy == HighSchool3SchoolYear + ronin && Config != null && ronin <= config.reservationYearsAfterGraduation;
    }

    /// <summary>予約の画面を出す（画面0から）。</summary>
    public void RequestReservation(int sy)
    {
        state.pendingDialog = "reserve";
        state.reservedSchoolYear = sy;
        state.screened = state.closed = state.reservationUnused = false;
        state.entries.Clear();
        state.school = -1;
        Changed();
        ScholarshipDialogs.ShowIntro(this);
    }

    /// <summary>予約の画面で決めた中身を申し込みとして残す。どれも選ばなければ「使わない」。</summary>
    public void ConfirmReservation(ReservationDraft d)
    {
        state.pendingDialog = "";
        state.entries.Clear();
        if (d != null && d.Any)
        {
            if (d.kyufu) Apply(ScholarshipKind.Kyufu, 0, false);
            if (d.daiisshu > 0 || d.daiisshuMax) Apply(ScholarshipKind.Daiisshu, d.daiisshu, d.daiisshuMax);
            if (d.dainishu > 0) Apply(ScholarshipKind.Dainishu, d.dainishu, false);
            if (d.zogaku > 0 && d.AnyLoan) Apply(ScholarshipKind.NyugakuZogaku, d.zogaku, false);
            SchoolNotice.Toast("奨学金の予約に申し込みました（結果は9月）");
        }
        else
        {
            state.screened = true;   // 選考するものが無い
            SchoolNotice.Toast("奨学金は使わないことにしました");
        }
        Changed();
    }

    private void Apply(ScholarshipKind kind, int monthly, bool max)
    {
        var e = state.Get(kind, true);
        e.applied = true;
        e.requestedMonthly = monthly;
        e.requestedMax = max;
        e.requestedBelowMax = false;
        e.screened = e.candidate = e.active = false;
        e.rejectReason = "";
        e.tier = -1;
        e.baseMonthly = e.currentMonthly = 0;
    }

    // ─── 選考 ─────────────────────────────────

    /// <summary>前の年の所得から出す算定基準額（TaxManager が無ければ -1）。</summary>
    public int KijunGakuNow()
    {
        GameDate.FromAgeDays(Today, out int year, out _, out _);
        return ScholarshipIncome.KijunGaku(year - 1, Config);
    }

    /// <summary>今の評定平均（高校のテストが無ければ 0）。</summary>
    public float HyoteiNow()
    {
        var t = TermTestSystem.I;
        return t != null && t.Record != null ? t.Record.HyoteiAverage : 0f;
    }

    /// <summary>申し込んだ制度ごとに選考して、結果の画面を出す（scholarship.md 4章）。</summary>
    public void Screen()
    {
        if (Config == null) return;
        if (!state.AnyApplied) { state.screened = true; Changed(); return; }

        int kijun = KijunGakuNow();
        if (kijun < 0)
        {
            Debug.LogError("[奨学金] TaxManager が無いので収入を判定できません。選考を見送りました。");
            return;
        }
        float hyotei = HyoteiNow();
        var newly = new List<ScholarshipKind>();

        foreach (var e in state.entries)
        {
            if (e == null || !e.applied || e.screened || e.Kind == ScholarshipKind.NyugakuZogaku) continue;
            var r = ScholarshipRules.Screen(e.Kind, kijun, hyotei, config);
            SetResult(e, r);
            newly.Add(e.Kind);
        }

        // 第一種＋第二種：それぞれは通っても、併用の基準を超えていたら どちらか1つ
        var e1 = state.Get(ScholarshipKind.Daiisshu, false);
        var e2 = state.Get(ScholarshipKind.Dainishu, false);
        bool needChoice = false;
        if (e1 != null && e2 != null && e1.candidate && e2.candidate)
        {
            var h = ScholarshipRules.ScreenHeiyo(kijun, hyotei, config);
            needChoice = !h.passed;
        }
        // 第一種の最高月額は、併用の基準を満たす家だけ。超えていたら1つ下の額にする
        if (e1 != null && e1.candidate && e1.requestedMax && newly.Contains(ScholarshipKind.Daiisshu) && !ScholarshipRules.CanChooseDaiisshuMax(kijun, config))
        {
            e1.requestedMax = false;
            e1.requestedBelowMax = true;   // 入学した学校で「最高月額の1つ下」にする（S4：SnapDaiisshu・canChooseMax=false）
        }

        var z = state.Get(ScholarshipKind.NyugakuZogaku, false);
        if (z != null && z.applied && !z.screened) newly.Add(ScholarshipKind.NyugakuZogaku);
        ScreenZogaku();
        state.screened = true;
        lastScreened = newly;

        if (needChoice)
        {
            state.pendingDialog = "heiyo";
            Changed();
            ScholarshipDialogs.ShowHeiyoChoice(this);
            return;
        }
        Changed();
        ScholarshipDialogs.ShowResult(this);
    }

    /// <summary>入学時特別増額：第一種か第二種が採用候補で、第二種と同じ条件を満たすとき。</summary>
    private void ScreenZogaku()
    {
        var z = state.Get(ScholarshipKind.NyugakuZogaku, false);
        if (z == null || !z.applied || z.screened) return;
        var e1 = state.Get(ScholarshipKind.Daiisshu, false);
        var e2 = state.Get(ScholarshipKind.Dainishu, false);
        bool loan = (e1 != null && e1.candidate) || (e2 != null && e2.candidate);
        if (!loan)
        {
            z.candidate = false;
            z.screened = true;
            z.rejectReason = "第一種か第二種に通らないと借りられません";
            return;
        }
        SetResult(z, ScholarshipRules.Screen(ScholarshipKind.NyugakuZogaku, KijunGakuNow(), HyoteiNow(), config));
    }

    private static void SetResult(ScholarshipEntry e, ScreeningResult r)
    {
        e.screened = true;
        e.candidate = r.passed;
        e.tier = r.tier;
        e.rejectReason = r.passed ? "" : (r.reason ?? "");
    }

    /// <summary>併用の基準を超えたときに、第一種（true）か第二種（false）を選ぶ。選ばなかったほうは不採用にする。</summary>
    public void ChooseHeiyo(bool daiisshu)
    {
        state.pendingDialog = "";
        var drop = state.Get(daiisshu ? ScholarshipKind.Dainishu : ScholarshipKind.Daiisshu, false);
        if (drop != null)
        {
            drop.candidate = false;
            drop.active = false;
            drop.rejectReason = ScholarshipRules.ReasonHeiyo.Split('。')[0] + "。" + (daiisshu ? "第一種を選んだ" : "第二種を選んだ");
        }
        Changed();
        ScholarshipDialogs.ShowResult(this);
    }

    // ─── 締め（3月の終わり）─────────────────────────────────

    /// <summary>入学が決まっていれば学校の組を覚える（S4 が使う）。決まっていなければ「使わずに終わった」。</summary>
    public void CloseReservation(int sy)
    {
        state.closed = true;
        var ps = PathSystem.I;
        bool admitted = ps != null && ps.IsEnrolled && ps.State.enrolledSchoolYear == sy + 1 && ps.CurrentPath != null;
        if (admitted)
        {
            var school = ScholarshipRules.SchoolOf(ps.CurrentPath.kind, ps.CurrentPath.ownership);
            state.school = school.HasValue ? (int)school.Value : -1;
            Changed();
            return;
        }

        bool ronin = ps != null && ps.IsRonin;
        state.reservationUnused = state.AnyApplied;
        Changed();
        if (!state.AnyApplied) return;
        // 浪人なら来年の5月（学年度 sy+1）にもう一度申し込めるか
        bool again = ronin && Config != null && ps.State.roninCount <= config.reservationYearsAfterGraduation;
        ScholarshipDialogs.ShowUnused(this, ronin, again);
    }

    // ─── セーブ ─────────────────────────────────
    public string Capture() => JsonUtility.ToJson(state);

    public void Restore(string json)
    {
        state = string.IsNullOrEmpty(json) ? new ScholarshipState() : (JsonUtility.FromJson<ScholarshipState>(json) ?? new ScholarshipState());
        Changed();
        // 選んでもらう途中でセーブしていたら、ロードが全部終わった次のフレームで出し直す（PathSystem と同じ）
        if (!string.IsNullOrEmpty(state.pendingDialog) && isActiveAndEnabled) StartCoroutine(ReshowNextFrame());
    }

    private IEnumerator ReshowNextFrame()
    {
        yield return null;
        if (state.pendingDialog == "reserve") ScholarshipDialogs.ShowIntro(this);   // 途中の選択は保存しないので最初から
        else if (state.pendingDialog == "inschool") ScholarshipDialogs.ShowIntro(this, InSchoolDraft());
        else if (state.pendingDialog == "heiyo") ScholarshipDialogs.ShowHeiyoChoice(this);
    }

    private void Changed() => OnStateChanged?.Invoke();

    // ─── 確認用 ─────────────────────────────────
    [ContextMenu("Debug/今すぐ予約の案内")]
    public void DebugReserve()
    {
        state.pendingDialog = "";
        RequestReservation(GameDate.SchoolYear(Today));
    }

    [ContextMenu("Debug/今すぐ選考")]
    public void DebugScreen()
    {
        state.screened = false;
        foreach (var e in state.entries) if (e != null) { e.screened = false; e.candidate = false; e.rejectReason = ""; e.tier = -1; }
        Screen();
    }

    [ContextMenu("Debug/今すぐ予約を締める")]
    public void DebugClose()
    {
        state.closed = false;
        CloseReservation(state.reservedSchoolYear >= 0 ? state.reservedSchoolYear : GameDate.SchoolYear(Today));
    }

    [ContextMenu("Debug/状態をリセット")]
    public void DebugReset()
    {
        state = new ScholarshipState();
        Changed();
    }
}
