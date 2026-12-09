using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 数値の調整ウィンドウ：タブ「職業」。
/// ・Resources/Careers/ の CareerDefinition を1行1職業の表で編集（healthWeight は非表示）
/// ・各職業がどの進路の候補に入っているかを行の右に表示
/// ・再生していなくても使える「試し判定」（CareerJudge.Judge / Explain をそのまま使用）
/// </summary>
public class TuningCareerTab : ITuningTab
{
    public string Title => "職業";

    private static readonly PathKind[] JudgePathKinds =
    {
        PathKind.就職,
        PathKind.専門学校,
        PathKind.大学,
        PathKind.推薦
    };

    private readonly List<CareerDefinition> careers = new List<CareerDefinition>();
    private readonly List<PathDefinition> paths = new List<PathDefinition>();
    private readonly List<TraitDefinition> allTraits = new List<TraitDefinition>();
    private readonly HashSet<string> selectedTraitIds = new HashSet<string>();

    private Vector2 tableScroll;
    private bool showTraitsFoldout = false;
    private bool showExplainDetails = true;

    // 試し判定の入力値
    private int testGrade = 60;
    private int testHealth = 85;
    private HobbyKind testHobby = HobbyKind.なし;
    private int testHobbyLevel = 0;
    private int testFailCount = 0;

    public void OnEnable()
    {
        ReloadAll();
    }

    private void ReloadAll()
    {
        careers.Clear();
        careers.AddRange(Resources.LoadAll<CareerDefinition>(DreamSystem.CareersResourcePath));
        careers.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        paths.Clear();
        paths.AddRange(Resources.LoadAll<PathDefinition>(PathSystem.PathsResourcePath));
        paths.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : string.CompareOrdinal(a.name, b.name));

