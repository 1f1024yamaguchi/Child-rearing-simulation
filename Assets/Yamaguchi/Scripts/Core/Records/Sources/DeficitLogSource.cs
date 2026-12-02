using UnityEngine;

/// <summary>
/// 赤字の月数が 0 → 1 になったときに記録するソース（antigravity-life-recorder.md 2章）。
/// </summary>
public class DeficitLogSource : ILifeLogSource
{
    private LifeRecorder recorder;
    private BankruptcyWatcher watcher;
    private int lastDeficitMonths;

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        watcher = Object.FindFirstObjectByType<BankruptcyWatcher>(FindObjectsInactive.Include);
        if (watcher == null) return;

        lastDeficitMonths = watcher.DeficitMonths;
        watcher.OnDeficitMonthsChanged += HandleDeficitMonthsChanged;
    }

    public void Detach()
    {
        if (watcher != null)
        {
            watcher.OnDeficitMonthsChanged -= HandleDeficitMonthsChanged;
            watcher = null;
        }
        recorder = null;
    }

    private void HandleDeficitMonthsChanged(int months)
    {
        int prev = lastDeficitMonths;
        lastDeficitMonths = months;

        if (recorder == null) return;
        if (prev == 0 && months == 1)
        {
            int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;
            recorder.Add(new LifeLogEntry
            {
                ageDays = ageDays,
                kind = LifeLogKinds.Deficit,
                who = "family",
                text = "赤字の月が始まった",
                amount = 0
            });
        }
    }
}
