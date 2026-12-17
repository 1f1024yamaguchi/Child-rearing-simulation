using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 出番表アセット（Resources/MiniGameSchedule）の作成と、MiniGameKind との自動同期。
/// 新しいミニゲームを MiniGameKind に足してコンパイルが終わると、出番表に OFF の行が自動で増える。
/// </summary>
[InitializeOnLoad]
public static class MiniGameScheduleTools
{
    static MiniGameScheduleTools()
    {
        // アセットの読み込み中は触れないので、読み込みが終わってから
        EditorApplication.delayCall += AutoSync;
    }

    private static void AutoSync()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var table = AssetDatabase.LoadAssetAtPath<MiniGameSchedule>(MiniGameSchedule.AssetPath);
        if (table == null) return;   // アセットが無いときは、メニューかウィンドウから作る
        SyncAndReport(table);
    }

    /// <summary>MiniGameKind にあって表に無い種類を足す。足したら保存して知らせる。足した種類があれば true。</summary>
    public static bool SyncAndReport(MiniGameSchedule table)
    {
        var added = table.SyncWithKinds();
        if (added.Count == 0) return false;
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
        var sb = new StringBuilder();
        foreach (var k in added) sb.Append("「").Append(k).Append("」 ");
        Debug.LogWarning("[ミニゲーム] 新しいミニゲーム " + sb + "を出番表に OFF で足しました。" +
                         "メニュー「子育て → ミニゲーム → 確認ウィンドウ」で、いつ出すかを決めて ON にしてください。");
        return true;
    }

    /// <summary>アセットを返す。無ければ初期値で作る。</summary>
    public static MiniGameSchedule EnsureAsset()
    {
        var table = AssetDatabase.LoadAssetAtPath<MiniGameSchedule>(MiniGameSchedule.AssetPath);
        if (table != null) return table;

        string dir = System.IO.Path.GetDirectoryName(MiniGameSchedule.AssetPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(dir))
        {
            Debug.LogError("[ミニゲーム] " + dir + " がありません。出番表を作れませんでした。");
            return null;
        }
        table = ScriptableObject.CreateInstance<MiniGameSchedule>();
        table.ResetToDefault();
        AssetDatabase.CreateAsset(table, MiniGameSchedule.AssetPath);
        AssetDatabase.SaveAssets();
        MiniGameSchedule.ClearCache();
        Debug.Log("[ミニゲーム] 出番表を作りました: " + MiniGameSchedule.AssetPath);
        return table;
    }

    [MenuItem("子育て/ミニゲーム/出番表を作る・更新する")]
    private static void CreateOrUpdate()
    {
        var table = EnsureAsset();
        if (table == null) return;
        bool added = SyncAndReport(table);
        Selection.activeObject = table;
        EditorGUIUtility.PingObject(table);
        if (!added) Debug.Log("[ミニゲーム] 出番表は最新です（足りない種類はありません）。");
    }
}
