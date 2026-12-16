using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

/// <summary>
/// 数値の調整ウィンドウ：タブ「専門学校の学費」（ADR 0062）。
/// Resources/SenmonFeeTable.asset の職業ごとの入学金・学費・出典を表で編集する。
/// 0（未入力）の欄は、支出アセット（Expense_SenmonEntrance / Expense_SenmonTuition）の額＝全分野の平均を使う。
/// </summary>
public class TuningSenmonFeeTab : ITuningTab
{
    public string Title => "専門学校の学費";

    private const string AssetPath = "Assets/Yamaguchi/Resources/SenmonFeeTable.asset";
    private const string SenmonPathId = "senmon";

    private SenmonFeeTable table;
    private SerializedObject so;
    private ReorderableList list;
    private Vector2 scroll;

    private ExpenseItem entranceItem;
    private ExpenseItem tuitionItem;
    private int avgEntrance;
    private int avgTuitionPerYear;

    public void OnEnable() => Reload();

    private void Reload()
    {
        table = AssetDatabase.LoadAssetAtPath<SenmonFeeTable>(AssetPath);
        if (table == null) table = Resources.Load<SenmonFeeTable>("SenmonFeeTable");
        so = table != null ? TuningUi.GetSerializedObject(table) : null;
        list = so != null ? BuildList() : null;
        LoadAverages();
    }

    private void LoadAverages()
    {
        entranceItem = null; tuitionItem = null; avgEntrance = 0; avgTuitionPerYear = 0;
        string entId = table != null ? table.entranceExpenseId : "senmon_entrance";
        string tuiId = table != null ? table.tuitionExpenseId : "senmon_tuition";
        foreach (var guid in AssetDatabase.FindAssets("t:ExpenseItem"))
        {
            var item = AssetDatabase.LoadAssetAtPath<ExpenseItem>(AssetDatabase.GUIDToAssetPath(guid));
            if (item == null) continue;
            if (item.id == entId) entranceItem = item;
            if (item.id == tuiId) tuitionItem = item;
        }
        avgEntrance = FirstTierCost(entranceItem);
        int perPayment = FirstTierCost(tuitionItem);
        avgTuitionPerYear = perPayment * (table != null ? Mathf.Max(1, table.tuitionPaymentsPerYear) : 2);
    }

    private static int FirstTierCost(ExpenseItem item)
    {
        if (item == null || item.tiers == null) return 0;
        foreach (var t in item.tiers) if (t != null && t.monthlyCost > 0) return t.monthlyCost;
        return 0;
    }

    private ReorderableList BuildList()
    {
        var rowsProp = so.FindProperty("rows");
        var l = new ReorderableList(so, rowsProp, true, true, true, true);
        float h = EditorGUIUtility.singleLineHeight;
        l.elementHeight = h * 2f + 10f;
        l.drawHeaderCallback = rect =>
        {
            float x = rect.x + 14f;
            EditorGUI.LabelField(new Rect(x, rect.y, 150, h), "職業（夢）");
            EditorGUI.LabelField(new Rect(x + 154, rect.y, 110, h), "分野");
            EditorGUI.LabelField(new Rect(x + 268, rect.y, 90, h), "入学金（円）");
            EditorGUI.LabelField(new Rect(x + 362, rect.y, 100, h), "学費／年（円）");
            EditorGUI.LabelField(new Rect(x + 466, rect.y, 260, h), "実際に引く額");
        };
        l.drawElementCallback = (rect, index, active, focused) =>
        {
            var e = rowsProp.GetArrayElementAtIndex(index);
            float y = rect.y + 3f;
            EditorGUI.PropertyField(new Rect(rect.x, y, 150, h), e.FindPropertyRelative("career"), GUIContent.none);
            EditorGUI.PropertyField(new Rect(rect.x + 154, y, 110, h), e.FindPropertyRelative("fieldName"), GUIContent.none);
            var ent = e.FindPropertyRelative("entranceFee");
            var tui = e.FindPropertyRelative("tuitionPerYear");
            EditorGUI.PropertyField(new Rect(rect.x + 268, y, 90, h), ent, GUIContent.none);
            EditorGUI.PropertyField(new Rect(rect.x + 362, y, 100, h), tui, GUIContent.none);

            string entText = ent.intValue > 0 ? $"{ent.intValue:N0}" : $"平均 {avgEntrance:N0}";
            int tuiYear = tui.intValue > 0 ? tui.intValue : avgTuitionPerYear;
            int pays = Mathf.Max(1, table.tuitionPaymentsPerYear);
            string tuiText = (tui.intValue > 0 ? "" : "平均 ") + $"{tuiYear / pays:N0}×{pays}回";
            EditorGUI.LabelField(new Rect(rect.x + 466, y, rect.width - 466, h), $"入学金 {entText}／学費 {tuiText}", EditorStyles.miniLabel);

            float y2 = y + h + 3f;
            EditorGUI.LabelField(new Rect(rect.x, y2, 40, h), "出典");
            var src = e.FindPropertyRelative("source");
            EditorGUI.BeginChangeCheck();
            string sv = EditorGUI.TextField(new Rect(rect.x + 44, y2, rect.width - 44, h), src.stringValue);
            if (EditorGUI.EndChangeCheck()) src.stringValue = sv;
        };
        l.onAddCallback = rl =>
        {
            rowsProp.arraySize++;
            var e = rowsProp.GetArrayElementAtIndex(rowsProp.arraySize - 1);
            e.FindPropertyRelative("career").objectReferenceValue = null;
            e.FindPropertyRelative("fieldName").stringValue = "";
            e.FindPropertyRelative("entranceFee").intValue = 0;
            e.FindPropertyRelative("tuitionPerYear").intValue = 0;
            e.FindPropertyRelative("source").stringValue = "";
        };
        return l;
    }

