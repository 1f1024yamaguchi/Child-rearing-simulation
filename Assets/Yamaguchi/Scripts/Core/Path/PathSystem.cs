using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 進路（ending.md 2章〜4章）。高校受験・進路決定・推薦・一般入試・不合格の選び直し・留年・ゴール（巣立ちの日）の更新。
/// セーブキー "path"。本編シーンでは SchoolBootstrap が自動で作る。進路のアセットは Resources/Paths から読む。
///
/// 判断・お知らせの画面は専用パネル（PathPanelUI。PathDialogs が作る）。選ばれたら、カードに付けた処理が Decide / Retry を呼ぶ。
/// 時間はパネルが止める。
/// 合否の乱数はセーブに入れない（ロードで引き直せてよい。ending.md 0章）。
/// </summary>
public class PathSystem : MonoBehaviour, ISaveParticipant
{
    public const string PathsResourcePath = "Paths";
    public static PathSystem I { get; private set; }

    [Header("子ストレス（たたき台）")]
    [Tooltip("希望と違う進路を選んだとき（3.1）")]
    [SerializeField] private int wishMismatchStress = 30;
    [Tooltip("公立高校に落ちたとき（2.5）")]
    [SerializeField] private int highSchoolFailStress = 10;
    [Tooltip("浪人を選んだとき（3.5）")]
    [SerializeField] private int roninStress = 5;
    [Tooltip("留年したとき（4章）")]
    [SerializeField] private int repeatStress = 10;

    [Header("時期（月）")]
    [SerializeField] private int decideMonth = 7;      // 高3の7月：進路を決める
    [SerializeField] private int recommendMonth = 11;  // 高3の11月：推薦の合否
    [SerializeField] private int examMonth = 2;        // 2月：高校受験（中3）・一般入試（高3・浪人中）

    private ChildPath state = new ChildPath();
    private readonly List<PathDefinition> paths = new List<PathDefinition>();
    private bool loaded, subscribed, testSubscribed;

    public event Action OnPathDecisionNeeded;
    public event Action<PathDefinition> OnPathChanged;
    public event Action<ExamRecord> OnExamResult;
    public event Action OnRetryChoiceNeeded;
    public event Action OnRepeatYear;

    public ChildPath State => state;
    public bool IsEnrolled => state.enrolled;

    /// <summary>浪人中か：浪人したことがあり、まだ入学しておらず、進路が大学・専門のまま（就職に切り替えていない）。</summary>
    public bool IsRonin
    {
        get
        {
            if (state.enrolled || state.roninCount <= 0) return false;
            var t = TargetPath;
            return t != null && (t.kind == PathKind.大学 || t.kind == PathKind.専門学校);
        }
    }

    /// <summary>勉強の伸びの倍率。予備校の倍率は通い事のアセット（Resources/Lessons/Lesson_Yobikou）に移した（ADR 0057）。</summary>
    public float StudyMultiplier => LessonSystem.StudyMultiplier;
    public PathDefinition CurrentPath => Find(state.currentPathId);
    public PathDefinition TargetPath => Find(state.targetPathId);
    /// <summary>巣立ちのときの職業判定に使う進路。決めていなければ就職。</summary>
    public PathDefinition CareerPath => CurrentPath ?? Find(PathKind.就職);
    public IReadOnlyList<PathDefinition> AllPaths { get { Load(); return paths; } }

    public string SaveKey => "path";
    public int RestoreOrder => 60;

    // ─── ライフサイクル ─────────────────────────────────
    private void Awake()
    {
        if (I != null && I != this) { Destroy(this); return; }
        I = this;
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
        if (subscribed && MonthTicker.I != null) MonthTicker.I.OnMonthChanged -= HandleMonthChanged;
        if (testSubscribed && TermTestSystem.I != null) TermTestSystem.I.OnTermTest -= HandleTermTest;
        subscribed = testSubscribed = false;
    }

    private void OnDestroy() { if (I == this) I = null; }

