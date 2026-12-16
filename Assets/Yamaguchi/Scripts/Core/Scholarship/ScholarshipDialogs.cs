using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>予約の画面で選んでいる途中の中身（セーブしない。途中でロードしたら最初から選び直す）。</summary>
public class ReservationDraft
{
    public bool inSchool;                       // 在学採用（入学後）の画面か
    public HashSet<ScholarshipKind> skip = new HashSet<ScholarshipKind>();   // もう採用されているので聞かない制度
    public bool hasLoan;                        // もう第一種か第二種が採用されている（入学時特別増額を聞くため）

    public bool kyufu;
    public int daiisshu;        // 月額（0＝申し込まない）
    public bool daiisshuMax;    // 最高月額
    public int dainishu;        // 月額（0＝申し込まない）
    public int zogaku;          // 1回の額（0＝なし）

    public bool AnyLoan => daiisshu > 0 || daiisshuMax || dainishu > 0 || hasLoan;
    public bool Any => kyufu || daiisshu > 0 || daiisshuMax || dainishu > 0 || zogaku > 0;

    /// <summary>選んだ中身を捨てて、同じ画面の種類（予約／在学採用・聞かない制度）で選び直す。</summary>
    public ReservationDraft Fresh() => new ReservationDraft { inSchool = inSchool, skip = new HashSet<ScholarshipKind>(skip), hasLoan = hasLoan };
}

/// <summary>
/// 奨学金の判断・お知らせを、進路と同じ専用パネル（PathPanelUI）で出す（scholarship.md 3・4章）。PathDialogs と同じ形。
/// 文と画像は ScholarshipScreens、カード（選択肢）はここで作る。決めたことは ScholarshipManager に渡す。
/// 数字は ScholarshipConfig・ScholarshipRules から出す（ここに金額を書かない）。
/// </summary>
public static class ScholarshipDialogs
{
    // ─── 予約採用（高3・浪人中の5月）─────────────────────────────────

    /// <summary>予約の案内（画面0）。「申し込みを考える」で画面1へ、「使わない」でその場で決まる。d が在学採用なら在学採用の文。</summary>
    public static void ShowIntro(ScholarshipManager m, ReservationDraft d = null)
    {
        if (d == null) d = new ReservationDraft();
        var options = new List<PathPanelUI.Option>
        {
            new PathPanelUI.Option
            {
                title = "申し込みを考える", sub = "3つの制度を順に見る",
                note = "給付型：返さなくてよい。収入の条件がきびしい\n第一種：無利子で借りる。評定が必要\n第二種：利息が付くが借りやすい",
                buttonLabel = "次へ", debugKey = "scholar:consider",
                onSelect = () => ShowKyufu(m, d.Fresh()),
            },
            new PathPanelUI.Option
            {
                title = "使わない", sub = "学費は家のお金で払う",
                note = d.inSchool ? "このあとは申し込めない。" : "あとで必要になったら、入学した4月にもう一度申し込める。",
                buttonLabel = "使わない", debugKey = "scholar:none",
                onSelect = () => Finish(m, d.Fresh()),
            },
        };
        Show(m, d.inSchool ? "scholar_intro_zaigaku" : "scholar_intro", null, options);
    }

