using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 振り返りの「できごとの記録」欄（review-records.md 5.2・5.3）。
/// 年齢の区切り（0〜5歳／小学生／中学生／高校生／卒業後）ごとに見出しを入れて並べる。
/// 同じ文が続いたときは「風邪をひいた ×3（4歳）」のように表示だけまとめる（元の記録は書き換えない）。
/// </summary>
public class ReviewLogSection
{
    private static readonly Color PositiveAmountColor = new Color(0.24f, 0.60f, 0.32f, 1f);
    private static readonly Color NegativeAmountColor = new Color(0.80f, 0.25f, 0.22f, 1f);
    private static readonly Color MutedTextColor = new Color(0.45f, 0.42f, 0.38f, 1f);

    private readonly Transform root;

    private GameObject stageTemplate;
    private GameObject rowTemplate;
    private bool templatesCaptured;
    private readonly List<GameObject> spawnedItems = new List<GameObject>();

    private struct IndexedEntry
    {
        public int order;
        public LifeLogEntry entry;
    }

    private struct GroupedRow
    {
        public int firstAgeDays;
        public int lastAgeDays;
        public string displayText;
        public int count;
        public long totalAmount;
    }

    public ReviewLogSection(Transform root)
    {
        this.root = root;
    }

    public void Show(EndingResult r)
    {
        if (root == null) return;
        root.gameObject.SetActive(true);

        CaptureTemplates();
        ClearSpawned();

        var sourceLog = r != null && r.record != null ? r.record.log : null;
        if (sourceLog == null || sourceLog.Count == 0)
        {
            SpawnRow("", "できごとの記録はありません", 0);
            return;
        }

        // 元のリストを書き換えず、年齢順に安定ソートしたコピーを作る
        var sorted = new List<IndexedEntry>(sourceLog.Count);
        for (int i = 0; i < sourceLog.Count; i++)
        {
            if (sourceLog[i] == null) continue;
            sorted.Add(new IndexedEntry { order = i, entry = sourceLog[i] });
        }
        sorted.Sort((a, b) =>
        {
            int cmp = a.entry.ageDays.CompareTo(b.entry.ageDays);
            return cmp != 0 ? cmp : a.order.CompareTo(b.order);
        });

        if (sorted.Count == 0)
        {
            SpawnRow("", "できごとの記録はありません", 0);
            return;
        }

        // 年齢の区切りごとに仕分けして見出し＋まとめ表示を作る
        SchoolStage[] stageOrder =
        {
            SchoolStage.未就学,
            SchoolStage.小学校,
            SchoolStage.中学校,
            SchoolStage.高校,
            SchoolStage.高校卒業後,
        };

        for (int s = 0; s < stageOrder.Length; s++)
        {
            SchoolStage stage = stageOrder[s];
            var grouped = BuildGroupedRowsForStage(sorted, stage);
            if (grouped.Count == 0) continue;

            SpawnStageHeader(StageLabel(stage));

            for (int i = 0; i < grouped.Count; i++)
            {
                var g = grouped[i];
                string ageCol;
                string textCol;

                if (g.count > 1)
                {
                    GameDate.FromAgeDays(g.firstAgeDays, out int firstYear, out _, out _);
                    GameDate.FromAgeDays(g.lastAgeDays, out int lastYear, out _, out _);
                    ageCol = firstYear == lastYear ? $"{firstYear}歳" : $"{firstYear}歳〜{lastYear}歳";
                    string rangeInParen = firstYear == lastYear ? $"{firstYear}歳" : $"{firstYear}〜{lastYear}歳";
                    textCol = $"{g.displayText} ×{g.count}（{rangeInParen}）";
                }
                else
                {
                    ageCol = FormatAgeMonth(g.firstAgeDays);
                    textCol = g.displayText;
                }

                SpawnRow(ageCol, textCol, g.totalAmount);
            }
        }
    }

    private static List<GroupedRow> BuildGroupedRowsForStage(List<IndexedEntry> sorted, SchoolStage stage)
    {
        var result = new List<GroupedRow>();

        for (int i = 0; i < sorted.Count; i++)
        {
            var e = sorted[i].entry;
            if (GameDate.Stage(e.ageDays) != stage) continue;

            string text = FormatLogText(e);
            if (string.IsNullOrEmpty(text)) continue;

            if (result.Count > 0 && result[result.Count - 1].displayText == text)
            {
                var last = result[result.Count - 1];
                last.lastAgeDays = e.ageDays;
                last.count++;
                last.totalAmount += e.amount;
                result[result.Count - 1] = last;
            }
            else
            {
                result.Add(new GroupedRow
                {
                    firstAgeDays = e.ageDays,
                    lastAgeDays = e.ageDays,
                    displayText = text,
                    count = 1,
                    totalAmount = e.amount,
                });
            }
        }

        return result;
    }

    private void CaptureTemplates()
    {
        if (templatesCaptured) return;
        templatesCaptured = true;

        var extras = new List<GameObject>();
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i).gameObject;
            if (child.name == "head" || child.name == "rule") continue;

