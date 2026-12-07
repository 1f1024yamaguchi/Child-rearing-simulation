using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 振り返りの「お金」欄（所持金の移り変わりグラフ＋時期ごとの家計のまとめ＋家計簿を開くボタン）。
/// 所持金グラフは 0 の線を引き、マイナス区間を赤く描く。
/// タイトル画面（Ledger が空）から開いたときは EndingResult.ledgerYears を渡して家計簿を開く（review-records.md 3.5）。
/// </summary>
public class ReviewMoneySection
{
    private readonly struct StageRange
    {
        public readonly string label;
        public readonly int minAge;
        public readonly int maxAge;

        public StageRange(string label, int minAge, int maxAge)
        {
            this.label = label;
            this.minAge = minAge;
            this.maxAge = maxAge;
        }
    }

    private static readonly StageRange[] Stages =
    {
        new StageRange("0〜5歳", 0, 5),
        new StageRange("小学生", 6, 11),
        new StageRange("中学生", 12, 14),
        new StageRange("高校生", 15, 17),
        new StageRange("卒業後", 18, 999),
    };

    private readonly Transform graphRoot;
    private readonly Transform ledgerRoot;
    private readonly List<Button> boundButtons = new List<Button>();

    private LedgerPanelUI ledgerPanel;
    private List<LedgerYearSummary> currentLedgerYears;

    public ReviewMoneySection(Transform graphRoot, Transform ledgerRoot, Button extraLedgerButton = null)
    {
        this.graphRoot = graphRoot;
        this.ledgerRoot = ledgerRoot;

        if (extraLedgerButton != null)
        {
            RegisterButton(extraLedgerButton);
        }

        if (ledgerRoot != null)
        {
            var t = ledgerRoot.Find("btn_open_ledger_2_row/btn_open_ledger_2");
            var btn = t != null ? t.GetComponent<Button>() : null;
            if (btn != null) RegisterButton(btn);
        }
    }

    public void Show(
        EndingResult r,
        List<GraphSeriesConfig> seriesConfigs,
        int xMin,
        int xMax,
        LedgerPanelUI ledgerPanel)
    {
        this.ledgerPanel = ledgerPanel;
        currentLedgerYears = r != null ? r.ledgerYears : null;

        ShowMoneyGraph(r, seriesConfigs, xMin, xMax);
        ShowLedgerSummaryTable(r, xMax);
        UpdateLedgerButtons();
    }

    /// <summary>ボタンに付けたリスナーをすべて解除する。</summary>
    public void Detach()
    {
        for (int i = 0; i < boundButtons.Count; i++)
        {
            if (boundButtons[i] != null)
            {
                boundButtons[i].onClick.RemoveListener(HandleOpenLedgerClicked);
            }
        }
        boundButtons.Clear();
    }

    private void RegisterButton(Button btn)
    {
        if (btn == null || boundButtons.Contains(btn)) return;
        btn.onClick.RemoveListener(HandleOpenLedgerClicked);
        btn.onClick.AddListener(HandleOpenLedgerClicked);
        boundButtons.Add(btn);
    }

    private void ShowMoneyGraph(EndingResult r, List<GraphSeriesConfig> seriesConfigs, int xMin, int xMax)
    {
        if (graphRoot == null) return;
        graphRoot.gameObject.SetActive(true);

        Transform plot = graphRoot.Find("plot");
        Transform legend = graphRoot.Find("legend");

        ReviewGraphHelper.UpdateLegend(legend, seriesConfigs);

        var graph = ReviewGraphHelper.FindOrEnsureGraph(plot, isChildGraph: false);
        if (graph == null) return;

        var table = r != null && r.record != null ? r.record.monthly : null;
        var series = ReviewGraphHelper.BuildSeries(table, seriesConfigs);

        ComputeMoneyRange(series, out float yMin, out float yMax);
        float zeroNormY = (0f - yMin) / Mathf.Max(1f, yMax - yMin);

        ReviewGraphHelper.SyncPlotAxes(
            plot,
            graph,
            xMin,
            xMax,
            ageUnit: "歳",
            wantZeroLine: true,
            highlightNegative: true,
            zeroNormalizedY: zeroNormY);

        graph.SetSeries(series, xMin, xMax, yMin, yMax);
        ReviewGraphHelper.ReplayReveal(plot);
    }

