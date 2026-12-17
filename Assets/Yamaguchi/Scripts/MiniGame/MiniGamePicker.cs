using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// どのミニゲームを何回出したかの履歴（セーブに入る）。
/// 種類は MiniGameKind の番号で持つ。MiniGameKind は並べ替えず、末尾に足すこと。
/// </summary>
[Serializable]
public class MiniGameHistory
{
    public List<int> kinds = new List<int>();     // 出したことのある種類
    public List<int> counts = new List<int>();    // kinds と同じ並びで、出した回数
    public List<int> cycle = new List<int>();     // 「全部出るまで繰り返さない」の今の周で、もう出した種類
    public int last = -1;                         // 直前に出した種類（まだ無ければ -1）

    public int Count(MiniGameKind k)
    {
        int i = kinds.IndexOf((int)k);
        return i < 0 ? 0 : counts[i];
    }

    public bool InCycle(MiniGameKind k) { return cycle.Contains((int)k); }

    public void Add(MiniGameKind k)
    {
        int i = kinds.IndexOf((int)k);
        if (i < 0) { kinds.Add((int)k); counts.Add(1); }
        else counts[i]++;
        if (!cycle.Contains((int)k)) cycle.Add((int)k);
        last = (int)k;
    }

    public void Clear()
    {
        kinds.Clear();
        counts.Clear();
        cycle.Clear();
        last = -1;
    }

    public MiniGameHistory Clone()
    {
        return JsonUtility.FromJson<MiniGameHistory>(JsonUtility.ToJson(this));
    }

    public string ToJson() { return JsonUtility.ToJson(this); }

    public void FromJson(string json)
    {
        Clear();
        if (string.IsNullOrEmpty(json)) return;
        try { JsonUtility.FromJsonOverwrite(json, this); }
        catch (Exception e)
        {
            Debug.LogWarning("[MiniGame] 履歴を読めなかったので空にします: " + e.Message);
            Clear();
            return;
        }
        if (kinds == null || counts == null || cycle == null || kinds.Count != counts.Count) Clear();
    }
}

/// <summary>
/// 出番ごとに、出すミニゲームを選ぶ。MiniGameSchedule（表）と MiniGameHistory（履歴）だけで決まるので、
/// ゲームの外（確認ウィンドウのシミュレーション）でも同じ結果になる。
/// </summary>
public static class MiniGamePicker
{
    /// <summary>
    /// この出番（slot = 歳×12 + 月 − 1）で出せる候補。期間・月・ON/OFF・回数の上限を見て、
    /// 優先の指定があれば優先のものだけにする。「同じゲームを避ける」決まりは Pick で見る。
    /// </summary>
    public static List<MiniGameScheduleEntry> Eligible(MiniGameSchedule table, MiniGameHistory history, int slot)
    {
        var list = new List<MiniGameScheduleEntry>();
        if (table == null || table.entries == null || slot < 0) return list;
        int month = slot % 12 + 1;
        foreach (var e in table.entries)
        {
            if (e == null || !e.enabled) continue;
            if (!e.InWindow(slot) || !e.MonthAllowed(month)) continue;
            if (e.maxPlays > 0 && history != null && history.Count(e.kind) >= e.maxPlays) continue;
            list.Add(e);
        }
        if (list.Exists(e => e.priority)) list.RemoveAll(e => !e.priority);
        return list;
    }

    /// <summary>
    /// この出番に出すミニゲームを1つ選ぶ。無ければ null。
    /// commit が true のときだけ履歴に記録する（予約の確認・シミュレーションの下見は false）。
    /// </summary>
    public static MiniGameKind? Pick(MiniGameSchedule table, MiniGameHistory history, int slot, Func<float> rng, bool commit)
    {
        var list = Eligible(table, history, slot);
        if (list.Count == 0) return null;

        bool resetCycle = false;
        switch (table.repeatRule)
        {
            case MiniGameRepeatRule.前回と同じは避ける:
                AvoidLast(list, history);
                break;
            case MiniGameRepeatRule.全部出るまで繰り返さない:
            {
                var fresh = list.FindAll(e => !history.InCycle(e.kind));
                if (fresh.Count > 0) list = fresh;
                else
                {
                    // 候補を1周したので、新しい周を始める。周の変わり目で同じものが続かないよう前回のものは外す
                    resetCycle = true;
                    AvoidLast(list, history);
                }
                break;
            }
        }

        var chosen = WeightedPick(list, rng);
        if (commit)
        {
            if (resetCycle) history.cycle.Clear();
            history.Add(chosen.kind);
        }
        return chosen.kind;
    }