    /// <summary>画面1：給付型。</summary>
    public static void ShowKyufu(ScholarshipManager m, ReservationDraft d)
    {
        if (d.skip.Contains(ScholarshipKind.Kyufu)) { ShowDaiisshu(m, d); return; }
        var c = m.Config;
        int kijun = m.KijunGakuNow();
        int tier = kijun >= 0 ? ScholarshipRules.TierByKijun(kijun, c) : -1;
        float hyotei = m.HyoteiNow();

        string status = kijun < 0 ? "収入の記録が無いので、見込みは出せない" : tier >= 0
            ? $"前の年の収入から見ると：第{Roman(tier)}区分の見込み"
            : $"前の年の収入から見ると：基準を超えている（通らない可能性が高い）";

        var apply = new PathPanelUI.Option
        {
            title = "申し込む",
            sub = tier >= 0 ? $"第{Roman(tier)}区分の見込み" : "通らないかも",
            note = tier >= 0
                ? $"毎月 国公立{Man(ScholarshipRules.KyufuMonthly(tier, ScholarshipSchool.国公立大学, c))}／私立・専門{Man(ScholarshipRules.KyufuMonthly(tier, ScholarshipSchool.私立大学, c))}。授業料・入学金も減る。"
                : $"算定基準額 {Yen(kijun)}。第Ⅲ区分の基準は {Yen(LastTierLimit(c))}未満。",
            buttonLabel = "申し込む", debugKey = "kyufu:1",
            onSelect = () => { d.kyufu = true; ShowDaiisshu(m, d); },
        };
        if (hyotei < c.daiisshuHyoteiLine)
        {
            apply.note += "\n評定が3.5未満なので、学修計画書を出して申し込む。";
            apply.buttonLabel = "計画書で申し込む";
        }
        var options = new List<PathPanelUI.Option>
        {
            apply,
            new PathPanelUI.Option
            {
                title = "申し込まない", sub = "", note = "給付型は使わない。",
                buttonLabel = "申し込まない", debugKey = "kyufu:0",
                onSelect = () => { d.kyufu = false; ShowDaiisshu(m, d); },
            },
        };
        Show(m, "scholar_kyufu", new Dictionary<string, string> { { "status", status } }, options);
    }

    /// <summary>画面2：第一種（無利子）。額は入学した学校で決まるので、学校ごとの額を並べる。</summary>
    public static void ShowDaiisshu(ScholarshipManager m, ReservationDraft d)
    {
        if (d.skip.Contains(ScholarshipKind.Daiisshu)) { ShowDainishu(m, d); return; }
        var c = m.Config;
        int kijun = m.KijunGakuNow();
        float hyotei = m.HyoteiNow();
        bool canMax = kijun >= 0 && ScholarshipRules.CanChooseDaiisshuMax(kijun, c);

        string hy = hyotei <= 0f ? "評定：まだ出ていない"
            : hyotei >= c.daiisshuHyoteiLine ? $"評定平均 {hyotei:0.0}：基準内"
            : $"評定平均 {hyotei:0.0}：基準の{c.daiisshuHyoteiLine:0.0}に届いていない";
        string inc = kijun < 0 ? "収入：判定できない" : kijun <= c.daiisshuKijunLimit ? "収入：基準内" : "収入：基準を超えている（通らない可能性が高い）";

        var options = new List<PathPanelUI.Option>
        {
            new PathPanelUI.Option
            {
                title = "申し込まない", note = "第一種は使わない。", buttonLabel = "選ぶ", debugKey = "d1:0",
                onSelect = () => { d.daiisshu = 0; d.daiisshuMax = false; ShowDainishu(m, d); },
            },
        };

        foreach (int amount in DaiisshuCommonAmounts(c))
        {
            int a = amount;
            var plan = ScholarshipRules.Preview(ScholarshipKind.Daiisshu, a, c.previewMonths, c);
            string note = plan != null ? $"返すのは {plan.years}年・毎月{Yen(plan.monthly)}。" : "";
            string missing = MissingSchools(a, c);
            if (missing != "") note += $"\n{missing}は1つ下の額になる。";
            options.Add(new PathPanelUI.Option
            {
                title = $"月{Man(a)}", sub = $"{c.previewMonths / 12}年で{Man((long)a * c.previewMonths)}",
                note = note, buttonLabel = "選ぶ", debugKey = "d1:" + a,
                onSelect = () => { d.daiisshu = a; d.daiisshuMax = false; ShowDainishu(m, d); },
            });
        }

        var max = new PathPanelUI.Option
        {
            title = "最高月額", sub = "学校で額が決まる",
            note = $"国公立 {Man(MaxOf(ScholarshipSchool.国公立大学, c))}\n私立 {Man(MaxOf(ScholarshipSchool.私立大学, c))}\n専門 {Man(MaxOf(ScholarshipSchool.専門学校, c))}",
            buttonLabel = "選ぶ", debugKey = "d1:max",
            enabled = canMax,
            onSelect = () => { d.daiisshu = 0; d.daiisshuMax = true; ShowDainishu(m, d); },
        };
        if (!canMax) max.note = "収入が併用の基準を超えているので選べない。";
        options.Add(max);

        Show(m, "scholar_daiisshu", new Dictionary<string, string> { { "status", hy + "／" + inc } }, options);
    }

