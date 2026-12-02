using UnityEngine;

/// <summary>
/// 子どもの趣味の種類が変わったときに記録するソース（antigravity-life-recorder.md 2章）。
/// レベルだけ上がったときは記録せず、種類が変わったときだけ記録する。
/// </summary>
public class HobbyLogSource : ILifeLogSource
{
    private LifeRecorder recorder;
    private ChildStatus child;
    private HobbyKind lastHobby = HobbyKind.なし;

    public void Attach(LifeRecorder recorder)
    {
        Detach();
        this.recorder = recorder;

        child = Household.I != null ? Household.I.Child : null;
        if (child == null) return;

        lastHobby = child.Hobby;
        child.OnHobbyChanged += HandleHobbyChanged;
    }

    public void Detach()
    {
        if (child != null)
        {
            child.OnHobbyChanged -= HandleHobbyChanged;
            child = null;
        }
        recorder = null;
    }

    private void HandleHobbyChanged(HobbyKind kind, int level)
    {
        if (recorder == null) return;
        if (kind == lastHobby) return;

        lastHobby = kind;
        if (kind == HobbyKind.なし) return;

        string hobbyName = HobbyDisplayName.Get(kind);
        string text = StoryTextFormatter.Format($"{hobbyName}に夢中になった");
        int ageDays = GameState.I != null ? Mathf.FloorToInt(GameState.I.AgeDays) : 0;

        recorder.Add(new LifeLogEntry
        {
            ageDays = ageDays,
            kind = LifeLogKinds.Hobby,
            who = "child",
            text = text,
            amount = 0
        });
    }
}
