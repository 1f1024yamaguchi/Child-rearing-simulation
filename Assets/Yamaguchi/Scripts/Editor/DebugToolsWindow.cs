using UnityEditor;
using UnityEngine;

/// <summary>
/// メニュー「子育て → デバッグツール」。再生中に使う。
/// ・全部オート：判断画面（食事・イベント・税金・赤字警告・ミニゲーム）と支援制度の申請を自動で行う
/// ・ジャンプ：指定した年齢まで、毎日の処理を全部通しながら早送りする
/// 中身の処理は DebugAutoPilot / DebugTimeJump が持つ。このウィンドウは表示と操作だけ。
/// </summary>
public class DebugToolsWindow : EditorWindow
{
    private int targetYear = 10;
    private int targetMonth = 1;
    private int targetDay = 1;
    private Vector2 scrollPos;

    private static readonly int[] PresetYears = { 1, 3, 6, 10, 12, 15, 18 };

    [MenuItem("子育て/デバッグツール")]
    private static void Open()
    {
        var w = GetWindow<DebugToolsWindow>("デバッグツール");
        w.minSize = new Vector2(320f, 440f);
    }

    // 再生中は進み具合が変わるので、定期的に描き直す
    private void OnInspectorUpdate()
    {
        if (Application.isPlaying) Repaint();
    }

