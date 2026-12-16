using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// end シーンのリザルト画面の進行役（result-scene.md 4章）。計算はしない。EndingResult を受け取って表示するだけ。
/// 画面は end シーンに仮組みしてある ResultCanvas を名前で探してつなぐ（作り直さない。座標が消えるため）。
///
/// - ResultCarrier に結果があれば、それで中身を書き換える。無ければ（end シーンを単独で再生したとき）仮組みの見本のまま。
/// - 家族のこと（家計の一文・子育ての一文）と親の最終状態の表を表示し、振り返り欄は ReviewScreenUI.Show(r) に委譲する。
/// - 「将来の夢」「なった職業」を並べて出す。叶った／叶わなかったとは書かない（ending.md 5.3）。
/// - 上から順に出す。画面を押すと全部すぐ出す。
/// </summary>
public class ResultScreenUI : MonoBehaviour
{
    [Header("見出し（終わり方ごと）")]
    [Tooltip("使われていません。Resources/ResultTextTable を使う")]
    [SerializeField] private string headingGoal = "巣立ちの日";
    [Tooltip("使われていません。Resources/ResultTextTable を使う")]
    [SerializeField] private string headingRunaway = "家出";
    [Tooltip("使われていません。Resources/ResultTextTable を使う")]
    [SerializeField] private string headingBankrupt = "家計破綻";

    [Header("流し方")]
    [SerializeField] private float stepSeconds = 0.6f;
    [SerializeField] private string titleSceneName = "Start_scene";

    [Header("振り返り・家計簿（空ならシーン内から自動検索）")]
    [SerializeField] private ReviewScreenUI reviewScreen;
    [SerializeField] private LedgerPanelUI ledgerPanel;

    private const string ContentPath = "result_scroll/Viewport/Content";

    /// <summary>ReviewScreenUI がまだシーンに置かれていないときにだけ隠す仮組みの欄。</summary>
    private static readonly string[] ReviewFallbackHidden =
    {
        "review_divider", "sec_graph_child", "sec_graph_money", "sec_ledger", "sec_mother", "sec_father", "sec_lifelog",
        "sec_ledger/btn_open_ledger_2_row",
    };

    private Transform content;
    private readonly List<CanvasGroup> steps = new List<CanvasGroup>();
    private bool skipping;
    private Button moneyLedgerButton;
    private EndingResult currentResult;
    private static bool warnedMissingTextTable;

    private void OnDestroy()
    {
        if (moneyLedgerButton != null)
        {
            moneyLedgerButton.onClick.RemoveListener(OpenLedgerFromSummary);
        }
    }

    private void Start()
    {
        content = transform.Find(ContentPath);
        if (content == null)
        {
            Debug.LogWarning($"[ResultScreenUI] {ContentPath} が見つかりません。ResultCanvas に付けてください。");
            return;
        }
        BindTitleButton();

        if (!ResultCarrier.HasResult)
        {
            Debug.Log("[ResultScreenUI] 結果がありません（end シーンを単独で再生した）。仮組みの見本のまま表示します。");
            return;
        }

        Apply(ResultCarrier.Current);
        StartCoroutine(Reveal());
    }

    private void Update()
    {
        if (!skipping && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame) skipping = true;
    }

