using System.Collections.Generic;
using Maruyama.Events;
using UnityEngine;

/// <summary>
/// 奨学金の画面（PathPanelUI に出す）の「文と画像」。PathScreens と同じ考え方で、イベントツールで作った EventData を id で探し、
/// タイトル・説明・画像を使う。アセットが無ければ、ここに書いた既定の文で出す。選択肢（カード）は ScholarshipDialogs が作る。
/// 置き場所：Assets/Yamaguchi/Resources/Events/（id は scholar_ で始める。出方は「コードから」）。
///
/// 説明に使える差し込み：{name}（子の名前・PathPanelUI が置き換える）{status}（収入・評定から見た見込み）
/// {rate}（第二種の利率）{chosen}（ここまでに選んだもの）{school}（入学した学校）
/// </summary>
public static class ScholarshipScreens
{
    public const string ResourcesPath = "Events";
    public const string IdPrefix = "scholar_";

    public class Def
    {
        public string id, title, description, imageNote;
        public Def(string id, string title, string description, string imageNote)
        { this.id = id; this.title = title; this.description = description; this.imageNote = imageNote; }
    }

    public static readonly Def[] All =
    {
        new Def("scholar_intro", "奨学金の予約ができます",
            "大学・専門学校に進むなら、今のうちに奨学金を申し込める（予約採用）。結果は9月に出る。",
            "高校で奨学金の案内のプリントを受け取る子"),
        new Def("scholar_kyufu", "給付型奨学金に申し込む？",
            "返さなくてよいお金。授業料・入学金も減る。ただし収入の条件がきびしい。\n{status}",
            "奨学金の書類を見る親子"),
        new Def("scholar_daiisshu", "第一種奨学金（無利子）に申し込む？",
            "無利子で借りる。卒業後に{name}が返す。\n{status}",
            "奨学金の書類を見る親子"),
        new Def("scholar_dainishu", "第二種奨学金（有利子）に申し込む？",
            "利息が付く（今の利率 年{rate}%）が、借りやすい。卒業後に{name}が返す。\n{chosen}",
            "奨学金の書類を見る親子"),
        new Def("scholar_zogaku", "入学のときに追加で借りる？",
            "入学後の最初の振り込みで1回だけ入る。3月の入学金の支払いには間に合わない。利息は第二種より少し高い（年{rate}%）。",
            "入学手続きの書類と電卓"),
        new Def("scholar_confirm", "この組み合わせで申し込みますか？",
            "結果は9月に出る。条件を満たしていなくても申し込める。",
            "申込書に記入する子"),
        new Def("scholar_heiyo", "第一種と第二種のどちらかを選ぶ",
            "収入が「両方を一緒に借りる」基準を超えていた。どちらか1つなら借りられる。",
            "奨学金の通知を読む親子"),
        new Def("scholar_result", "奨学金の選考の結果",
            "申し込んだ奨学金の結果が出た。お金が入るのは入学してから。",
            "奨学金の通知を読む親子"),
        new Def("scholar_intro_zaigaku", "奨学金に申し込める（在学採用）",
            "入学した今からでも、まだ使っていない奨学金に申し込める。結果はすぐに出て、通れば来月から振り込まれる。",
            "大学の窓口で奨学金の案内を受け取る子"),
        new Def("scholar_confirm_zaigaku", "この組み合わせで申し込みますか？",
            "結果はすぐに出る。通れば来月から振り込まれる。",
            "申込書に記入する子"),
        new Def("scholar_result_zaigaku", "奨学金の選考の結果",
            "在学採用の結果が出た。通ったものは来月から振り込まれる。",
            "奨学金の通知を読む子"),
        new Def("scholar_start", "奨学金の振り込みが始まる",
            "{name}の口座に、毎月奨学金が振り込まれる。借りたお金は卒業後に{name}が返す。",
            "通帳を見る子"),
        new Def("scholar_change", "奨学金のお知らせ",
            "奨学金の額が変わった。",
            "奨学金の通知を読む親子"),
        new Def("scholar_review", "給付型奨学金の成績の判定",
            "給付型は毎年、成績で続けられるかを判定される。",
            "成績表を見る子"),
        new Def("scholar_repeat", "給付型奨学金の打ち切り",
            "給付型は、決められた年数で卒業できないと打ち切りになる。",
            "成績表を見て落ち込む子"),
        new Def("scholar_unused_job", "奨学金の予約は使わずに終わった",
            "{name}は就職するので、予約した奨学金は使わない。",
            "通知を片付ける親"),
        new Def("scholar_unused_ronin", "今年の奨学金の予約は使わずに終わった",
            "{name}は浪人するので、今年の予約は使わない。{status}",
            "通知を片付ける親"),
    };

    private static Dictionary<string, EventData> assets;

    public static Def FindDef(string id)
    {
        foreach (var d in All) if (d.id == id) return d;
        return null;
    }

    /// <summary>id のイベントのアセット（無ければ null）。</summary>
    public static EventData FindAsset(string id)
    {
        if (assets == null)
        {
            assets = new Dictionary<string, EventData>();
            foreach (var e in Resources.LoadAll<EventData>(ResourcesPath))
                if (e != null && !string.IsNullOrEmpty(e.id) && e.id.StartsWith(IdPrefix) && !assets.ContainsKey(e.id)) assets[e.id] = e;
        }
        EventData found;
        return id != null && assets.TryGetValue(id, out found) ? found : null;
    }

    /// <summary>出す中身。アセット → 既定の文 の順で使い、差し込みを置き換える。</summary>
    public static void Resolve(string id, Dictionary<string, string> tokens, out string title, out string description, out Sprite image)
    {
        title = description = ""; image = null;
        var def = FindDef(id);
        var asset = FindAsset(id);
        if (def != null) { title = def.title; description = def.description; }
        if (asset != null)
        {
            if (!string.IsNullOrWhiteSpace(asset.title)) title = asset.title;
            if (!string.IsNullOrWhiteSpace(asset.description)) description = asset.description;
            image = asset.iconSprite;
        }
        title = Replace(title, tokens);
        description = Replace(description, tokens).TrimEnd('\n', ' ');
    }

    private static string Replace(string s, Dictionary<string, string> tokens)
    {
        if (string.IsNullOrEmpty(s) || tokens == null) return s ?? "";
        foreach (var kv in tokens) s = s.Replace("{" + kv.Key + "}", kv.Value ?? "");
        return s;
    }
}