    /// <summary>画面3：第二種（有利子）。額ごとに返す合計の目安と、第一種と合わせた毎月の額を出す。</summary>
    public static void ShowDainishu(ScholarshipManager m, ReservationDraft d)
    {
        if (d.skip.Contains(ScholarshipKind.Dainishu)) { Next(m, d); return; }
        var c = m.Config;

        var options = new List<PathPanelUI.Option>
        {
            new PathPanelUI.Option
            {
                title = "申し込まない", note = "第二種は使わない。", buttonLabel = "選ぶ", debugKey = "d2:0",
                onSelect = () => { d.dainishu = 0; Next(m, d); },
            },
        };
        foreach (int amount in c.dainishuMonthlyOptions)
        {
            int a = amount;
            var plan = ScholarshipRules.Preview(ScholarshipKind.Dainishu, a, c.previewMonths, c);
            string note = plan != null ? $"返す {Man(plan.totalRepay)}\n利息 {Man(plan.interest)}" : "";
            options.Add(new PathPanelUI.Option
            {
                title = $"月{Man(a)}", sub = $"{c.previewMonths / 12}年で{Man((long)a * c.previewMonths)}",
                note = note, buttonLabel = "選ぶ", debugKey = "d2:" + a,
                onSelect = () => { d.dainishu = a; Next(m, d); },
            });
        }

        var tokens = new Dictionary<string, string>
        {
            { "rate", Percent(c.dainishuAnnualRate) },
            { "chosen", "ここまで：" + Summary(d, c, includeDainishu: false, oneLine: true) },
        };
        Show(m, "scholar_dainishu", tokens, options);
    }

    /// <summary>第二種のあと：第一種か第二種を申し込んだときだけ画面4（入学時特別増額）。無ければ確認へ。</summary>
    private static void Next(ScholarshipManager m, ReservationDraft d)
    {
        if (d.AnyLoan && !d.skip.Contains(ScholarshipKind.NyugakuZogaku)) ShowZogaku(m, d);
        else { d.zogaku = 0; ShowConfirm(m, d); }
    }

    /// <summary>画面4：入学時特別増額。</summary>
    public static void ShowZogaku(ScholarshipManager m, ReservationDraft d)
    {
        var c = m.Config;
        var options = new List<PathPanelUI.Option>
        {
            new PathPanelUI.Option
            {
                title = "なし", note = "追加では借りない。", buttonLabel = "選ぶ", debugKey = "zogaku:0",
                onSelect = () => { d.zogaku = 0; ShowConfirm(m, d); },
            },
        };
        foreach (int amount in c.zogakuOptions)
        {
            int a = amount;
            var plan = ScholarshipRules.Preview(ScholarshipKind.NyugakuZogaku, a, 1, c);
            options.Add(new PathPanelUI.Option
            {
                title = Man(a), sub = "1回だけ",
                note = plan != null ? $"返す {Man(plan.totalRepay)}\n利息 {Man(plan.interest)}" : "",
                buttonLabel = "選ぶ", debugKey = "zogaku:" + a,
                onSelect = () => { d.zogaku = a; ShowConfirm(m, d); },
            });
        }
        Show(m, "scholar_zogaku", new Dictionary<string, string> { { "rate", Percent(c.dainishuAnnualRate + c.zogakuRateExtra) } }, options);
    }

    /// <summary>最後の確認。「最初から選び直す」は画面1からやり直す（それまでの選択は捨てる）。</summary>
    public static void ShowConfirm(ScholarshipManager m, ReservationDraft d)
    {
        var c = m.Config;
        var ok = new PathPanelUI.Option
        {
            title = d.Any ? "申し込む" : "奨学金を使わない",
            sub = d.Any ? Totals(d, c) : "",
            note = d.Any ? Summary(d, c, includeDainishu: true, oneLine: false) : "どれにも申し込まない。学費は家のお金で払う。",
            buttonLabel = d.Any ? "申し込む" : "これでよい", debugKey = "confirm:1",
            onSelect = () => Finish(m, d),
        };
        var redo = new PathPanelUI.Option
        {
            title = "最初から選び直す", note = "はじめの画面から選び直す。",
            buttonLabel = "選び直す", debugKey = "confirm:0",
            onSelect = () => ShowKyufu(m, d.Fresh()),
        };
        Show(m, d.inSchool ? "scholar_confirm_zaigaku" : "scholar_confirm", null, new List<PathPanelUI.Option> { ok, redo });
    }

