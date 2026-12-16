using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 奨学金のできごとを記録するソース（scholarship.md 6章・antigravity-scholarship.md 依頼S5）。
/// 申し込んだ／採用候補・不採用／受け始めた／給付型の警告・停止・廃止。
/// ScholarshipManager.OnStateChanged のたびに、前回の写しと比べて変わった分だけ記録する（毎月の振り込みや同じ状態の通知では記録しない）。
/// セーブ・ロードで state が丸ごと入れ替わったときは、写しを取り直すだけで記録しない。
/// </summary>
public class ScholarshipLogSource : ILifeLogSource
{
    private struct Snap
    {
        public bool applied, screened, candidate, active, suspended, abolished;
        public int warningCount;
    }

    private LifeRecorder recorder;
    private ScholarshipManager manager;
    private ScholarshipState watchedState;
    private readonly Dictionary<int, Snap> last = new Dictionary<int, Snap>();

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        if (ScholarshipManager.I != null) Hook(ScholarshipManager.I);
        else ScholarshipManager.Created += Hook;   // 本体はあとから作られる（ScholarshipBootstrap）
    }

    public void Detach()
    {
        ScholarshipManager.Created -= Hook;
        if (manager != null)
        {
            manager.OnStateChanged -= HandleChanged;
            manager = null;
        }
        watchedState = null;
        last.Clear();
        recorder = null;
    }

    private void Hook(ScholarshipManager m)
    {
        if (recorder == null || m == null || manager == m) return;
        ScholarshipManager.Created -= Hook;
        manager = m;
        Resnapshot();
        manager.OnStateChanged += HandleChanged;
    }

    private void Resnapshot()
    {
        watchedState = manager.State;
        last.Clear();
        if (watchedState == null) return;
        foreach (var e in watchedState.entries)
            if (e != null) last[e.kind] = SnapOf(e);
    }

    private static Snap SnapOf(ScholarshipEntry e) => new Snap
    {
        applied = e.applied, screened = e.screened, candidate = e.candidate, active = e.active,
        suspended = e.suspended, abolished = e.abolished, warningCount = e.warningCount,
    };

    private void HandleChanged()
    {
        if (recorder == null || manager == null) return;

        // ロードで state が入れ替わったら、記録せずに写しだけ取り直す
        if (!ReferenceEquals(watchedState, manager.State)) { Resnapshot(); return; }

        // 予約をやり直すと（浪人中の再予約など）entries が一度空になる。前の年の写しを残すと、また申し込んでも「変わっていない」と見えて記録されない
        var present = new HashSet<int>();
        foreach (var e in watchedState.entries) if (e != null) present.Add(e.kind);
        var stale = new List<int>();
        foreach (var k in last.Keys) if (!present.Contains(k)) stale.Add(k);
        foreach (var k in stale) last.Remove(k);

        var applied = new List<string>();
        foreach (var e in watchedState.entries)
        {
            if (e == null) continue;
            last.TryGetValue(e.kind, out var prev);   // 無ければ全部 false の写し
            var now = SnapOf(e);
            string name = KindName(e.Kind);

            if (now.applied && !prev.applied) applied.Add(name);

            if (now.screened && !prev.screened && now.applied)
                Record(now.candidate ? $"{name}の採用候補になった" : $"{name}は採用されなかった");

            if (now.active && !prev.active)
                Record(e.Kind == ScholarshipKind.Kyufu ? $"{name}を受け始めた" : $"{name}を借り始めた");

            if (e.Kind == ScholarshipKind.Kyufu)
            {
                if (now.warningCount > prev.warningCount && !now.suspended && !now.abolished) Record($"{name}で成績の警告を受けた");
                if (now.suspended && !prev.suspended) Record($"{name}が停止された");
                if (now.abolished && !prev.abolished) Record($"{name}が廃止された");
            }

            last[e.kind] = now;
        }

        if (applied.Count > 0) Record($"奨学金（{string.Join("・", applied)}）に申し込んだ");
    }

    private static string KindName(ScholarshipKind k)
    {
        switch (k)
        {
            case ScholarshipKind.Kyufu: return "給付型奨学金";
            case ScholarshipKind.Daiisshu: return "第一種奨学金";
            case ScholarshipKind.Dainishu: return "第二種奨学金";
            case ScholarshipKind.NyugakuZogaku: return "入学時特別増額";
            default: return k.ToString();
        }
    }

    private void Record(string rawText)
    {
        if (recorder == null) return;
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;
        recorder.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = LifeLogKinds.Scholarship,
            who = "child",
            text = StoryTextFormatter.Format(rawText),
            amount = 0,
        });
    }
}
