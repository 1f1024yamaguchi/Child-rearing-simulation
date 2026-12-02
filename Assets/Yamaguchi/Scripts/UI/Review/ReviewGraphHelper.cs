using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 振り返りの各グラフ欄（成長・お金・母・父）で共通して使う補助処理。
/// 凡例の更新、横軸目盛りと 0 線の位置合わせ、GraphReveal との連携をまとめる。
/// </summary>
internal static class ReviewGraphHelper
{
    public static readonly int[] DefaultMilestoneAges = { 0, 6, 12, 15, 18 };

    private static TMP_FontAsset cachedFont;

    /// <summary>JPFont を Resources から取得する。</summary>
    public static TMP_FontAsset GetFont()
    {
        if (cachedFont == null) cachedFont = Resources.Load<TMP_FontAsset>("JPFont");
        return cachedFont;
    }

    /// <summary>横軸の最大日数（endAgeDays と月の記録の末尾の大きい方。最低1年）。</summary>
    public static int ResolveXMax(EndingResult r)
    {
        int maxDays = r != null ? r.endAgeDays : 0;
        if (r != null && r.record != null && r.record.monthly != null && r.record.monthly.rows != null)
        {
            var rows = r.record.monthly.rows;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] != null && rows[i].ageDays > maxDays)
                {
                    maxDays = rows[i].ageDays;
                }
            }
        }
        return Mathf.Max(maxDays, GameDate.DaysPerYear);
    }

    /// <summary>キー一覧の設定から MonthlyTable の時系列データを作成する。</summary>
    public static List<(string label, Color color, List<Vector2Int> points)> BuildSeries(
        MonthlyTable table,
        List<GraphSeriesConfig> configs)
    {
        var list = new List<(string label, Color color, List<Vector2Int> points)>();
        if (configs == null) return list;

        for (int i = 0; i < configs.Count; i++)
        {
            var cfg = configs[i];
            if (cfg == null || string.IsNullOrEmpty(cfg.key)) continue;
            var pts = table != null ? table.Series(cfg.key) : new List<Vector2Int>();
            list.Add((cfg.DisplayLabel, cfg.color, pts));
        }
        return list;
    }

    /// <summary>
    /// plot の中から LineGraphUI を探す。まだ置かれていない場合は lines の下に実行時生成してフォールバックする。
    /// </summary>
    public static LineGraphUI FindOrEnsureGraph(Transform plotRoot, bool isChildGraph)
    {
        if (plotRoot == null) return null;

        var existing = plotRoot.GetComponentInChildren<LineGraphUI>(true);
        if (existing != null) return existing;

        // まだ仮の Image のままの場合は lines の下に1つ作る（仮の細い Image は非表示にする）
        Transform lines = plotRoot.Find("lines");
        Transform parent = lines != null ? lines : plotRoot;
        if (lines != null)
        {
            for (int i = 0; i < lines.childCount; i++)
            {
                lines.GetChild(i).gameObject.SetActive(false);
            }
        }

        var go = new GameObject("LineGraph", typeof(RectTransform), typeof(CanvasRenderer), typeof(LineGraphUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(576f, isChildGraph ? 218f : 164f);

        var graph = go.GetComponent<LineGraphUI>();
        graph.SetPadding(30f, 46f, isChildGraph ? 68f : 14f, 10f);
        return graph;
    }

    /// <summary>
    /// legend 欄のラベルを configs に合わせて更新する（Inspector で系列を増やしたときも自動で増える）。
    /// </summary>
    public static void UpdateLegend(Transform legendRoot, List<GraphSeriesConfig> configs)
    {
        if (legendRoot == null || configs == null) return;

        var labels = new List<TMP_Text>();
        for (int i = 0; i < legendRoot.childCount; i++)
        {
            var tmp = legendRoot.GetChild(i).GetComponent<TMP_Text>();
            if (tmp != null) labels.Add(tmp);
        }

        int needed = 0;
        for (int i = 0; i < configs.Count; i++)
        {
            var cfg = configs[i];
            if (cfg == null || string.IsNullOrEmpty(cfg.key)) continue;

            TMP_Text target;
            if (needed < labels.Count)
            {
                target = labels[needed];
            }
            else
            {
                target = CreateLegendItem(legendRoot, labels.Count > 0 ? labels[0] : null);
                labels.Add(target);
            }

            target.gameObject.SetActive(true);
            target.text = $"━ {cfg.DisplayLabel}";
            target.color = cfg.color;
            target.overflowMode = TextOverflowModes.Overflow;
            needed++;
        }

        for (int i = needed; i < labels.Count; i++)
        {
            labels[i].gameObject.SetActive(false);
        }
    }

    private static TMP_Text CreateLegendItem(Transform parent, TMP_Text template)
    {
        if (template != null)
        {
            var copy = Object.Instantiate(template.gameObject, parent);
            copy.name = "legend_item";
            var tmp = copy.GetComponent<TMP_Text>();
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        var go = new GameObject("legend_item", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.font = GetFont();
        text.fontSize = 13f;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    /// <summary>
    /// plot に置かれた縦線（vline）・横軸ラベル（text）・0 線（zero）を実際の範囲（xMin〜xMax）に揃える。
    /// 静的な vline / zero が外に置かれている場合は、LineGraphUI 側の重複描画を抑える。
    /// </summary>
    public static void SyncPlotAxes(
        Transform plotRoot,
        LineGraphUI graph,
        int xMin,
        int xMax,
        string ageUnit,
        bool wantZeroLine,
        bool highlightNegative,
        float zeroNormalizedY = -1f)
    {
        if (plotRoot == null || graph == null) return;

        graph.SyncSizeToParentPlotIfNeeded();

        var vlines = new List<RectTransform>();
        var labels = new List<RectTransform>();
        RectTransform zeroLine = null;

        for (int i = 0; i < plotRoot.childCount; i++)
        {
            var child = plotRoot.GetChild(i) as RectTransform;
            if (child == null) continue;
            if (child.name == "vline") vlines.Add(child);
            else if (child.name == "text") labels.Add(child);
            else if (child.name == "zero") zeroLine = child;
        }

        bool hasStaticVlines = vlines.Count > 0;
        bool hasStaticZero = zeroLine != null;

        // 静的な縦線／0 線が plot の外（RectMask2D の外）にあるときは、それらを正確な位置に並べて重複描画を避ける
        graph.SetGuideOptions(
            verticalLines: !hasStaticVlines,
            zeroLine: wantZeroLine && !hasStaticZero,
            negativeRed: highlightNegative,
            ageTicks: DefaultMilestoneAges);

        float plotWidth = graph.rectTransform.rect.width;
        if (plotWidth <= 1f) plotWidth = graph.rectTransform.sizeDelta.x;
        if (plotWidth <= 1f) plotWidth = 576f;

        float xLeft = graph.PaddingLeft;
        float xRight = Mathf.Max(xLeft + 1f, plotWidth - graph.PaddingRight);
        float span = Mathf.Max(1f, xMax - xMin);

        // 目盛りの年齢一覧（0, 6, 12, 15, 18 のうち範囲内＋右端の終了年齢）
        int endAge = Mathf.Max(1, Mathf.RoundToInt(xMax / (float)GameDate.DaysPerYear));
        var tickAges = new List<int>();
        for (int i = 0; i < DefaultMilestoneAges.Length; i++)
        {
            int a = DefaultMilestoneAges[i];
            if (a * GameDate.DaysPerYear <= xMax) tickAges.Add(a);
        }
        // 右端が既存の目盛りと離れていれば終了年齢も追加
        if (tickAges.Count == 0 || endAge - tickAges[tickAges.Count - 1] >= 2)
        {
            tickAges.Add(endAge);
        }

        int pairCount = Mathf.Max(vlines.Count, labels.Count);
        for (int i = 0; i < pairCount; i++)
        {
            bool active = i < tickAges.Count;
            float px = xLeft;
            string labelText = "";

            if (active)
            {
                int age = tickAges[i];
                float days = i == tickAges.Count - 1 && age == endAge
                    ? xMax
                    : Mathf.Min(xMax, age * GameDate.DaysPerYear);
                float t = Mathf.Clamp01((days - xMin) / span);
                px = Mathf.Lerp(xLeft, xRight, t);
                labelText = $"{age}{ageUnit}";
            }

            if (i < vlines.Count)
            {
                vlines[i].gameObject.SetActive(active);
                if (active)
                {
                    var pos = vlines[i].anchoredPosition;
                    pos.x = px;
                    vlines[i].anchoredPosition = pos;
                }
            }

            if (i < labels.Count)
            {
                labels[i].gameObject.SetActive(active);
                if (active)
                {
                    var pos = labels[i].anchoredPosition;
                    pos.x = px;
                    labels[i].anchoredPosition = pos;
                    var tmp = labels[i].GetComponent<TMP_Text>();
                    if (tmp != null)
                    {
                        tmp.text = labelText;
                        tmp.overflowMode = TextOverflowModes.Overflow;
                    }
                }
            }
        }

        // 静的な 0 線がある場合は y 位置を合わせる
        if (zeroLine != null)
        {
            bool showZero = wantZeroLine && zeroNormalizedY >= 0f && zeroNormalizedY <= 1f;
            zeroLine.gameObject.SetActive(showZero);
            if (showZero)
            {
                float plotHeight = graph.rectTransform.rect.height;
                if (plotHeight <= 1f) plotHeight = graph.rectTransform.sizeDelta.y;
                if (plotHeight <= 1f) plotHeight = 164f;

                float yBottom = graph.PaddingBottom;
                float yTop = Mathf.Max(yBottom + 1f, plotHeight - graph.PaddingTop);
                float py = Mathf.Lerp(yBottom, yTop, zeroNormalizedY);
                var pos = zeroLine.anchoredPosition;
                pos.x = xLeft;
                pos.y = py;
                zeroLine.anchoredPosition = pos;

                var sz = zeroLine.sizeDelta;
                sz.x = xRight - xLeft;
                zeroLine.sizeDelta = sz;
            }
        }
    }

    /// <summary>GraphReveal が付いていれば描き直しを予約する。</summary>
    public static void ReplayReveal(Transform plotRoot)
    {
        if (plotRoot == null) return;
        var reveal = plotRoot.GetComponent<GraphReveal>();
        if (reveal != null && reveal.isActiveAndEnabled)
        {
            reveal.Replay();
        }
    }
}