    private static void ComputeMoneyRange(
        List<(string label, Color color, List<Vector2Int> points)> series,
        out float yMin,
        out float yMax)
    {
        long minVal = 0;
        long maxVal = 0;
        bool hasAny = false;

        if (series != null)
        {
            for (int s = 0; s < series.Count; s++)
            {
                var pts = series[s].points;
                if (pts == null) continue;
                for (int i = 0; i < pts.Count; i++)
                {
                    int v = pts[i].y;
                    if (!hasAny)
                    {
                        minVal = Mathf.Min(0, v);
                        maxVal = Mathf.Max(0, v);
                        hasAny = true;
                    }
                    else
                    {
                        if (v < minVal) minVal = v;
                        if (v > maxVal) maxVal = v;
                    }
                }
            }
        }

        if (!hasAny || minVal == maxVal)
        {
            yMin = 0f;
            yMax = 1000000f;
            return;
        }

        float span = maxVal - minVal;
        float margin = Mathf.Max(span * 0.1f, 100000f);
        yMax = maxVal + margin;
        yMin = minVal < 0 ? minVal - margin : 0f;
    }

    private void ShowLedgerSummaryTable(EndingResult r, int xMax)
    {
        if (ledgerRoot == null) return;
        ledgerRoot.gameObject.SetActive(true);

        Transform table = ledgerRoot.Find("ledger_table");
        if (table == null) return;

        int endAge = xMax / GameDate.DaysPerYear;
        var years = r != null ? r.ledgerYears : null;

        for (int i = 0; i < Stages.Length; i++)
        {
            Transform row = table.Find($"row_{i + 1}");
            if (row == null) continue;

            var stage = Stages[i];
            long income = 0;
            long expense = 0;
            long support = 0;
            bool hasYearInStage = false;

            if (years != null)
            {
                for (int y = 0; y < years.Count; y++)
                {
                    var ys = years[y];
                    if (ys == null) continue;
                    if (ys.age < stage.minAge || ys.age > stage.maxAge) continue;
                    income += ys.income;
                    expense += ys.expense;
                    support += ys.support;
                    hasYearInStage = true;
                }
            }

            bool show = hasYearInStage || endAge >= stage.minAge;
            row.gameObject.SetActive(show);
            if (!show || row.childCount < 4) continue;

            SetTMP(row.GetChild(0), stage.label);
            SetTMP(row.GetChild(1), ResultScreenUI.Man(income));
            SetTMP(row.GetChild(2), ResultScreenUI.Man(expense));
            SetTMP(row.GetChild(3), ResultScreenUI.Man(support));
        }
    }

    private void UpdateLedgerButtons()
    {
        bool canOpen = Ledger.I.HasData || (currentLedgerYears != null && currentLedgerYears.Count > 0);
        if (ledgerRoot != null)
        {
            var btnRow = ledgerRoot.Find("btn_open_ledger_2_row");
            if (btnRow != null) btnRow.gameObject.SetActive(canOpen);
        }

        for (int i = 0; i < boundButtons.Count; i++)
        {
            if (boundButtons[i] != null)
            {
                boundButtons[i].interactable = canOpen;
            }
        }
    }

    private void HandleOpenLedgerClicked()
    {
        var panel = ledgerPanel != null
            ? ledgerPanel
            : Object.FindFirstObjectByType<LedgerPanelUI>(FindObjectsInactive.Include);

        if (panel == null)
        {
            Debug.LogWarning("[ReviewMoneySection] LedgerPanelUI が見つかりません。LedgerPanel プレハブを Canvas の一番下に配置してください。");
            return;
        }

        panel.OpenYearTabForReview(currentLedgerYears);
    }

    private static void SetTMP(Transform t, string text)
    {
        var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
        if (tmp != null)
        {
            tmp.text = text;
            tmp.overflowMode = TextOverflowModes.Overflow;
        }
    }
}
