using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 数値の調整ウィンドウで各タブが共用する描画小物・SerializedObject キャッシュ。
/// 値の表示と変更はすべて SerializedObject + EditorGUILayout.PropertyField を通し、
/// Undo と dirty（保存マーク）が確実に効くようにする。
/// </summary>
public static class TuningUi
{
    private static readonly Dictionary<Object, SerializedObject> Cache = new Dictionary<Object, SerializedObject>();
    private static readonly List<Object> StaleKeys = new List<Object>();

    /// <summary>シーンの値の枠に出す再生中の注意。</summary>
    public static void DrawSceneNotice()
    {
        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "再生中に変えた値は、再生を止めると戻ります。\n決めた値は再生を止めてから入れて、シーンを保存してください。",
                MessageType.Warning);
        }
    }

    /// <summary>アセットの値の枠に出す説明。</summary>
    public static void DrawAssetNotice()
    {
        EditorGUILayout.HelpBox("アセットの値は再生中に変えても残ります。", MessageType.Info);
    }

    /// <summary>本編シーンが開いていないときの案内。</summary>
    public static void DrawMissingSceneWarning()
    {
        EditorGUILayout.HelpBox(TuningSceneLookup.OpenMainSceneMessage, MessageType.Info);
    }

    /// <summary>
    /// 本編シーンは開いているが、実行時自動生成されるコンポーネントがシーンに置かれていないときの案内。
    /// </summary>
    public static void DrawAutoCreatedMissingNote(string componentName, string bootstrapName)
    {
        EditorGUILayout.HelpBox(
            $"{componentName} はシーンに置かれていません（再生時に {bootstrapName} が自動生成します）。\n" +
            "値をシーンに保存したい場合は、本編シーンの GameObject にこのコンポーネントを付けてください。",
            MessageType.None);
    }

    /// <summary>対象 Object に対応するキャッシュ済み SerializedObject を返す（破棄済みは作り直す）。</summary>
    public static SerializedObject GetSerializedObject(Object target)
    {
        if (target == null) return null;

        if (Cache.TryGetValue(target, out var so))
        {
            if (so != null && so.targetObject != null) return so;
            Cache.Remove(target);
        }

        so = new SerializedObject(target);
        Cache[target] = so;
        return so;
    }

    /// <summary>破棄された Object のキャッシュを掃除する。</summary>
    public static void PruneCache()
    {
        StaleKeys.Clear();
        foreach (var kv in Cache)
        {
            if (kv.Key == null || kv.Value == null || kv.Value.targetObject == null)
                StaleKeys.Add(kv.Key);
        }
        foreach (var k in StaleKeys) Cache.Remove(k);
    }

    /// <summary>SerializedObject から指定フィールドを PropertyField で描画する。</summary>
    public static void DrawProp(SerializedObject so, string propName, string customLabel = null)
    {
        if (so == null) return;
        var prop = so.FindProperty(propName);
        if (prop == null)
        {
            EditorGUILayout.HelpBox($"フィールド '{propName}' が見つかりません。", MessageType.Warning);
            return;
        }
        if (string.IsNullOrEmpty(customLabel))
            EditorGUILayout.PropertyField(prop, true);
        else
            EditorGUILayout.PropertyField(prop, new GUIContent(customLabel, prop.tooltip), true);
    }

    /// <summary>SerializedObject から指定フィールドをラベルなしで PropertyField 描画する（表のセル用）。</summary>
    public static void DrawCellProp(SerializedObject so, string propName, float width)
    {
        if (so == null) return;
        var prop = so.FindProperty(propName);
        if (prop == null)
        {
            EditorGUILayout.LabelField("—", GUILayout.Width(width));
            return;
        }
        EditorGUILayout.PropertyField(prop, GUIContent.none, GUILayout.Width(width));
    }
}