    private static void Finish(ScholarshipManager m, ReservationDraft d)
    {
        if (d.inSchool) m.ConfirmInSchool(d);
        else m.ConfirmReservation(d);
    }

    // ─── 選考（9月）─────────────────────────────────

    /// <summary>第一種と第二種の両方に通ったが、併用の基準を超えていたとき。どちらか1つを選ぶ。</summary>
    public static void ShowHeiyoChoice(ScholarshipManager m)
    {
        var c = m.Config;
        var s = m.State;
        var e1 = s.Get(ScholarshipKind.Daiisshu, false);
        var e2 = s.Get(ScholarshipKind.Dainishu, false);
        var p2 = e2 != null ? ScholarshipRules.Preview(ScholarshipKind.Dainishu, e2.requestedMonthly, c.previewMonths, c) : null;
        var options = new List<PathPanelUI.Option>
        {
            new PathPanelUI.Option
            {
                title = "第一種（無利子）", sub = e1 != null ? DaiisshuLabel(e1, c) : "",
                note = "利息が付かない。借りられる額は小さい。",
                buttonLabel = "第一種にする", debugKey = "heiyo:1",
                onSelect = () => m.ChooseHeiyo(true),
            },
            new PathPanelUI.Option
            {
                title = "第二種（有利子）", sub = e2 != null ? $"月{Man(e2.requestedMonthly)}" : "",
                note = "多く借りられる。利息が付く" + (p2 != null ? $"（{c.previewMonths / 12}年借りると利息 {Man(p2.interest)}）。" : "。"),
                buttonLabel = "第二種にする", debugKey = "heiyo:2",
                onSelect = () => m.ChooseHeiyo(false),
            },
        };
        Show(m, "scholar_heiyo", null, options);
    }

    /// <summary>選考の結果。制度ごとに1行（採用候補／不採用と理由）を、横長のカード1枚に並べる。</summary>
    public static void ShowResult(ScholarshipManager m)
    {
        var c = m.Config;
        var sb = new StringBuilder();
        var only = m.LastScreened;
        bool anyPass = false;
        foreach (ScholarshipKind kind in Enum.GetValues(typeof(ScholarshipKind)))
        {
            var e = m.State.Get(kind, false);
            if (e == null || !e.applied) continue;
            if (only != null && only.Count > 0 && !Contains(only, kind)) continue;
            if (e.candidate) anyPass = true;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(KindName(kind)).Append("：");
            if (e.candidate)
            {
                sb.Append("採用候補");
                if (kind == ScholarshipKind.Kyufu && e.tier >= 0) sb.Append($"（第{Roman(e.tier)}区分）");
                else if (kind == ScholarshipKind.Daiisshu) sb.Append($"（{DaiisshuLabel(e, c)}）");
                else if (e.requestedMonthly > 0) sb.Append(kind == ScholarshipKind.NyugakuZogaku ? $"（{Man(e.requestedMonthly)}）" : $"（月{Man(e.requestedMonthly)}）");
            }
            else sb.Append("不採用　").Append((e.rejectReason ?? "").Replace("\n", "／"));
        }
        var card = new PathPanelUI.Option
        {
            title = anyPass ? "結果" : "どれも通らなかった",
            note = sb.ToString(), buttonLabel = "わかった", debugKey = "result:ok",
        };
        Show(m, m.IsInSchoolNow ? "scholar_result_zaigaku" : "scholar_result", null, new List<PathPanelUI.Option> { card });
    }

