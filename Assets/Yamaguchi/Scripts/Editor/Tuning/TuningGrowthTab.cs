using UnityEditor;
using UnityEngine;

/// <summary>
/// 数値の調整ウィンドウ：タブ「成長・家出」。
/// ・上に「勉強⇔遊び・親の働き方が真ん中のときの、子ストレスの1日の増え方」を計算して表示
/// ・シーンの値：ChildGrowthSystem（見出しごとに折りたたみ）、RunawayWatcher、BankruptcyWatcher、DreamSystem
/// </summary>
public class TuningGrowthTab : ITuningTab
{
    public string Title => "成長・家出";

    private bool foldRef = false;
    private bool foldGrade = true;
    private bool foldHobby = true;
    private bool foldStress = true;
    private bool foldHealth = true;

    public void OnEnable()
    {
    }

    public void Draw()
    {
        EditorGUILayout.LabelField("シーンの値（成長・家出・家計破綻・将来の夢）", EditorStyles.boldLabel);
        TuningUi.DrawSceneNotice();

        if (!TuningSceneLookup.HasMainScene)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                TuningUi.DrawMissingSceneWarning();
            }
            return;
        }

        var growth = TuningSceneLookup.ChildGrowthSystem;
        var runaway = TuningSceneLookup.RunawayWatcher;
        var bankrupt = TuningSceneLookup.BankruptcyWatcher;
        var dream = TuningSceneLookup.DreamSystem;
        var child = TuningSceneLookup.ChildStatus;

        // 上に「真ん中のときの1日の子ストレス増え方」の目安を表示
        DrawCenterStressPreview(growth, runaway, child);

        EditorGUILayout.Space(6);
        DrawChildGrowth(growth);
        EditorGUILayout.Space(6);
        DrawRunaway(runaway);
        EditorGUILayout.Space(6);
        DrawBankruptcy(bankrupt);
        EditorGUILayout.Space(6);
        DrawDream(dream);
    }

    private static void DrawCenterStressPreview(ChildGrowthSystem growth, RunawayWatcher runaway, ChildStatus child)
    {
        if (growth == null) return;

        var so = TuningUi.GetSerializedObject(growth);
        so.Update();

        float atStudy = GetFloat(so, "stressPerDayAtStudy", 5f);
        float atPlay = GetFloat(so, "stressPerDayAtPlay", -5f);
        float parentLife = GetFloat(so, "stressPerDayParentLife", -1f);
        float parentWork = GetFloat(so, "stressPerDayParentWork", 2f);

        // 勉強⇔遊び b=0.5、親の働き方 w=0.5 のときの1日の増え方（親の平均ストレスによる上乗せは除く）
        float dailyDelta = Mathf.Lerp(atStudy, atPlay, 0.5f) + Mathf.Lerp(parentLife, parentWork, 0.5f);

        float limitStress = 91f;
        if (runaway != null)
        {
            var rSo = TuningUi.GetSerializedObject(runaway);
            rSo.Update();
            limitStress = GetFloat(rSo, "limitStress", 91f);
        }

        float startStress = 30f;
        if (child != null)
        {
            var cSo = TuningUi.GetSerializedObject(child);
            cSo.Update();
            startStress = GetFloat(cSo, "stress", 30f);
        }

        string sign = dailyDelta >= 0f ? "+" : "";
        string reachText;
        if (dailyDelta > 0.0001f)
        {
            float remain = Mathf.Max(0f, limitStress - startStress);
            int daysToLimit = Mathf.CeilToInt(remain / dailyDelta);
            reachText = $"スライダーを触らないと、ストレス {startStress:0.#} → 限界 {limitStress:0.#} に約 {daysToLimit}日 で到達します。";
        }
        else
        {
            reachText = "増えないため、スライダーを触らなくても限界には届きません。";
        }

        EditorGUILayout.HelpBox(
            $"勉強⇔遊び・親の働き方が真ん中（0.5）のときの子ストレス変化：{sign}{dailyDelta:0.##} / 日（親ストレス過負荷の上乗せ除く）\n{reachText}",
            MessageType.Info);
    }

    private void DrawChildGrowth(ChildGrowthSystem growth)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("ChildGrowthSystem（毎日の成長・ストレス・体調）", EditorStyles.boldLabel);
                if (growth != null && GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(44)))
                    EditorGUIUtility.PingObject(growth);
            }

            if (growth == null)
            {
                EditorGUILayout.HelpBox("ChildGrowthSystem がシーンに見つかりません。", MessageType.Warning);
                return;
            }

            var so = TuningUi.GetSerializedObject(growth);
            so.Update();

            foldRef = EditorGUILayout.Foldout(foldRef, "参照", true);
            if (foldRef)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    TuningUi.DrawProp(so, "child", "子どものステータス");
                }
            }

            foldGrade = EditorGUILayout.Foldout(foldGrade, "成績 Lerp係数（1ヶ月あたり）", true);
            if (foldGrade)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    TuningUi.DrawProp(so, "gradeAtStudy", "勉強寄り (b=0)");
                    TuningUi.DrawProp(so, "gradePerMonthAtPlay", "遊び寄り (b=1)");
                    TuningUi.DrawProp(so, "minHealthGradeFactor", "体調0時の伸び倍率下限");
                    TuningUi.DrawProp(so, "gradeParentLife", "親ライフ寄り (w=0)");
                    TuningUi.DrawProp(so, "gradeParentWork", "親ワーク寄り (w=1)");
                }
            }

            foldHobby = EditorGUILayout.Foldout(foldHobby, "趣味経験値（1ヶ月あたり）", true);
            if (foldHobby)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    TuningUi.DrawProp(so, "hobbyExpAtStudy", "勉強寄り (b=0)");
                    TuningUi.DrawProp(so, "hobbyExpAtPlay", "遊び寄り (b=1)");
                    TuningUi.DrawProp(so, "hobbyExpParentLife", "親ライフ寄り (w=0)");
                    TuningUi.DrawProp(so, "hobbyExpParentWork", "親ワーク寄り (w=1)");
                }
            }

            foldStress = EditorGUILayout.Foldout(foldStress, "ストレス Lerp係数（1日あたり）", true);
            if (foldStress)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    TuningUi.DrawProp(so, "stressPerDayAtStudy", "勉強寄り (b=0)");
                    TuningUi.DrawProp(so, "stressPerDayAtPlay", "遊び寄り (b=1)");
                    TuningUi.DrawProp(so, "stressPerDayParentLife", "親ライフ寄り (w=0)");
                    TuningUi.DrawProp(so, "stressPerDayParentWork", "親ワーク寄り (w=1)");
                    TuningUi.DrawProp(so, "stressPerDayParentOverloadBonus", "親過負荷時の追加分");
                    TuningUi.DrawProp(so, "parentStressOverloadThreshold", "親過負荷の閾値");
                }
            }

            foldHealth = EditorGUILayout.Foldout(foldHealth, "体調（1ヶ月あたり）", true);
            if (foldHealth)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    TuningUi.DrawProp(so, "initialHealth", "ゲーム開始時の体調");
                    TuningUi.DrawProp(so, "healthTargetAtBirth", "0歳時の目標体調");
                    TuningUi.DrawProp(so, "healthTargetStable", "安定後の目標体調");
                    TuningUi.DrawProp(so, "healthStableAgeYears", "安定に届く歳");
                    TuningUi.DrawProp(so, "healthRecovery", "自然回復量（月あたり）");
                    TuningUi.DrawProp(so, "healthStressPenalty", "高ストレス時のペナルティ（月あたり）");
                    TuningUi.DrawProp(so, "childStressHealthThreshold", "体調低下を始める子ストレス閾値");
                }
            }

            so.ApplyModifiedProperties();
        }
    }

    private static void DrawRunaway(RunawayWatcher runaway)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("RunawayWatcher（家出判定）", EditorStyles.boldLabel);
                if (runaway != null && GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(44)))
                    EditorGUIUtility.PingObject(runaway);
            }

            if (runaway == null)
            {
                EditorGUILayout.HelpBox("RunawayWatcher がシーンに見つかりません。", MessageType.Warning);
                return;
            }

            var so = TuningUi.GetSerializedObject(runaway);
            so.Update();
            TuningUi.DrawProp(so, "limitStress", "限界ストレス");
            TuningUi.DrawProp(so, "runawayDays", "家出までの日数");
            TuningUi.DrawProp(so, "activeFromAge", "判定を始める歳");
            TuningUi.DrawProp(so, "activeFromMonth", "判定を始める月");
            so.ApplyModifiedProperties();
        }
    }

    private static void DrawBankruptcy(BankruptcyWatcher bankrupt)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("BankruptcyWatcher（家計破綻）", EditorStyles.boldLabel);
                if (bankrupt != null && GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(44)))
                    EditorGUIUtility.PingObject(bankrupt);
            }

            if (bankrupt == null)
            {
                EditorGUILayout.HelpBox("BankruptcyWatcher がシーンに見つかりません。", MessageType.Warning);
                return;
            }

            var so = TuningUi.GetSerializedObject(bankrupt);
            so.Update();
            TuningUi.DrawProp(so, "maxDeficitMonths", "破綻までの連続赤字月数");
            so.ApplyModifiedProperties();
        }
    }

    private static void DrawDream(DreamSystem dream)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("DreamSystem（将来の夢を決める日）", EditorStyles.boldLabel);
                if (dream != null && GUILayout.Button("選択", EditorStyles.miniButton, GUILayout.Width(44)))
                    EditorGUIUtility.PingObject(dream);
            }

            if (dream == null)
            {
                TuningUi.DrawAutoCreatedMissingNote("DreamSystem", "StoryBootstrap");
                return;
            }

            var so = TuningUi.GetSerializedObject(dream);
            so.Update();
            TuningUi.DrawProp(so, "decideAgeYears", "夢を決める歳");
            TuningUi.DrawProp(so, "decideMonth", "夢を決める月");
            TuningUi.DrawProp(so, "decideDay", "夢を決める日");
            so.ApplyModifiedProperties();
        }
    }

    private static float GetFloat(SerializedObject so, string propName, float fallback)
    {
        var p = so != null ? so.FindProperty(propName) : null;
        return p != null ? p.floatValue : fallback;
    }
}