    // ─── 中身を入れる ─────────────────────────────────
    private void Apply(EndingResult r)
    {
        currentResult = r;

        var textTable = ResultTextTable.LoadFromResources();
        string heading, main, sub, cornerText;

        if (textTable != null)
        {
            switch (r.reason)
            {
                case GameEndReason.Runaway:
                    heading = ResultTextTable.Fill(textTable.headingRunaway, r);
                    main = ResultTextTable.Fill(textTable.runawayMain, r);
                    sub = ResultTextTable.Fill(textTable.runawaySub, r);
                    break;
                case GameEndReason.Bankrupt:
                    heading = ResultTextTable.Fill(textTable.headingBankrupt, r);
                    main = ResultTextTable.Fill(textTable.bankruptMain, r);
                    sub = ResultTextTable.Fill(textTable.bankruptSub, r);
                    break;
                default:
                    heading = ResultTextTable.Fill(textTable.headingGoal, r);
                    main = ResultTextTable.Fill(
                        string.IsNullOrEmpty(r.careerName) ? textTable.goalMainNoCareer : textTable.goalMainWithCareer,
                        r);
                    sub = ResultTextTable.Fill(textTable.goalSub, r);
                    break;
            }
            cornerText = ResultTextTable.Fill(
                r.reason == GameEndReason.GoalReached ? textTable.cornerGoal : textTable.cornerOther,
                r);
        }
        else
        {
            if (!warnedMissingTextTable)
            {
                warnedMissingTextTable = true;
                Debug.LogWarning("[ResultScreenUI] Resources/ResultTextTable が見つかりません。既定の文言で表示します。");
            }

            string age = r.GetAgeText();
            switch (r.reason)
            {
                case GameEndReason.Runaway:
                    heading = headingRunaway;
                    main = $"{r.childName} は {age}で、家を出ていきました";
                    sub = $"ストレスが限界のまま {r.causeDays}日 が過ぎました（最後のストレス {r.causeValue}）";
                    break;
                case GameEndReason.Bankrupt:
                    heading = headingBankrupt;
                    main = $"{age}のとき、家計が立ち行かなくなりました";
                    sub = $"赤字が {r.causeDays}か月 続きました（最後の不足額 {r.causeValue:N0}円）";
                    break;
                default:
                    heading = headingGoal;
                    main = string.IsNullOrEmpty(r.careerName) ? $"{r.childName} は 巣立っていきました" : $"{r.childName} は {r.careerName} になりました";
                    sub = $"{age}で巣立ちました";
                    break;
            }
            cornerText = r.reason == GameEndReason.GoalReached ? "巣立ちの日" : "終わった日";
        }

        SetText("hero/heading", heading);
        SetText("hero/mainLine", main);
        SetText("hero/subLine", sub);
        var corner = transform.Find("corner_top_right/text");
        if (corner != null) SetTMP(corner, cornerText);

        // 家族のこと（家計の一文・子育ての一文・親の最終状態の表）
        SetActive("sec_family", true);
        SetActive("sec_family/familyLine", !string.IsNullOrEmpty(r.familyLine));
        SetText("sec_family/familyLine", r.familyLine);
        SetActive("sec_family/parentingLine", !string.IsNullOrEmpty(r.parentingLine));
        SetText("sec_family/parentingLine", r.parentingLine);
        SetActive("sec_family/parent_table", true);
        SetParentRow("sec_family/parent_table/row_1", "母", r.mother);
        SetParentRow("sec_family/parent_table/row_2", "父", r.father);

        // お金
        SetRow("sec_money/row_childCost", Man(r.totalChildCost), r.totalChildCost != 0);
        SetRow("sec_money/row_support", Man(r.totalSupport), r.totalSupport != 0);
        SetRow("sec_money/row_income", Man(r.totalIncome), r.totalIncome != 0);
        SetRow("sec_money/row_deficit", $"{r.deficitMonths}か月", r.deficitMonths > 0);
        SetRow("sec_money/row_finalMoney", Man(r.finalMoney), true);

        ShowScholarship(r);

        bool canOpenLedger = Ledger.I.HasData || (r.ledgerYears != null && r.ledgerYears.Count > 0);
        SetActive("sec_money/btn_open_ledger_row", canOpenLedger);
        BindMoneyLedgerButton();

        // 子ども
        SetRow("sec_child/row_dream", string.IsNullOrEmpty(r.dreamName) ? "まだ決まっていなかった" : r.dreamName, true);
        SetRow("sec_child/row_career", r.careerName, !string.IsNullOrEmpty(r.careerName));
        SetRow("sec_child/row_grade", r.grade.ToString(), true);
        SetRow("sec_child/row_hobby", string.IsNullOrEmpty(r.hobby) ? "なし" : $"{r.hobby} Lv{r.hobbyLevel}", true);
        SetRow("sec_child/row_health", r.health.ToString(), true);
        SetRow("sec_child/row_stress", r.childStress.ToString(), true);
        SetRow("sec_child/row_traits", r.traits.Count == 0 ? "なし" : string.Join("／", r.traits), true);

        if (!string.IsNullOrEmpty(r.epilogue)) SetText("hero/subLine", sub + "\n" + r.epilogue);

        // 振り返り（成長グラフ・所持金・母父の20年・できごと）
        if (reviewScreen == null) reviewScreen = GetComponentInChildren<ReviewScreenUI>(true);
        if (reviewScreen != null)
        {
            reviewScreen.Show(r);
        }
        else
        {
            foreach (var path in ReviewFallbackHidden) SetActive(path, false);
        }
    }

