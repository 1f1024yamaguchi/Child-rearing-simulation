using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>同じミニゲームの出し方の決まり。</summary>
public enum MiniGameRepeatRule
{
    制限なし,
    前回と同じは避ける,
    全部出るまで繰り返さない,
}

/// <summary>
/// 出番表の1行＝ミニゲーム1本ぶんの「いつ・どれくらい出すか」。
/// 出番の日の子どもの年齢が [from, to) のとき、月が合えば候補になる。
/// 同じ種類を複数行持てる（期間ごとに重みを変えたいとき）。
/// </summary>
[Serializable]
public class MiniGameScheduleEntry
{
    public MiniGameKind kind;

    [Tooltip("OFF のあいだは出ない。新しく足したミニゲームは最初 OFF にしてある")]
    public bool enabled = true;

    [Tooltip("出番の日の子どもの年齢が、ここ以上のときだけ出る（歳）")] public int fromYears;
    [Tooltip("同（か月）。0〜11")] public int fromMonths;
    [Tooltip("出番の日の子どもの年齢が、ここ未満のときだけ出る（歳）")] public int toYears = 3;
    [Tooltip("同（か月）。0〜11")] public int toMonths;

    [Tooltip("出す月をしぼる。ビット0＝1月 … ビット11＝12月。0 のときは、どの出番の月でも出る")]
    public int monthMask;

    [Tooltip("候補が複数あるときの選ばれやすさ。0 のものは、重みのある候補がほかにあれば選ばれない")]
    public float weight = 1f;

    [Tooltip("一生のうちに出る回数の上限。0 は無制限、1 なら一度きり")]
    public int maxPlays;

    [Tooltip("ON のとき、この期間の出番では、ほかのミニゲームより先にこれを出す（上限に達したら出ない）。出番を指定したいときは、期間を1回ぶんだけにして ON にする")]
    public bool priority;

    public int FromIndex { get { return fromYears * 12 + fromMonths; } }
    public int ToIndex { get { return toYears * 12 + toMonths; } }

    /// <summary>slot（通算の月番号 = 歳×12 + 月 − 1）が期間の中か。</summary>
    public bool InWindow(int slot) { return slot >= FromIndex && slot < ToIndex; }

    /// <summary>month（1〜12）が出す月か。</summary>
    public bool MonthAllowed(int month)
    {
        return monthMask == 0 || (monthMask & (1 << (month - 1))) != 0;
    }

    public void SetMonth(int month, bool on)
    {
        int bit = 1 << (month - 1);
        monthMask = on ? (monthMask | bit) : (monthMask & ~bit);
    }

    public string PeriodText()
    {
        return fromYears + "歳" + fromMonths + "か月 〜 " + toYears + "歳" + toMonths + "か月未満";
    }

    public string MonthsText()
    {
        if (monthMask == 0) return "どの出番の月でも";
        var sb = new StringBuilder();
        for (int m = 1; m <= 12; m++)
        {
            if (!MonthAllowed(m)) continue;
            if (sb.Length > 0) sb.Append('・');
            sb.Append(m);
        }
        return sb.Append("月だけ").ToString();
    }
}

/// <summary>
/// ミニゲームの出番表。「どの年齢の、どの出番に、どのミニゲームを出すか」と、
/// 「同じゲームをどう避けるか」をここで決める。実体は Resources/MiniGameSchedule.asset。
/// 編集はメニュー「子育て → ミニゲーム → 確認ウィンドウ」から。
///
/// 新しいミニゲームを足すときは MiniGameKind に1つ足すだけで、この表にも自動で行が増える（最初は OFF）。
/// 足し方の全手順は docs（game-design/minigame.md）。
/// </summary>
[CreateAssetMenu(menuName = "子育て/ミニゲームの出番表", fileName = "MiniGameSchedule")]
public class MiniGameSchedule : ScriptableObject
{
    public const string ResourceName = "MiniGameSchedule";
    public const string AssetPath = "Assets/Yamaguchi/Resources/MiniGameSchedule.asset";

    [Header("出番（いつ出るか）")]
    [Tooltip("最初の出番の月。既定は6月（0歳6月1日が1回目）")]
    [Range(1, 12)] public int firstMonth = 6;
    [Tooltip("何か月ごとに出番が来るか。既定は6か月（6月・12月）")]
    [Range(1, 12)] public int intervalMonths = 6;
    [Tooltip("出番の月の何日に出すか")]
    [Range(1, 28)] public int triggerDay = 1;

