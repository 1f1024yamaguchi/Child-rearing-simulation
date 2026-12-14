using System.Collections.Generic;
using System.IO;
using System.Linq;
using Maruyama.Events;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 通い事（塾・予備校・習い事）を作る・数値を変えるウィンドウ（docs/design/lessons.md・ADR 0057）。
/// メニュー「子育て/通い事（塾・予備校）」。イベントの編集ウィンドウと同じく、左に一覧・右に中身。
/// - 新しく作る（塾・予備校・習い事のひな形）／複製
/// - 「通っている」の条件アセットを作る（イベント・支援制度・支出の段の条件に入れる）
/// - 通っている間に付ける状態（バッジ）を作る
/// - この通い事を使っているイベント・支援制度・支出・条件の一覧（入口が無いと警告）
/// - プレイ中：今すぐ通わせる・やめる
/// </summary>
public class LessonEditorWindow : EditorWindow
{
    private const string LessonFolder = "Assets/Yamaguchi/Resources/Lessons";
    private const string DataFolder = "Assets/Yamaguchi/Data/Lessons";

    private List<LessonDefinition> lessons = new List<LessonDefinition>();
    private LessonDefinition selected;
    private SerializedObject so;
    private Vector2 listScroll, bodyScroll;
    private List<Object> usages = new List<Object>();
    private bool usagesDirty = true;

    [MenuItem("子育て/通い事（塾・予備校）")]
    public static void Open() => Open(null);

    public static void Open(LessonDefinition select)
    {
        var w = GetWindow<LessonEditorWindow>("通い事（塾・予備校）");
        w.minSize = new Vector2(760, 480);
        w.Refresh();
        if (select != null) w.Select(select);
    }

    private void OnEnable() => Refresh();
    private void OnFocus() { Refresh(); usagesDirty = true; }
    private void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