    // ─── 奨学金（借りたお金・もらったお金・返す見込み）。scholarship.md 6章 ─────────────
    private const string LoanRowPrefix = "row_loan_";

    /// <summary>
    /// sec_money の下に奨学金の行を足す。行は row_support を複製して作る（end シーンの座標を触らない）。
    /// 借りた奨学金ももらった奨学金も無ければ何も出さない。
    /// </summary>
    private void ShowScholarship(EndingResult r)
    {
        var sec = content.Find("sec_money");
        var template = content.Find("sec_money/row_support");
        if (sec == null || template == null) return;

        // 作り直しのとき前の複製を消す
        for (int i = sec.childCount - 1; i >= 0; i--)
        {
            var c = sec.GetChild(i);
            if (c.name.StartsWith(LoanRowPrefix)) Destroy(c.gameObject);
        }

        bool hasLoan = r.totalScholarship > 0 && r.loans != null && r.loans.Count > 0;
        bool hasKyufu = r.totalKyufu > 0;
        if (!hasLoan && !hasKyufu) return;

        // ボタンの行より前に入れる
        var btnRow = sec.Find("btn_open_ledger_row");
        int insertAt = btnRow != null ? btnRow.GetSiblingIndex() : sec.childCount;
        int n = 0;

        void Add(string label, string value)
        {
            var row = Instantiate(template.gameObject, sec).transform;
            row.name = LoanRowPrefix + n++;
            row.gameObject.SetActive(true);
            row.SetSiblingIndex(insertAt++);
            var l = row.Find("label");
            if (l != null) SetTMP(l, label);
            var v = row.Find("value");
            if (v != null)
            {
                SetTMP(v, value);
                v.gameObject.SetActive(!string.IsNullOrEmpty(value));
            }
        }

        if (hasKyufu) Add("もらった奨学金（返さなくてよい）", Man(r.totalKyufu));
        if (hasLoan)
        {
            Add("借りた奨学金（返すお金）", Man(r.totalScholarship));
            foreach (var p in r.loans)
            {
                string kind = LoanKindName(p.Kind);
                Add($"{kind}　借りた{Man(p.borrowed)}", $"毎月 {p.monthly:N0}円 × {p.years}年");
                string interest = p.interest > 0
                    ? $"返す合計 {Man(p.totalRepay)}（うち利息 {Man(p.interest)}）"
                    : $"返す合計 {Man(p.totalRepay)}（利息なし）";
                Add("　　" + interest, "");
            }
            string name = string.IsNullOrEmpty(r.childName) ? "子ども" : r.childName;
            Add($"返し始めるのは卒業の{r.repaymentStartMonthsAfter}か月後。{name}が自分で返します", "");
        }
    }

    private static string LoanKindName(ScholarshipKind k)
    {
        switch (k)
        {
            case ScholarshipKind.Daiisshu: return "第一種";
            case ScholarshipKind.Dainishu: return "第二種";
            case ScholarshipKind.NyugakuZogaku: return "入学時増額";
            default: return k.ToString();
        }
    }

