using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ミニゲームの出番表エディタ兼・確認ウィンドウ。
/// いつ・どのミニゲームを出すか、同じゲームをどう避けるかを編集し、年表とシミュレーションで確かめ、
/// 各ミニゲームを再生して試せる。編集先は Resources/MiniGameSchedule.asset。
/// </summary>
public class MiniGameToolWindow : EditorWindow
{
    private const int MaxYears = 22;

    private Vector2 scroll;
    private MiniGameSchedule table;
    private readonly Dictionary<int, bool> foldouts = new Dictionary<int, bool>();
    private string simText = "";
    private string summaryText = "";
    private List<MiniGamePicker.Issue> issues = new List<MiniGamePicker.Issue>();
    private bool issuesDirty = true;

    [MenuItem("子育て/ミニゲーム/確認ウィンドウ")]
    public static void Open()
    {
        var w = GetWindow<MiniGameToolWindow>("ミニゲーム");
        w.minSize = new Vector2(560, 480);
        w.Show();
    }

    private void OnEnable() { EditorApplication.playModeStateChanged += OnPlayMode; }
    private void OnDisable() { EditorApplication.playModeStateChanged -= OnPlayMode; }
    private void OnPlayMode(PlayModeStateChange s) { Repaint(); }
    private void OnInspectorUpdate() { if (EditorApplication.isPlaying) Repaint(); }

