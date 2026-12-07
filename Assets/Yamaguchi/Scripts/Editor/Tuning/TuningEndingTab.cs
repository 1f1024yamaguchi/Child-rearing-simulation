using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

/// <summary>
/// 数値の調整ウィンドウ：タブ「家庭の結末・リザルト」。
/// ・Resources/FamilyEndingTable.asset の familyRows / parentingRows を並べ替え可能なリストで編集
/// ・Resources/ResultTextTable.asset（段階2）の見出し・本文・副文・右上の文言を編集
/// </summary>
public class TuningEndingTab : ITuningTab
{
    public string Title => "家庭の結末・リザルト";

    private FamilyEndingTable familyTable;
    private ResultTextTable resultTextTable;

    private SerializedObject familySo;
    private ReorderableList familyRowsList;
    private ReorderableList parentingRowsList;

    private bool showFamilyRows = true;
    private bool showParentingRows = true;
    private bool showResultTexts = true;

    public void OnEnable()
    {
        ReloadAssets();
    }

    private void ReloadAssets()
    {
        familyTable = FamilyEndingTable.LoadFromResources();
        resultTextTable = ResultTextTable.LoadFromResources();
        RebuildFamilyLists();
    }

    private void RebuildFamilyLists()
    {
        familyRowsList = null;
        parentingRowsList = null;
        familySo = null;

        if (familyTable == null) return;

        familySo = TuningUi.GetSerializedObject(familyTable);
        var famProp = familySo.FindProperty("familyRows");
        var parProp = familySo.FindProperty("parentingRows");

        if (famProp != null)
            familyRowsList = CreateRowList(familySo, famProp, "家計の一文（ドラッグで並べ替え可）");
        if (parProp != null)
            parentingRowsList = CreateRowList(familySo, parProp, "子育ての一文（ドラッグで並べ替え可）");
    }

    private static ReorderableList CreateRowList(SerializedObject so, SerializedProperty listProp, string header)
    {
        var list = new ReorderableList(so, listProp, true, true, true, true);
        list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, header, EditorStyles.boldLabel);

        float lineH = EditorGUIUtility.singleLineHeight;
        list.elementHeight = lineH * 2f + 10f;

        list.drawElementCallback = (rect, index, isActive, isFocused) =>
        {
            var elem = listProp.GetArrayElementAtIndex(index);
            var condProp = elem.FindPropertyRelative("condition");
            var threshProp = elem.FindPropertyRelative("threshold");
            var textProp = elem.FindPropertyRelative("text");

            float y1 = rect.y + 3f;
            float numWidth = 44f;
            float threshLabelW = 24f;
            float threshFieldW = 70f;
            float condW = Mathf.Max(100f, rect.width - numWidth - threshLabelW - threshFieldW - 12f);

            // 1行目：番号・条件・数値 X
            EditorGUI.LabelField(new Rect(rect.x, y1, numWidth, lineH), $"#{index + 1}");
            if (condProp != null)
                EditorGUI.PropertyField(new Rect(rect.x + numWidth, y1, condW, lineH), condProp, GUIContent.none);
            EditorGUI.LabelField(new Rect(rect.x + numWidth + condW + 6f, y1, threshLabelW, lineH), "X=");
            if (threshProp != null)
                EditorGUI.PropertyField(new Rect(rect.x + numWidth + condW + threshLabelW + 6f, y1, threshFieldW, lineH), threshProp, GUIContent.none);

            // 2行目：一文
            float y2 = y1 + lineH + 3f;
            if (textProp != null)
                EditorGUI.PropertyField(new Rect(rect.x, y2, rect.width, lineH), textProp, GUIContent.none);
        };

