using UnityEditor;
using UnityEngine;

/// <summary>育成記録（RecordStore）の確認用メニュー。</summary>
public static class RecordStoreMenu
{
    [MenuItem("子育て/セーブ/育成記録をログ")]
    private static void Log()
    {
        var list = RecordStore.LoadSummaries();
        var sb = new System.Text.StringBuilder($"[育成記録] {list.Count} 件（概要: {RecordStore.FilePath} / 詳細: {RecordStore.DetailDirPath}）\n");
        foreach (var s in list)
        {
            if (s == null) continue;
            var detail = RecordStore.LoadDetail(s.id);
            string detailInfo = detail != null
                ? $"夢「{detail.dreamName}」支援{detail.totalSupport:N0}円 月記録{(detail.record?.monthly?.rows?.Count ?? 0)}行 ログ{(detail.record?.log?.Count ?? 0)}件"
                : "（詳細読込失敗）";
            sb.AppendLine($"  [{s.id}] {s.finishedAt} {s.reason} {s.childName} {s.GetAgeText()} 職業「{s.careerName}」子育て{s.totalChildCost:N0}円 家出:{s.isRunaway} {detailInfo}");
        }
        Debug.Log(sb.ToString());
    }

    [MenuItem("子育て/セーブ/育成記録を消す")]
    private static void Delete()
    {
        if (!EditorUtility.DisplayDialog("育成記録を消す", "育成記録をすべて消します。元に戻せません。", "消す", "やめる")) return;
        RecordStore.DeleteAll();
        Debug.Log("[育成記録] 消しました。");
    }
}