    [Header("同じゲームの出し方")]
    [Tooltip("制限なし＝毎回ただの抽選／前回と同じは避ける＝ほかに候補があれば前回のものを外す／全部出るまで繰り返さない＝候補を1周するまで同じものを出さない")]
    public MiniGameRepeatRule repeatRule = MiniGameRepeatRule.全部出るまで繰り返さない;

    [Header("ミニゲームごとの出し方")]
    public List<MiniGameScheduleEntry> entries = new List<MiniGameScheduleEntry>();

    private static MiniGameSchedule cached;
    private static bool warned;

    /// <summary>Resources/MiniGameSchedule を読む。無ければ初期値（コードの中）で動く。</summary>
    public static MiniGameSchedule Load()
    {
        if (cached != null) return cached;
        cached = Resources.Load<MiniGameSchedule>(ResourceName);
        if (cached == null)
        {
            if (!warned)
            {
                warned = true;
                Debug.LogWarning("[MiniGameSchedule] Resources/MiniGameSchedule が見つかりません。コードの初期値で動きます。" +
                                 "メニュー「子育て → ミニゲーム → 出番表を作る・更新する」で作ってください。");
            }
            cached = CreateDefault();
        }
        return cached;
    }

    public static void ClearCache() { cached = null; }

    /// <summary>初期値の出番表（メモリ上だけ）。</summary>
    public static MiniGameSchedule CreateDefault()
    {
        var t = CreateInstance<MiniGameSchedule>();
        t.hideFlags = HideFlags.DontSave;
        t.ResetToDefault();
        return t;
    }

    /// <summary>初期値に戻す。乳幼児期・幼児期・小学生期のゲームを ON にする。</summary>
    public void ResetToDefault()
    {
        firstMonth = 6;
        intervalMonths = 6;
        triggerDay = 1;
        repeatRule = MiniGameRepeatRule.全部出るまで繰り返さない;
        entries = new List<MiniGameScheduleEntry>();
        entries.Add(new MiniGameScheduleEntry { kind = MiniGameKind.ミルクの温度合わせ, toYears = 3 });
        entries.Add(new MiniGameScheduleEntry { kind = MiniGameKind.寝かしつけ, toYears = 3 });
        entries.Add(new MiniGameScheduleEntry { kind = MiniGameKind.ミルクを飲ませる, toYears = 3 });
        entries.Add(new MiniGameScheduleEntry { kind = MiniGameKind.おかたづけ, enabled = true, fromYears = 3, toYears = 6 });
        entries.Add(new MiniGameScheduleEntry { kind = MiniGameKind.なぞり書き, enabled = true, fromYears = 6, toYears = 12 });
        entries.Add(new MiniGameScheduleEntry { kind = MiniGameKind.探し物, enabled = true, fromYears = 6, toYears = 12 });
        SyncWithKinds();
    }

    /// <summary>
    /// MiniGameKind にあって表に無い種類を、OFF の行として足す。足した種類を返す。
    /// 新しいミニゲームを足したあと、表に反映し忘れないための仕組み（エディタが自動で呼ぶ）。
    /// </summary>
    public List<MiniGameKind> SyncWithKinds()
    {
        var added = new List<MiniGameKind>();
        foreach (MiniGameKind k in Enum.GetValues(typeof(MiniGameKind)))
        {
            bool has = false;
            foreach (var e in entries)
            {
                if (e != null && e.kind == k) { has = true; break; }
            }
            if (has) continue;
            entries.Add(new MiniGameScheduleEntry { kind = k, enabled = false, fromYears = 0, toYears = 0 });
            added.Add(k);
        }
        return added;
    }

    /// <summary>0歳から maxYears 歳までの出番を、通算の月番号（歳×12 + 月 − 1）で並べる。</summary>
    public List<int> SlotIndices(int maxYears)
    {
        var list = new List<int>();
        int interval = Mathf.Max(1, intervalMonths);
        for (int i = firstMonth - 1; i < (maxYears + 1) * 12; i += interval) list.Add(i);
        return list;
    }
}