    private void OnGUI()
    {
        table = AssetDatabase.LoadAssetAtPath<MiniGameSchedule>(MiniGameSchedule.AssetPath);
        if (table == null)
        {
            EditorGUILayout.HelpBox("出番表（Resources/MiniGameSchedule）がまだありません。いまは初期値で動いています。", MessageType.Warning);
            if (GUILayout.Button("出番表を作る", GUILayout.Height(28)))
            {
                MiniGameScheduleTools.EnsureAsset();
                issuesDirty = true;
            }
            return;
        }

        // 新しい種類が enum に足されていたら、表にも足す
        if (MiniGameScheduleTools.SyncAndReport(table)) issuesDirty = true;

        EditorGUI.BeginChangeCheck();
        Undo.RecordObject(table, "ミニゲーム出番表");

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawCadence();
        EditorGUILayout.Space(6);
        DrawEntries();
        EditorGUILayout.Space(6);
        DrawIssues();
        DrawTimeline();
        DrawSimulation();
        DrawRuntime();
        EditorGUILayout.EndScrollView();

        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            MiniGameSchedule.ClearCache();
            issuesDirty = true;
        }
    }

    // ---------------- 出番・同じゲームの出し方 ----------------
    private void DrawCadence()
    {
        EditorGUILayout.LabelField("出番（いつ出るか）", EditorStyles.boldLabel);
        table.firstMonth = EditorGUILayout.IntSlider(new GUIContent("最初の出番の月", "既定は6月"), table.firstMonth, 1, 12);
        table.intervalMonths = EditorGUILayout.IntSlider(new GUIContent("何か月ごとか", "既定は6か月（6月・12月）"), table.intervalMonths, 1, 12);
        table.triggerDay = EditorGUILayout.IntSlider(new GUIContent("出番の月の何日か"), table.triggerDay, 1, 28);
        table.repeatRule = (MiniGameRepeatRule)EditorGUILayout.EnumPopup(
            new GUIContent("同じゲームの出し方", "制限なし／前回と同じは避ける／全部出るまで繰り返さない"), table.repeatRule);
        string hint;
        switch (table.repeatRule)
        {
            case MiniGameRepeatRule.制限なし: hint = "毎回、重みどおりの抽選です。同じゲームが続くことがあります。"; break;
            case MiniGameRepeatRule.前回と同じは避ける: hint = "ほかに候補があれば、前回と同じものは出ません。2回前と同じは出ることがあります。"; break;
            default: hint = "候補を1周するまで、同じゲームは出ません（1周したらまた最初から）。候補が1つしかない出番だけは同じものが続きます。"; break;
        }
        EditorGUILayout.HelpBox(hint, MessageType.None);
    }

    // ---------------- ミニゲームごとの行 ----------------
    private void DrawEntries()
    {
        EditorGUILayout.LabelField("ミニゲームごとの出し方", EditorStyles.boldLabel);
        for (int i = 0; i < table.entries.Count; i++)
        {
            var e = table.entries[i];
            if (e == null) continue;
            DrawEntry(i, e);
        }
        if (GUILayout.Button("＋ 行を足す（同じゲームを別の期間で出したいとき）"))
        {
            table.entries.Add(new MiniGameScheduleEntry { kind = MiniGameKind.ミルクの温度合わせ, enabled = false, toYears = 0 });
        }
    }

    private void DrawEntry(int index, MiniGameScheduleEntry e)
    {
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        e.enabled = EditorGUILayout.Toggle(e.enabled, GUILayout.Width(16));
        e.kind = (MiniGameKind)EditorGUILayout.EnumPopup(e.kind, GUILayout.Width(170));
        EditorGUILayout.LabelField(e.enabled ? e.PeriodText() : "OFF（出ません）", GUILayout.MinWidth(120));
        bool open;
        foldouts.TryGetValue(index, out open);
        foldouts[index] = GUILayout.Toggle(open, "詳細", EditorStyles.miniButton, GUILayout.Width(44));
        EditorGUILayout.EndHorizontal();

        if (foldouts[index])
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("いつから", GUILayout.Width(60));
            e.fromYears = Mathf.Max(0, EditorGUILayout.IntField(e.fromYears, GUILayout.Width(40)));
            EditorGUILayout.LabelField("歳", GUILayout.Width(16));
            e.fromMonths = Mathf.Clamp(EditorGUILayout.IntField(e.fromMonths, GUILayout.Width(40)), 0, 11);
            EditorGUILayout.LabelField("か月 から", GUILayout.Width(52));
            EditorGUILayout.LabelField("いつまで", GUILayout.Width(60));
            e.toYears = Mathf.Max(0, EditorGUILayout.IntField(e.toYears, GUILayout.Width(40)));
            EditorGUILayout.LabelField("歳", GUILayout.Width(16));
            e.toMonths = Mathf.Clamp(EditorGUILayout.IntField(e.toMonths, GUILayout.Width(40)), 0, 11);
            EditorGUILayout.LabelField("か月 未満", GUILayout.Width(52));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("出す月", GUILayout.Width(60));
            for (int m = 1; m <= 12; m++)
            {
                bool on = e.MonthAllowed(m) && e.monthMask != 0;
                bool now = GUILayout.Toggle(on, m.ToString(), EditorStyles.miniButton, GUILayout.Width(26));
                if (now != on) e.SetMonth(m, now);
            }
            if (GUILayout.Button("全部", EditorStyles.miniButton, GUILayout.Width(36))) e.monthMask = 0;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("　→ " + e.MonthsText() + "（出番の月に合うときだけ）", EditorStyles.miniLabel);

            e.weight = Mathf.Max(0f, EditorGUILayout.FloatField(new GUIContent("重み", "大きいほど選ばれやすい"), e.weight));
            e.maxPlays = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("出る回数の上限", "0=無制限 / 1=一度きり"), e.maxPlays));
            e.priority = EditorGUILayout.Toggle(new GUIContent("優先する", "この期間の出番では、ほかより先にこれを出す"), e.priority);
            EditorGUI.indentLevel--;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("説明画面から遊ぶ", GUILayout.Height(22))) MiniGamePreviewLauncher.Run(e.kind, null, true);
            foreach (MiniGameRank r in System.Enum.GetValues(typeof(MiniGameRank)))
                if (GUILayout.Button("結果：" + r, GUILayout.Height(22))) MiniGamePreviewLauncher.Run(e.kind, r, true);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("この行を複製", EditorStyles.miniButton))
            {
                var copy = JsonUtility.FromJson<MiniGameScheduleEntry>(JsonUtility.ToJson(e));
                table.entries.Insert(index + 1, copy);
                foldouts.Clear();
                GUIUtility.ExitGUI();
            }
            bool dup = table.entries.FindAll(x => x != null && x.kind == e.kind).Count > 1;
            using (new EditorGUI.DisabledScope(!dup))
            {
                if (GUILayout.Button(dup ? "この行を削除" : "削除（この種類の最後の1行は消せません）", EditorStyles.miniButton))
                {
                    table.entries.RemoveAt(index);
                    foldouts.Clear();
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();
    }

    // ---------------- 点検 ----------------
    private void DrawIssues()
    {
        if (issuesDirty)
        {
            issues = MiniGamePicker.Validate(table, MaxYears);
            issuesDirty = false;
        }
        EditorGUILayout.LabelField("点検", EditorStyles.boldLabel);
        if (issues.Count == 0) EditorGUILayout.HelpBox("問題は見つかりませんでした。", MessageType.Info);
        foreach (var it in issues)
            EditorGUILayout.HelpBox(it.text, it.isError ? MessageType.Error : MessageType.Warning);
        if (GUILayout.Button("出番表に足りない種類を足す"))
        {
            var added = table.SyncWithKinds();
            if (added.Count == 0) Debug.Log("[ミニゲーム] 足りない種類はありません。");
            issuesDirty = true;
        }
    }

    // ---------------- 年表 ----------------
    private void DrawTimeline()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("年表（各出番で出られるゲーム。履歴なしの状態）", EditorStyles.boldLabel);
        var empty = new MiniGameHistory();
        var sb = new StringBuilder();
        var rows = new List<string>();
        int lastYear = -1;
        var old = GUI.color;
        foreach (int slot in table.SlotIndices(MaxYears))
        {
            int year = slot / 12;
            if (year != lastYear)
            {
                if (lastYear >= 0) rows.Add(sb.ToString());
                sb.Length = 0;
                sb.Append(year).Append("歳　");
                lastYear = year;
            }
            var list = MiniGamePicker.Eligible(table, empty, slot);
            sb.Append(slot % 12 + 1).Append("月:");
            if (list.Count == 0) sb.Append("―");
            else
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append("/");
                    sb.Append(list[i].kind);
                }
            }
            sb.Append("　");
        }
        if (sb.Length > 0) rows.Add(sb.ToString());
        foreach (var r in rows)
        {
            GUI.color = r.Contains(":―") ? new Color(1f, 0.7f, 0.7f) : old;
            EditorGUILayout.LabelField(r, EditorStyles.wordWrappedLabel);
        }
        GUI.color = old;
    }

    // ---------------- シミュレーション ----------------
    private void DrawSimulation()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("シミュレーション（本番と同じ選び方）", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("1回通しで引く")) RunOne();
        if (GUILayout.Button("200回引いて集計する")) RunMany();
        EditorGUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(simText)) EditorGUILayout.HelpBox(simText, MessageType.None);
        if (!string.IsNullOrEmpty(summaryText)) EditorGUILayout.HelpBox(summaryText, MessageType.None);
    }

    private void RunOne()
    {
        var res = MiniGamePicker.Simulate(table, MaxYears, new System.Random());
        var sb = new StringBuilder();
        int n = 0;
        foreach (var kv in res)
        {
            sb.Append(MiniGamePicker.SlotText(kv.Key)).Append(' ').Append(kv.Value.HasValue ? kv.Value.Value.ToString() : "―").Append("　");
            if (++n % 4 == 0) sb.AppendLine();
        }
        simText = sb.ToString();
    }

    private void RunMany()
    {
        const int Runs = 200;
        var counts = new Dictionary<MiniGameKind, int>();
        int repeats = 0, empties = 0, total = 0;
        for (int r = 0; r < Runs; r++)
        {
            var res = MiniGamePicker.Simulate(table, MaxYears, new System.Random(r * 7919 + 13));
            MiniGameKind? prev = null;
            foreach (var kv in res)
            {
                total++;
                if (!kv.Value.HasValue) { empties++; prev = null; continue; }
                int c; counts.TryGetValue(kv.Value.Value, out c);
                counts[kv.Value.Value] = c + 1;
                if (prev.HasValue && prev.Value == kv.Value.Value) repeats++;
                prev = kv.Value;
            }
        }
        var sb = new StringBuilder();
        sb.AppendLine(Runs + "回ぶん（0〜" + MaxYears + "歳、出番 " + total + " 回）");
        sb.AppendLine("同じゲームが続いた回数: " + repeats + "（出番の " + (total == 0 ? 0 : repeats * 100f / total).ToString("0.0") + "%）");
        sb.AppendLine("候補が無く出なかった出番: " + empties);
        foreach (var kv in counts) sb.AppendLine("・" + kv.Key + ": " + kv.Value + "回（1周あたり " + (kv.Value / (float)Runs).ToString("0.0") + "）");
        summaryText = sb.ToString();
    }

    // ---------------- 再生中の履歴 ----------------
    private void DrawRuntime()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("いまのゲームの履歴（再生中のみ）", EditorStyles.boldLabel);
        var m = EditorApplication.isPlaying ? MiniGameManager.I : null;
        if (m == null) { EditorGUILayout.LabelField("再生していません。", EditorStyles.miniLabel); return; }
        var h = m.History;
        if (h.kinds.Count == 0) EditorGUILayout.LabelField("まだ1回も出ていません。", EditorStyles.miniLabel);
        for (int i = 0; i < h.kinds.Count; i++)
            EditorGUILayout.LabelField("・" + (MiniGameKind)h.kinds[i] + ": " + h.counts[i] + "回" +
                                       (h.last == h.kinds[i] ? "（直前）" : ""), EditorStyles.miniLabel);
        if (GUILayout.Button("履歴を消す")) m.ResetHistory();
    }
}