    private static void AvoidLast(List<MiniGameScheduleEntry> list, MiniGameHistory history)
    {
        if (history == null || history.last < 0) return;
        // ほかに候補があるときだけ外す（1つしか無いときは、同じものが続いてもやむを得ない）
        if (list.Exists(e => (int)e.kind != history.last))
            list.RemoveAll(e => (int)e.kind == history.last);
    }

    private static MiniGameScheduleEntry WeightedPick(List<MiniGameScheduleEntry> list, Func<float> rng)
    {
        float total = 0f;
        foreach (var e in list) total += Mathf.Max(0f, e.weight);
        if (total <= 0f)
        {
            int i = Mathf.Min(list.Count - 1, (int)(rng() * list.Count));
            return list[i];
        }
        float r = rng() * total;
        foreach (var e in list)
        {
            float w = Mathf.Max(0f, e.weight);
            if (w <= 0f) continue;
            r -= w;
            if (r <= 0f) return e;
        }
        for (int i = list.Count - 1; i >= 0; i--) if (list[i].weight > 0f) return list[i];
        return list[list.Count - 1];
    }

    /// <summary>
    /// 0歳から maxYears 歳までの出番を、本番と同じ選び方で通しで引く（履歴はこの中だけ）。
    /// 戻り値は（出番の月番号, 出るミニゲーム。無ければ null）の並び。
    /// </summary>
    public static List<KeyValuePair<int, MiniGameKind?>> Simulate(MiniGameSchedule table, int maxYears, System.Random random)
    {
        var history = new MiniGameHistory();
        var result = new List<KeyValuePair<int, MiniGameKind?>>();
        Func<float> rng = () => (float)random.NextDouble();
        foreach (int slot in table.SlotIndices(maxYears))
            result.Add(new KeyValuePair<int, MiniGameKind?>(slot, Pick(table, history, slot, rng, true)));
        return result;
    }

    /// <summary>出番表の点検結果の1件。</summary>
    public class Issue
    {
        public bool isError;
        public string text;
        public Issue(bool isError, string text) { this.isError = isError; this.text = text; }
    }

    /// <summary>出番表の点検。出ないミニゲーム・候補が無い出番・表に無い種類などを知らせる。</summary>
    public static List<Issue> Validate(MiniGameSchedule table, int maxYears)
    {
        var issues = new List<Issue>();
        if (table == null) return issues;
        if (table.intervalMonths <= 0) issues.Add(new Issue(true, "出番の間隔が0以下です。ミニゲームは出ません。"));

        foreach (MiniGameKind k in Enum.GetValues(typeof(MiniGameKind)))
        {
            if (!table.entries.Exists(e => e != null && e.kind == k))
                issues.Add(new Issue(true, "「" + k + "」が出番表にありません。［出番表に足す］を押してください。"));
        }

        var slots = table.SlotIndices(maxYears);
        foreach (var e in table.entries)
        {
            if (e == null) continue;
            string name = "「" + e.kind + "」";
            if (!e.enabled)
            {
                issues.Add(new Issue(false, name + "は OFF です（出ません）。"));
                continue;
            }
            if (e.fromMonths < 0 || e.fromMonths > 11 || e.toMonths < 0 || e.toMonths > 11)
                issues.Add(new Issue(true, name + "の「か月」は 0〜11 で入れてください。"));
            if (e.ToIndex <= e.FromIndex)
            {
                issues.Add(new Issue(true, name + "の期間が空か逆です（" + e.PeriodText() + "）。出ません。"));
                continue;
            }
            int n = 0;
            foreach (int slot in slots)
                if (e.InWindow(slot) && e.MonthAllowed(slot % 12 + 1)) n++;
            if (n == 0)
                issues.Add(new Issue(true, name + "は、期間（" + e.PeriodText() + "）と月（" + e.MonthsText() + "）の中に出番が1回も無く、出ません。"));
            if (e.weight <= 0f)
                issues.Add(new Issue(false, name + "の重みが 0 以下です。ほかに候補があるときは選ばれません。"));
        }

        int empty = 0;
        int firstEmpty = -1;
        int lastEmpty = -1;
        foreach (int slot in slots)
        {
            if (Eligible(table, new MiniGameHistory(), slot).Count > 0) continue;
            empty++;
            if (firstEmpty < 0) firstEmpty = slot;
            lastEmpty = slot;
        }
        if (empty > 0)
            issues.Add(new Issue(false, "候補が無い出番が " + empty + " 回あります（" + SlotText(firstEmpty) + " 〜 " + SlotText(lastEmpty) + "）。その出番ではミニゲームは出ません。"));
        return issues;
    }

    /// <summary>出番の月番号を「3歳6月」の形にする。</summary>
    public static string SlotText(int slot)
    {
        return (slot / 12) + "歳" + (slot % 12 + 1) + "月";
    }
}
