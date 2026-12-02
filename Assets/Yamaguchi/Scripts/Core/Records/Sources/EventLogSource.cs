using Maruyama.Events;
using UnityEngine;

/// <summary>
/// イベントで選択肢が選ばれたときに記録するソース（antigravity-life-recorder.md 2章）。
/// </summary>
public class EventLogSource : ILifeLogSource
{
    private LifeRecorder recorder;
    private bool attached;

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;
        EventManager.OnEventResolved += HandleEventResolved;
        attached = true;
    }

    public void Detach()
    {
        if (attached)
        {
            EventManager.OnEventResolved -= HandleEventResolved;
            attached = false;
        }
        recorder = null;
    }

    private void HandleEventResolved(EventResolvedInfo info)
    {
        if (recorder == null) return;

        string title = StoryTextFormatter.Format(info.title);
        string choice = StoryTextFormatter.Format(info.choiceLabel);
        string text;
        if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(choice))
            text = $"{title}：{choice}";
        else if (!string.IsNullOrEmpty(title))
            text = title;
        else
            text = choice ?? "";

        int ageDays = info.ageDays >= 0
            ? info.ageDays
            : (GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0);

        recorder.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = LifeLogKinds.Event,
            who = "family",
            text = text,
            amount = info.money
        });
    }
}
