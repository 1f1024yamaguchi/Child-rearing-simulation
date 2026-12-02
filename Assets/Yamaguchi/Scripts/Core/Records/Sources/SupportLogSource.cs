using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 支援制度の状態が Active（受給中）または Received（受取済）になったときに記録するソース（antigravity-life-recorder.md 2章）。
/// 毎月の入金や、同じ状態での更新通知では二重に記録しない。
/// </summary>
public class SupportLogSource : ILifeLogSource
{
    private LifeRecorder recorder;
    private SupportManager manager;
    private readonly Dictionary<string, SupportState> lastStates = new Dictionary<string, SupportState>();

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        manager = SupportManager.I != null ? SupportManager.I : Object.FindFirstObjectByType<SupportManager>();
        if (manager == null) return;

        lastStates.Clear();
        if (manager.Schemes != null)
        {
            foreach (var s in manager.Schemes)
            {
                if (s != null && !string.IsNullOrEmpty(s.id))
                    lastStates[s.id] = manager.GetState(s);
            }
        }

        manager.OnStateChanged += HandleStateChanged;
    }

    public void Detach()
    {
        if (manager != null)
        {
            manager.OnStateChanged -= HandleStateChanged;
            manager = null;
        }
        lastStates.Clear();
        recorder = null;
    }

    private void HandleStateChanged(SupportScheme scheme, SupportState state)
    {
        if (recorder == null || scheme == null || string.IsNullOrEmpty(scheme.id)) return;

        if (lastStates.TryGetValue(scheme.id, out var prev) && prev == state)
            return;

        lastStates[scheme.id] = state;

        if (state != SupportState.Active && state != SupportState.Received)
            return;

        string title = string.IsNullOrEmpty(scheme.title) ? scheme.name : scheme.title;
        string rawText = state == SupportState.Active
            ? $"{title}を受け始めた"
            : $"{title}を受け取った";
        string text = StoryTextFormatter.Format(rawText);
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;

        recorder.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = LifeLogKinds.Support,
            who = "family",
            text = text,
            amount = 0
        });
    }
}