    private void OnGUI()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("本編シーンを再生すると使えます。", MessageType.Info);
            return;
        }

        var gs = GameState.I;
        if (gs == null)
        {
            EditorGUILayout.HelpBox("GameState が見つかりません。本編シーン（GameManager のあるシーン）を再生してください。", MessageType.Warning);
            return;
        }

        DebugTools.Ensure();
        var pilot = DebugAutoPilot.I;
        var jump = DebugTimeJump.I;
        var stressCap = DebugStressCap.I;

        using (var sv = new EditorGUILayout.ScrollViewScope(scrollPos))
        {
            scrollPos = sv.scrollPosition;

            DrawStatus(gs);
            EditorGUILayout.Space(8);
            DrawGuards(pilot, stressCap);
            EditorGUILayout.Space(8);
            DrawAuto(pilot);
            EditorGUILayout.Space(8);
            DrawPathScenario(gs, jump, pilot);
            EditorGUILayout.Space(8);
            DrawJump(gs, jump);
        }
    }

    private void DrawStatus(GameState gs)
    {
        EditorGUILayout.LabelField("いま", EditorStyles.boldLabel);
        var clock = GameClock.I;
        string run = clock == null ? "?" : clock.IsRunning ? "進行中" : $"停止中（止めている画面 {clock.PauseRequests}）";
        EditorGUILayout.LabelField("日付", GameDate.Format(gs.AgeDays));
        EditorGUILayout.LabelField("お金", $"{gs.Money:N0} 円");
        EditorGUILayout.LabelField("時間", run);
        if (gs.IsGameOver) EditorGUILayout.HelpBox("ゲームは終了しています。", MessageType.Warning);
    }


    private void DrawGuards(DebugAutoPilot pilot, DebugStressCap stressCap)
    {
        EditorGUILayout.LabelField("終わり方を止める", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            DebugEndGuard.BlockRunaway = EditorGUILayout.Toggle(
                new GUIContent("家出を止める", "ON の間、子どものストレスが限界で規定日数に達しても家出でゲーム終了にしません（警告表示は残ります）"),
                DebugEndGuard.BlockRunaway);

            DebugEndGuard.BlockBankrupt = EditorGUILayout.Toggle(
                new GUIContent("家計破綻を止める", "ON の間、連続赤字が規定月数に達しても家計破綻でゲーム終了にしません（赤字の警告は出ます）"),
                DebugEndGuard.BlockBankrupt);

            if (stressCap != null)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    stressCap.Enabled = EditorGUILayout.Toggle(
                        new GUIContent("子ストレスの上限", "ON の間、毎日子どものストレスが指定した上限を超えないよう抑えます（既定 80）"),
                        stressCap.Enabled);
                    using (new EditorGUI.DisabledScope(!stressCap.Enabled))
                    {
                        stressCap.Cap = Mathf.Clamp(EditorGUILayout.IntField(stressCap.Cap, GUILayout.Width(45)), 0, 100);
                    }
                }
            }

            if (pilot != null)
            {
                pilot.ManualPath = EditorGUILayout.Toggle(
                    new GUIContent("進路の画面はオートにしない", "ON の間、オートやジャンプ中でも進路パネルを自動で処理せず、プレイヤーの選択を待ちます"),
                    pilot.ManualPath);
            }

            EditorGUILayout.LabelField("再生を止めると全部 OFF に戻ります。", EditorStyles.wordWrappedMiniLabel);
        }
    }

    private void DrawAuto(DebugAutoPilot pilot)
    {
        EditorGUILayout.LabelField("全部オート", EditorStyles.boldLabel);
        pilot.AutoEnabled = EditorGUILayout.Toggle("オート", pilot.AutoEnabled);
        using (new EditorGUI.IndentLevelScope())
        {
            pilot.EventChoice = (DebugDialogResolver.ChoicePolicy)EditorGUILayout.EnumPopup("イベントの選択肢", pilot.EventChoice);
            pilot.AutoApplySupports = EditorGUILayout.Toggle("支援制度を自動申請", pilot.AutoApplySupports);
            using (new EditorGUI.DisabledScope(!pilot.AutoApplySupports))
            {
                pilot.IncludeWorkModeSchemes = EditorGUILayout.Toggle(new GUIContent("育休・時短も申請", "親の働き方が変わる制度も申請する"), pilot.IncludeWorkModeSchemes);
            }
        }
        EditorGUILayout.LabelField("処理した画面", $"{pilot.ResolvedCount} 回　／　制度の操作 {pilot.SupportActionCount} 回");
        EditorGUILayout.HelpBox("食事＝先月と同じ（初回は普通）、税金＝提出、赤字警告＝閉じる、ミニゲーム＝スキップ（効果なし）。", MessageType.None);

        DrawFixedChoices(pilot);
    }

    // ─── 選択肢の固定 ─────────────────────────────────────────────
    // 表は EditorPrefs に保存し、再生のたびに DebugAutoPilot へ入れ直す（再生を止めても消えない）。
    // イベントと選択肢はドロップダウンで選ぶ（ID の打ち間違いで黙って効かない、を防ぐ）。

    private const string FixedChoicesPrefKey = "Kosodate.Debug.FixedChoices";

    [System.Serializable]
    private class FixedChoiceSave
    {
        public System.Collections.Generic.List<DebugAutoPilot.FixedChoiceEntry> entries =
            new System.Collections.Generic.List<DebugAutoPilot.FixedChoiceEntry>();
    }

    private int loadedPilotId;              // どの DebugAutoPilot に読み込み済みか（再生のたびに作り直されるため）
    private int pickEventIndex = -1;
    private int pickChoiceIndex;

    /// 保存してある表を、この再生の DebugAutoPilot に入れる（再生ごとに1回）。
    private void LoadFixedChoicesInto(DebugAutoPilot pilot)
    {
        if (pilot == null || loadedPilotId == pilot.GetInstanceID()) return;
        loadedPilotId = pilot.GetInstanceID();

        pilot.ClearAllFixedChoices();
        string json = EditorPrefs.GetString(FixedChoicesPrefKey, "");
        if (string.IsNullOrEmpty(json)) return;
        var data = JsonUtility.FromJson<FixedChoiceSave>(json);
        if (data?.entries == null) return;
        foreach (var e in data.entries)
            if (e != null) pilot.SetFixedChoice(e.eventId, e.choiceId);
    }

    private static void SaveFixedChoices(DebugAutoPilot pilot)
    {
        var data = new FixedChoiceSave();
        foreach (var e in pilot.FixedChoices)
            data.entries.Add(new DebugAutoPilot.FixedChoiceEntry { eventId = e.eventId, choiceId = e.choiceId });
        EditorPrefs.SetString(FixedChoicesPrefKey, JsonUtility.ToJson(data));
    }

    private static string EventTitleOf(string eventId)
    {
        foreach (var e in EventRegistry.All())
            if (e != null && e.id == eventId) return string.IsNullOrEmpty(e.title) ? e.name : e.title;
        return null;
    }

    private static string ChoiceLabelOf(string eventId, string choiceId)
    {
        foreach (var e in EventRegistry.All())
        {
            if (e == null || e.id != eventId || e.choices == null) continue;
            for (int i = 0; i < e.choices.Count; i++)
            {
                var c = e.choices[i];
                if (c != null && c.GetOrFallbackId(i) == choiceId) return c.label;
            }
        }
        return null;
    }

    private void DrawFixedChoices(DebugAutoPilot pilot)
    {
        LoadFixedChoicesInto(pilot);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"選択肢の固定（{pilot.FixedChoices.Count}件）", EditorStyles.boldLabel);
                if (pilot.FixedChoices.Count > 0 && GUILayout.Button("全解除", EditorStyles.miniButton, GUILayout.Width(60)))
                {
                    pilot.ClearAllFixedChoices();
                    SaveFixedChoices(pilot);
                }
            }
            EditorGUILayout.LabelField("オートのとき、このイベントでは必ずこの選択肢を選びます（再生を止めても残ります）。", EditorStyles.wordWrappedMiniLabel);

            for (int i = 0; i < pilot.FixedChoices.Count; i++)
            {
                var entry = pilot.FixedChoices[i];
                string title = EventTitleOf(entry.eventId);
                string label = ChoiceLabelOf(entry.eventId, entry.choiceId);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (title == null || label == null)
                    {
                        // イベントか選択肢が見つからない（ID が変わった・消えた）
                        var red = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Color.red } };
                        EditorGUILayout.LabelField($"⚠ {entry.eventId} → {entry.choiceId}（見つかりません。効きません）", red);
                    }
                    else
                    {
                        EditorGUILayout.LabelField($"{title} → {label}", EditorStyles.miniLabel);
                    }
                    if (GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(24)))
                    {
                        pilot.ClearFixedChoice(entry.eventId);
                        SaveFixedChoices(pilot);
                        break;
                    }
                }
            }

            // 追加：イベント → 選択肢 をドロップダウンで選ぶ
            var events = EventRegistry.All().FindAll(e => e != null && e.choices != null && e.choices.Count > 0);
            if (events.Count == 0)
            {
                EditorGUILayout.LabelField("選択肢のあるイベントがありません。", EditorStyles.miniLabel);
                return;
            }
            var eventNames = new string[events.Count];
            for (int i = 0; i < events.Count; i++)
                eventNames[i] = (string.IsNullOrEmpty(events[i].title) ? events[i].name : events[i].title).Replace('/', '／');

            using (new EditorGUILayout.HorizontalScope())
            {
                int ev = EditorGUILayout.Popup(pickEventIndex, eventNames);
                if (ev != pickEventIndex) { pickEventIndex = ev; pickChoiceIndex = 0; }

                var picked = (pickEventIndex >= 0 && pickEventIndex < events.Count) ? events[pickEventIndex] : null;
                string[] choiceNames = new string[picked != null ? picked.choices.Count : 0];
                for (int i = 0; i < choiceNames.Length; i++)
                {
                    var c = picked.choices[i];
                    choiceNames[i] = (c != null ? c.label : "（空）").Replace('/', '／');
                }
                using (new EditorGUI.DisabledScope(picked == null))
                {
                    pickChoiceIndex = EditorGUILayout.Popup(pickChoiceIndex, choiceNames, GUILayout.Width(110));
                    if (GUILayout.Button("固定を追加", EditorStyles.miniButton, GUILayout.Width(70)) &&
                        picked != null && pickChoiceIndex >= 0 && pickChoiceIndex < picked.choices.Count &&
                        picked.choices[pickChoiceIndex] != null)
                    {
                        string choiceId = picked.choices[pickChoiceIndex].GetOrFallbackId(pickChoiceIndex);
                        pilot.SetFixedChoice(picked.id, choiceId);
                        SaveFixedChoices(pilot);
                    }
                }
            }
        }
    }

    private void DrawJump(GameState gs, DebugTimeJump jump)
    {
        EditorGUILayout.LabelField("指定の年齢までジャンプ", EditorStyles.boldLabel);
        int now = Mathf.FloorToInt(gs.AgeDays);

        using (new EditorGUILayout.HorizontalScope())
        {
            targetYear = Mathf.Clamp(EditorGUILayout.IntField(targetYear, GUILayout.Width(40)), 0, 30);
            GUILayout.Label("歳", GUILayout.Width(18));
            targetMonth = Mathf.Clamp(EditorGUILayout.IntField(targetMonth, GUILayout.Width(30)), 1, 12);
            GUILayout.Label("月", GUILayout.Width(18));
            targetDay = Mathf.Clamp(EditorGUILayout.IntField(targetDay, GUILayout.Width(30)), 1, GameDate.DaysInMonth(targetMonth));
            GUILayout.Label("日", GUILayout.Width(18));
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (int y in PresetYears)
            {
                int presetDays = GameDate.ToAgeDays(y, 1, 1);
                using (new EditorGUI.DisabledScope(presetDays <= now))
                {
                    if (GUILayout.Button($"{y}歳", EditorStyles.miniButton))
                    {
                        targetYear = y; targetMonth = 1; targetDay = 1;
                    }
                }
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            DrawDestinationButton("高3の4月1日", DebugTimeJump.GetHighSchool3StartDay(), now);
            DrawDestinationButton("次の7月1日", DebugTimeJump.GetNextFirstOfMonth(7), now);
            DrawDestinationButton("次の11月1日", DebugTimeJump.GetNextFirstOfMonth(11), now);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            DrawDestinationButton("次の2月1日", DebugTimeJump.GetNextFirstOfMonth(2), now);
            DrawDestinationButton("巣立ち", DebugTimeJump.GetGoalAgeDays(), now);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            // 高校卒業後1年目（浪人1年目・入学1年目）。巣立ちより後でも押せる（進路で延びれば着く）
            DrawDestinationButton("卒業後の4月2日", DebugPathScenario.RoninDay(1, 4, 2), now);
            DrawDestinationButton("卒業後の7月1日", DebugPathScenario.RoninDay(1, 7, 1), now);
            DrawDestinationButton("卒業後の2月1日", DebugPathScenario.RoninDay(1, 2, 1), now);
        }

        jump.DaysPerFrame = EditorGUILayout.IntSlider("1フレームの日数", jump.DaysPerFrame, 1, 60);
        jump.AutoDuringJump = EditorGUILayout.Toggle(new GUIContent("ジャンプ中はオート", "OFF にすると判断画面のたびに止まって待つ"), jump.AutoDuringJump);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(jump.IsJumping || gs.IsGameOver))
            {
                if (GUILayout.Button($"{targetYear}歳{targetMonth}月{targetDay}日 へジャンプ", GUILayout.Height(26)))
                {
                    jump.JumpTo(targetYear, targetMonth, targetDay);
                }
            }
            using (new EditorGUI.DisabledScope(!jump.IsJumping))
            {
                if (GUILayout.Button("止める", GUILayout.Width(60), GUILayout.Height(26))) jump.Stop();
            }
        }

        if (jump.IsJumping)
        {
            var r = EditorGUILayout.GetControlRect(false, 18);
            EditorGUI.ProgressBar(r, jump.Progress, $"{GameDate.Format(gs.AgeDays)} → {GameDate.Format(jump.TargetAgeDays)}");
        }
        else if (!string.IsNullOrEmpty(jump.LastResult))
        {
            EditorGUILayout.HelpBox(jump.LastResult, MessageType.None);
        }
    }

    /// <summary>行き先ボタンを描画する。行き先が無効または今日以前なら押せなくする。</summary>
    private void DrawDestinationButton(string label, int targetDays, int nowDays)
    {
        bool enabled = targetDays > nowDays;
        using (new EditorGUI.DisabledScope(!enabled))
        {
            if (GUILayout.Button(label, EditorStyles.miniButton))
            {
                GameDate.FromAgeDays(targetDays, out targetYear, out targetMonth, out targetDay);
            }
        }
    }


    // ─── 進路シナリオ ─────────────────────────────────────────────
    private bool pathScenarioFold = true;
    private bool presetBlockRunaway = true;

    private void DrawPathScenario(GameState gs, DebugTimeJump jump, DebugAutoPilot pilot)
    {
        var sc = DebugPathScenario.I;
        if (sc == null) return;

        pathScenarioFold = EditorGUILayout.Foldout(pathScenarioFold, "進路シナリオ（浪人・入学の状態まで飛ぶ）", true, EditorStyles.foldoutHeader);
        if (!pathScenarioFold) return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            sc.Enabled = EditorGUILayout.Toggle(new GUIContent("シナリオ ON", "ON の間、オート・ジャンプ中の進路の画面と受験の合否を、下の設定どおりにする"), sc.Enabled);
            using (new EditorGUI.DisabledScope(!sc.Enabled))
            using (new EditorGUI.IndentLevelScope())
            {
                sc.Path = (DebugPathScenario.PathChoice)EditorGUILayout.EnumPopup(new GUIContent("決める進路", "高3の7月と、浪人中の7月の見直しで選ぶ進路。希望と違うと子ストレスが上がるのは本番と同じ"), sc.Path);
                sc.Exam = (DebugPathScenario.ExamMode)EditorGUILayout.EnumPopup(new GUIContent("受験の結果", "推薦・一般入試（浪人中も）。高校受験はいつもどおり乱数"), sc.Exam);
                sc.AfterFail = (RetryChoice)EditorGUILayout.EnumPopup("落ちたあと", sc.AfterFail);
                using (new EditorGUI.DisabledScope(sc.AfterFail != RetryChoice.浪人))
                {
                    sc.RoninYears = EditorGUILayout.IntSlider(new GUIContent("浪人する年数", "この年数だけ必ず落とし、そのあとは「受験の結果」に従う"), sc.RoninYears, 0, DebugPathScenario.MaxRoninYears);
                    sc.Yobikou = EditorGUILayout.Toggle("予備校に通う", sc.Yobikou);
                }
            }
            EditorGUILayout.LabelField("成績は変えず、合否だけを決めます。推薦の出願条件を満たさないときなど、合うカードが選べなければいつものオート（★の希望）になります。", EditorStyles.wordWrappedMiniLabel);
            if (pilot != null && pilot.ManualPath)
                EditorGUILayout.HelpBox("「進路の画面はオートにしない」が ON なので、進路の画面で止まります（合否の固定は効きます）。", MessageType.Warning);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("1クリックで設定してジャンプ", EditorStyles.miniBoldLabel);
            presetBlockRunaway = EditorGUILayout.ToggleLeft(new GUIContent("家出を止めるも ON にする", "スライダーを動かさないと中1で家出するので、途中で終わらないようにする"), presetBlockRunaway);

            int now = Mathf.FloorToInt(gs.AgeDays);
            var presets = (DebugPathScenario.Preset[])System.Enum.GetValues(typeof(DebugPathScenario.Preset));
            using (new EditorGUI.DisabledScope(jump.IsJumping || gs.IsGameOver))
            {
                for (int i = 0; i < presets.Length; i += 2)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int k = i; k < i + 2 && k < presets.Length; k++)
                        {
                            var p = presets[k];
                            using (new EditorGUI.DisabledScope(PresetDay(p) <= now))
                            {
                                if (GUILayout.Button(DebugPathScenario.PresetLabel(p), EditorStyles.miniButton))
                                    DebugTools.JumpToPathPreset(p, presetBlockRunaway);
                            }
                        }
                    }
                }
            }
            EditorGUILayout.LabelField("0歳からだと1分前後かかります。着いたら手動セーブしておくと、次からはロードで戻れます。", EditorStyles.wordWrappedMiniLabel);
        }
    }

    /// <summary>組み合わせの行き先の日（押せるかの判定用。設定は変えない）。</summary>
    private static int PresetDay(DebugPathScenario.Preset p)
    {
        switch (p)
        {
            case DebugPathScenario.Preset.浪人中の7月の見直し: return DebugPathScenario.RoninDay(1, 7, 1);
            case DebugPathScenario.Preset.浪人中の2月の再受験: return DebugPathScenario.RoninDay(1, 2, 1);
            case DebugPathScenario.Preset.浪人2年目_予備校: return DebugPathScenario.RoninDay(2, 4, 2);
            default: return DebugPathScenario.RoninDay(1, 4, 2);
        }
    }
}
