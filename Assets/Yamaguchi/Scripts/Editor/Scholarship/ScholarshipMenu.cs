using UnityEditor;
using UnityEngine;

/// <summary>
/// 奨学金（S2）のメニュー。設定アセットを作るだけ。
/// 返済と家計の判定の確認は ScholarshipToolWindow（メニュー「子育て/奨学金/確認ツール」）で行う。
/// </summary>
public static class ScholarshipMenu
{
    private const string AssetPath = "Assets/Yamaguchi/Resources/ScholarshipConfig.asset";

    [MenuItem("子育て/奨学金/設定アセットを作る")]
    public static void CreateConfig()
    {
        var existing = AssetDatabase.LoadAssetAtPath<ScholarshipConfig>(AssetPath);
        if (existing != null)
        {
            Debug.Log($"[奨学金] 設定アセットはもうあります：{AssetPath}");
            Selection.activeObject = existing;
            return;
        }
        var c = ScriptableObject.CreateInstance<ScholarshipConfig>();
        AssetDatabase.CreateAsset(c, AssetPath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = c;
        Debug.Log($"[奨学金] 設定アセットを作りました：{AssetPath}");
    }
}