    private void Subscribe()
    {
        if (!subscribed && MonthTicker.I != null) { MonthTicker.I.OnMonthChanged += HandleMonthChanged; subscribed = true; }
        if (!testSubscribed && TermTestSystem.I != null) { TermTestSystem.I.OnTermTest += HandleTermTest; testSubscribed = true; }
    }

    private void Load()
    {
        if (loaded) return;
        loaded = true;
        paths.Clear();
        paths.AddRange(Resources.LoadAll<PathDefinition>(PathsResourcePath));
        paths.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : string.CompareOrdinal(a.name, b.name));
        if (paths.Count == 0) Debug.LogWarning($"[PathSystem] 進路のアセットが Resources/{PathsResourcePath} にありません。");
    }

    public PathDefinition Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        Load();
        return paths.Find(p => p != null && p.id == id);
    }

    /// <summary>同じ種類の進路を全部（合格ラインの高い順）。大学は国公立と私立の2つある。</summary>
    public List<PathDefinition> FindAll(PathKind kind)
    {
        Load();
        var list = paths.FindAll(p => p != null && p.kind == kind);
        list.Sort((a, b) => b.passLine.CompareTo(a.passLine));
        return list;
    }

    /// <summary>
    /// 成績に合う大学を1つ。国公立の合格ライン以上なら国公立、届かなければ私立（school-ownership.md 2.1）。
    /// 大学のアセットが1つしか無ければそれを返す。
    /// </summary>
    public PathDefinition UniversityFor(ChildStatus child)
    {
        var all = FindAll(PathKind.大学);
        if (all.Count == 0) return null;
        if (all.Count == 1) return all[0];
        if (child != null)
        {
            var pub = all.Find(p => p.ownership == SchoolOwnership.公立 && child.Grade >= p.passLine);
            if (pub != null) return pub;
        }
        return all.Find(p => p.ownership == SchoolOwnership.私立) ?? all[all.Count - 1];
    }

    /// <summary>合格済み・在学中の進路の国公立／私立。在学していなければ null。</summary>
    public SchoolOwnership? EnrolledOwnership => state.enrolled && CurrentPath != null ? CurrentPath.ownership : (SchoolOwnership?)null;

    public PathDefinition Find(PathKind kind)
    {
        Load();
        return paths.Find(p => p != null && p.kind == kind);
    }

    private static ChildStatus Child => Household.I != null ? Household.I.Child : null;
    private static AcademicRecord Academic => TermTestSystem.I != null ? TermTestSystem.I.Record : null;
    private static int Today => GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;

    // ─── 毎月 ─────────────────────────────────
    private void HandleMonthChanged(int age, int month)
    {
        if (GameState.I == null || GameState.I.IsGameOver) return;
        int sy = GameDate.SchoolYear(Today);

        if (sy == 14 && month == examMonth && !state.highSchoolExamDone) HighSchoolExam();
        // 高3の7月から、決めるまで毎月出し直す（パネルは選ぶまで閉じられないので、ふつうは7月の1回で決まる。古いセーブなどで取りこぼしたときの保険）。
        // 2月になっても決まっていなければ、子どもが自分の希望で決める（就職を望んでいれば就職）。
        if (sy == 17 && TargetPath == null && !state.enrolled && state.pendingDialog != "decide")
        {
            if (month == examMonth) AutoDecideByChild();
            else if (InDecideWindow(month)) RequestDecision();
        }
        // 浪人中は、その年の7月にもう一度進路の画面を出す（国公立⇔私立・専門・就職に変えられる。決めないと今の志望のまま受ける）
        if (IsRonin && sy == 17 + state.roninCount && month == decideMonth && string.IsNullOrEmpty(state.pendingDialog)) RequestDecision();
        if (sy == 17 && month == recommendMonth && TargetPath != null && TargetPath.kind == PathKind.推薦 && !state.recommendationDone) Recommendation();
        if (month == examMonth && !state.enrolled && sy == 17 + state.roninCount)
        {
            var t = TargetPath;
            if (t != null && (t.kind == PathKind.大学 || t.kind == PathKind.専門学校)) GeneralExam(t, sy);
        }
    }

    // ─── 子カードの1行（志望／進路／在学）─────────────────────────────────
    /// <summary>
    /// 子カードに出す進路の1行。高校生になってから出す。
    /// 決める前は「志望：大学 B判定」（子どもの希望と模試の判定）、決めたあとは「進路：大学 B判定」、在学中は「在学：大学 2年」。
    /// </summary>
    public bool TryGetCardLine(out string label, out string value)
    {
        label = value = "";
        var child = Child;
        if (child == null) return false;
        int sy = GameDate.SchoolYear(Today);

        if (state.enrolled)
        {
            var cur = CurrentPath;
            if (cur == null) return false;
            label = "在学"; value = $"{cur.DisplayNameOrName} {state.yearInSchool}年";
            return true;
        }
        var target = TargetPath;
        if (target != null)
        {
            label = "進路";
            value = target.DisplayNameOrName + CardRank(child, target) + (state.roninCount > 0 ? $"（浪人{state.roninCount}年目）" : "");
            return true;
        }
        if (sy < 15) return false;   // 高校生になってから
        var wish = Wish();
        if (wish == null) return false;
        label = "志望"; value = wish.DisplayNameOrName + CardRank(child, wish);
        return true;
    }

    private static string CardRank(ChildStatus child, PathDefinition p)
        => p.kind == PathKind.就職 ? "" : " " + AdmissionCalc.MockRank(AdmissionCalc.PassRate(child.Grade, p)) + "判定";

    /// <summary>高3の7月〜1月（2月は子どもが決める）。</summary>
    private bool InDecideWindow(int month) => month >= decideMonth || month == 1;

    /// <summary>推薦に出願できる時期か（高3の11月に結果が出るので、決めるのが11月より前でなければ間に合わない）。</summary>
    public bool RecommendationOpen
    {
        get
        {
            int sy = GameDate.SchoolYear(Today);
            if (sy < 17) return true;
            if (sy > 17) return false;
            GameDate.FromAgeDays(Today, out _, out int month, out _);
            return month >= 4 && month < recommendMonth;
        }
    }

    /// <summary>期限（2月）までに親が決めなかったとき、子どもが自分の希望で決める。希望どおりなので、希望違いのストレスは無い。</summary>
    private void AutoDecideByChild()
    {
        var p = Wish();
        if (p == null) p = Find(PathKind.就職);
        if (p == null) return;
        Decide(p);
        PathDialogs.Notice(p, "", "path_auto_decided");
    }

    // ─── 子どもの希望 ─────────────────────────────────
    /// <summary>
    /// 子どもの希望の進路。夢があれば、夢の職業が候補に入っている進路（推薦→大学→専門→就職の順。推薦は出願できるときだけ）。
    /// 夢が無ければ：推薦に出願できる → 推薦／成績が大学のライン以上 → 大学／趣味がある → 専門／それ以外 → 就職（たたき台）。
    /// </summary>
    public PathDefinition Wish()
    {
        Load();
        var child = Child;
        var order = new[] { PathKind.推薦, PathKind.大学, PathKind.専門学校, PathKind.就職 };
        var dream = DreamSystem.I != null ? DreamSystem.I.Dream : null;
        if (dream != null)
        {
            foreach (var k in order)
            {
                // 大学は国公立と私立の2つ。夢の職業を候補に持つ大学のうち、成績に合うほう（UniversityFor）を先に見る
                var candidates = FindAll(k);
                if (k == PathKind.大学)
                {
                    var fit = UniversityFor(child);
                    if (fit != null && candidates.Remove(fit)) candidates.Insert(0, fit);
                }
                foreach (var p in candidates)
                {
                    if (p == null || p.careers == null || !p.careers.Contains(dream)) continue;
                    if (k == PathKind.推薦 && (!RecommendationOpen || !AdmissionCalc.CanApplyRecommendation(child, Academic, p, out _))) continue;
                    return p;
                }
            }
        }
        var rec = Find(PathKind.推薦);
        if (rec != null && RecommendationOpen && AdmissionCalc.CanApplyRecommendation(child, Academic, rec, out _)) return rec;
        // 成績がいちばん入りやすい大学（私立）のライン以上なら大学。国公立に届くなら国公立
        var easiest = FindAll(PathKind.大学);
        var univ = easiest.Count > 0 ? easiest[easiest.Count - 1] : null;
        if (univ != null && child != null && child.Grade >= univ.passLine) return UniversityFor(child);
        if (child != null && child.Hobby != HobbyKind.なし && Find(PathKind.専門学校) != null) return Find(PathKind.専門学校);
        return Find(PathKind.就職);
    }

    // ─── 進路を決める（高3の7月）─────────────────────────────────
    public void RequestDecision()
    {
        state.pendingDialog = "decide";
        OnPathDecisionNeeded?.Invoke();
        PathDialogs.ShowDecision(this);
    }

    /// <summary>進路を決める。希望と違えば子ストレス＋。就職ならその場で巣立ちの日が決まる。</summary>
    public void Decide(PathDefinition p)
    {
        if (p == null) return;
        var wish = Wish();
        state.wishPathId = wish != null ? wish.id : "";
        state.targetPathId = p.id;
        state.pendingDialog = "";
        state.decidedByParent = wish != null && wish != p;
        if (state.decidedByParent && Child != null) Child.AddStress(wishMismatchStress);

        if (p.kind == PathKind.就職)
        {
            state.currentPathId = p.id;
            GameState.I?.SetGoal(GameDate.SchoolYearStart(GameDate.SchoolYear(Today) + 1), "巣立ち");
        }
        SchoolNotice.Toast($"進路を「{p.DisplayNameOrName}」に決めました" + (state.decidedByParent ? "（本人の希望とは違う）" : ""));
        OnPathChanged?.Invoke(p);
    }

    // ─── 高校受験（中3の2月）─────────────────────────────────
    public void HighSchoolExam()
    {
        state.highSchoolExamDone = true;
        var p = Find(PathKind.公立高校);
        var child = Child;
        if (p == null || child == null) return;
        float rate = AdmissionCalc.PassRate(child.Grade, p);
        bool passed = RollPass(ExamKind.高校受験, p, rate);
        var rec = AddExam(ExamKind.高校受験, p, rate, passed, true);
        // 高校は私立ベースで学費は同じ（school-ownership.md 1章）。落ちたときは子どものストレスだけ。isPrivateHighSchool は使わない
        if (!passed) child.AddStress(highSchoolFailStress);
        PathDialogs.Notice(p, "", passed ? "path_hs_pass" : "path_hs_fail");
        OnExamResult?.Invoke(rec);
    }

    // ─── 推薦（高3の11月）─────────────────────────────────
    public void Recommendation()
    {
        state.recommendationDone = true;
        var p = TargetPath;
        var child = Child;
        var univ = UniversityFor(child);   // 出願できない・落ちたときの行き先（成績に合う大学）
        if (p == null || child == null) return;
        if (!AdmissionCalc.CanApplyRecommendation(child, Academic, p, out string reason))
        {
            if (univ != null) state.targetPathId = univ.id;
            PathDialogs.Notice(p, reason, "path_rec_cannot");
            return;
        }
        int sy = GameDate.SchoolYear(Today);
        float rate = AdmissionCalc.PassRate(child.Grade, p);
        bool passed = RollPass(ExamKind.推薦, p, rate);
        var rec = AddExam(ExamKind.推薦, p, rate, passed, state.wishPathId == p.id);
        if (passed)
        {
            Admit(p, sy + 1);
            PathDialogs.Notice(p, "", "path_rec_pass");
        }
        else
        {
            if (univ != null) state.targetPathId = univ.id;
            PathDialogs.Notice(p, "", "path_rec_fail");
        }
        OnExamResult?.Invoke(rec);
    }

    // ─── 一般入試（高3・浪人中の2月）─────────────────────────────────
    public void GeneralExam(PathDefinition p, int sy)
    {
        var child = Child;
        if (p == null || child == null) return;
        float rate = AdmissionCalc.PassRate(child.Grade, p);
        bool passed = RollPass(ExamKind.一般, p, rate);
        var rec = AddExam(ExamKind.一般, p, rate, passed, state.wishPathId == p.id);
        if (passed)
        {
            Admit(p, sy + 1);
            PathDialogs.Notice(p, "", "path_pass_" + p.id, p.kind == PathKind.専門学校 ? "path_pass_senmon" : "path_pass_univ");
        }
        else RequestRetry(p);
        OnExamResult?.Invoke(rec);
    }

    /// <summary>浪人が決まったら、予備校に通うか自宅で勉強するかを選んでもらう（浪人するたびに選び直す）。</summary>
    public void RequestYobikou()
    {
        state.pendingDialog = "yobikou";
        PathDialogs.ShowYobikou(this);
    }

    /// <summary>
    /// 予備校に通う／自宅で勉強する。予備校は通い事（LessonSystem・Lesson_Yobikou）として通う：入学金はここで、授業料は4月・10月に引く。
    /// 浪人が終わる（合格・就職）と、通い事の「通い続けられる条件（浪人中）」を満たさなくなり自動でやめる（ADR 0057）。
    /// </summary>
    public void ChooseYobikou(bool attend)
    {
        state.pendingDialog = "";
        state.yobikou = attend;
        var ls = LessonSystem.I;
        var lesson = ls != null ? ls.YobikouLesson : null;
        if (lesson == null) Debug.LogWarning("[PathSystem] 予備校の通い事（Resources/Lessons、kind 予備校）がありません。予備校代・勉強の伸びがかかりません。");
        else if (attend) ls.Join(lesson, force: true);
        else ls.Leave(lesson);
        SchoolNotice.Toast(attend ? "予備校に通って、来年の入試を目指す" : "自宅で勉強して、来年の入試を目指す");
    }

    private void RequestRetry(PathDefinition failed)
    {
        state.pendingDialog = "retry";
        OnRetryChoiceNeeded?.Invoke();
        PathDialogs.ShowRetry(this, failed);
    }

    /// <summary>一般入試に落ちたあとの選び直し（3.5）。</summary>
    public void Retry(RetryChoice choice)
    {
        state.pendingDialog = "";
        int sy = GameDate.SchoolYear(Today);
        var wish = Find(state.wishPathId);
        bool wishedUniv = wish != null && (wish.kind == PathKind.大学 || wish.kind == PathKind.推薦);
        var child = Child;

        switch (choice)
        {
            case RetryChoice.浪人:
                state.roninCount++;
                if (child != null) child.AddStress(roninStress);
                GameState.I?.SetGoal(GameDate.SchoolYearStart(18 + state.roninCount), "巣立ち");
                SchoolNotice.Toast($"浪人して、来年もう一度受ける（浪人{state.roninCount}年目）");
                RequestYobikou();
                break;

            case RetryChoice.就職:
                if (wishedUniv && child != null) child.AddStress(wishMismatchStress);
                var job = Find(PathKind.就職);
                if (job != null) { state.currentPathId = job.id; state.targetPathId = job.id; }
                GameState.I?.SetGoal(GameDate.SchoolYearStart(sy + 1), "巣立ち");
                SchoolNotice.Toast("就職することにした");
                OnPathChanged?.Invoke(job);
                break;

            case RetryChoice.専門:
                var senmon = Find(PathKind.専門学校);
                if (senmon == null || child == null) return;
                if (wishedUniv) child.AddStress(wishMismatchStress);
                state.targetPathId = senmon.id;
                float rate = AdmissionCalc.PassRate(child.Grade, senmon);
                bool passed = RollPass(ExamKind.一般, senmon, rate);
                var rec = AddExam(ExamKind.一般, senmon, rate, passed, state.wishPathId == senmon.id);
                if (passed)
                {
                    Admit(senmon, sy + 1);
                    PathDialogs.Notice(senmon, "", "path_pass_" + senmon.id, "path_pass_senmon");
                }
                else RequestRetry(senmon);
                OnExamResult?.Invoke(rec);
                break;
        }
    }

    // ─── 合格・在学・留年 ─────────────────────────────────
    private void Admit(PathDefinition p, int startSchoolYear)
    {
        state.currentPathId = p.id;
        state.targetPathId = p.id;
        state.enrolled = true;
        state.yobikou = false;
        state.enrolledSchoolYear = startSchoolYear;
        state.yearInSchool = 1;
        UpdateGoalForEnrolled();
        OnPathChanged?.Invoke(p);
    }

    /// <summary>巣立ちの日 = 入学年度 + 在学年数 + 留年 の年の4月1日。</summary>
    private void UpdateGoalForEnrolled()
    {
        var p = CurrentPath;
        if (p == null || !state.enrolled) return;
        GameState.I?.SetGoal(GameDate.SchoolYearStart(state.enrolledSchoolYear + p.years + state.repeatCount), "巣立ち");
    }

    /// <summary>在学中の3月のテストのあと、その学年の平均で留年を判定する（4章）。</summary>
    private void HandleTermTest(TermTestRecord r)
    {
        if (r == null || r.stage != SchoolStage.高校卒業後 || r.month != 3 || !state.enrolled) return;
        // 浪人中の2月に合格すると、入学前（浪人の年）の3月のテストもここに来る。入学した年度より前は判定しない
        if (r.schoolYear < state.enrolledSchoolYear) return;
        YearEndCheck(r.schoolYear);
    }

    public void YearEndCheck(int schoolYear)
    {
        var p = CurrentPath;
        if (p == null || Academic == null) return;
        float avg = Academic.AverageOfYear(schoolYear);
        if (avg >= 0 && avg < p.inSchoolPassLine)
        {
            state.repeatCount++;
            Child?.AddStress(repeatStress);
            UpdateGoalForEnrolled();
            SchoolNotice.Toast($"{p.DisplayNameOrName}{state.yearInSchool}年の成績が足りず、留年した（巣立ちが1年のびた）");
            OnRepeatYear?.Invoke();
        }
        else state.yearInSchool++;
    }

    /// <summary>デバッグ用：合否を外から決める差し込み口（DebugPathScenario が入れる）。null を返すといつもどおり乱数で決める。本番では誰も入れない。</summary>
    public static Func<ExamKind, PathDefinition, bool?> DebugExamOverride;

    /// <summary>合否を決める（合格率 rate の乱数）。受験は全部ここを通る。</summary>
    private static bool RollPass(ExamKind kind, PathDefinition p, float rate)
    {
        var forced = DebugExamOverride?.Invoke(kind, p);
        if (forced.HasValue)
        {
            Debug.Log($"[PathSystem] デバッグ：{kind} {p?.DisplayNameOrName} の合否を「{(forced.Value ? "合格" : "不合格")}」に固定");
            return forced.Value;
        }
        return UnityEngine.Random.value < rate;
    }

    private ExamRecord AddExam(ExamKind kind, PathDefinition p, float rate, bool passed, bool wished)
    {
        var rec = new ExamRecord
        {
            kind = kind,
            schoolYear = GameDate.SchoolYear(Today),
            pathId = p.id,
            wasWished = wished,
            mockRank = AdmissionCalc.MockRank(rate),
            passed = passed,
        };
        state.exams.Add(rec);
        Debug.Log($"[PathSystem] {kind}：{p.DisplayNameOrName} 合格率{rate:P0}（{rec.mockRank}判定）→ {(passed ? "合格" : "不合格")}");
        return rec;
    }

    // ─── セーブ ─────────────────────────────────
    public string Capture() => JsonUtility.ToJson(state);

    public void Restore(string json)
    {
        state = string.IsNullOrEmpty(json) ? new ChildPath() : (JsonUtility.FromJson<ChildPath>(json) ?? new ChildPath());
        // 通い事（lesson）が無い古いセーブの「予備校に通う」を引き継ぐ。lesson があるセーブでは、あとの LessonSystem.Restore（65）が上書きする
        LessonSystem.I?.AdoptLegacyYobikou();
        // 選んでもらう途中でセーブしていたら、ロードが全部終わった次のフレームで出し直す
        // （EventManager の復元（110）が出番待ちを捨てるので、ここでは出さない）
        if (!string.IsNullOrEmpty(state.pendingDialog) && isActiveAndEnabled) StartCoroutine(ReshowNextFrame());
    }

    private IEnumerator ReshowNextFrame()
    {
        yield return null;
        if (state.pendingDialog == "decide") RequestDecision();
        else if (state.pendingDialog == "retry") RequestRetry(TargetPath);
        else if (state.pendingDialog == "yobikou") RequestYobikou();
    }

    // ─── 確認用 ─────────────────────────────────
    [ContextMenu("Debug/今の学年・進路をログに出す")]
    private void DebugLog()
    {
        float d = Today;
        var child = Child;
        var sb = new System.Text.StringBuilder($"[PathSystem] {GameDate.Format(d)}　{GameDate.Stage(d)} {GameDate.GradeInStage(d)}年（年度{GameDate.SchoolYear(d)}）　ゴール {GameDate.Format(GameState.I != null ? GameState.I.GoalAgeDays : 0)}「{GameState.I?.GoalLabel}」\n");
        sb.AppendLine($"  希望：{Wish()?.DisplayNameOrName}　決めた進路：{TargetPath?.DisplayNameOrName}　在学：{(state.enrolled ? CurrentPath?.DisplayNameOrName + " " + state.yearInSchool + "年" : "なし")}　浪人{state.roninCount}{(state.yobikou ? "（予備校）" : "")} 留年{state.repeatCount}");
        foreach (var p in AllPaths)
        {
            if (child == null) break;
            float rate = AdmissionCalc.PassRate(child.Grade, p);
            string extra = p.kind == PathKind.推薦 ? (AdmissionCalc.CanApplyRecommendation(child, Academic, p, out string why) ? " 出願できる" : " 出願できない：" + why) : "";
            sb.AppendLine($"  {p.DisplayNameOrName}（{p.ownership}）：ライン{p.passLine} 合格率{rate:P0}（{AdmissionCalc.MockRank(rate)}）{extra}");
        }
        foreach (var e in state.exams) sb.AppendLine($"  受験：年度{e.schoolYear} {e.kind} {Find(e.pathId)?.DisplayNameOrName} {e.mockRank} {(e.passed ? "合格" : "不合格")}");
        Debug.Log(sb.ToString());
    }

    [ContextMenu("Debug/進路を決める画面を出す")] private void DebugDecideDialog() => RequestDecision();
    [ContextMenu("Debug/就職に決める")] private void DebugJob() => Decide(Find(PathKind.就職));
    [ContextMenu("Debug/専門に決める")] private void DebugSenmon() => Decide(Find(PathKind.専門学校));
    [ContextMenu("Debug/私立大学に決める")] private void DebugUniv() => Decide(FindAll(PathKind.大学).Find(p => p.ownership == SchoolOwnership.私立) ?? Find(PathKind.大学));
    [ContextMenu("Debug/国公立大学に決める")] private void DebugUnivPublic() => Decide(FindAll(PathKind.大学).Find(p => p.ownership == SchoolOwnership.公立) ?? Find(PathKind.大学));
    [ContextMenu("Debug/推薦に決める")] private void DebugRec() => Decide(Find(PathKind.推薦));
    [ContextMenu("Debug/今すぐ高校受験")] private void DebugHs() => HighSchoolExam();
    [ContextMenu("Debug/今すぐ推薦の合否")] private void DebugRecExam() => Recommendation();
    [ContextMenu("Debug/今すぐ一般入試")] private void DebugExam() { var t = TargetPath; if (t != null) GeneralExam(t, GameDate.SchoolYear(Today)); }
    [ContextMenu("Debug/浪人")] private void DebugRonin() => Retry(RetryChoice.浪人);
    [ContextMenu("Debug/予備校の選択を出す")] private void DebugYobikou() => RequestYobikou();
    [ContextMenu("Debug/就職（不合格のあと）")] private void DebugRetryJob() => Retry(RetryChoice.就職);
    [ContextMenu("Debug/専門（不合格のあと）")] private void DebugRetrySenmon() => Retry(RetryChoice.専門);
    [ContextMenu("Debug/今すぐ学年末判定")] private void DebugYearEnd() => YearEndCheck(GameDate.SchoolYear(Today));
}