    public void Draw()
    {
        EditorGUILayout.HelpBox(
            "専門学校の入学金・学費を、子どもの夢（職業）ごとに決める表です。\n" +
            "・0 の欄は「全分野の平均」を使います（夢が無い・表に無い職業も平均）。\n" +
            "・学費は1年分を入れます。前期・後期に半分ずつ引きます（1年目の前期は合格した年の3月）。\n" +
            "・調べた値には「出典」を書いてください。空の行は未確認の値として警告が出ます。",
            MessageType.Info);
        TuningUi.DrawAssetNotice();

        if (table == null)
        {
            EditorGUILayout.HelpBox($"{AssetPath} がありません。", MessageType.Warning);
            if (GUILayout.Button("学費表を作る（専門学校の職業の行を入れる）")) CreateAsset();
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("全分野の平均（支出アセットの額）", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"入学金 {avgEntrance:N0}円／学費 年 {avgTuitionPerYear:N0}円");
            if (entranceItem != null && GUILayout.Button("入学金の支出を選ぶ", GUILayout.Width(130))) Selection.activeObject = entranceItem;
            if (tuitionItem != null && GUILayout.Button("学費の支出を選ぶ", GUILayout.Width(120))) Selection.activeObject = tuitionItem;
        }
        if (entranceItem == null || tuitionItem == null)
            EditorGUILayout.HelpBox("専門学校の入学金・学費の支出アセットが見つかりません（id を確認してください）。", MessageType.Warning);

        EditorGUILayout.Space();
        so.Update();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        list.DoLayoutList();
        EditorGUILayout.EndScrollView();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("専門学校の職業で、表に無いものを足す")) AddMissingSenmonCareers();
            if (GUILayout.Button("アセットを選ぶ", GUILayout.Width(110))) Selection.activeObject = table;
            if (GUILayout.Button("読み直す", GUILayout.Width(80))) { Reload(); return; }
        }
        so.ApplyModifiedProperties();

        DrawWarnings();
        DrawPlayModeInfo();
    }

    private void DrawWarnings()
    {
        var seen = new HashSet<CareerDefinition>();
        var senmonCareers = SenmonCareers();
        var msgs = new List<string>();
        for (int i = 0; i < table.rows.Count; i++)
        {
            var r = table.rows[i];
            if (r == null) continue;
            string name = r.career != null ? r.career.DisplayNameOrName : $"#{i + 1}";
            if (r.career == null) { msgs.Add($"#{i + 1}：職業が空です（この行は使われません）"); continue; }
            if (!seen.Add(r.career)) msgs.Add($"{name}：同じ職業が2行あります（上の行を使います）");
            if ((r.entranceFee > 0 || r.tuitionPerYear > 0) && string.IsNullOrWhiteSpace(r.source)) msgs.Add($"{name}：額を入れていますが、出典が空です");
            if (senmonCareers.Count > 0 && !senmonCareers.Contains(r.career)) msgs.Add($"{name}：専門学校の職業の候補（Path_senmon）に入っていません。夢がこの職業で専門学校に進めば使われます");
        }
        if (msgs.Count > 0) EditorGUILayout.HelpBox(string.Join("\n", msgs), MessageType.Warning);
    }

    private void DrawPlayModeInfo()
    {
        if (!Application.isPlaying) return;
        var dream = DreamSystem.I != null ? DreamSystem.I.Dream : null;
        string dreamName = dream != null ? dream.DisplayNameOrName : "（まだ無い）";
        int ent = 0, tui = 0;
        bool e = entranceItem != null && table.TryGetAmount(entranceItem, dream, out ent);
        bool t = tuitionItem != null && table.TryGetAmount(tuitionItem, dream, out tui);
        EditorGUILayout.HelpBox(
            $"再生中：いまの夢＝{dreamName}\n" +
            $"引く額：入学金 {(e ? ent : avgEntrance):N0}円{(e ? "" : "（平均）")}／学費 1回 {(t ? tui : avgTuitionPerYear / Mathf.Max(1, table.tuitionPaymentsPerYear)):N0}円{(t ? "" : "（平均）")}",
            MessageType.None);
    }

    private static List<CareerDefinition> SenmonCareers()
    {
        var result = new List<CareerDefinition>();
        foreach (var p in Resources.LoadAll<PathDefinition>("Paths"))
        {
            if (p == null || p.id != SenmonPathId || p.careers == null) continue;
            foreach (var c in p.careers) if (c != null && !result.Contains(c)) result.Add(c);
        }
        return result;
    }

    private void AddMissingSenmonCareers()
    {
        Undo.RecordObject(table, "専門学校の職業を足す");
        foreach (var c in SenmonCareers())
        {
            if (table.RowFor(c) != null) continue;
            table.rows.Add(new SenmonFeeTable.Row { career = c });
        }
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
        Reload();
    }

    private void CreateAsset()
    {
        var t = ScriptableObject.CreateInstance<SenmonFeeTable>();
        foreach (var c in SenmonCareers()) t.rows.Add(new SenmonFeeTable.Row { career = c });
        AssetDatabase.CreateAsset(t, AssetPath);
        AssetDatabase.SaveAssets();
        Reload();
    }
}
