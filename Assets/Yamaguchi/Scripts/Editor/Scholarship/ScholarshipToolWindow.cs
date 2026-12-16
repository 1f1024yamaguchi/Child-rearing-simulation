using UnityEditor;
using UnityEngine;

/// <summary>
/// メニュー「子育て → 奨学金 → 確認ツール」。奨学金（S2）の数値と計算を、Console ではなく専用ウィンドウで確かめる。
/// 再生しなくても使える（「いまのゲーム」の欄だけ再生中に出る）。
/// ・返済：借りる額から「何年・毎月いくら・利息いくら」を出す
/// ・家計の判定：年収ごとの算定基準額と、給付型・第一種・第二種・併用が通るか
/// ・照合：JASSO が公表している返還例と、この計算が合っているか
/// ・いまのゲーム（再生中）：予約・選考の状態と、予約の案内・選考・締めをその場で起こすボタン
/// ScholarshipConfig.asset の値を Inspector で変えると、このウィンドウの数字も変わる。
/// 計算そのものは ScholarshipRules が持つ。このウィンドウは入力と表示だけ。
/// </summary>
public class ScholarshipToolWindow : EditorWindow
{
    private const string ConfigPath = "Assets/Yamaguchi/Resources/ScholarshipConfig.asset";

    private enum Tab { 返済, 家計の判定, 照合, いまのゲーム }
    private static readonly string[] TabNames = { "返済", "家計の判定", "照合（JASSOの例）", "いまのゲーム" };

    private Tab tab;
    private Vector2 scroll;
    private ScholarshipConfig config;
    private TaxTable taxTable;

    // 返済
    private static readonly ScholarshipKind[] LoanKinds = { ScholarshipKind.Daiisshu, ScholarshipKind.Dainishu, ScholarshipKind.NyugakuZogaku };
    private static readonly string[] LoanKindNames = { "第一種（無利子）", "第二種（有利子）", "入学時特別増額（有利子・1回）" };
    private int loanKindIndex = 1;
    private int monthly = 50000;
    private int months = 48;

    // 家計の判定
    private float motherShare = 0.4f;
    private int dependentDeduction = 330000;
    private float hyotei = 4.0f;
    private int incomeFrom = 3000000;
    private int incomeTo = 13000000;
    private int incomeStep = 500000;
    private int nowBaseYear;

    [MenuItem("子育て/奨学金/確認ツール")]
    private static void Open()
    {
        var w = GetWindow<ScholarshipToolWindow>("奨学金の確認");
        w.minSize = new Vector2(560f, 460f);
    }

    private void OnEnable() => LoadAssets();

    private void LoadAssets()
    {
        if (config == null) config = AssetDatabase.LoadAssetAtPath<ScholarshipConfig>(ConfigPath);
        if (taxTable == null)
        {
            var guids = AssetDatabase.FindAssets("t:TaxTable");
            if (guids.Length > 0) taxTable = AssetDatabase.LoadAssetAtPath<TaxTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }
    }

    // 再生中の数字（いまのゲーム）が変わるので、定期的に描き直す
    private void OnInspectorUpdate()
    {
        if (Application.isPlaying) Repaint();
    }

    private void OnGUI()
    {
        EditorGUIUtility.labelWidth = 230f;   // 長い項目名が切れないように
        LoadAssets();
        DrawHeader();
        if (config == null)
        {
            EditorGUILayout.HelpBox("ScholarshipConfig がありません。メニュー「子育て/奨学金/設定アセットを作る」で作ってください。", MessageType.Warning);
            return;
        }

        tab = (Tab)GUILayout.Toolbar((int)tab, TabNames);
        EditorGUILayout.Space(6);

        using (var sv = new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll = sv.scrollPosition;
            switch (tab)
            {
                case Tab.返済: DrawRepayment(); break;
                case Tab.家計の判定: DrawScreening(); break;
                case Tab.照合: DrawVerification(); break;
                case Tab.いまのゲーム: DrawGame(); break;
            }
        }
    }