    private void BindMoneyLedgerButton()
    {
        var t = content.Find("sec_money/btn_open_ledger_row/btn_open_ledger");
        var btn = t != null ? t.GetComponent<Button>() : null;
        if (btn == null) return;
        moneyLedgerButton = btn;
        btn.onClick.RemoveListener(OpenLedgerFromSummary);
        btn.onClick.AddListener(OpenLedgerFromSummary);
    }

    private void OpenLedgerFromSummary()
    {
        var panel = ledgerPanel != null
            ? ledgerPanel
            : FindFirstObjectByType<LedgerPanelUI>(FindObjectsInactive.Include);
        if (panel == null)
        {
            Debug.LogWarning("[ResultScreenUI] LedgerPanelUI が見つかりません。LedgerPanel プレハブを ResultCanvas の一番下に配置してください。");
            return;
        }
        panel.OpenYearTabForReview(currentResult != null ? currentResult.ledgerYears : null);
    }

    private void SetParentRow(string path, string who, EndingResult.ParentResult p)
    {
        var row = content.Find(path);
        if (row == null) return;
        row.gameObject.SetActive(p != null && p.exists);
        if (p == null || !p.exists || row.childCount < 5) return;
        SetTMP(row.GetChild(0), who);
        SetTMP(row.GetChild(1), p.rank);
        SetTMP(row.GetChild(2), Man(p.salary));
        SetTMP(row.GetChild(3), p.stress.ToString());
        SetTMP(row.GetChild(4), p.workStyle);
    }

    // ─── 上から順に出す ─────────────────────────────────
    private IEnumerator Reveal()
    {
        steps.Clear();
        foreach (Transform child in content)
        {
            if (!child.gameObject.activeSelf) continue;
            var cg = child.GetComponent<CanvasGroup>();
            if (cg == null) cg = child.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            steps.Add(cg);
        }
        foreach (var cg in steps)
        {
            float t = 0f;
            while (t < 1f && !skipping)
            {
                t += Time.unscaledDeltaTime / Mathf.Max(0.05f, stepSeconds * 0.5f);
                cg.alpha = Mathf.Clamp01(t);
                yield return null;
            }
            cg.alpha = 1f;
            if (!skipping) yield return new WaitForSecondsRealtime(stepSeconds * 0.5f);
        }
    }

    // ─── タイトルへ ─────────────────────────────────
    private void BindTitleButton()
    {
        var t = content.Find("btn_title_row/btn_title");
        var btn = t != null ? t.GetComponent<Button>() : null;
        if (btn == null) return;
        btn.onClick.RemoveListener(GoTitle);
        btn.onClick.AddListener(GoTitle);
    }

    private void GoTitle()
    {
        // Ledger は static なので、消さないと［最初から］で前のプレイの家計簿が残る
        ResultCarrier.Clear();
        Ledger.I.Clear();
        SceneManager.LoadScene(titleSceneName);
    }

    // ─── 小物 ─────────────────────────────────
    /// <summary>「○○万円」。1万円未満は切り捨て。1億以上は「1億1,820万円」。マイナスは「−」。</summary>
    public static string Man(long yen)
    {
        bool neg = yen < 0;
        long man = System.Math.Abs(yen) / 10000;
        string s;
        if (man >= 10000)
        {
            long oku = man / 10000, rest = man % 10000;
            s = rest == 0 ? $"{oku}億円" : $"{oku}億{rest:N0}万円";
        }
        else s = $"{man:N0}万円";
        return neg ? "−" + s : s;
    }

    private void SetActive(string path, bool on)
    {
        var t = content.Find(path);
        if (t != null) t.gameObject.SetActive(on);
    }

    private void SetText(string path, string text)
    {
        var t = content.Find(path);
        if (t != null) SetTMP(t, text);
    }

    private void SetRow(string path, string value, bool show)
    {
        var row = content.Find(path);
        if (row == null) return;
        row.gameObject.SetActive(show);
        var v = row.Find("value");
        if (v != null) SetTMP(v, value);
    }

    private static void SetTMP(Transform t, string text)
    {
        var tmp = t.GetComponent<TMP_Text>();
        if (tmp != null) tmp.text = text;
    }
}
