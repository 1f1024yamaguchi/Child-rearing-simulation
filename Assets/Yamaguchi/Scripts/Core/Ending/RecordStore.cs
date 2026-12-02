using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// 育成記録の保存・読み出し（result-scene.md 5章・review-records.md 6.2・antigravity-life-recorder.md 依頼L2）。
/// - records.json：一覧用の概要（RecordSummary）だけ
/// - records/&lt;id&gt;.json：1件ぶんの EndingResult 全部
/// - 古い records.json（EndingResult を丸ごと並べた形）を読んだときは、1回だけ詳細ファイルを作って概要に置き換える（失敗時は元のファイルを消さない）。
/// </summary>
public static class RecordStore
{
    [Serializable]
    private class SummaryList
    {
        public List<RecordSummary> summaries = new List<RecordSummary>();
    }

    [Serializable]
    private class LegacyRecordList
    {
        public List<EndingResult> records = new List<EndingResult>();
    }

    public static string FilePath => Path.Combine(Application.persistentDataPath, "records.json");
    public static string DetailDirPath => Path.Combine(Application.persistentDataPath, "records");

    public static string DetailFilePath(string id) => Path.Combine(DetailDirPath, $"{id}.json");

    /// <summary>起動時に古い records.json があれば新しい形に1回だけ移しておく。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void MigrateOnStartup()
    {
        ReadSummaryList();
    }