    private static bool Contains(IReadOnlyList<ScholarshipKind> list, ScholarshipKind k)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == k) return true;
        return false;
    }

    // ─── 入学してから ─────────────────────────────────

    /// <summary>振り込みが始まったお知らせ。制度ごとに毎月の額（第一種は併給調整のあと）。</summary>
    public static void ShowStarted(ScholarshipManager m, List<ScholarshipKind> started)
    {
        var c = m.Config;
        var school = m.School ?? ScholarshipSchool.私立大学;
        var lines = new List<string>();
        foreach (var kind in started)
        {
            var e = m.State.Get(kind, false);
            if (e == null) continue;
            switch (kind)
            {
                case ScholarshipKind.Kyufu:
                    lines.Add($"給付型：毎月 {Yen(e.baseMonthly)}（第{Roman(e.tier)}区分・返さなくてよい）。授業料が1回 {Yen(ScholarshipRules.ReductionCap(e.tier, school, true, c) / Math.Max(1, c.tuitionPaymentsPerYear))} まで減る");
                    break;
                case ScholarshipKind.Daiisshu:
                    string d1 = $"第一種：毎月 {Yen(e.currentMonthly)}（無利子・借りたお金）";
                    if (!e.requestedMax && !e.requestedBelowMax && e.baseMonthly != e.requestedMonthly) d1 += $"。{SchoolShort(school)}には月{Man(e.requestedMonthly)}が無いので月{Man(e.baseMonthly)}にした";
                    if (e.currentMonthly < e.baseMonthly) d1 += e.currentMonthly == 0 ? "。給付型を受けるので0円になった" : $"。給付型を受けるので月{Man(e.baseMonthly)}から減った";
                    lines.Add(d1);
                    break;
                case ScholarshipKind.Dainishu:
                    lines.Add($"第二種：毎月 {Yen(e.currentMonthly)}（利息が付く・借りたお金）");
                    break;
                case ScholarshipKind.NyugakuZogaku:
                    lines.Add($"入学時の追加：{Yen(e.baseMonthly)}（今月1回だけ・借りたお金）");
                    break;
            }
        }
        if (lines.Count > 0) ShowInfo("scholar_start", null, "今月から", lines);
    }

    /// <summary>お知らせ（横長のカード1枚に、1行ずつ並べる）。</summary>
    public static void ShowInfo(string id, Dictionary<string, string> tokens, string cardTitle, List<string> lines)
    {
        ScholarshipScreens.Resolve(id, tokens, out string title, out string desc, out Sprite image);
        var card = new PathPanelUI.Option { title = cardTitle, note = string.Join("\n", lines), buttonLabel = "わかった", debugKey = "info:ok" };
        PathPanelUI.Show(title, desc, new List<PathPanelUI.Option> { card }, image);
    }

    /// <summary>入学しなかったので、予約を使わずに終わったお知らせ。</summary>
    public static void ShowUnused(ScholarshipManager m, bool ronin, bool canReserveAgain)
    {
        string status = canReserveAgain ? "来年の5月に、もう一度申し込める。" : "予約に申し込める期間は過ぎた。";
        ScholarshipScreens.Resolve(ronin ? "scholar_unused_ronin" : "scholar_unused_job",
            new Dictionary<string, string> { { "status", status } }, out string title, out string desc, out Sprite image);
        PathPanelUI.ShowNotice(title, desc, image);
    }

    // ─── 部品 ─────────────────────────────────

    private static void Show(ScholarshipManager m, string id, Dictionary<string, string> tokens, List<PathPanelUI.Option> options)
    {
        ScholarshipScreens.Resolve(id, tokens, out string title, out string desc, out Sprite image);
        PathPanelUI.Show(title, desc, options, image);
    }

    /// <summary>第一種で、どの学校にもある最高月額より下の額（2万・3万・4万など）。並べて重複を除く。</summary>
    private static List<int> DaiisshuCommonAmounts(ScholarshipConfig c)
    {
        var set = new SortedSet<int>();
        foreach (var s in c.schools)
        {
            if (s == null || s.daiisshuMonthlyOptions == null) continue;
            for (int i = 0; i < s.daiisshuMonthlyOptions.Length - 1; i++) set.Add(s.daiisshuMonthlyOptions[i]);
        }
        return new List<int>(set);
    }

    /// <summary>その額を選べない学校の名前（「国公立」など）。全部で選べれば空。</summary>
    private static string MissingSchools(int amount, ScholarshipConfig c)
    {
        var names = new List<string>();
        foreach (var s in c.schools)
        {
            if (s == null || s.daiisshuMonthlyOptions == null) continue;
            if (Array.IndexOf(s.daiisshuMonthlyOptions, amount) < 0) names.Add(SchoolShort(s.school));
        }
        return string.Join("・", names);
    }

    private static int MaxOf(ScholarshipSchool school, ScholarshipConfig c)
    {
        var s = c.Get(school);
        return s != null ? s.DaiisshuMax : 0;
    }

    /// <summary>画面で合計を出すときの第一種の月額（最高月額は私立大学の額で見積もる）。</summary>
    private static int DaiisshuPreviewMonthly(ReservationDraft d, ScholarshipConfig c)
    {
        if (d.daiisshuMax) return MaxOf(ScholarshipSchool.私立大学, c);
        return d.daiisshu;
    }

    private static string DaiisshuLabel(ScholarshipEntry e, ScholarshipConfig c)
    {
        if (e.requestedMax) return "最高月額";
        if (e.requestedBelowMax) return "最高月額の1つ下";
        return $"月{Man(e.requestedMonthly)}";
    }

    /// <summary>選んだものの一覧。</summary>
    private static string Summary(ReservationDraft d, ScholarshipConfig c, bool includeDainishu, bool oneLine)
    {
        var parts = new List<string>();
        if (!d.skip.Contains(ScholarshipKind.Kyufu)) parts.Add("給付型 " + (d.kyufu ? "申し込む" : "なし"));
        if (!d.skip.Contains(ScholarshipKind.Daiisshu)) parts.Add("第一種 " + (d.daiisshuMax ? "最高月額" : d.daiisshu > 0 ? $"月{Man(d.daiisshu)}" : "なし"));
        if (includeDainishu)
        {
            if (!d.skip.Contains(ScholarshipKind.Dainishu)) parts.Add("第二種 " + (d.dainishu > 0 ? $"月{Man(d.dainishu)}" : "なし"));
            if (d.AnyLoan && !d.skip.Contains(ScholarshipKind.NyugakuZogaku)) parts.Add("入学時の追加 " + (d.zogaku > 0 ? Man(d.zogaku) : "なし"));
        }
        if (parts.Count == 0) parts.Add("なし");
        if (oneLine) return string.Join("／", parts);
        var lines = new List<string>();
        for (int i = 0; i < parts.Count; i += 2) lines.Add(i + 1 < parts.Count ? parts[i] + "／" + parts[i + 1] : parts[i]);
        if (d.kyufu) lines.Add("給付型は通れば返さなくてよい");
        if (d.daiisshuMax) lines.Add("最高月額は私立大学の額で計算");
        return string.Join("\n", lines);
    }

    /// <summary>借りるお金の毎月の合計と、卒業までに借りる合計（目安・1行）。借りなければ給付型だけ。</summary>
    private static string Totals(ReservationDraft d, ScholarshipConfig c)
    {
        int monthlyLoan = DaiisshuPreviewMonthly(d, c) + d.dainishu;
        long borrow = (long)monthlyLoan * c.previewMonths + d.zogaku;
        if (borrow <= 0) return "給付型だけ（借りない）";
        return monthlyLoan > 0
            ? $"毎月{Man(monthlyLoan)}・{c.previewMonths / 12}年で{Man(borrow)}借りる"
            : $"{Man(borrow)}借りる";
    }

    private static int LastTierLimit(ScholarshipConfig c)
    {
        return c.kyufuTierLimits != null && c.kyufuTierLimits.Length > 0 ? c.kyufuTierLimits[c.kyufuTierLimits.Length - 1] : 0;
    }

    public static string KindName(ScholarshipKind k)
    {
        switch (k)
        {
            case ScholarshipKind.Kyufu: return "給付型";
            case ScholarshipKind.Daiisshu: return "第一種";
            case ScholarshipKind.Dainishu: return "第二種";
            case ScholarshipKind.NyugakuZogaku: return "入学時の追加";
        }
        return k.ToString();
    }

    private static string SchoolShort(ScholarshipSchool s)
    {
        switch (s)
        {
            case ScholarshipSchool.国公立大学: return "国公立";
            case ScholarshipSchool.私立大学: return "私立";
            default: return "専門";
        }
    }

    public static string Roman(int tier) => tier >= 0 && tier < 3 ? "ⅠⅡⅢ".Substring(tier, 1) : "?";

    public static string Yen(long yen) => $"{yen:N0}円";

    /// <summary>「3万円」「1.28万円」「約33万円」「約298万円」。</summary>
    public static string Man(long yen)
    {
        if (yen % 10000 == 0) return $"{yen / 10000}万円";
        if (yen < 100000) return $"{yen / 10000.0:0.##}万円";
        return $"約{Math.Round(yen / 10000.0):0}万円";
    }

    private static string Percent(float rate) => $"{rate * 100f:0.0##}";
}