    private void DrawHeader()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            config = (ScholarshipConfig)EditorGUILayout.ObjectField("設定", config, typeof(ScholarshipConfig), false);
            if (config != null && GUILayout.Button("選択", GUILayout.Width(48f)))
            {
                Selection.activeObject = config;
                EditorGUIUtility.PingObject(config);
            }
        }
        taxTable = (TaxTable)EditorGUILayout.ObjectField("税金の表", taxTable, typeof(TaxTable), false);
        EditorGUILayout.Space(4);
    }

    // ------------------------------------------------------------
    // 返済
    // ------------------------------------------------------------

    private void DrawRepayment()
    {
        EditorGUILayout.LabelField("借りる額から、返す年数・毎月・利息を出す", EditorStyles.boldLabel);
        loanKindIndex = EditorGUILayout.Popup("制度", loanKindIndex, LoanKindNames);
        var kind = LoanKinds[Mathf.Clamp(loanKindIndex, 0, LoanKinds.Length - 1)];

        if (kind == ScholarshipKind.NyugakuZogaku)
        {
            monthly = Mathf.Max(0, EditorGUILayout.IntField("借りる額（1回）", monthly));
            months = 1;
        }
        else
        {
            monthly = Mathf.Max(0, EditorGUILayout.IntField("毎月の月額", monthly));
            months = Mathf.Max(1, EditorGUILayout.IntField("借りる月数", months));
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("月数の目安");
                if (GUILayout.Button("2年 (24)")) months = 24;
                if (GUILayout.Button("4年 (48)")) months = 48;
                if (GUILayout.Button("6年 (72)")) months = 72;
            }
        }

        var plan = ScholarshipRules.Preview(kind, monthly, months, config);
        EditorGUILayout.Space(6);
        if (plan == null)
        {
            EditorGUILayout.HelpBox("額を入れてください。", MessageType.Info);
            return;
        }
        DrawPlan(plan);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("この制度で選べる月額の例（月額 × 48か月・4年）", EditorStyles.boldLabel);
        DrawMonthlyTable(kind);
    }

    private void DrawPlan(RepaymentPlan p)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            Row("借りた合計", $"{p.borrowed:N0} 円");
            Row("返す年数（返還年数算出表）", $"{p.years} 年（{p.months} 回）");
            Row("毎月", $"{p.monthly:N0} 円（最後の回 {p.lastMonthly:N0} 円）");
            Row("利率", p.annualRate > 0f ? $"年 {p.annualRate * 100f:0.0##} %" : "無利子");
            Row("返す合計", $"{p.totalRepay:N0} 円");
            Row("うち利息", p.graceInterest > 0 ? $"{p.interest:N0} 円（返し始めるまでの {config.graceInterestMonths}か月分 {p.graceInterest:N0} 円を含む）" : $"{p.interest:N0} 円");
        }
    }

    private void DrawMonthlyTable(ScholarshipKind kind)
    {
        int[] options;
        if (kind == ScholarshipKind.Dainishu) options = config.dainishuMonthlyOptions;
        else if (kind == ScholarshipKind.NyugakuZogaku) options = config.zogakuOptions;
        else
        {
            var s = config.Get(ScholarshipSchool.私立大学);
            options = s != null ? s.daiisshuMonthlyOptions : new int[0];
            EditorGUILayout.LabelField("（私立大学の選べる月額）", EditorStyles.miniLabel);
        }
        if (options == null || options.Length == 0) return;

        foreach (int m in options)
        {
            int mo = kind == ScholarshipKind.NyugakuZogaku ? 1 : 48;
            var p = ScholarshipRules.Preview(kind, m, mo, config);
            if (p == null) continue;
            string head = kind == ScholarshipKind.NyugakuZogaku ? $"{m:N0} 円（1回）" : $"月 {m:N0} 円";
            GUILayout.Label(
                $"{head}：借りる合計 {p.borrowed:N0} 円 → {p.years}年・毎月 {p.monthly:N0} 円・返す合計 {p.totalRepay:N0} 円（利息 {p.interest:N0} 円）",
                EditorStyles.wordWrappedLabel);
        }
    }

    // ------------------------------------------------------------
    // 家計の判定
    // ------------------------------------------------------------

    private void DrawScreening()
    {
        EditorGUILayout.LabelField("世帯の年収ごとに、算定基準額と通る制度を出す", EditorStyles.boldLabel);
        if (taxTable == null)
        {
            EditorGUILayout.HelpBox("税金の表（TaxTable）が見つかりません。上の「税金の表」に入れてください。", MessageType.Warning);
            return;
        }

        motherShare = EditorGUILayout.Slider("母の収入の割合", motherShare, 0f, 0.6f);
        dependentDeduction = Mathf.Max(0, EditorGUILayout.IntField("父が申請する扶養控除（住民税）", dependentDeduction));
        hyotei = EditorGUILayout.Slider("評定平均", hyotei, 1f, 5f);
        incomeFrom = Mathf.Max(0, EditorGUILayout.IntField("表の年収 はじめ", incomeFrom));
        incomeTo = Mathf.Max(incomeFrom, EditorGUILayout.IntField("表の年収 おわり", incomeTo));
        incomeStep = Mathf.Max(100000, EditorGUILayout.IntField("表の年収 刻み", incomeStep));
        EditorGUILayout.HelpBox("扶養控除を 0 にすると「年末調整で申請し忘れた家」の見え方になります。母の割合 0 は片働きです。", MessageType.None);

        // 表の見出し
        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            Cell("年収", 70f, true); Cell("算定基準額", 90f, true); Cell("給付型", 70f, true);
            Cell("第一種", 60f, true); Cell("第二種", 60f, true); Cell("併用", 60f, true);
        }

        int lastKyufu = -1, lastD1 = -1, lastD2 = -1, lastHeiyo = -1;
        for (long total = incomeFrom; total <= incomeTo; total += incomeStep)
        {
            int t = (int)total;
            int mom = Mathf.RoundToInt(t * motherShare);
            int dad = t - mom;
            int bm = TaxCalculator.ResidentTaxableBase(taxTable, mom, TaxCalculator.SocialInsurance(taxTable, mom), 0);
            int bd = TaxCalculator.ResidentTaxableBase(taxTable, dad, TaxCalculator.SocialInsurance(taxTable, dad), dependentDeduction);
            int kijun = ScholarshipRules.KijunGaku(new[] { bm, bd }, config);

            var ky = ScholarshipRules.Screen(ScholarshipKind.Kyufu, kijun, hyotei, config);
            var d1 = ScholarshipRules.Screen(ScholarshipKind.Daiisshu, kijun, hyotei, config);
            var d2 = ScholarshipRules.Screen(ScholarshipKind.Dainishu, kijun, hyotei, config);
            var hy = ScholarshipRules.ScreenHeiyo(kijun, hyotei, config);
            if (ky.passed) lastKyufu = t;
            if (d1.passed) lastD1 = t;
            if (d2.passed) lastD2 = t;
            if (hy.passed) lastHeiyo = t;

            using (new EditorGUILayout.HorizontalScope())
            {
                Cell($"{t / 10000}万", 70f, false);
                Cell($"{kijun:N0}", 90f, false);
                Mark(ky.passed, ky.passed ? $"第{"ⅠⅡⅢ"[ky.tier]}区分" : "×", 70f);
                Mark(d1.passed, d1.passed ? "○" : "×", 60f);
                Mark(d2.passed, d2.passed ? "○" : "×", 60f);
                Mark(hy.passed, hy.passed ? "○" : "×", 60f);
            }
        }

        EditorGUILayout.Space(6);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("通る年収の上限（上の表の範囲・刻みの中で）", EditorStyles.boldLabel);
            Row("給付型（第Ⅲ区分まで）", Limit(lastKyufu));
            Row("併用（第一種の最高月額もここまで）", Limit(lastHeiyo));
            Row("第一種", Limit(lastD1));
            Row("第二種", Limit(lastD2));
        }
    }

    // ------------------------------------------------------------
    // いまのゲーム（再生中）
    // ------------------------------------------------------------

    private void DrawGame()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("本編シーンを再生すると、いまの家の判定と予約・選考の状態が出ます。ボタンで予約の案内・選考をその場で起こせます。", MessageType.Info);
            return;
        }
        var m = ScholarshipManager.I;
        if (m == null) { EditorGUILayout.HelpBox("ScholarshipManager が見つかりません（本編シーンを再生してください）。", MessageType.Warning); return; }
        var gs = GameState.I;
        float today = gs != null ? gs.AgeDays : 0f;
        int sy = GameDate.SchoolYear(today);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("いまの家", EditorStyles.boldLabel);
            Row("日付", $"{GameDate.Format(today)}（{GameDate.SchoolLabel(today)}・学年度 {sy}）");
            int kijun = m.KijunGakuNow();
            float hy = m.HyoteiNow();
            if (kijun < 0) Row("算定基準額（前の年の所得）", "TaxManager が無いので出せない");
            else
            {
                int tier = ScholarshipRules.TierByKijun(kijun, config);
                Row("算定基準額（前の年の所得）", $"{kijun:N0} 円");
                Row("給付型", tier >= 0 ? $"第{ScholarshipDialogs.Roman(tier)}区分の見込み" : "対象外");
                Row("第一種／第二種／併用",
                    $"{Yes(ScholarshipRules.Screen(ScholarshipKind.Daiisshu, kijun, hy, config).passed)} ／ " +
                    $"{Yes(ScholarshipRules.Screen(ScholarshipKind.Dainishu, kijun, hy, config).passed)} ／ " +
                    $"{Yes(ScholarshipRules.ScreenHeiyo(kijun, hy, config).passed)}");
            }
            Row("評定平均", hy > 0f ? hy.ToString("0.0") : "まだ出ていない");
            Row("この学年度に予約できるか", m.CanReserve(sy) ? "できる（5月に案内が出る）" : "できない");
        }

        var s = m.State;
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("予約・選考の状態", EditorStyles.boldLabel);
            Row("予約した学年度", s.reservedSchoolYear >= 0 ? s.reservedSchoolYear.ToString() : "まだ");
            Row("途中の画面", string.IsNullOrEmpty(s.pendingDialog) ? "なし" : s.pendingDialog);
            Row("選考／締め", $"{(s.screened ? "済み" : "まだ")} ／ {(s.closed ? "済み" : "まだ")}{(s.reservationUnused ? "（使わずに終わった）" : "")}");
            Row("入学した学校", s.school >= 0 ? ((ScholarshipSchool)s.school).ToString() : "まだ");
            if (s.entries.Count == 0) Row("申し込み", "なし");
            foreach (var e in s.entries)
            {
                if (e == null) continue;
                string amount = e.Kind == ScholarshipKind.Kyufu ? "" : e.requestedMax ? "最高月額" : e.requestedBelowMax ? "最高月額の1つ下" : $"{e.requestedMonthly:N0}円";
                string result = !e.screened ? "選考まだ" : e.candidate ? "採用候補" + (e.tier >= 0 ? $"（第{ScholarshipDialogs.Roman(e.tier)}区分）" : "") : "不採用：" + e.rejectReason.Replace("\n", "／");
                Row(ScholarshipDialogs.KindName(e.Kind), $"{amount}　{result}");
                if (e.active || e.abolished)
                {
                    string st = e.abolished ? "廃止" : e.suspended ? "停止中" : e.Kind == ScholarshipKind.Kyufu && e.tier < 0 ? "対象外（止まっている）" : "振り込み中";
                    string money = e.Kind == ScholarshipKind.Kyufu
                        ? $"もらった合計 {e.receivedTotal:N0}円（今年度 {e.receivedThisYear:N0}円）・警告 {e.warningCount}回"
                        : $"毎月 {e.currentMonthly:N0}円（学校の額 {e.baseMonthly:N0}円）・借りた合計 {e.borrowedTotal:N0}円";
                    Row("　└ " + st, money);
                }
            }
        }

        EditorGUILayout.LabelField("その場で起こす", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("予約の案内を出す")) m.DebugReserve();
            if (GUILayout.Button("選考する")) m.DebugScreen();
            if (GUILayout.Button("予約を締める（3月末）")) m.DebugClose();
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("在学採用の案内")) m.DebugInSchool();
            if (GUILayout.Button("区分の見直し（10月）")) m.DebugTierReview();
            if (GUILayout.Button("成績の判定（3月末）")) m.DebugYearEndReview();
        }
        Row("在学中", m.IsInSchoolNow ? $"はい（給付型の区分 {(m.EffectiveKyufuTier >= 0 ? "第" + ScholarshipDialogs.Roman(m.EffectiveKyufuTier) + "区分" : "なし")}）" : "いいえ");
        Row("借りた合計／もらった合計", $"{s.TotalBorrowed:N0}円 ／ {s.TotalReceived:N0}円");
        if (GUILayout.Button("奨学金の状態をリセット")) m.DebugReset();
        EditorGUILayout.HelpBox("「予約の案内を出す」は学年に関係なく出します。本番どおりの時期で試すときは、デバッグツールで高3の5月にジャンプしてください。", MessageType.None);
    }

    // ------------------------------------------------------------
    // 照合
    // ------------------------------------------------------------

    private struct Case
    {
        public string name; public ScholarshipKind kind; public long total; public float rateOverride;
        public int years; public int monthly; public long totalRepay; public string source;
    }

    private static readonly Case[] Cases =
    {
        new Case { name = "第一種 国公立・自宅 月4.5万×48", kind = ScholarshipKind.Daiisshu, total = 2160000, years = 14, monthly = 12857, source = "JASSO 返還例（第一種・4年制）" },
        new Case { name = "第一種 月3万×48", kind = ScholarshipKind.Daiisshu, total = 1440000, years = 13, monthly = 9230, source = "JASSO 返還例（第一種・4年制）" },
        new Case { name = "第一種 私立・自宅 月5.4万×48", kind = ScholarshipKind.Daiisshu, total = 2592000, years = 15, monthly = 14400, source = "JASSO 返還例（第一種・4年制）" },
        new Case { name = "第二種 月5万×36・年0.5%", kind = ScholarshipKind.Dainishu, total = 1800000, rateOverride = 0.005f, years = 13, monthly = 11947, totalRepay = 1863847, source = "JASSO 返還例（第二種・3年制）" },
    };

    private void DrawVerification()
    {
        EditorGUILayout.LabelField("JASSO が公表している返還例と、この計算が合っているか", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox($"第二種は、借り終わってから返し始めるまでの利息（設定：{config.graceInterestMonths}か月）を元金に足して計算します。JASSO の正確な計算方法は公表されていないので近似です（差が 0.1% 以内なら「ほぼ一致」）。", MessageType.Info);

        foreach (var c in Cases)
        {
            var cfg = config;
            ScholarshipConfig temp = null;
            if (c.rateOverride > 0f)
            {
                temp = Instantiate(config);
                temp.dainishuAnnualRate = c.rateOverride;
                cfg = temp;
            }
            var p = ScholarshipRules.Plan(c.kind, c.total, cfg);
            if (temp != null) DestroyImmediate(temp);

            bool yearsOk = p != null && p.years == c.years;
            bool monthlyOk = p != null && Near(p.monthly, c.monthly);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(c.name, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(c.source, EditorStyles.miniLabel);
                CompareRow("返す年数", c.years, p != null ? p.years : 0, yearsOk);
                CompareRow("毎月", c.monthly, p != null ? p.monthly : 0, monthlyOk);
                if (c.totalRepay > 0 && p != null)
                {
                    double diff = (p.totalRepay - c.totalRepay) / (double)c.totalRepay * 100.0;
                    CompareRow("返す合計", c.totalRepay, p.totalRepay, Near(p.totalRepay, c.totalRepay), $"（差 {diff:+0.00;-0.00} %）");
                }
            }
        }
    }

    // ------------------------------------------------------------
    // 部品
    // ------------------------------------------------------------

    private static void Row(string label, string value)
    {
        EditorGUILayout.LabelField(label, value);
    }

    /// <summary>差が 0.1% 以内なら合っているとみなす。</summary>
    private static bool Near(long actual, long expected) => expected != 0 && System.Math.Abs(actual - expected) <= System.Math.Abs(expected) * 0.001;

    private static void CompareRow(string label, long expected, long actual, bool ok, string extra = "")
    {
        var old = GUI.color;
        GUI.color = ok ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.6f, 0.5f);
        string word = !ok ? "ずれ" : actual == expected ? "一致" : "ほぼ一致";
        EditorGUILayout.LabelField(label, $"{word}　JASSO {expected:N0}　／　この計算 {actual:N0} {extra}");
        GUI.color = old;
    }

    private static void Cell(string text, float width, bool bold)
    {
        GUILayout.Label(text, bold ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.Width(width));
    }

    private static void Mark(bool pass, string text, float width)
    {
        var old = GUI.color;
        GUI.color = pass ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.6f, 0.5f);
        GUILayout.Label(text, GUILayout.Width(width));
        GUI.color = old;
    }

    private static string Limit(int income) => income < 0 ? "表の範囲では通りません" : $"約 {income / 10000} 万円";

    private static string Yes(bool b) => b ? "○" : "×";
}