    /// <summary>1件の EndingResult を詳細ファイル（records/&lt;id&gt;.json）と概要ファイル（records.json）に追加する。</summary>
    public static void Add(EndingResult result)
    {
        if (result == null) return;

        var list = ReadSummaryList();
        var usedIds = new HashSet<string>();
        foreach (var s in list.summaries)
        {
            if (s != null && !string.IsNullOrEmpty(s.id))
                usedIds.Add(s.id);
        }

        string id = GenerateUniqueId(result.finishedAt, usedIds);
        try
        {
            Directory.CreateDirectory(DetailDirPath);
            WriteAtomic(DetailFilePath(id), JsonUtility.ToJson(result));

            var summary = RecordSummary.From(result, id);
            list.summaries.Add(summary);
            WriteAtomic(FilePath, JsonUtility.ToJson(list));
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RecordStore] 育成記録を書けませんでした: {ex.Message}");
        }
    }

    /// <summary>概要の一覧を新しい順（finishedAt・id の降順）で返す。ファイルが無い・壊れているときは空のリスト。</summary>
    public static List<RecordSummary> LoadSummaries()
    {
        var list = ReadSummaryList().summaries;
        list.Sort(CompareSummariesDesc);
        return list;
    }

    /// <summary>指定した id の詳細（EndingResult 全部）を読む。無い・壊れているときは LogWarning を出して null を返す。</summary>
    public static EndingResult LoadDetail(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            Debug.LogWarning("[RecordStore] LoadDetail に空の id が渡されました。");
            return null;
        }

        string path = DetailFilePath(id);
        if (!File.Exists(path))
        {
            Debug.LogWarning($"[RecordStore] 詳細ファイルが見つかりません: {path}");
            return null;
        }

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogWarning($"[RecordStore] 詳細ファイルが空です: {path}");
                return null;
            }
            var detail = JsonUtility.FromJson<EndingResult>(json);
            if (detail == null)
            {
                Debug.LogWarning($"[RecordStore] 詳細ファイルを解釈できませんでした: {path}");
                return null;
            }
            return detail;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RecordStore] 詳細ファイルを読めませんでした（{path}）: {ex.Message}");
            return null;
        }
    }

    /// <summary>従来の呼び出し互換。概要順に各詳細を読み出して返す。</summary>
    public static List<EndingResult> LoadAll()
    {
        var summaries = LoadSummaries();
        var results = new List<EndingResult>();
        foreach (var s in summaries)
        {
            if (s == null || string.IsNullOrEmpty(s.id)) continue;
            var d = LoadDetail(s.id);
            if (d != null) results.Add(d);
        }
        return results;
    }

    public static int Count => ReadSummaryList().summaries.Count;

    public static void DeleteAll()
    {
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            if (File.Exists(FilePath + ".tmp")) File.Delete(FilePath + ".tmp");
            if (Directory.Exists(DetailDirPath)) Directory.Delete(DetailDirPath, true);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RecordStore] 育成記録を消せませんでした: {ex.Message}");
        }
    }

    // ─── 内部読み込み・古い形式からの移し替え ─────────────────────

    private static SummaryList ReadSummaryList()
    {
        try
        {
            if (!File.Exists(FilePath)) return new SummaryList();
            string raw = File.ReadAllText(FilePath);
            if (string.IsNullOrWhiteSpace(raw)) return new SummaryList();

            // 古い形式（{"records":[...]}）かどうかを判定
            if (IsLegacyFormat(raw))
            {
                var migrated = TryMigrateLegacy(raw);
                if (migrated != null) return migrated;
            }

            var list = JsonUtility.FromJson<SummaryList>(raw);
            if (list == null || list.summaries == null) return new SummaryList();
            return list;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RecordStore] 育成記録が読めませんでした（壊れている？）: {ex.Message}");
            return new SummaryList();
        }
    }

    private static bool IsLegacyFormat(string raw)
    {
        // 新形式は "summaries" を持ち、旧形式は "records" を持つ
        return raw.Contains("\"records\"") && !raw.Contains("\"summaries\"");
    }

    /// <summary>
    /// 古い records.json（EndingResult を丸ごと並べた形）から詳細ファイルを作り、records.json を概要に置き換える。
    /// 移し替えに失敗しても元の records.json は消さない。
    /// </summary>
    private static SummaryList TryMigrateLegacy(string raw)
    {
        LegacyRecordList legacy;
        try
        {
            legacy = JsonUtility.FromJson<LegacyRecordList>(raw);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RecordStore] 古い records.json の解析に失敗したため、移し替えを中止しました: {ex.Message}");
            return null;
        }

        if (legacy == null || legacy.records == null)
            return new SummaryList();

        var summaryList = new SummaryList();
        var usedIds = new HashSet<string>();

        try
        {
            Directory.CreateDirectory(DetailDirPath);

            foreach (var r in legacy.records)
            {
                if (r == null) continue;
                string id = GenerateUniqueId(r.finishedAt, usedIds);
                usedIds.Add(id);

                string detailPath = DetailFilePath(id);
                WriteAtomic(detailPath, JsonUtility.ToJson(r));
                summaryList.summaries.Add(RecordSummary.From(r, id));
            }

            // すべての詳細ファイルの書き出しに成功してから、records.json を概要に置き換える
            WriteAtomic(FilePath, JsonUtility.ToJson(summaryList));
            Debug.Log($"[RecordStore] 古い records.json（{summaryList.summaries.Count} 件）を新しい形式（概要＋詳細ファイル）に移し替えました。");
            return summaryList;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[RecordStore] 古い records.json の移し替えに失敗しました（元のファイルは残しています）: {ex.Message}");
            // 移し替えに失敗した場合でも、メモリ上では読み出せた概要を返して動作を継続する
            return summaryList;
        }
    }

    // ─── ID 生成・ユーティリティ ─────────────────────────────────

    private static string GenerateUniqueId(string finishedAt, HashSet<string> existingIds)
    {
        string baseId = FormatBaseId(finishedAt);
        string candidate = baseId;
        int suffix = 2;
        while ((existingIds != null && existingIds.Contains(candidate)) || File.Exists(DetailFilePath(candidate)))
        {
            candidate = $"{baseId}_{suffix}";
            suffix++;
        }
        return candidate;
    }

    private static string FormatBaseId(string finishedAt)
    {
        if (!string.IsNullOrWhiteSpace(finishedAt))
        {
            string[] formats =
            {
                "yyyy/MM/dd HH:mm:ss",
                "yyyy/MM/dd HH:mm",
                "yyyy-MM-dd HH:mm:ss",
                "yyyy-MM-dd HH:mm"
            };
            if (DateTime.TryParseExact(finishedAt.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ||
                DateTime.TryParse(finishedAt.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                // finishedAt に秒が含まれていない（yyyy/MM/dd HH:mm）かつ「今」と同じ分なら現在の秒を補う
                var now = DateTime.Now;
                if (dt.Second == 0 && finishedAt.Trim().Length <= 16 &&
                    dt.Year == now.Year && dt.Month == now.Month && dt.Day == now.Day &&
                    dt.Hour == now.Hour && dt.Minute == now.Minute)
                {
                    dt = new DateTime(dt.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, now.Second);
                }
                return dt.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            }
        }
        return DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
    }

    private static int CompareSummariesDesc(RecordSummary a, RecordSummary b)
    {
        if (a == null && b == null) return 0;
        if (a == null) return 1;
        if (b == null) return -1;
        int cmp = string.CompareOrdinal(b.finishedAt, a.finishedAt);
        if (cmp != 0) return cmp;
        return string.CompareOrdinal(b.id, a.id);
    }

    private static void WriteAtomic(string path, string text)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }
}