            if (stageTemplate == null && child.name == "stage")
            {
                stageTemplate = child;
                stageTemplate.SetActive(false);
            }
            else if (rowTemplate == null && child.name == "log_row")
            {
                rowTemplate = child;
                rowTemplate.SetActive(false);
            }
            else if (child.name == "stage" || child.name == "log_row")
            {
                extras.Add(child);
            }
        }

        for (int i = 0; i < extras.Count; i++)
        {
            UnityEngine.Object.Destroy(extras[i]);
        }
    }

    private void ClearSpawned()
    {
        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null) UnityEngine.Object.Destroy(spawnedItems[i]);
        }
        spawnedItems.Clear();
    }

    private void SpawnStageHeader(string title)
    {
        GameObject go;
        if (stageTemplate != null)
        {
            go = UnityEngine.Object.Instantiate(stageTemplate, root);
            go.name = "stage_item";
            go.SetActive(true);
            var tmp = go.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                tmp.text = title;
                tmp.overflowMode = TextOverflowModes.Overflow;
            }
        }
        else
        {
            go = new GameObject("stage_item", typeof(RectTransform), typeof(LayoutElement), typeof(TextMeshProUGUI));
            go.transform.SetParent(root, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 24f;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = ReviewGraphHelper.GetFont();
            tmp.fontSize = 14f;
            tmp.color = new Color(0.50f, 0.40f, 0.70f, 1f);
            tmp.text = title;
            tmp.overflowMode = TextOverflowModes.Overflow;
        }

        spawnedItems.Add(go);
    }

    private void SpawnRow(string ageText, string bodyText, long amount)
    {
        GameObject go;
        TMP_Text ageTmp;
        TMP_Text bodyTmp;
        TMP_Text amtTmp;

        if (rowTemplate != null)
        {
            go = UnityEngine.Object.Instantiate(rowTemplate, root);
            go.name = "log_item";
            go.SetActive(true);
            ageTmp = go.transform.Find("age")?.GetComponent<TMP_Text>();
            bodyTmp = go.transform.Find("text")?.GetComponent<TMP_Text>();
            amtTmp = go.transform.Find("amount")?.GetComponent<TMP_Text>();
        }
        else
        {
            go = new GameObject("log_item", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(root, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 22f;
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            ageTmp = CreateCell(go.transform, "age", 86f, 0f, 13f, MutedTextColor, TextAlignmentOptions.Left);
            bodyTmp = CreateCell(go.transform, "text", 0f, 1f, 14f, new Color(0.22f, 0.20f, 0.18f, 1f), TextAlignmentOptions.Left);
            amtTmp = CreateCell(go.transform, "amount", 92f, 0f, 14f, PositiveAmountColor, TextAlignmentOptions.Right);
        }

        if (ageTmp != null)
        {
            ageTmp.text = ageText;
            ageTmp.overflowMode = TextOverflowModes.Overflow;
        }
        if (bodyTmp != null)
        {
            bodyTmp.text = bodyText;
            bodyTmp.overflowMode = TextOverflowModes.Overflow;
        }
        if (amtTmp != null)
        {
            amtTmp.text = FormatAmount(amount);
            amtTmp.color = amount < 0 ? NegativeAmountColor : PositiveAmountColor;
            amtTmp.overflowMode = TextOverflowModes.Overflow;
        }

        spawnedItems.Add(go);
    }

    private static TMP_Text CreateCell(
        Transform parent,
        string name,
        float preferredWidth,
        float flexibleWidth,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var le = go.GetComponent<LayoutElement>();
        if (preferredWidth > 0f) le.preferredWidth = preferredWidth;
        le.flexibleWidth = flexibleWidth;

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = ReviewGraphHelper.GetFont();
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    private static string StageLabel(SchoolStage stage)
    {
        switch (stage)
        {
            case SchoolStage.未就学: return "0〜5歳";
            case SchoolStage.小学校: return "小学生";
            case SchoolStage.中学校: return "中学生";
            case SchoolStage.高校: return "高校生";
            default: return "卒業後";
        }
    }

    private static string FormatLogText(LifeLogEntry e)
    {
        if (e == null || string.IsNullOrEmpty(e.text)) return "";
        string t = e.text.Trim();

        if (e.who == "mother" && !t.StartsWith("母")) return "母：" + t;
        if (e.who == "father" && !t.StartsWith("父")) return "父：" + t;
        return t;
    }

    private static string FormatAgeMonth(int ageDays)
    {
        GameDate.FromAgeDays(ageDays, out int y, out int m, out _);
        int months = m - 1;
        return months > 0 ? $"{y}歳{months}か月" : $"{y}歳";
    }

    private static string FormatAmount(long amount)
    {
        if (amount == 0) return "";
        string sign = amount > 0 ? "+" : "−";
        long abs = Math.Abs(amount);
        if (abs >= 10000 && abs % 10000 == 0)
        {
            return $"{sign}{abs / 10000:N0}万円";
        }
        return $"{sign}{abs:N0}円";
    }
}