    private void Refresh()
    {
        lessons = AssetDatabase.FindAssets("t:LessonDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<LessonDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(l => l != null).OrderBy(l => (int)l.kind).ThenBy(l => l.DisplayNameOrName).ToList();
        if (selected == null && lessons.Count > 0) Select(lessons[0]);
    }

    private void Select(LessonDefinition l)
    {
        selected = l;
        so = l != null ? new SerializedObject(l) : null;
        usagesDirty = true;
    }

    private void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawList();
            DrawBody();
        }
    }

    // ─── 左：一覧 ─────────────────────────────────────
    private void DrawList()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(220)))
        {
            EditorGUILayout.LabelField("通い事", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("＋塾")) Create(LessonKind.塾);
                if (GUILayout.Button("＋予備校")) Create(LessonKind.予備校);
                if (GUILayout.Button("＋習い事")) Create(LessonKind.習い事);
            }
            listScroll = EditorGUILayout.BeginScrollView(listScroll, EditorStyles.helpBox);
            foreach (var l in lessons)
            {
                bool attending = Application.isPlaying && LessonSystem.I != null && LessonSystem.I.IsAttending(l);
                string label = $"[{l.kind}] {l.DisplayNameOrName}{(attending ? "　●通っている" : "")}";
                if (GUILayout.Toggle(l == selected, label, "Button") && l != selected) Select(l);
            }
            if (lessons.Count == 0) EditorGUILayout.HelpBox("まだありません。上のボタンで作れます。", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
    }

    // ─── 右：中身 ─────────────────────────────────────
    private void DrawBody()
    {
        using (new EditorGUILayout.VerticalScope())
        {
            if (selected == null || so == null || so.targetObject == null)
            {
                EditorGUILayout.HelpBox("左で通い事を選ぶか、新しく作ってください。", MessageType.Info);
                return;
            }
            bodyScroll = EditorGUILayout.BeginScrollView(bodyScroll);
            so.Update();

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(selected.DisplayNameOrName, EditorStyles.largeLabel);
                if (GUILayout.Button("アセットを選ぶ", GUILayout.Width(100))) { Selection.activeObject = selected; EditorGUIUtility.PingObject(selected); }
                if (GUILayout.Button("複製", GUILayout.Width(50))) Duplicate(selected);
            }

            DrawProblems();

            Section("基本");
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                EditorGUILayout.PropertyField(so.FindProperty("id"), new GUIContent("ID（英数字・あとで変えない）"));
            EditorGUILayout.PropertyField(so.FindProperty("displayName"), new GUIContent("名前"));
            EditorGUILayout.PropertyField(so.FindProperty("kind"), new GUIContent("種類"));
            EditorGUILayout.PropertyField(so.FindProperty("description"), new GUIContent("説明"));

            Section("お金");
            SupportEditorGUI.DrawYen(so.FindProperty("entranceFee"), "入学金（始めたときに1回）");
            SupportEditorGUI.DrawYen(so.FindProperty("feePerCharge"), "1回に払う額");
            DrawMonths(so.FindProperty("chargeMonths"));
            EditorGUILayout.PropertyField(so.FindProperty("ledgerCategory"), new GUIContent("家計簿の種類"));
            so.ApplyModifiedProperties();
            EditorGUILayout.HelpBox($"1年目：入学金 {selected.entranceFee:N0}円 ＋ 月謝 {selected.FeePerYear:N0}円 ＝ {selected.entranceFee + selected.FeePerYear:N0}円（{selected.ChargeText()}）\n2年目から：{selected.FeePerYear:N0}円／年", MessageType.None);

            Section("効果");
            EditorGUILayout.PropertyField(so.FindProperty("studyMultiplier"), new GUIContent("勉強の伸びの倍率", "1.4 なら勉強の伸び（プラスのとき）が4割増し。2つ以上通っていれば大きいほう"));
            EditorGUILayout.PropertyField(so.FindProperty("monthlyEffects"), new GUIContent("毎月の効果（月末）"), true);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(so.FindProperty("condition"), new GUIContent("通っている間の状態", "子カードのバッジ。補正（伸び方）も付けられる"));
                if (selected.condition == null && GUILayout.Button("作る", GUILayout.Width(50))) { so.ApplyModifiedProperties(); CreateCondition(selected); so.Update(); }
            }

            Section("条件");
            EditorGUILayout.PropertyField(so.FindProperty("joinRequirements"), new GUIContent("通い始められる条件"), true);
            EditorGUILayout.PropertyField(so.FindProperty("stayRequirements"), new GUIContent("通い続けられる条件（満たさなくなったら自動でやめる）"), true);
            so.ApplyModifiedProperties();
            string join = LessonDefinition.DescribeAll(selected.joinRequirements);
            string stay = LessonDefinition.DescribeAll(selected.stayRequirements);
            EditorGUILayout.HelpBox($"始められる：{(join == "" ? "いつでも" : join)}\n続けられる：{(stay == "" ? "やめる効果を使うまで" : stay)}", MessageType.None);

            DrawUsages();
            DrawPlayMode();

            EditorGUILayout.EndScrollView();
        }
    }

    private static void Section(string title)
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    /// <summary>払う月：12個のトグル。全部オフ＝毎月。</summary>
    private static void DrawMonths(SerializedProperty months)
    {
        var set = new HashSet<int>();
        for (int i = 0; i < months.arraySize; i++) set.Add(months.GetArrayElementAtIndex(i).intValue);
        EditorGUILayout.LabelField("払う月（全部オフ＝毎月）");
        bool changed = false;
        using (new EditorGUILayout.HorizontalScope())
        {
            for (int m = 1; m <= 12; m++)
            {
                bool on = set.Contains(m);
                bool next = GUILayout.Toggle(on, m.ToString(), "Button", GUILayout.Width(30));
                if (next != on) { changed = true; if (next) set.Add(m); else set.Remove(m); }
            }
        }
        if (!changed) return;
        var sorted = set.OrderBy(x => x).ToList();
        months.arraySize = sorted.Count;
        for (int i = 0; i < sorted.Count; i++) months.GetArrayElementAtIndex(i).intValue = sorted[i];
    }

    // ─── 問題の表示 ─────────────────────────────────────
    private void DrawProblems()
    {
        var problems = new List<string>();
        if (string.IsNullOrEmpty(selected.id)) problems.Add("ID が空です（ゲームで使えません）");
        else if (lessons.Count(l => l.id == selected.id) > 1) problems.Add($"ID「{selected.id}」がほかの通い事と重なっています");
        if (string.IsNullOrEmpty(selected.displayName)) problems.Add("名前が空です");
        if (!AssetDatabase.GetAssetPath(selected).StartsWith(LessonFolder)) problems.Add($"{LessonFolder} の外にあります（ゲームが読みません）");
        if (selected.chargeMonths.Any(m => m < 1 || m > 12)) problems.Add("払う月に 1〜12 以外があります");
        foreach (var p in problems) EditorGUILayout.HelpBox(p, MessageType.Error);
        if (selected.studyMultiplier < 1f) EditorGUILayout.HelpBox("勉強の伸びの倍率が 1 より小さい（通うと伸びにくくなる）", MessageType.Warning);
    }

    // ─── 使われている場所 ─────────────────────────────────
    private void DrawUsages()
    {
        Section("使われている場所");
        if (usagesDirty) { usages = FindUsages(selected); usagesDirty = false; }

        bool hasEntry = selected.kind == LessonKind.予備校 && LessonSystemYobikou() == selected;
        foreach (var u in usages)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(UsageLabel(u, ref hasEntry));
                if (GUILayout.Button("開く", GUILayout.Width(44)))
                {
                    if (u is EventData ev) EventEditorWindow.OpenWith(ev);
                    else { Selection.activeObject = u; EditorGUIUtility.PingObject(u); }
                }
            }
        }
        if (usages.Count == 0) EditorGUILayout.LabelField("（まだどこにも使われていません）", EditorStyles.miniLabel);
        if (hasEntry && selected.kind == LessonKind.予備校 && LessonSystemYobikou() == selected)
            EditorGUILayout.LabelField("・進路の画面（浪人したとき「予備校に通う」）", EditorStyles.miniLabel);
        if (!hasEntry)
            EditorGUILayout.HelpBox("通い始める入口がありません。イベントの選択肢の「通い事を始める」にこの通い事を入れてください。", MessageType.Warning);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("「通っている」の条件を作る")) CreateRequirement(selected, LessonRequirementSO.Mode.通っている);
            if (GUILayout.Button("「通っていない」の条件を作る")) CreateRequirement(selected, LessonRequirementSO.Mode.通っていない);
            if (GUILayout.Button("イベントの編集を開く")) EventEditorWindow.OpenWindow();
        }
        EditorGUILayout.LabelField("条件はイベントの「条件を満たしたら」（RequirementCondition）・支援制度の申請条件・支出の段に入れて使う", EditorStyles.wordWrappedMiniLabel);
    }

    private static string UsageLabel(Object u, ref bool hasEntry)
    {
        if (u is EventData ev)
        {
            bool joins = ev.choices != null && ev.choices.Any(c => c?.effects != null && c.effects.Any(e => e != null && e.kind == EffectKind.JoinLesson));
            if (joins) hasEntry = true;
            return $"イベント「{ev.title}」{(joins ? "（始める）" : "")}";
        }
        if (u is SupportScheme s) return $"支援制度「{s.name}」";
        if (u is ExpenseItem ex) return $"支出「{ex.title}」";
        if (u is LessonRequirementSO r) return $"条件「{r.Describe()}」（{r.name}）";
        if (u is RequirementCondition rc) return $"イベントの条件「{rc.Describe()}」（{rc.name}）";
        return $"{u.GetType().Name}「{u.name}」";
    }

    private static LessonDefinition LessonSystemYobikou()
    {
        var all = AssetDatabase.FindAssets("t:LessonDefinition", new[] { LessonFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<LessonDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(l => l != null).ToList();
        return all.FirstOrDefault(l => l.id == "yobikou") ?? all.FirstOrDefault(l => l.kind == LessonKind.予備校);
    }

    /// <summary>この通い事、またはこの通い事を見る条件（LessonRequirementSO）を参照しているアセット。</summary>
    private static List<Object> FindUsages(LessonDefinition lesson)
    {
        var result = new List<Object>();
        string lessonPath = AssetDatabase.GetAssetPath(lesson);
        var targets = new HashSet<string> { lessonPath };
        foreach (var g in AssetDatabase.FindAssets("t:LessonRequirementSO"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            var r = AssetDatabase.LoadAssetAtPath<LessonRequirementSO>(p);
            if (r == null) continue;
            bool refers = r.lesson == lesson || (r.lesson == null && r.kind == lesson.kind);
            if (refers) { targets.Add(p); result.Add(r); }
        }
        foreach (var type in new[] { "t:EventData", "t:SupportScheme", "t:ExpenseItem", "t:RequirementCondition", "t:LessonDefinition" })
        {
            foreach (var g in AssetDatabase.FindAssets(type))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p == lessonPath) continue;
                var deps = AssetDatabase.GetDependencies(p, false);
                if (!deps.Any(targets.Contains)) continue;
                var o = AssetDatabase.LoadMainAssetAtPath(p);
                if (o != null && !result.Contains(o)) result.Add(o);
            }
        }
        return result;
    }

    // ─── プレイ中 ─────────────────────────────────────
    private void DrawPlayMode()
    {
        Section("プレイ中");
        if (!Application.isPlaying) { EditorGUILayout.LabelField("（再生すると、ここから通わせる・やめるができる）", EditorStyles.miniLabel); return; }
        var ls = LessonSystem.I;
        if (ls == null) { EditorGUILayout.HelpBox("LessonSystem がありません（本編シーンで再生してください）。", MessageType.Warning); return; }
        bool att = ls.IsAttending(selected);
        var ctx = GameContext.Current();
        EditorGUILayout.LabelField(att ? $"通っている（{ls.MonthsOf(selected.id)}か月）" : "通っていない");
        EditorGUILayout.LabelField($"始められる条件：{(selected.CanJoin(ctx) ? "満たしている" : "満たしていない")}　続けられる条件：{(selected.CanStay(ctx) ? "満たしている" : "満たしていない")}");
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(att))
            {
                if (GUILayout.Button("通わせる（条件どおり）")) ls.Join(selected);
                if (GUILayout.Button("通わせる（条件を無視）")) ls.Join(selected, force: true);
            }
            using (new EditorGUI.DisabledScope(!att))
                if (GUILayout.Button("やめる")) ls.Leave(selected);
        }
        EditorGUILayout.LabelField($"今の勉強の伸びの倍率：×{LessonSystem.StudyMultiplier:0.##}");
    }

    // ─── 作る ─────────────────────────────────────────
    private void Create(LessonKind kind)
    {
        EnsureFolder(LessonFolder);
        string baseId = kind == LessonKind.塾 ? "juku" : kind == LessonKind.予備校 ? "yobikou" : "naraigoto";
        string id = baseId;
        for (int n = 2; lessons.Any(l => l.id == id); n++) id = baseId + "_" + n;
        var l = CreateInstance<LessonDefinition>();
        l.id = id;
        l.kind = kind;
        l.displayName = kind.ToString();
        l.ledgerCategory = ExpenseCategory.塾習い事;
        l.studyMultiplier = kind == LessonKind.習い事 ? 1f : 1.2f;
        l.feePerCharge = kind == LessonKind.予備校 ? 500000 : 20000;
        if (kind == LessonKind.予備校) { l.chargeMonths.Add(4); l.chargeMonths.Add(10); }
        string path = AssetDatabase.GenerateUniqueAssetPath($"{LessonFolder}/Lesson_{id}.asset");
        AssetDatabase.CreateAsset(l, path);
        AssetDatabase.SaveAssets();
        Refresh();
        Select(l);
    }

    private void Duplicate(LessonDefinition src)
    {
        string path = AssetDatabase.GetAssetPath(src);
        string dst = AssetDatabase.GenerateUniqueAssetPath(path);
        if (!AssetDatabase.CopyAsset(path, dst)) return;
        var copy = AssetDatabase.LoadAssetAtPath<LessonDefinition>(dst);
        string id = src.id + "_copy";
        for (int n = 2; lessons.Any(l => l.id == id); n++) id = src.id + "_copy" + n;
        copy.id = id;
        copy.displayName = src.DisplayNameOrName + "（コピー）";
        copy.condition = null;   // 状態は同じものを使い回さない（外すと両方から消えるため）
        EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssets();
        Refresh();
        Select(copy);
    }

    private static void CreateCondition(LessonDefinition l)
    {
        EnsureFolder(DataFolder);
        var c = CreateInstance<ConditionDefinition>();
        c.id = "lesson_" + l.id;
        c.displayName = l.DisplayNameOrName + "通い";
        c.description = $"{l.DisplayNameOrName}に通っている（通い事が付け外しする）";
        c.defaultDays = 36500;
        c.badgeColor = new Color(0.45f, 0.65f, 0.95f);
        AssetDatabase.CreateAsset(c, AssetDatabase.GenerateUniqueAssetPath($"{DataFolder}/Condition_{l.id}.asset"));
        l.condition = c;
        EditorUtility.SetDirty(l);
        AssetDatabase.SaveAssets();
    }

    private void CreateRequirement(LessonDefinition l, LessonRequirementSO.Mode mode)
    {
        EnsureFolder(DataFolder);
        var r = CreateInstance<LessonRequirementSO>();
        r.lesson = l;
        r.kind = l.kind;
        r.mode = mode;
        string suffix = mode == LessonRequirementSO.Mode.通っている ? "Attending" : "NotAttending";
        AssetDatabase.CreateAsset(r, AssetDatabase.GenerateUniqueAssetPath($"{DataFolder}/Req_Lesson_{l.id}_{suffix}.asset"));
        // イベントの条件にそのまま入れられるよう、RequirementCondition も一緒に作る
        var rc = CreateInstance<RequirementCondition>();
        rc.requirement = r;
        AssetDatabase.CreateAsset(rc, AssetDatabase.GenerateUniqueAssetPath($"{DataFolder}/EventCond_Lesson_{l.id}_{suffix}.asset"));
        AssetDatabase.SaveAssets();
        Selection.activeObject = r;
        EditorGUIUtility.PingObject(r);
        usagesDirty = true;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
