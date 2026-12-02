using UnityEngine;

/// <summary>
/// 子どもの将来の夢が決まったときに記録するソース（antigravity-life-recorder.md 2章）。
/// </summary>
public class DreamLogSource : ILifeLogSource
{
    private LifeRecorder recorder;
    private DreamSystem dreamSystem;

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        dreamSystem = DreamSystem.I != null ? DreamSystem.I : Object.FindFirstObjectByType<DreamSystem>(FindObjectsInactive.Include);
        if (dreamSystem == null) return;

        dreamSystem.OnDreamDecided += HandleDreamDecided;
    }

    public void Detach()
    {
        if (dreamSystem != null)
        {
            dreamSystem.OnDreamDecided -= HandleDreamDecided;
            dreamSystem = null;
        }
        recorder = null;
    }

    private void HandleDreamDecided(CareerDefinition career)
    {
        if (recorder == null || career == null) return;

        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;
        string text = StoryTextFormatter.Format($"将来の夢は{career.DisplayNameOrName}");

        recorder.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = LifeLogKinds.Dream,
            who = "child",
            text = text,
            amount = 0
        });
    }
}
