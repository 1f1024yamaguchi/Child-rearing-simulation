using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 毎月の値の履歴を「列の名前（keys）＋行ごとの値の配列（rows）」で持つ表（review-records.md 4章・決定 0045）。
/// JsonUtility でそのまま保存できる形にするため、Dictionary は使わない。
/// </summary>
[Serializable]
public class MonthlyTable
{
    /// <summary>値が無いとき（2歳前の成績・途中から足した列の古い月）。</summary>
    public const int NoValue = int.MinValue;

    /// <summary>1か月ぶんの行。</summary>
    [Serializable]
    public class MonthRow
    {
        public int ageDays;
        public List<int> values = new List<int>();
    }

    public List<string> keys = new List<string>();
    public List<MonthRow> rows = new List<MonthRow>();

    /// <summary>
    /// 指定したキーが無ければ keys の末尾に足し、既存のすべての行の末尾を NoValue で埋める。
    /// </summary>
    public void EnsureKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (keys == null) keys = new List<string>();
        if (rows == null) rows = new List<MonthRow>();

        if (keys.Contains(key))
        {
            // 既存の行の長さが足りない場合だけ埋めておく
            foreach (var r in rows)
            {
                if (r == null) continue;
                if (r.values == null) r.values = new List<int>();
                while (r.values.Count < keys.Count) r.values.Add(NoValue);
            }
            return;
        }

        keys.Add(key);
        foreach (var r in rows)
        {
            if (r == null) continue;
            if (r.values == null) r.values = new List<int>();
            while (r.values.Count < keys.Count) r.values.Add(NoValue);
        }
    }

    /// <summary>
    /// 1か月ぶんの行を追加する。valuesByKey に新しいキーがあれば先に EnsureKey で列を足し、
    /// keys の順に並べて保存する（valuesByKey に無いキーは NoValue）。
    /// </summary>
    public void AddRow(int ageDays, Dictionary<string, int> valuesByKey)
    {
        if (keys == null) keys = new List<string>();
        if (rows == null) rows = new List<MonthRow>();

        if (valuesByKey != null)
        {
            foreach (var k in valuesByKey.Keys)
            {
                if (!string.IsNullOrEmpty(k) && !keys.Contains(k))
                {
                    EnsureKey(k);
                }
            }
        }

        var row = new MonthRow { ageDays = ageDays };
        for (int i = 0; i < keys.Count; i++)
        {
            string k = keys[i];
            int v = (valuesByKey != null && valuesByKey.TryGetValue(k, out int val)) ? val : NoValue;
            row.values.Add(v);
        }
        rows.Add(row);
    }

    /// <summary>
    /// 指定したキーの時系列データ（x = ageDays, y = 値）を返す。NoValue の行は除く。
    /// </summary>
    public List<Vector2Int> Series(string key)
    {
        var result = new List<Vector2Int>();
        if (keys == null || rows == null || string.IsNullOrEmpty(key)) return result;

        int idx = keys.IndexOf(key);
        if (idx < 0) return result;

        foreach (var r in rows)
        {
            if (r == null || r.values == null || idx >= r.values.Count) continue;
            int v = r.values[idx];
            if (v == NoValue) continue;
            result.Add(new Vector2Int(r.ageDays, v));
        }
        return result;
    }

    /// <summary>
    /// 指定したキーの平均（fromAgeDays 以上の行のうち、NoValue を除いた平均）。
    /// 該当する値が1件も無ければ null を返す。
    /// </summary>
    public float? Average(string key, int fromAgeDays = 0)
    {
        if (keys == null || rows == null || string.IsNullOrEmpty(key)) return null;

        int idx = keys.IndexOf(key);
        if (idx < 0) return null;

        long sum = 0;
        int count = 0;
        foreach (var r in rows)
        {
            if (r == null || r.ageDays < fromAgeDays || r.values == null || idx >= r.values.Count) continue;
            int v = r.values[idx];
            if (v == NoValue) continue;
            sum += v;
            count++;
        }

        if (count == 0) return null;
        return (float)((double)sum / count);
    }

    /// <summary>すべて空にする。</summary>
    public void Clear()
    {
        keys?.Clear();
        rows?.Clear();
    }
}
