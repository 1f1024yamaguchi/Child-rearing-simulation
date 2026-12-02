using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 振り返りの「母の20年」「父の20年」欄（review-records.md 3.4・3.5）。
/// その親のストレスと働き方（0〜100）の折れ線グラフ（横軸は「0年・6年…」）と、
/// できごとの記録（LifeLogKinds.Promotion）から作った役職の移り変わりを表示する。
/// </summary>
public class ReviewParentSection
{
    private readonly ParentRole role;
    private readonly Transform root;

    private GameObject badgeTemplate;
    private GameObject arrowTemplate;
    private bool templatesCaptured;
    private readonly List<GameObject> spawnedSteps = new List<GameObject>();

    public ReviewParentSection(ParentRole role, Transform root)
    {
        this.role = role;
        this.root = root;
    }

    public void Show(EndingResult r, List<GraphSeriesConfig> seriesConfigs, int xMin, int xMax)
    {
        if (root == null) return;

        var parent = r == null
            ? null
            : (role == ParentRole.Mother ? r.mother : r.father);

        if (parent == null || !parent.exists)
        {
            root.gameObject.SetActive(false);
            return;
        }

        root.gameObject.SetActive(true);

        Transform plot = root.Find("plot");
        Transform legend = root.Find("legend");

        ReviewGraphHelper.UpdateLegend(legend, seriesConfigs);

        var graph = ReviewGraphHelper.FindOrEnsureGraph(plot, isChildGraph: false);
        if (graph != null)
        {
            // 親のグラフは親の年齢に見えないよう「年」で表記する（review-records.md 3.5）
            ReviewGraphHelper.SyncPlotAxes(
                plot,
                graph,
                xMin,
                xMax,
                ageUnit: "年",
                wantZeroLine: false,
                highlightNegative: false);

            var table = r.record != null ? r.record.monthly : null;
            var series = ReviewGraphHelper.BuildSeries(table, seriesConfigs);
            graph.SetSeries(series, xMin, xMax, 0f, 100f);
            ReviewGraphHelper.ReplayReveal(plot);
        }

        ShowRankHistory(r, parent);
    }

    private void ShowRankHistory(EndingResult r, EndingResult.ParentResult parent)
    {
        Transform stepsRoot = root.Find("rank_steps");
        if (stepsRoot == null) return;

        CaptureTemplates(stepsRoot);
        ClearSpawnedSteps();

        string whoKey = role == ParentRole.Mother ? "mother" : "father";
        var promotions = new List<LifeLogEntry>();
        if (r.record != null && r.record.log != null)
        {
            for (int i = 0; i < r.record.log.Count; i++)
            {
                var e = r.record.log[i];
                if (e == null) continue;
                if (e.kind == LifeLogKinds.Promotion && e.who == whoKey)
                {
                    promotions.Add(e);
                }
            }
        }
        promotions.Sort((a, b) => a.ageDays.CompareTo(b.ageDays));

        var labels = new List<string>();
        string initialRank = promotions.Count == 0 && !string.IsNullOrEmpty(parent.rank)
            ? parent.rank
            : JobRank.平社員.ToString();
        labels.Add($"はじめ  {initialRank}");

        for (int i = 0; i < promotions.Count; i++)
        {
            var e = promotions[i];
            string rankName = ExtractRankName(e.text);
            if (string.IsNullOrEmpty(rankName)) continue;

            GameDate.FromAgeDays(e.ageDays, out int year, out _, out _);
            string stepText = year <= 0 ? $"はじめ  {rankName}" : $"{year}年目  {rankName}";

            // 最初の項目と同じ役職が0年目に記録された場合は重複させない
            if (labels.Count > 0 && labels[labels.Count - 1] == stepText) continue;
            labels.Add(stepText);
        }

        for (int i = 0; i < labels.Count; i++)
        {
            if (i > 0)
            {
                SpawnArrow(stepsRoot);
            }
            SpawnBadge(stepsRoot, labels[i]);
        }
    }

    private void CaptureTemplates(Transform stepsRoot)
    {
        if (templatesCaptured) return;
        templatesCaptured = true;

        var extras = new List<GameObject>();
        for (int i = 0; i < stepsRoot.childCount; i++)
        {
            var child = stepsRoot.GetChild(i).gameObject;
            if (badgeTemplate == null && child.name.StartsWith("rank_"))
            {
                badgeTemplate = child;
                badgeTemplate.SetActive(false);
            }
            else if (arrowTemplate == null && child.GetComponent<TMP_Text>() != null)
            {
                arrowTemplate = child;
                arrowTemplate.SetActive(false);
            }
            else
            {
                extras.Add(child);
            }
        }

        for (int i = 0; i < extras.Count; i++)
        {
            Object.Destroy(extras[i]);
        }
    }

    private void ClearSpawnedSteps()
    {
        for (int i = 0; i < spawnedSteps.Count; i++)
        {
            if (spawnedSteps[i] != null) Object.Destroy(spawnedSteps[i]);
        }
        spawnedSteps.Clear();
    }

    private void SpawnBadge(Transform parent, string label)
    {
        GameObject go;
        if (badgeTemplate != null)
        {
            go = Object.Instantiate(badgeTemplate, parent);
            go.name = "rank_step";
            go.SetActive(true);
            var tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                tmp.text = label;
                tmp.overflowMode = TextOverflowModes.Overflow;
            }
        }
        else
        {
            go = new GameObject("rank_step", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = role == ParentRole.Mother
                ? new Color(0.85f, 0.40f, 0.60f, 0.15f)
                : new Color(0.35f, 0.50f, 0.75f, 0.15f);

            var textGo = new GameObject("text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.font = ReviewGraphHelper.GetFont();
            tmp.fontSize = 13f;
            tmp.color = new Color(0.22f, 0.20f, 0.18f, 1f);
            tmp.text = label;
            tmp.overflowMode = TextOverflowModes.Overflow;
        }

        spawnedSteps.Add(go);
    }

    private void SpawnArrow(Transform parent)
    {
        GameObject go;
        if (arrowTemplate != null)
        {
            go = Object.Instantiate(arrowTemplate, parent);
            go.name = "arrow";
            go.SetActive(true);
            var tmp = go.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                tmp.text = "→";
                tmp.overflowMode = TextOverflowModes.Overflow;
            }
        }
        else
        {
            go = new GameObject("arrow", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = ReviewGraphHelper.GetFont();
            tmp.fontSize = 14f;
            tmp.color = new Color(0.45f, 0.42f, 0.38f, 1f);
            tmp.text = "→";
            tmp.overflowMode = TextOverflowModes.Overflow;
        }

        spawnedSteps.Add(go);
    }

    /// <summary>
    /// PromotionLogSource の文（「主任になった（月給 250,000円）」など）から役職名だけを取り出す。
    /// </summary>
    private static string ExtractRankName(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string s = text.Trim();

        int idx = s.IndexOf("になった");
        if (idx > 0) s = s.Substring(0, idx);

        // 先頭に「母が」「父が」「母：」「父：」が付いていれば落とす
        if (s.StartsWith("母が") || s.StartsWith("父が") || s.StartsWith("母：") || s.StartsWith("父："))
        {
            s = s.Substring(2);
        }

        return s.Trim();
    }
}