        allTraits.Clear();
        string[] guids = AssetDatabase.FindAssets("t:TraitDefinition");
        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            var t = AssetDatabase.LoadAssetAtPath<TraitDefinition>(assetPath);
            if (t != null) allTraits.Add(t);
        }
        allTraits.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
    }

    public void Draw()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"職業一覧（Resources/{DreamSystem.CareersResourcePath}/：{careers.Count}件）", EditorStyles.boldLabel);
            if (GUILayout.Button("再読み込み", EditorStyles.miniButton, GUILayout.Width(80)))
                ReloadAll();
        }
        TuningUi.DrawAssetNotice();
        EditorGUILayout.LabelField("※ 体調は条件だけに使う（点数には入れない）。", EditorStyles.wordWrappedMiniLabel);

        DrawCareerTable();

        EditorGUILayout.Space(12);
        DrawTrialJudge();
    }

    private void DrawCareerTable()
    {
        if (careers.Count == 0)
        {
            EditorGUILayout.HelpBox($"Resources/{DreamSystem.CareersResourcePath} に CareerDefinition アセットが見つかりません。", MessageType.Warning);
            return;
        }

        const float wName = 125f;
        const float wGrade = 46f;
        const float wHealth = 46f;
        const float wHobby = 80f;
        const float wHobbyLv = 52f;
        const float wFail = 48f;
        const float wGWeight = 58f;
        const float wHWeight = 58f;
        const float wEpilogue = 200f;
        const float wPaths = 120f;
        const float wPing = 40f;

        using (var sv = new EditorGUILayout.ScrollViewScope(tableScroll, EditorStyles.helpBox, GUILayout.MinHeight(240f), GUILayout.MaxHeight(400f)))
        {
            tableScroll = sv.scrollPosition;

            // ヘッダー行
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("表示名", EditorStyles.miniBoldLabel, GUILayout.Width(wName));
                EditorGUILayout.LabelField("成績", EditorStyles.miniBoldLabel, GUILayout.Width(wGrade));
                EditorGUILayout.LabelField("体調", EditorStyles.miniBoldLabel, GUILayout.Width(wHealth));
                EditorGUILayout.LabelField("趣味", EditorStyles.miniBoldLabel, GUILayout.Width(wHobby));
                EditorGUILayout.LabelField("趣味Lv", EditorStyles.miniBoldLabel, GUILayout.Width(wHobbyLv));
                EditorGUILayout.LabelField("不合格", EditorStyles.miniBoldLabel, GUILayout.Width(wFail));
                EditorGUILayout.LabelField("成績重み", EditorStyles.miniBoldLabel, GUILayout.Width(wGWeight));
                EditorGUILayout.LabelField("趣味重み", EditorStyles.miniBoldLabel, GUILayout.Width(wHWeight));
                EditorGUILayout.LabelField("エピローグ", EditorStyles.miniBoldLabel, GUILayout.Width(wEpilogue));
                EditorGUILayout.LabelField("候補の進路", EditorStyles.miniBoldLabel, GUILayout.Width(wPaths));
                GUILayout.Label("", GUILayout.Width(wPing));
            }

            // 1行1職業（体調の重み healthWeight は出さない）
            for (int i = 0; i < careers.Count; i++)
            {
                var c = careers[i];
                if (c == null) continue;

                var so = TuningUi.GetSerializedObject(c);
                so.Update();

                using (new EditorGUILayout.HorizontalScope())
                {
                    TuningUi.DrawCellProp(so, "displayName", wName);
                    TuningUi.DrawCellProp(so, "minGrade", wGrade);
                    TuningUi.DrawCellProp(so, "minHealth", wHealth);
                    TuningUi.DrawCellProp(so, "hobby", wHobby);
                    TuningUi.DrawCellProp(so, "minHobbyLevel", wHobbyLv);
                    TuningUi.DrawCellProp(so, "maxFailCount", wFail);
                    TuningUi.DrawCellProp(so, "gradeWeight", wGWeight);
                    TuningUi.DrawCellProp(so, "hobbyWeight", wHWeight);
                    TuningUi.DrawCellProp(so, "epilogue", wEpilogue);

                    string belongs = GetPathsForCareer(c);
                    if (c.isFallback)
                        belongs = string.IsNullOrEmpty(belongs) ? "（既定）" : belongs + "／既定";
                    EditorGUILayout.LabelField(belongs, EditorStyles.miniLabel, GUILayout.Width(wPaths));

                    if (GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(wPing)))
                        EditorGUIUtility.PingObject(c);
                }

                so.ApplyModifiedProperties();
            }
        }
    }

    private string GetPathsForCareer(CareerDefinition career)
    {
        var list = new List<string>();
        foreach (var p in paths)
        {
            if (p != null && p.careers != null && p.careers.Contains(career))
                list.Add(p.DisplayNameOrName);
        }
        return list.Count > 0 ? string.Join("・", list) : "—";
    }

    private void DrawTrialJudge()
    {
        EditorGUILayout.LabelField("試し判定（再生していなくても使えます）", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(
                "※ context は null で判定するため、追加条件（requirements）は満たしたものとして扱われます。",
                EditorStyles.wordWrappedMiniLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                testGrade = EditorGUILayout.IntSlider("成績", testGrade, 0, 100);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                testHealth = EditorGUILayout.IntSlider("体調", testHealth, 0, 100);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                testHobby = (HobbyKind)EditorGUILayout.EnumPopup("趣味の種類", testHobby);
                testHobbyLevel = Mathf.Max(0, EditorGUILayout.IntField("趣味Lv", testHobbyLevel));
            }
            testFailCount = Mathf.Max(0, EditorGUILayout.IntField("学期末テスト不合格回数", testFailCount));

            // 特性（任意、複数）
            showTraitsFoldout = EditorGUILayout.Foldout(showTraitsFoldout, $"特性（選択中：{selectedTraitIds.Count}個）", true);
            if (showTraitsFoldout)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    if (allTraits.Count == 0)
                    {
                        EditorGUILayout.LabelField("特性アセットが見つかりません。", EditorStyles.miniLabel);
                    }
                    else
                    {
                        foreach (var t in allTraits)
                        {
                            if (t == null || string.IsNullOrEmpty(t.id)) continue;
                            bool has = selectedTraitIds.Contains(t.id);
                            string label = string.IsNullOrEmpty(t.displayName) ? t.id : $"{t.displayName}（{t.id}）";
                            bool next = EditorGUILayout.ToggleLeft(label, has);
                            if (next && !has) selectedTraitIds.Add(t.id);
                            else if (!next && has) selectedTraitIds.Remove(t.id);
                        }
                    }
                }
            }

            showExplainDetails = EditorGUILayout.Toggle("候補ごとの点数を表示", showExplainDetails);

            EditorGUILayout.Space(6);

            // CareerJudge.Input を手で組み立て、既存の Judge / Explain をそのまま使う
            var input = new CareerJudge.Input
            {
                grade = testGrade,
                health = testHealth,
                hobby = testHobby,
                hobbyLevel = testHobbyLevel,
                failCount = testFailCount,
                traitIds = new List<string>(selectedTraitIds),
                context = null
            };

            CareerDefinition globalFallback = FindGlobalFallback();

            foreach (var kind in JudgePathKinds)
            {
                var path = paths.Find(p => p != null && p.kind == kind);
                if (path == null) continue;

                var fallback = path.fallbackCareer != null ? path.fallbackCareer : globalFallback;
                var candidates = path.careers;
                var picked = CareerJudge.Judge(candidates, fallback, input);
                string pickedName = picked != null ? picked.DisplayNameOrName : "（なし）";

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"{path.DisplayNameOrName} → {pickedName}", EditorStyles.boldLabel);
                    if (showExplainDetails)
                    {
                        string explain = CareerJudge.Explain(candidates, input);
                        EditorGUILayout.LabelField(explain.TrimEnd(), EditorStyles.wordWrappedMiniLabel);
                    }
                }
            }
        }
    }

    private CareerDefinition FindGlobalFallback()
    {
        foreach (var c in careers)
        {
            if (c != null && c.isFallback) return c;
        }
        return null;
    }
}
