using System;
using UnityEngine;

/// <summary>
/// 振り返りグラフに描く1本の線の設定（MonthlyTable のキー・凡例名・色）。
/// Inspector でリストに足すだけで新しい指標をグラフに追加できる（review-records.md 4章・決定 0045）。
/// </summary>
[Serializable]
public class GraphSeriesConfig
{
    [Tooltip("MonthlyTable の列キー（例：grade / childStress / health / money / motherStress）")]
    public string key = "";

    [Tooltip("凡例に表示する名前（空ならキーをそのまま使う）")]
    public string label = "";

    [Tooltip("折れ線と凡例の色")]
    public Color color = Color.white;

    public GraphSeriesConfig() { }

    public GraphSeriesConfig(string key, string label, Color color)
    {
        this.key = key;
        this.label = label;
        this.color = color;
    }

    public string DisplayLabel => string.IsNullOrEmpty(label) ? key : label;
}
