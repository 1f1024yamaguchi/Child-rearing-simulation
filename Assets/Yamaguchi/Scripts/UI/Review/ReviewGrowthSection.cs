using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 振り返りの「子どもの成長」欄（review-records.md 4.2・3.5）。
/// 成績・ストレス・体調などの折れ線グラフ（0〜100）と、成長段階の絵（stage_0〜4）の位置を更新する。
/// </summary>
public class ReviewGrowthSection
{
    // stage_0〜4 の代表年齢（表示位置用）と、その段階に到達したとみなす開始年齢
    private static readonly float[] StagePosAges = { 0.5f, 3.0f, 9.0f, 13.5f, 19.5f };
    private static readonly int[] StageStartAges = { 0, 2, 6, 12, 18 };

    private readonly Transform root;

    public ReviewGrowthSection(Transform root)
    {
        this.root = root;
    }

    public void Show(EndingResult r, List<GraphSeriesConfig> seriesConfigs, int xMin, int xMax)
    {
        if (root == null) return;
        root.gameObject.SetActive(true);

        Transform plot = root.Find("plot");
        Transform legend = root.Find("legend");

        ReviewGraphHelper.UpdateLegend(legend, seriesConfigs);

        var graph = ReviewGraphHelper.FindOrEnsureGraph(plot, isChildGraph: true);
        if (graph == null) return;

        ReviewGraphHelper.SyncPlotAxes(
            plot,
            graph,
            xMin,
            xMax,
            ageUnit: "歳",
            wantZeroLine: false,
            highlightNegative: false);

        var table = r != null && r.record != null ? r.record.monthly : null;
        var series = ReviewGraphHelper.BuildSeries(table, seriesConfigs);
        graph.SetSeries(series, xMin, xMax, 0f, 100f);

        UpdateStageIcons(plot, graph, xMin, xMax);
        ReviewGraphHelper.ReplayReveal(plot);
    }

    private static void UpdateStageIcons(Transform plot, LineGraphUI graph, int xMin, int xMax)
    {
        if (plot == null || graph == null) return;

        float plotWidth = graph.rectTransform.rect.width;
        if (plotWidth <= 1f) plotWidth = graph.rectTransform.sizeDelta.x;
        if (plotWidth <= 1f) plotWidth = 576f;

        float xLeft = graph.PaddingLeft;
        float xRight = Mathf.Max(xLeft + 1f, plotWidth - graph.PaddingRight);
        float span = Mathf.Max(1f, xMax - xMin);
        int endAge = xMax / GameDate.DaysPerYear;

        for (int i = 0; i < StagePosAges.Length; i++)
        {
            var stage = plot.Find($"stage_{i}") as RectTransform;
            if (stage == null) continue;

            bool reached = endAge >= StageStartAges[i];
            stage.gameObject.SetActive(reached);
            if (!reached) continue;

            float days = Mathf.Min(xMax, StagePosAges[i] * GameDate.DaysPerYear);
            float t = Mathf.Clamp01((days - xMin) / span);
            var pos = stage.anchoredPosition;
            pos.x = Mathf.Lerp(xLeft, xRight, t);
            stage.anchoredPosition = pos;
        }
    }
}