        return list;
    }

    public void Draw()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("家庭の結末・リザルトの文言", EditorStyles.boldLabel);
            if (GUILayout.Button("再読み込み", EditorStyles.miniButton, GUILayout.Width(80)))
                ReloadAssets();
        }
        TuningUi.DrawAssetNotice();

        DrawFamilyEndingSection();
        EditorGUILayout.Space(10);
        DrawResultTextSection();
    }

    private void DrawFamilyEndingSection()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"家庭の結末（Resources/{FamilyEndingTable.ResourcePath}.asset）", EditorStyles.boldLabel);
            if (familyTable != null && GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(44)))
                EditorGUIUtility.PingObject(familyTable);
        }

        if (familyTable == null)
        {
            EditorGUILayout.HelpBox($"Resources/{FamilyEndingTable.ResourcePath}.asset が見つかりません。", MessageType.Warning);
            return;
        }

        var currentSo = TuningUi.GetSerializedObject(familyTable);
        if (familySo != currentSo || familyRowsList == null || parentingRowsList == null)
            RebuildFamilyLists();

        EditorGUILayout.LabelField("※ 上から順に見て、最初に当てはまった行が使われます。", EditorStyles.wordWrappedMiniLabel);

        familySo.Update();

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            showFamilyRows = EditorGUILayout.Foldout(showFamilyRows, "家計の一文（familyRows）", true, EditorStyles.foldoutHeader);
            if (showFamilyRows && familyRowsList != null)
                familyRowsList.DoLayoutList();

            EditorGUILayout.Space(6);

            showParentingRows = EditorGUILayout.Foldout(showParentingRows, "子育ての一文（parentingRows）", true, EditorStyles.foldoutHeader);
            if (showParentingRows && parentingRowsList != null)
                parentingRowsList.DoLayoutList();
        }

        familySo.ApplyModifiedProperties();
    }

    private void DrawResultTextSection()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"リザルトの文言（Resources/{ResultTextTable.ResourcePath}.asset）", EditorStyles.boldLabel);
            if (resultTextTable != null && GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(44)))
                EditorGUIUtility.PingObject(resultTextTable);
        }

        if (resultTextTable == null)
        {
            EditorGUILayout.HelpBox($"Resources/{ResultTextTable.ResourcePath}.asset が見つかりません。メニュー「子育て/リザルトの文言」から作成してください。", MessageType.Warning);
            return;
        }

        EditorGUILayout.HelpBox(
            "使える置き換え文字：\n" +
            "{name}＝子の名前 ／ {career}＝職業名 ／ {age}＝年齢（○歳○か月） ／ {days}＝継続日数・赤字月数 ／ {value}＝最後のストレス・不足額（破綻時は3桁区切り）",
            MessageType.None);

        var so = TuningUi.GetSerializedObject(resultTextTable);
        so.Update();

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            showResultTexts = EditorGUILayout.Foldout(showResultTexts, "リザルト画面の見出し・本文・副文・右上", true, EditorStyles.foldoutHeader);
            if (showResultTexts)
            {
                EditorGUILayout.LabelField("見出し", EditorStyles.miniBoldLabel);
                TuningUi.DrawProp(so, "headingGoal", "巣立ちの見出し");
                TuningUi.DrawProp(so, "headingRunaway", "家出の見出し");
                TuningUi.DrawProp(so, "headingBankrupt", "家計破綻の見出し");

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("巣立ち", EditorStyles.miniBoldLabel);
                TuningUi.DrawProp(so, "goalMainWithCareer", "本文（職業あり）");
                TuningUi.DrawProp(so, "goalMainNoCareer", "本文（職業なし）");
                TuningUi.DrawProp(so, "goalSub", "副文");

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("家出", EditorStyles.miniBoldLabel);
                TuningUi.DrawProp(so, "runawayMain", "本文");
                TuningUi.DrawProp(so, "runawaySub", "副文");

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("家計破綻", EditorStyles.miniBoldLabel);
                TuningUi.DrawProp(so, "bankruptMain", "本文");
                TuningUi.DrawProp(so, "bankruptSub", "副文");

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("右上", EditorStyles.miniBoldLabel);
                TuningUi.DrawProp(so, "cornerGoal", "巣立ちの右上");
                TuningUi.DrawProp(so, "cornerOther", "家出・破綻の右上");
            }
        }

        so.ApplyModifiedProperties();
    }
}
