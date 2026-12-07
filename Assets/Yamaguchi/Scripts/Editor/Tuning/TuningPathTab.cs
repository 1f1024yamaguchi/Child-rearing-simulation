using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 数値の調整ウィンドウ：タブ「進路」。
/// ・シーンの値：PathSystem（ストレス・時期の月）、TermTestSystem.failStress、ChildStatus.passLine
/// ・アセットの値：Resources/Paths/ の PathDefinition を折りたたみで編集＋AdmissionCalc による合格率の目安
/// </summary>
public class TuningPathTab : ITuningTab
{
    public string Title => "進路";

    private static readonly int[] PreviewGrades = { 40, 50, 60, 70, 80 };

    private readonly List<PathDefinition> paths = new List<PathDefinition>();
    private readonly Dictionary<PathDefinition, bool> foldouts = new Dictionary<PathDefinition, bool>();

    public void OnEnable()
    {
        ReloadPaths();
    }

    private void ReloadPaths()
    {
        paths.Clear();
        paths.AddRange(Resources.LoadAll<PathDefinition>(PathSystem.PathsResourcePath));
        paths.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : string.CompareOrdinal(a.name, b.name));
    }

    public void Draw()
    {
        DrawSceneSection();
        EditorGUILayout.Space(10);
        DrawAssetSection();
    }

    private void DrawSceneSection()
    {
        EditorGUILayout.LabelField("シーンの値（進路・学期末テスト）", EditorStyles.boldLabel);
        TuningUi.DrawSceneNotice();

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            if (!TuningSceneLookup.HasMainScene)
            {
                TuningUi.DrawMissingSceneWarning();
                return;
            }

            // PathSystem
            var pathSystem = TuningSceneLookup.PathSystem;
            EditorGUILayout.LabelField("PathSystem（ストレス・時期）", EditorStyles.boldLabel);
            if (pathSystem != null)
            {
                var so = TuningUi.GetSerializedObject(pathSystem);
                so.Update();
                TuningUi.DrawProp(so, "wishMismatchStress", "希望違いのストレス");
                TuningUi.DrawProp(so, "highSchoolFailStress", "高校不合格のストレス");
                TuningUi.DrawProp(so, "roninStress", "浪人のストレス");
                TuningUi.DrawProp(so, "repeatStress", "留年のストレス");
                TuningUi.DrawProp(so, "decideMonth", "進路を決める月（高3）");
                TuningUi.DrawProp(so, "recommendMonth", "推薦の合否の月（高3）");
                TuningUi.DrawProp(so, "examMonth", "受験の月（中3・高3・浪人）");
                so.ApplyModifiedProperties();
            }
            else
            {
                TuningUi.DrawAutoCreatedMissingNote("PathSystem", "SchoolBootstrap");
            }

            EditorGUILayout.Space(4);

            // TermTestSystem
            var termTest = TuningSceneLookup.TermTestSystem;
            EditorGUILayout.LabelField("TermTestSystem（学期末テスト）", EditorStyles.boldLabel);
            if (termTest != null)
            {
                var so = TuningUi.GetSerializedObject(termTest);
                so.Update();
                TuningUi.DrawProp(so, "failStress", "学期末テスト不合格のストレス");
                so.ApplyModifiedProperties();
            }
            else
            {
                TuningUi.DrawAutoCreatedMissingNote("TermTestSystem", "SchoolBootstrap");
            }

            EditorGUILayout.Space(4);

            // ChildStatus.passLine
            var childStatus = TuningSceneLookup.ChildStatus;
            EditorGUILayout.LabelField("ChildStatus（学期末テストの合格ライン）", EditorStyles.boldLabel);
            if (childStatus != null)
            {
                var so = TuningUi.GetSerializedObject(childStatus);
                so.Update();
                TuningUi.DrawProp(so, "passLine", "学期末テストの合格ライン");
                so.ApplyModifiedProperties();
            }
            else
            {
                EditorGUILayout.HelpBox("ChildStatus がシーンに見つかりません。", MessageType.Warning);
            }
        }
    }

    private void DrawAssetSection()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"進路アセット（Resources/{PathSystem.PathsResourcePath}/：{paths.Count}件）", EditorStyles.boldLabel);
            if (GUILayout.Button("再読み込み", EditorStyles.miniButton, GUILayout.Width(80)))
                ReloadPaths();
        }
        TuningUi.DrawAssetNotice();

        if (paths.Count == 0)
        {
            EditorGUILayout.HelpBox($"Resources/{PathSystem.PathsResourcePath} に PathDefinition アセットが見つかりません。", MessageType.Warning);
            return;
        }

        for (int i = 0; i < paths.Count; i++)
        {
            var path = paths[i];
            if (path == null) continue;

            if (!foldouts.TryGetValue(path, out bool open)) open = true;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    open = EditorGUILayout.Foldout(open, $"{path.DisplayNameOrName}（{path.kind} / {path.name}）", true, EditorStyles.foldoutHeader);
                    if (GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(44)))
                        EditorGUIUtility.PingObject(path);
                }
                foldouts[path] = open;

                if (open)
                {
                    var so = TuningUi.GetSerializedObject(path);
                    so.Update();

                    TuningUi.DrawProp(so, "displayName", "表示名");
                    TuningUi.DrawProp(so, "years", "在学年数");
                    TuningUi.DrawProp(so, "passLine", "合格ライン");

                    EditorGUILayout.LabelField("合格率の式（基準・傾き・下限・上限）", EditorStyles.miniBoldLabel);
                    using (new EditorGUI.IndentLevelScope())
                    {
                        TuningUi.DrawProp(so, "baseRate", "基準（ラインちょうど）");
                        TuningUi.DrawProp(so, "slope", "傾き（1点あたり）");
                        TuningUi.DrawProp(so, "minRate", "下限");
                        TuningUi.DrawProp(so, "maxRate", "上限");
                    }

                    TuningUi.DrawProp(so, "inSchoolPassLine", "在学中のライン（留年判定）");

                    if (path.kind == PathKind.推薦)
                    {
                        EditorGUILayout.LabelField("推薦の出願条件", EditorStyles.miniBoldLabel);
                        using (new EditorGUI.IndentLevelScope())
                        {
                            TuningUi.DrawProp(so, "requiredHobby", "必要な趣味の種類");
                            TuningUi.DrawProp(so, "requiredHobbyLevel", "必要な趣味Lv");
                            TuningUi.DrawProp(so, "requiredHyotei", "必要な評定（1〜5）");
                        }
                    }

                    so.ApplyModifiedProperties();

                    // 職業の候補は名前の一覧だけ表示する（変更は職業タブか Inspector で）
                    DrawCareerNameList(path);
                }

                // 各進路の下に「合格率の目安」を1行で出す（AdmissionCalc の既存関数を使用）
                DrawPassRatePreview(path);
            }
        }
    }

    private static void DrawCareerNameList(PathDefinition path)
    {
        var names = new List<string>();
        if (path.careers != null)
        {
            foreach (var c in path.careers)
            {
                if (c != null) names.Add(c.DisplayNameOrName);
            }
        }
        string listText = names.Count > 0 ? string.Join("・", names) : "（なし）";
        EditorGUILayout.LabelField("職業の候補", listText, EditorStyles.wordWrappedMiniLabel);
    }

    private static void DrawPassRatePreview(PathDefinition path)
    {
        if (path.kind == PathKind.就職)
        {
            float rate = AdmissionCalc.PassRate(60, path);
            EditorGUILayout.LabelField($"合格率の目安：受験なし（{Mathf.RoundToInt(rate * 100f)}%）", EditorStyles.miniLabel);
            return;
        }

        var parts = new string[PreviewGrades.Length];
        for (int i = 0; i < PreviewGrades.Length; i++)
        {
            int g = PreviewGrades[i];
            float r = AdmissionCalc.PassRate(g, path);
            string rank = AdmissionCalc.MockRank(r);
            parts[i] = $"{g}→{Mathf.RoundToInt(r * 100f)}%({rank})";
        }
        EditorGUILayout.LabelField("合格率の目安：" + string.Join(" / ", parts), EditorStyles.miniLabel);
    }
}
